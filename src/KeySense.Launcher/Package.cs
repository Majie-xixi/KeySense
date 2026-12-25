using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace KeySense.Deployment;

// Shared by the inbox CLR launcher and the .NET 10 download verifier.
internal static partial class Package
{
    internal const string Exe = "KeySense.App.exe";
    internal const string Manifest = "files.sha256";

    internal static bool IsVersion(string value) =>
        Version.TryParse(value, out var v) && v.Revision < 0 && v.Build >= 0 && v.ToString() == value;

    static string PackageError(string key)
    {
#if NETFRAMEWORK
        // The standalone launcher records the failure type and displays its own recovery message.
        return key;
#else
        return KeySense.Core.I18n.T(key);
#endif
    }

    static FileVersionInfo VersionInfo(string path)
    {
        // GetFileVersionInfo may report empty fields past MAX_PATH even when
        // File.OpenRead succeeds (notably under long per-user staging paths).
        string full = Path.GetFullPath(path);
        if (full.Length >= 260 && !full.StartsWith(@"\\?\",StringComparison.Ordinal))
            full = full.StartsWith(@"\\",StringComparison.Ordinal)
                ? @"\\?\UNC\" + full.Substring(2) : @"\\?\" + full;
        return FileVersionInfo.GetVersionInfo(full);
    }

    internal static void CheckDirectory(string path)
    {
        if ((File.GetAttributes(path) & (FileAttributes.Directory | FileAttributes.ReparsePoint)) != FileAttributes.Directory)
            throw new InvalidDataException(PackageError("package.link"));
    }

    static bool Matches(string path, string hash)
    {
        if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return false;
        using var sha = SHA256.Create();
        using var input = File.OpenRead(path);
        return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").Equals(hash, StringComparison.OrdinalIgnoreCase);
    }

    // Only the flat Windows publish payload and one level of satellite assemblies are owned.
    static Dictionary<string,string> ReadFiles(string dir)
    {
        CheckDirectory(dir);
        string list = Path.Combine(dir, Manifest);
        if ((File.GetAttributes(list) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidDataException(PackageError("package.invalid"));
        var files = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadLines(list))
        {
            var match = Regex.Match(line, @"^([a-fA-F0-9]{64})  ((?:[a-z]{2}(?:-[A-Za-z]{2,4})?/[A-Za-z0-9._-]+\.resources\.dll|[A-Za-z0-9_][A-Za-z0-9._-]*\.(?:dll|exe)|KeySense\.App\.(?:deps|runtimeconfig)\.json))$");
            if (!match.Success) throw new InvalidDataException(PackageError("package.extra"));
            files.Add(match.Groups[2].Value.Replace('/', Path.DirectorySeparatorChar), match.Groups[1].Value);
        }
        if (!files.ContainsKey(Exe) || !files.ContainsKey("KeySense.App.dll"))
            throw new InvalidDataException(PackageError("package.missing"));
        return files;
    }

    internal static void Validate(string dir, string version)
    {
        var expected = ReadFiles(dir);
        var actual = new List<string>(Directory.GetFiles(dir));
        foreach (var child in Directory.GetDirectories(dir))
        {
            CheckDirectory(child);
            if (Directory.GetDirectories(child).Length != 0 || Directory.GetFiles(child).Length == 0)
                throw new InvalidDataException(PackageError("package.unknown"));
            actual.AddRange(Directory.GetFiles(child));
        }
        if (actual.Count != expected.Count + 1 || expected.Any(f => !Matches(Path.Combine(dir, f.Key), f.Value)))
            throw new InvalidDataException(PackageError("package.corrupt"));
        var info = VersionInfo(Path.Combine(dir, Exe));
        if (!IsVersion(version) || info.ProductName != "KeySense.App" || info.FileVersion != version + ".0")
            throw new InvalidDataException(PackageError("package.version"));
    }

    // Never recursively delete a version directory. Preserve unknown or changed files.
    internal static void Retire(string dir)
    {
        var files = ReadFiles(dir);
        foreach (var pair in files)
        {
            string path = Path.Combine(dir, pair.Key);
            if (!File.Exists(path)) continue;
            CheckDirectory(Path.GetDirectoryName(path)!);
            if (Matches(path, pair.Value)) File.Delete(path);
        }
        RemoveEmptyLanguages(dir, files.Keys);
        File.Delete(Path.Combine(dir, Manifest));
        if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    static void RemoveEmptyLanguages(string root, IEnumerable<string> names)
    {
        foreach (var sub in names.Select(Path.GetDirectoryName).Distinct())
        {
            if (string.IsNullOrEmpty(sub)) continue;
            string dir = Path.Combine(root, sub);
            if (!Directory.Exists(dir)) continue;
            CheckDirectory(dir);
            if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
        }
    }
}
