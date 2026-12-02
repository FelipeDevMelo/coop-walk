using Godot;
using System.IO;

namespace CoopWalk.Diagnostics;

/// <summary>
/// What this build is. The release workflow writes two small files next to the executable:
/// <c>version.txt</c> (the commit the build was made from, used by the updater and in reports) and,
/// when the repository has a REPORT_WEBHOOK_URL secret, <c>report_endpoint.txt</c> (where reports
/// are uploaded). Local and editor runs have neither, so they report as "dev" and never self-update.
/// </summary>
public static class BuildInfo
{
    public const string Repository = "FelipeDevMelo/coop-walk";

    /// <summary>Full commit hash of the build, or "dev" outside the release workflow.</summary>
    public static string Commit { get; private set; }
    public static bool IsPackaged => Commit != "dev";
    public static string Short => IsPackaged ? Commit[..System.Math.Min(7, Commit.Length)] : "dev";

    /// <summary>Upload address for reports; empty when this build has none (reports are saved locally).</summary>
    public static string ReportEndpoint { get; }

    /// <summary>The folder holding the executable (where an update is installed).</summary>
    public static string InstallDir { get; }

    static BuildInfo()
    {
        InstallDir = Path.GetDirectoryName(OS.GetExecutablePath()) ?? "";
        Commit = ReadSibling("version.txt", "dev");
        ReportEndpoint = ReadSibling("report_endpoint.txt", "");
    }

    /// <summary>Test hook (--fake-build): pretend to be another release build.</summary>
    public static void Override(string commit) => Commit = commit;

    private static string ReadSibling(string name, string fallback)
    {
        try
        {
            var path = Path.Combine(InstallDir, name);
            if (File.Exists(path))
            {
                var text = File.ReadAllText(path).Trim();
                if (text.Length > 0) return text;
            }
        }
        catch (System.Exception e)
        {
            GD.PrintErr($"Could not read {name}: {e.Message}");
        }
        return fallback;
    }
}
