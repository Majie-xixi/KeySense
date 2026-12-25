using System.Diagnostics;
using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using KeySense.Deployment;
using System.Text.Json;
using System.Text.RegularExpressions;
using KeySense.Core;

namespace KeySense.Infrastructure;

public sealed partial class GitHubUpdater : IUpdater
{
    const long MaxPackageBytes = 250L * 1024 * 1024;
    readonly string root;
    readonly string repo;
    readonly HttpClient http;

    public string CurrentVersion { get; }
    public string ReleasesPageUrl => $"https://github.com/{repo}/releases";

    public GitHubUpdater(string root, string currentVersion, string repo = "Majie-xixi/KeySense", HttpClient? httpClient = null)
    {
        this.root = root;
        this.repo = repo;
        CurrentVersion = NormalizeVersionText(currentVersion);
        if (httpClient != null)
        {
            http = httpClient;
        }
        else
        {
            http = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd($"KeySense/{CurrentVersion}");
            http.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        }
    }

    static string NormalizeVersionText(string raw)
    {
        var trimmed = raw.Trim().TrimStart('v', 'V');
        var cut = trimmed.IndexOfAny(['+', '-']);
        return cut >= 0 ? trimmed[..cut] : trimmed;
    }

    public static Version? ParseVersion(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var clean = NormalizeVersionText(raw);
        if (!Version.TryParse(clean, out var parsed)) return null;
        int build = parsed.Build < 0 ? 0 : parsed.Build;
        int rev = parsed.Revision < 0 ? 0 : parsed.Revision;
        return new Version(parsed.Major, parsed.Minor, build, rev);
    }

    public static bool IsNewer(string current, string candidate)
    {
        var a = ParseVersion(current);
        var b = ParseVersion(candidate);
        return a != null && b != null && b > a;
    }

