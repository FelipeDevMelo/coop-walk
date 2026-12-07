using CoopWalk.Diagnostics;
using Godot;
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using HttpClient = System.Net.Http.HttpClient;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace CoopWalk.Updates;

/// <summary>
/// Self-update from the rolling "latest" GitHub release, so testers do not download a zip each time.
/// At startup it compares the build's commit (version.txt) with the release's. On request it downloads
/// the zip, unpacks it, and hands over to a small script that waits for the game to exit, copies the
/// new files over the install folder and starts the game again (Windows cannot replace a running exe).
/// The update starts by itself at launch, so testers just open the game. To avoid a restart loop when an
/// install cannot work (for example a read-only folder), the target commit is remembered and an already
/// tried update is only offered as a button the second time.
/// Only packaged release builds update; editor and local builds have no version.txt and stay as they are.
/// </summary>
public partial class Updater : Node
{
    private static readonly HttpClient Http = CreateClient();

    public enum UpdateState { Disabled, Checking, UpToDate, Available, Downloading, Failed }

    /// <summary>Written from background tasks, read by the menu every frame.</summary>
    public UpdateState State { get; private set; } = UpdateState.Disabled;
    public string Message { get; private set; } = "";
    public float Progress { get; private set; }

    private string _downloadUrl = "";
    private string _latest = "";
    private long _downloadSize;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("CoopWalk-updater");
        return client;
    }

    public override void _Ready()
    {
        if (!BuildInfo.IsPackaged || OS.GetName() != "Windows")
        {
            Message = Loc.T("Build: {0} (no self-update)", BuildInfo.Short);
            return;
        }
        State = UpdateState.Checking;
        Message = Loc.T("Build {0}: checking for updates...", BuildInfo.Short);
        Task.Run(CheckAsync);
    }

    private async Task CheckAsync()
    {
        try
        {
            var json = await Http.GetStringAsync($"https://api.github.com/repos/{BuildInfo.Repository}/releases/tags/latest");
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            // The workflow creates the release with --target <commit sha>
            string latest = root.GetProperty("target_commitish").GetString() ?? "";
            foreach (var asset in root.GetProperty("assets").EnumerateArray())
            {
                if (!(asset.GetProperty("name").GetString() ?? "").EndsWith(".zip")) continue;
                _downloadUrl = asset.GetProperty("browser_download_url").GetString() ?? "";
                _downloadSize = asset.GetProperty("size").GetInt64();
                break;
            }

            if (_downloadUrl == "" || latest == "") throw new Exception("the release has no build attached");
            if (latest.StartsWith(BuildInfo.Commit, StringComparison.OrdinalIgnoreCase) || BuildInfo.Commit.StartsWith(latest, StringComparison.OrdinalIgnoreCase))
            {
                Message = Loc.T("Build {0}: up to date", BuildInfo.Short);
                State = UpdateState.UpToDate;
                if (File.Exists(AttemptFile)) File.Delete(AttemptFile);
            }
            else
            {
                _latest = latest;
                Message = Loc.T("Update available ({0}), you have {1}", latest[..Math.Min(7, latest.Length)], BuildInfo.Short);
                State = UpdateState.Available;
                if (TriedBefore()) Message += Loc.T(". The automatic update did not work: click the button to retry.");
                else Install();
            }
        }
        catch (Exception e)
        {
            // Offline or rate-limited: not worth bothering the player
            GD.Print($"Update check failed: {e.Message}");
            Message = Loc.T("Build {0}: could not check for updates", BuildInfo.Short);
            State = UpdateState.Failed;
        }
    }

    private static string AttemptFile => ProjectSettings.GlobalizePath("user://update_attempt.txt");

    private bool TriedBefore() => File.Exists(AttemptFile) && File.ReadAllText(AttemptFile).Trim() == _latest;

    /// <summary>Downloads the new build and restarts the game into it.</summary>
    public void Install()
    {
        if (State != UpdateState.Available) return;
        State = UpdateState.Downloading;
        Progress = 0;
        Message = "Downloading the update...";
        int pid = Process.GetCurrentProcess().Id;
        File.WriteAllText(AttemptFile, _latest);
        Task.Run(() => InstallAsync(pid));
    }

    private async Task InstallAsync(int pid)
    {
        try
        {
            var work = ProjectSettings.GlobalizePath("user://update");
            if (Directory.Exists(work)) Directory.Delete(work, recursive: true);
            Directory.CreateDirectory(work);
            var zipPath = Path.Combine(work, "CoopWalk-windows.zip");

            using (var response = await Http.GetAsync(_downloadUrl, HttpCompletionOption.ResponseHeadersRead))
            {
                response.EnsureSuccessStatusCode();
                using var source = await response.Content.ReadAsStreamAsync();
                using var target = File.Create(zipPath);
                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await source.ReadAsync(buffer)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read));
                    done += read;
                    if (_downloadSize > 0) Progress = (float)done / _downloadSize;
                }
                if (_downloadSize > 0 && done != _downloadSize) throw new Exception("the download is incomplete");
            }

            Message = "Installing...";
            var unpacked = Path.Combine(work, "new");
            ZipFile.ExtractToDirectory(zipPath, unpacked);
            var source_ = Path.Combine(unpacked, "CoopWalk");
            if (!File.Exists(Path.Combine(source_, "CoopWalk.exe"))) throw new Exception("the update has no CoopWalk.exe");

            // The script outlives the game: wait for it to exit, copy over the install folder, relaunch
            var script = Path.Combine(work, "apply.cmd");
            var install = BuildInfo.InstallDir;
            File.WriteAllText(script,
                "@echo off\r\n" +
                ":wait\r\n" +
                $"tasklist /FI \"PID eq {pid}\" 2>nul | find \"{pid}\" >nul\r\n" +
                "if not errorlevel 1 (\r\n  timeout /t 1 /nobreak >nul\r\n  goto wait\r\n)\r\n" +
                $"xcopy /E /Y /Q \"{source_}\\*\" \"{install}\\\" >nul\r\n" +
                $"start \"\" \"{Path.Combine(install, "CoopWalk.exe")}\"\r\n");
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{script}\"") { UseShellExecute = false, CreateNoWindow = true });

            Message = "Restarting into the new build...";
            Callable.From(() => GetTree().Quit()).CallDeferred();
        }
        catch (Exception e)
        {
            GD.PrintErr($"Update failed: {e}");
            Message = Loc.T("Update failed: {0}", e.Message);
            State = UpdateState.Failed;
        }
    }
}
