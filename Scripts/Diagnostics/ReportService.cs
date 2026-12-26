using Godot;
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using HttpClient = System.Net.Http.HttpClient;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace CoopWalk.Diagnostics;

/// <summary>
/// Collects what we need to debug a playtest: the Godot log files (the game logs through GD.Print), a
/// small info file and, from the report form (UI/ReportDialog), the player's description and a screenshot,
/// all zipped. With an upload address (BuildInfo.ReportEndpoint, a Discord-style webhook that accepts
/// multipart files) the zip is uploaded, with the text and picture also shown in the message; otherwise
/// the zip is saved under user://reports and its folder opens, so the player can send it by hand.
/// </summary>
public partial class ReportService : Node
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(60) };

    public Game Game { get; set; }

    private bool _busy;

    public bool IsBusy => _busy;

    public override void _Ready()
    {
        // Put unhandled exceptions in the log too: they are the most useful thing to see in a report
        AppDomain.CurrentDomain.UnhandledException += (_, e) => GD.PrintErr($"UNHANDLED EXCEPTION: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) => GD.PrintErr($"UNOBSERVED TASK EXCEPTION: {e.Exception}");
        GD.Print("---- " + Header().Replace("\n", " | "));
    }

    /// <param name="screenshot">PNG bytes, or null when there is no picture.</param>
    public void SendReport(string description = "", byte[] screenshot = null)
    {
        if (_busy) return;
        _busy = true;
        Game.Menu.ShowBanner("Sending report...");

        // Everything that touches the scene is read here, on the main thread
        string info = Header();
        string who = SteamService.IsReady ? SteamService.MyName : "anonymous";
        Task.Run(() => Deliver(info, who, description, screenshot));
    }

    private async Task Deliver(string info, string who, string description, byte[] screenshot)
    {
        string message;
        try
        {
            var zip = BuildZip(info, description, screenshot);
            if (BuildInfo.ReportEndpoint == "")
            {
                message = Loc.T("Report saved: {0}. Send this file to the developer.", zip);
                // Show the file to the player (not in headless test runs)
                if (DisplayServer.GetName() != "headless") Callable.From(() => OS.ShellOpen(Path.GetDirectoryName(zip))).CallDeferred();
            }
            else
            {
                using var form = new MultipartFormDataContent();
                var content = $"CoopWalk report from {who}, build {BuildInfo.Short}";
                if (description != "") content += $"\n{description}";
                // Players write this text: never let it ping anyone on the server
                var payload = JsonSerializer.Serialize(new { content, allowed_mentions = new { parse = Array.Empty<string>() } });
                form.Add(new StringContent(payload, Encoding.UTF8, "application/json"), "payload_json");
                form.Add(new ByteArrayContent(await File.ReadAllBytesAsync(zip)), "files[0]", Path.GetFileName(zip));
                if (screenshot != null) form.Add(new ByteArrayContent(screenshot), "files[1]", "screenshot.png");
                using var response = await Http.PostAsync(BuildInfo.ReportEndpoint, form);
                message = response.IsSuccessStatusCode
                    ? "Report sent. Thank you!"
                    : Loc.T("Report upload failed ({0}). Saved at {1}", (int)response.StatusCode, zip);
            }
        }
        catch (Exception e)
        {
            GD.PrintErr($"Report failed: {e}");
            message = Loc.T("Report failed: {0}", e.Message);
        }
        Callable.From(() => Finish(message)).CallDeferred();
    }

    private void Finish(string message)
    {
        _busy = false;
        GD.Print(message);
        Game.Menu.ShowBanner(message);
    }

    /// <summary>Zips info.txt, the description, the screenshot and the three newest Godot logs into user://reports.</summary>
    private static string BuildZip(string info, string description, byte[] screenshot)
    {
        var dir = ProjectSettings.GlobalizePath("user://reports");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"report-{DateTime.UtcNow:yyyyMMdd-HHmmss}.zip");

        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        AddText(zip, "info.txt", info);
        if (description != "") AddText(zip, "description.txt", description);
        if (screenshot != null)
        {
            using var picture = zip.CreateEntry("screenshot.png").Open();
            picture.Write(screenshot);
        }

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

    private static void AddText(ZipArchive zip, string name, string text)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(text);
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
        sb.Append($"Session: server={Game.IsServer} offline={Game.Offline} players here={Game.Locals?.Slots.Count} peer={Game.LocalPeer} " +
                  $"level={Game.Levels?.CurrentId ?? "none"}");
        return sb.ToString();
    }
}