    public static bool IsTrustedDownloadUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
        if (!string.Equals(uri.Scheme, "https", StringComparison.OrdinalIgnoreCase)) return false;
        var host = uri.Host;
        return host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".github.com", StringComparison.OrdinalIgnoreCase)
            || host.Equals("githubusercontent.com", StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(@"(?im)^[ \t]*(?:\*\*)?Full Changelog(?:\*\*)?:[ \t]*https://github\.com/[^/\s]+/[^/\s]+/compare/\S+[ \t]*\r?$")]
    private static partial Regex ChangelogFooter();

    public static UpdateCheckResult ParseRelease(string json, string currentVersion)
    {
        using var doc = JsonDocument.Parse(json);
        var el = doc.RootElement;
        bool draft = el.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True;
        bool prerelease = el.TryGetProperty("prerelease", out var p) && p.ValueKind == JsonValueKind.True;
        if (draft || prerelease)
            return new(false, currentVersion, null, "当前没有可用的正式版本");

        string tag = el.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        string notes = el.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "";
        notes = ChangelogFooter().Replace(notes, "").Trim();
        string htmlUrl = el.TryGetProperty("html_url", out var h) ? h.GetString() ?? "" : "";
        if (string.IsNullOrWhiteSpace(tag) || ParseVersion(tag) == null)
            return new(false, currentVersion, null, "发布版本标签格式无法识别");

        ReleaseInfo? info = null;
        string? shaUrl = null;
        if (el.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
        {
            string? assetName = null;
            string? downloadUrl = null;
            long sizeBytes = 0;
            var shaCandidates = new List<(string Name, string Url)>();

            foreach (var asset in assets.EnumerateArray())
            {
                string name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                string url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() ?? "" : "";
                long size = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var val) ? val : 0;
                if (name == $"KeySense-{NormalizeVersionText(tag)}-win-x64-layout2.zip")
                {
                    if (!IsTrustedDownloadUrl(url))
                        throw new InvalidDataException("更新包下载地址不受信任");
                    assetName = name;
                    downloadUrl = url;
                    sizeBytes = size;
                }
                else if (name.EndsWith(".sha256", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase))
                {
                    shaCandidates.Add((name, url));
                }
            }

            if (assetName != null && downloadUrl != null)
            {
                var exact = shaCandidates.FirstOrDefault(x =>
                    x.Name.Equals(assetName + ".sha256", StringComparison.OrdinalIgnoreCase));
                var fallback = shaCandidates.FirstOrDefault(x =>
                    x.Name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase));
                var chosenSha = exact.Url ?? fallback.Url;
                if (chosenSha != null && IsTrustedDownloadUrl(chosenSha))
                    shaUrl = chosenSha;

                info = new ReleaseInfo(NormalizeVersionText(tag), tag, notes, assetName, downloadUrl, shaUrl, sizeBytes, htmlUrl);
            }
        }

        if (info == null || shaUrl == null)
            return new(false, currentVersion, null, $"版本 {tag} 需要打开发布页下载安装程序。");

        bool hasUpdate = IsNewer(currentVersion, tag);
        return hasUpdate
            ? new(true, currentVersion, info, $"发现新版本 {tag}（当前 v{NormalizeVersionText(currentVersion)}）")
            : new(false, currentVersion, info, $"已是最新版本（v{NormalizeVersionText(currentVersion)}）");
    }

    public static string? ParseExpectedSha256(string content, string assetName)
    {
        if (string.IsNullOrWhiteSpace(content)) return null;
        var lines = content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var line in lines)
        {
            var match = ShaLineRegex().Match(line);
            if (!match.Success) continue;
            string hash = match.Groups["hash"].Value;
            string file = match.Groups["file"].Value.TrimStart('*');
            if (string.IsNullOrEmpty(file) || file.Equals(assetName, StringComparison.OrdinalIgnoreCase))
                return hash;
        }
        return null;
    }

    [GeneratedRegex(@"^(?<hash>[0-9a-fA-F]{64})(?:\s+(?<file>.+))?$")]
    private static partial Regex ShaLineRegex();

    public static string ExtractSafely(string zipPath, string extractRoot, string? version = null)
    {
        string fullRoot = Path.GetFullPath(extractRoot);
        if (!fullRoot.EndsWith(Path.DirectorySeparatorChar))
            fullRoot += Path.DirectorySeparatorChar;
        if (Directory.Exists(extractRoot)) throw new IOException("解压目录已存在。");
        Directory.CreateDirectory(extractRoot);

        using (var archive = ZipFile.OpenRead(zipPath))
        {
            long remaining = MaxPackageBytes * 4;
            // Extract the manifest first so an interrupted extraction can be
            // cleaned up by hash without trusting arbitrary file names.
            string manifest = $"Application/{version}/{Package.Manifest}";
            foreach (var entry in archive.Entries.OrderByDescending(e => e.FullName.Replace('\\','/') == manifest))
            {
                if (entry.Length == 0 && (entry.FullName.EndsWith('/') || entry.FullName.EndsWith('\\'))) continue;
                if (entry.FullName.Contains(':') || Path.IsPathRooted(entry.FullName) ||
                    entry.FullName.Split('/', '\\').Any(p => p is "." or ".." || p.EndsWith('.') || p.EndsWith(' ')) ||
                    (remaining -= entry.Length) < 0)
                    throw new InvalidDataException("更新包路径或大小无效。");
                string destination = Path.GetFullPath(Path.Combine(extractRoot, entry.FullName));
                if (!destination.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("更新包包含非法路径，已中止解压");
                // Never import the portable ZIP's launcher or initial version pointer.
                string name = entry.FullName.Replace('\\','/');
                if (version != null && (name == "KeySense.exe" || name == "Updates/current.json")) continue;
                if (version != null && !name.StartsWith($"Application/{version}/",StringComparison.Ordinal))
                    throw new InvalidDataException("更新包包含分层程序目录以外的文件。");
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                entry.ExtractToFile(destination, overwrite: false);
            }
        }

        return extractRoot;
    }

    readonly SemaphoreSlim checkGate = new(1, 1);
    UpdateCheckResult? cached;
    DateTimeOffset nextCheck;

    public async Task<UpdateCheckResult> CheckAsync(CancellationToken ct = default)
    {
        await checkGate.WaitAsync(ct);
        try
        {
            if (cached != null && DateTimeOffset.UtcNow < nextCheck) return cached;
            cached = null;
            nextCheck = DateTimeOffset.UtcNow.AddMinutes(1);
            return cached = await FetchReleaseAsync(ct);
        }
        finally { checkGate.Release(); }
    }

    async Task<UpdateCheckResult> FetchReleaseAsync(CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(15));
        string url = $"https://api.github.com/repos/{repo}/releases/latest";
        try
        {
            using var response = await http.GetAsync(url, cts.Token);
            if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
            {
                var headers = response.Headers;
                var now = DateTimeOffset.UtcNow;
                bool exhausted = headers.TryGetValues("X-RateLimit-Remaining", out var left) && left.Contains("0");
                bool limited = exhausted || headers.RetryAfter != null || (int)response.StatusCode == 429;
                nextCheck = now.AddMinutes(1);
                var retry = headers.RetryAfter?.Date ?? now + headers.RetryAfter?.Delta;
                if (retry > nextCheck) nextCheck = retry.Value;
                if (exhausted && headers.TryGetValues("X-RateLimit-Reset", out var values) &&
                    long.TryParse(values.FirstOrDefault(), out long epoch) && epoch is > 0 and <= 253402300799)
                {
                    var reset = DateTimeOffset.FromUnixTimeSeconds(epoch);
                    if (reset > nextCheck) nextCheck = reset;
                }
                string reason = limited ? "GitHub 暂时限流" : "更新请求被拒绝，请检查网络或代理";
                return new(false, CurrentVersion, null,
                    $"{reason}（HTTP {(int)response.StatusCode}）。{nextCheck.ToLocalTime():MM-dd HH:mm:ss} 后重试，或打开发布页。");
            }
            if (response.StatusCode == HttpStatusCode.NotFound)
                return new(false, CurrentVersion, null, "未找到可访问的正式版本，请打开发布页确认。");
            if (!response.IsSuccessStatusCode)
                throw new InvalidOperationException($"检查更新失败（HTTP {(int)response.StatusCode}）");
            string json = await response.Content.ReadAsStringAsync(cts.Token);
            return ParseRelease(json, CurrentVersion);
        }
        catch (HttpRequestException)
        {
            throw new InvalidOperationException("无法连接到 GitHub，请检查网络或代理设置");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new InvalidOperationException("检查更新超时，请稍后重试");
        }
    }

    public async Task<string> DownloadAndVerifyAsync(ReleaseInfo release, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        if (!IsTrustedDownloadUrl(release.DownloadUrl))
            throw new InvalidDataException("更新包下载地址不受信任");
        if (release.SizeBytes > MaxPackageBytes)
            throw new InvalidDataException("更新包体积异常，已中止下载");

        if (!Package.IsVersion(release.Version) || !IsNewer(CurrentVersion, release.Version) ||
            release.AssetName != $"KeySense-{release.Version}-win-x64-layout2.zip" ||
            string.IsNullOrWhiteSpace(release.Sha256Url))
            throw new InvalidDataException("缺少匹配的版本包或 SHA-256 校验文件。");
        string updates = Path.Combine(root, "Updates");
        Directory.CreateDirectory(updates);
        Package.CheckDirectory(updates);
        string staging = Path.Combine(updates, $"staging-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);

        string zipPath = Path.Combine(staging, "package.zip");
        try
        {
            using (var response = await http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                if (!response.IsSuccessStatusCode)
                    throw new InvalidOperationException($"下载更新失败（HTTP {(int)response.StatusCode}）");

                long totalBytes = response.Content.Headers.ContentLength ?? release.SizeBytes;
                if (totalBytes > MaxPackageBytes)
                    throw new InvalidDataException("更新包体积异常，已中止下载");

                await using var input = await response.Content.ReadAsStreamAsync(ct);
                await using var output = File.Create(zipPath);
                var buffer = new byte[81920];
                long readTotal = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, ct)) > 0)
                {
                    readTotal += read;
                    if (readTotal > MaxPackageBytes)
                        throw new InvalidDataException("更新包体积超出限制，已中止下载");
                    await output.WriteAsync(buffer.AsMemory(0, read), ct);
                    if (totalBytes > 0)
                        progress?.Report(Math.Clamp(0.88 * readTotal / totalBytes, 0, 0.88));
                }
            }

            {
                if (!IsTrustedDownloadUrl(release.Sha256Url))
                    throw new InvalidDataException("校验文件地址不受信任");
                string checksumText = await http.GetStringAsync(release.Sha256Url, ct);
                string? expected = ParseExpectedSha256(checksumText, release.AssetName);
                if (string.IsNullOrEmpty(expected))
                    throw new InvalidDataException("校验文件格式无效，已中止更新");

                await using var fs = File.OpenRead(zipPath);
                string actual = Convert.ToHexString(await SHA256.HashDataAsync(fs, ct));
                if (!actual.Equals(expected, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("安装包 SHA-256 校验失败，已中止更新");
            }

            progress?.Report(0.95);
            string extracted = ExtractSafely(zipPath, Path.Combine(staging, "extracted"), release.Version);
            string appDir = Path.Combine(extracted, "Application", release.Version);
            if (!Directory.Exists(appDir))
                throw new InvalidDataException("缺少分层程序目录。");
            Package.Validate(appDir,release.Version);
            File.Delete(zipPath);
            progress?.Report(1.0);
            return appDir;
        }
        catch
        {
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); }
            catch (IOException) { }
            throw;
        }
    }

    (DirectoryInfo Stage, string Version, Guid Id) LocateStage(string stagingDir)
    {
        var app = new DirectoryInfo(stagingDir);
        string version = app.Name;
        var stage = app.Parent?.Parent?.Parent;
        if (stage == null || !stage.Name.StartsWith("staging-",StringComparison.Ordinal) ||
            !Guid.TryParseExact(stage.Name[8..],"N",out var id) || !Package.IsVersion(version) ||
            !IsNewer(CurrentVersion,version) ||
            !app.FullName.Equals(Path.GetFullPath(Path.Combine(root,"Updates","staging-"+id.ToString("N"),
                "extracted","Application",version)),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("更新目录或版本不正确。");
        return (stage,version,id);
    }

    public void Discard(string stagingDir)
    {
        var (stage,_,_) = LocateStage(stagingDir);
        if (stage.Exists) Directory.Delete(stage.FullName,true);
    }

    public void LaunchApplyAndRestart(string stagingDir, string targetDir, int currentPid)
    {
        var (_,version,id) = LocateStage(stagingDir);
        if (!Path.GetFullPath(targetDir).Equals(Path.GetFullPath(root),StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("更新目标不正确。");
        var launcher = Path.Combine(targetDir,"KeySense.exe");
        if (!File.Exists(launcher) || !File.Exists(Path.Combine(targetDir,"Updates","current.json")))
            throw new InvalidDataException("请使用新版安装程序完成升级。");
        using var process = Process.Start(new ProcessStartInfo(launcher)
        {
            UseShellExecute = false, WorkingDirectory = targetDir,
            ArgumentList = { "--apply", currentPid.ToString(), version, id.ToString("N") }
        }) ?? throw new IOException("无法启动更新程序。");
    }
}
