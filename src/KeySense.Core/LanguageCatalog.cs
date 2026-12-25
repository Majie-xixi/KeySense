using System.Text.Json;
using System.Text.RegularExpressions;

namespace KeySense.Core;

public sealed record LanguagePack(string Code, string Name, Dictionary<string,string> Strings);

// Resolve at display time, so a language change also updates an unfinished lesson.
public sealed record LocalizedMessage(string Key, params object?[] Arguments)
{
    public override string ToString() => I18n.T(Key, Arguments);
}

public sealed class LanguageCatalog
{
    public const string DefaultCode = "zh-CN";
    const string Prefix = "KeySense.Languages.";
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    static readonly Regex Slot = new(@"\{[0-9]\}");
    static readonly LanguagePack[] BuiltIns = ReadBuiltIns();
    static readonly LanguagePack Fallback = BuiltIns.Single(x => x.Code == DefaultCode);
    readonly string? preference;

    public LanguagePack Active { get; private set; } = Fallback;
    public IReadOnlyList<LanguagePack> Choices { get; }
    public bool HasInvalidTranslations { get; private set; }

    public LanguageCatalog(string? dataRoot = null, string? installRoot = null)
    {
        var choices = new List<LanguagePack>(BuiltIns);
        Choices = choices;
        if (installRoot != null)
        {
            try
            {
                var ini = Path.Combine(installRoot, "KeySense.install.ini");
                if (File.Exists(ini))
                {
                    var language = File.ReadLines(ini).FirstOrDefault(line =>
                        line.StartsWith("Language=", StringComparison.OrdinalIgnoreCase));
                    if (language != null) Select(language["Language=".Length..].Trim(), persist: false);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // A missing installer default must not prevent reading the user's preference.
            }
        }
        if (dataRoot == null) return;

        var config = Path.Combine(dataRoot, "Config");
        preference = Path.Combine(config, "language.txt");
        var directory = Path.Combine(config, "Languages");
        try
        {
            if (Directory.Exists(directory))
                foreach (var file in Directory.EnumerateFiles(directory, "*.json").Order(StringComparer.OrdinalIgnoreCase))
                    ReadPack(file, choices);
            if (File.Exists(preference) && new FileInfo(preference).Length <= 128)
                Select(File.ReadAllText(preference).Trim(), persist: false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            HasInvalidTranslations = true;
        }
    }

    static LanguagePack[] ReadBuiltIns()
    {
        var assembly = typeof(LanguageCatalog).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(x => x.StartsWith(Prefix, StringComparison.Ordinal))
            .Select(x => {
                using var stream = assembly.GetManifestResourceStream(x)!;
                return JsonSerializer.Deserialize<LanguagePack>(stream, Json)!;
            })
            .OrderByDescending(x => x.Code == DefaultCode).ThenBy(x => x.Code, StringComparer.Ordinal)
            .ToArray();
    }

    // Only plain text and positional slots are accepted. Formatting is owned by the caller.
    public static bool MatchesTemplate(string reference, string? value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 4096) return false;
        if (Slot.Replace(value, "").IndexOfAny(['{','}']) >= 0) return false;
        return Slot.Matches(reference).Select(m => m.Value).Order()
            .SequenceEqual(Slot.Matches(value).Select(m => m.Value).Order());
    }

    void ReadPack(string path, List<LanguagePack> choices)
    {
        try
        {
            var file = new FileInfo(path);
            if (file.Length > 512 * 1024 || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new InvalidDataException();
            using var stream = file.OpenRead();
            var pack = JsonSerializer.Deserialize<LanguagePack>(stream, Json);
            if (pack?.Strings == null || string.IsNullOrWhiteSpace(pack.Name) ||
                pack.Name.Length > 40 || pack.Name.Any(char.IsControl) ||
                pack.Code is not { Length: >= 2 and <= 35 } ||
                !Regex.IsMatch(pack.Code, @"\A[a-zA-Z]{2,8}(-[a-zA-Z0-9]{1,8})*\z") ||
                choices.Any(x => x.Code.Equals(pack.Code, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException();

            var translations = new Dictionary<string,string>();
            foreach (var (key, value) in pack.Strings)
            {
                if (!Fallback.Strings.TryGetValue(key, out var source)) continue;
                if (MatchesTemplate(source, value)) translations[key] = value;
                else HasInvalidTranslations = true;
            }
            if (translations.Count == 0) throw new InvalidDataException();
            choices.Add(pack with { Strings = translations });
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            HasInvalidTranslations = true;
        }
    }

    public bool Select(string code, bool persist = true)
    {
        var selected = Choices.FirstOrDefault(x => x.Code.Equals(code, StringComparison.OrdinalIgnoreCase));
        if (selected == null) return false;
        Active = selected;
        if (!persist || preference == null) return true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(preference)!);
            File.WriteAllText(preference, selected.Code);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public IEnumerable<string> Keys => Fallback.Strings.Keys;

    public string Text(string key, params object?[] args)
    {
        var format = Active.Strings.GetValueOrDefault(key) ?? Fallback.Strings.GetValueOrDefault(key) ?? key;
        return args.Length == 0 ? format : string.Format(format, args);
    }
}

public static class I18n
{
    public static LanguageCatalog Catalog { get; private set; } = new();
    public static void LoadLanguages(string? dataRoot, string? installRoot) => Catalog = new(dataRoot, installRoot);
    public static string T(string key, params object?[] args) => Catalog.Text(key, args);

    // Persisted mode IDs must remain stable across languages and upgrades.
    public static string ModeName(string mode) => mode switch
    {
        "渐进" => T("mode.progressive"), "连续" => T("mode.all"),
        "指法" => T("mode.drills"), "英文" => T("mode.words"),
        "专项" => T("mode.target"), _ => mode
    };
}
