using Godot;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using HttpClient = System.Net.Http.HttpClient;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;

namespace CoopWalk.Diagnostics;

/// <summary>
/// Collects what we need to debug a playtest: the Godot log files (the game logs through GD.Print) plus
/// a small info file, zipped. F9 or the menu button sends it. With an upload address (BuildInfo.ReportEndpoint,
/// a Discord-style webhook that accepts a multipart file) the zip is uploaded; otherwise it is saved
/// under user://reports and its folder opens, so the player can send it by hand.
/// </summary>
public partial class ReportService : Node
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    public Game Game { get; set; }

    private bool _busy;

    public override void _Ready()
    {
        // Put unhandled exceptions in the log too: they are the most useful thing to see in a report
        AppDomain.CurrentDomain.UnhandledException += (_, e) => GD.PrintErr($"UNHANDLED EXCEPTION: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) => GD.PrintErr($"UNOBSERVED TASK EXCEPTION: {e.Exception}");
        GD.Print("---- " + Header().Replace("\n", " | "));
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F9 }) SendReport();
    }

    public void SendReport()
    {
        if (_busy) return;
        _busy = true;
        Game.Menu.ShowBanner("Sending report...");

        // Everything that touches the scene is read here, on the main thread
        string info = Header();
        string who = SteamService.IsReady ? SteamService.MyName : "anonymous";
        Task.Run(() => Deliver(info, who));
    }

    private async Task Deliver(string info, string who)
    {
        string message;
        try
        {
            var zip = BuildZip(info);
            if (BuildInfo.ReportEndpoint == "")
            {
                message = $"Report saved: {zip}. Send this file to the developer.";
                // Show the file to the player (not in headless test runs)
                if (DisplayServer.GetName() != "headless") Callable.From(() => OS.ShellOpen(Path.GetDirectoryName(zip))).CallDeferred();
            }
            else
            {
                using var form = new MultipartFormDataContent();
                form.Add(new StringContent($"CoopWalk report from {who}, build {BuildInfo.Short}"), "content");
                form.Add(new ByteArrayContent(await File.ReadAllBytesAsync(zip)), "files[0]", Path.GetFileName(zip));
                using var response = await Http.PostAsync(BuildInfo.ReportEndpoint, form);
                message = response.IsSuccessStatusCode
                    ? "Report sent. Thank you!"
                    : $"Report upload failed ({(int)response.StatusCode}). Saved at {zip}";
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"Report failed: {e}");
            message = $"Report failed: {e.Message}";
        }
        Callable.From(() => Finish(message)).CallDeferred();
    }

    private void Finish(string message)
    {
        _busy = false;
        GD.Print(message);
        Game.Menu.ShowBanner(message);
    }

    /// <summary>Zips info.txt and the three newest Godot logs into user://reports.</summary>
    private static string BuildZip(string info)
    {
        var dir = ProjectSettings.GlobalizePath("user://reports");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"report-{DateTime.UtcNow:yyyyMMdd-HHmmss}.zip");

        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        var infoEntry = zip.CreateEntry("info.txt");
        using (var writer = new StreamWriter(infoEntry.Open(), new UTF8Encoding(false))) writer.Write(info);

        var logDir = ProjectSettings.GlobalizePath("user://logs");
        if (Directory.Exists(logDir))
        {
            foreach (var log in new DirectoryInfo(logDir).GetFiles("*.log").OrderByDescending(f => f.LastWriteTimeUtc).Take(3))
            {
                // The current log is still open for writing by the engine: share it
                using var source = new FileStream(log.FullName, FileMode.Open, System.IO.FileAccess.Read, FileShare.ReadWrite);
                using var target = zip.CreateEntry(log.Name).Open();
                source.CopyTo(target);
            }
        }
        return path;
    }

    private string Header()
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Build: {BuildInfo.Short} ({BuildInfo.Commit})");
        sb.AppendLine($"Time: {DateTime.UtcNow:u}");
        sb.AppendLine($"OS: {OS.GetName()} {OS.GetVersion()}");
        sb.AppendLine($"CPU: {OS.GetProcessorName()} x{OS.GetProcessorCount()}");
        sb.AppendLine($"GPU: {RenderingServer.GetVideoAdapterName()} ({RenderingServer.GetVideoAdapterVendor()})");
        sb.AppendLine($"Godot: {Engine.GetVersionInfo()["string"]}");
        sb.AppendLine(SteamService.IsReady ? $"Steam: ready, in lobby: {SteamService.InLobby}" : $"Steam: {SteamService.InitError}");
        sb.Append($"Session: server={Game.IsServer} split={Game.SplitScreen} peer={Game.LocalPeer} " +
                  $"level={Game.Levels?.CurrentId ?? "none"}");
        return sb.ToString();
    }
}
