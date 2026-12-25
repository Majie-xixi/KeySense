using static KeySense.Core.I18n;
using KeySense.Deployment;
using System.Text.Json;

namespace KeySense.Infrastructure;

public static class InstallLayout
{
    public static string Root => ResolveRoot(AppContext.BaseDirectory);

    // A pinned shortcut may still target the binary inside an older version.
    public static bool ShouldRelaunch(string baseDirectory)
    {
        var dir = new DirectoryInfo(Path.TrimEndingDirectorySeparator(baseDirectory));
        string root = ResolveRoot(baseDirectory);
        if (root == dir.FullName) return false;
        try
        {
            using var state = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"Updates","current.json")));
            return !state.RootElement.TryGetProperty("current",out var current) || current.GetString() != dir.Name;
        }
        catch (Exception ex) when (ex is IOException or JsonException or InvalidOperationException) { return true; }
    }

    public static string ResolveRoot(string baseDirectory)
    {
        var dir = new DirectoryInfo(Path.TrimEndingDirectorySeparator(baseDirectory));
        if (!Package.IsVersion(dir.Name) || dir.Parent?.Name != "Application")
            return dir.FullName;
        var root = dir.Parent.Parent?.FullName;
        if (root == null || !File.Exists(Path.Combine(root,"KeySense.exe")))
            throw new InvalidDataException(T("update.noLauncher"));
        return root;
    }
}
