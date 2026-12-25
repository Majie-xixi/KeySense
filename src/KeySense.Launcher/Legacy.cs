using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace KeySense.Deployment;

internal static partial class Package
{
    [DataContract]
    sealed class Dependencies
    {
        [DataMember(Name="targets")] public Dictionary<string,Dictionary<string,Library>>? Targets { get; set; }
    }

    [DataContract]
    sealed class Library
    {
        [DataMember(Name="runtime")] public Dictionary<string,Asset>? Runtime { get; set; }
        [DataMember(Name="native")] public Dictionary<string,Asset>? Native { get; set; }
    }

    [DataContract]
    sealed class Asset
    {
        [DataMember(Name="fileVersion")] public string? FileVersion { get; set; }
    }

    // Never use paths from the old dependency graph as deletion targets.
    static Dictionary<string,string> LegacyVersions(string root, string version)
    {
        string path = Path.Combine(root,"KeySense.App.deps.json");
        var result = new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(path) || new FileInfo(path).Length > 2_000_000 ||
            (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return result;
        try
        {
            using var input = File.OpenRead(path);
            var reader = new DataContractJsonSerializer(typeof(Dependencies),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat=true });
            var manifest = (Dependencies?)reader.ReadObject(input);
            if (manifest?.Targets == null ||
                !manifest.Targets.TryGetValue(".NETCoreApp,Version=v10.0/win-x64",out var target) ||
                !target.ContainsKey("KeySense.App/"+version)) return result;
            foreach (var library in target.Values)
            foreach (var assets in new[]{library?.Runtime,library?.Native})
            {
                if (assets == null) continue;
                foreach (var file in assets)
                    if (file.Value?.FileVersion is string v && Version.TryParse(v,out _))
                        result[Path.GetFileName(file.Key)] = v;
            }
        }
        catch (Exception ex) when (ex is SerializationException or ArgumentException or System.Xml.XmlException)
        { result.Clear(); }
        return result;
    }

    // Metadata is not proof of byte identity. Keep cross-patch matches in
    // a recoverable archive and leave unrecognised files exactly where they are.
    static void ArchiveDependency(string root, string version, string relative, string replacement,
        Dictionary<string,string> dependencies)
    {
        string path = Path.Combine(root,relative);
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return;
        string key = Path.GetFileName(relative).Replace(".resources.dll",".dll");
        if (!dependencies.TryGetValue(key,out string expected)) return;
        var old = VersionInfo(path);
        var next = VersionInfo(replacement);
        if (expected != $"{old.FileMajorPart}.{old.FileMinorPart}.{old.FileBuildPart}.{old.FilePrivatePart}" ||
            expected == "0.0.0.0" || old.CompanyName != next.CompanyName || old.ProductName != next.ProductName ||
            !string.Equals(old.OriginalFilename,next.OriginalFilename,StringComparison.OrdinalIgnoreCase) ||
            (string.IsNullOrEmpty(old.OriginalFilename) && key != "e_sqlite3.dll")) return;
        string archive = Path.Combine(root,"Updates");
        foreach (string part in new[]{"Legacy",version,Path.GetDirectoryName(relative)})
        {
            if (string.IsNullOrEmpty(part)) continue;
            archive = Path.Combine(archive,part);
            Directory.CreateDirectory(archive);
            CheckDirectory(archive);
        }
        File.Move(path,Path.Combine(archive,Path.GetFileName(relative)));
    }

    internal static void CleanLegacy(string root, string installed)
    {
        string legacy = Path.Combine(root, Exe);
        if (!File.Exists(legacy) || !File.Exists(Path.Combine(root,"KeySense.install.ini"))) return;
        var old = VersionInfo(legacy);
        if (old.ProductName != "KeySense.App" || old.FileMajorPart != 0 || old.FileMinorPart < 7 || old.FileMinorPart > 11) return;

        string version = $"0.{old.FileMinorPart}.{old.FileBuildPart}";
        var dependencies = LegacyVersions(root,version);
        var files = ReadFiles(installed);
        // The diagnostics DLL embeds the runtime patch in its filename.
        const string diagnostic = @"^mscordaccore_amd64_amd64_10\.0\.\d+\.\d+\.dll$";
        var replacement = files.Keys.FirstOrDefault(k => Regex.IsMatch(k,diagnostic));
        if (replacement != null)
        {
            foreach (string file in Directory.GetFiles(root,"mscordaccore_amd64_amd64_*.dll"))
            {
                string name = Path.GetFileName(file);
                if (!files.ContainsKey(name) && Regex.IsMatch(name,diagnostic))
                    ArchiveDependency(root,version,name,Path.Combine(installed,replacement),dependencies);
            }
        }
        foreach (var pair in files)
        {
            string path = Path.Combine(root, pair.Key);
            if (!File.Exists(path) || pair.Key == Exe) continue;
            CheckDirectory(Path.GetDirectoryName(path)!);
            if (Matches(path, pair.Value)) File.Delete(path);
            else if (!pair.Key.StartsWith("KeySense.",StringComparison.OrdinalIgnoreCase))
                ArchiveDependency(root,version,pair.Key,Path.Combine(installed,pair.Key),dependencies);
        }
        RemoveEmptyLanguages(root, files.Keys);
        foreach (string component in new[]{"KeySense.Core","KeySense.Engine","KeySense.Infrastructure","KeySense.App"})
        {
            string path = Path.Combine(root, component + ".dll");
            if (!File.Exists(path)) continue;
            var info = VersionInfo(path);
            if (info.ProductName != component || info.FileVersion != old.FileVersion) continue;
            File.Delete(path);
            File.Delete(Path.ChangeExtension(path, ".pdb"));
        }
        File.Delete(Path.Combine(root,"KeySense.App.deps.json"));
        File.Delete(Path.Combine(root,"KeySense.App.runtimeconfig.json"));
        File.Delete(legacy);
    }
}
