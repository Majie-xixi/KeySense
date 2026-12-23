using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using KeySense.Core;
using KeySense.Infrastructure;
using Xunit;

public sealed class UpdaterTests
{
    readonly string root = Path.Combine(Path.GetTempPath(), "ks-upd-" + Guid.NewGuid());

    [Fact]
    public void VersionComparisonHandlesSemverAndCommitMetadata()
    {
        Assert.True(GitHubUpdater.IsNewer("0.4.2", "v0.5.0"));
        Assert.True(GitHubUpdater.IsNewer("0.4.2+abc123", "0.4.3"));
        Assert.False(GitHubUpdater.IsNewer("0.5.0", "v0.5.0"));
        Assert.False(GitHubUpdater.IsNewer("0.5.0", "v0.4.9"));
        Assert.False(GitHubUpdater.IsNewer("0.5.0", "not-a-version"));
        Assert.Equal("0.5.0", new GitHubUpdater(root, "v0.5.0+deadbeef").CurrentVersion);
    }

    [Fact]
    public void ParseReleaseSelectsWinX64AssetAndRejectsUntrustedOrPrerelease()
    {
        string json = """
            {
              "tag_name": "v0.6.0",
              "body": "Release notes here",
              "html_url": "https://github.com/Majie-xixi/KeySense/releases/tag/v0.6.0",
              "draft": false,
              "prerelease": false,
              "assets": [
                { "name": "KeySense-0.6.0-linux.tar.gz", "browser_download_url": "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/linux.tar.gz", "size": 100 },
                { "name": "KeySense-0.6.0-win-x64.zip", "browser_download_url": "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64.zip", "size": 5000 },
                { "name": "KeySense-0.6.0-win-x64.zip.sha256", "browser_download_url": "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64.zip.sha256", "size": 96 }
              ]
            }
            """;
        var result = GitHubUpdater.ParseRelease(json, "0.5.0");
        Assert.True(result.HasUpdate);
        Assert.Equal("0.6.0", result.Latest!.Version);
        Assert.Equal("KeySense-0.6.0-win-x64.zip", result.Latest.AssetName);
        Assert.NotNull(result.Latest.Sha256Url);

        string prerelease = json.Replace("\"prerelease\": false", "\"prerelease\": true");
        Assert.False(GitHubUpdater.ParseRelease(prerelease, "0.5.0").HasUpdate);

        string untrusted = json.Replace("https://github.com/", "https://evil.example.com/");
        Assert.Throws<InvalidDataException>(() => GitHubUpdater.ParseRelease(untrusted, "0.5.0"));
    }

    static byte[] CreateTestZip(string prefix, string exeContent = "fake-exe")
    {
        using var ms = new MemoryStream();
        using (var archive = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry($"{prefix}KeySense.App.exe");
            using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
            writer.Write(exeContent);
        }
        return ms.ToArray();
    }

    [Fact]
    public async Task DownloadAndVerifyChecksSha256AndExtractsNestedApp()
    {
        byte[] zipBytes = CreateTestZip("KeySense-0.6.0-win-x64/");
        string hash = Convert.ToHexString(SHA256.HashData(zipBytes)).ToLowerInvariant();
        string checksum = $"{hash}  KeySense-0.6.0-win-x64.zip";

        var handler = new FakeHandler(req =>
        {
            string url = req.RequestUri!.ToString();
            if (url.EndsWith(".zip"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zipBytes) };
            if (url.EndsWith(".sha256"))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(checksum) };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        var updater = new GitHubUpdater(root, "0.5.0", httpClient: new HttpClient(handler));
        var release = new ReleaseInfo(
            "0.6.0", "v0.6.0", "notes", "KeySense-0.6.0-win-x64.zip",
            "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64.zip",
            "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64.zip.sha256",
            zipBytes.Length, "https://github.com/Majie-xixi/KeySense/releases/tag/v0.6.0");

        double lastProgress = 0;
        string appDir = await updater.DownloadAndVerifyAsync(release, new Progress<double>(v => lastProgress = v));
        Assert.True(File.Exists(Path.Combine(appDir, "KeySense.App.exe")));
        Assert.True(lastProgress >= 0.99);
    }

    [Fact]
    public async Task TamperedZipFailsSha256Verification()
    {
        byte[] zipBytes = CreateTestZip("KeySense-0.6.0-win-x64/", "tampered");
        string wrongHash = new string('0', 64);
        var handler = new FakeHandler(req =>
            req.RequestUri!.ToString().EndsWith(".zip")
                ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zipBytes) }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(wrongHash) });

        var updater = new GitHubUpdater(root, "0.5.0", httpClient: new HttpClient(handler));
        var release = new ReleaseInfo(
            "0.6.0", "v0.6.0", "notes", "KeySense-0.6.0-win-x64.zip",
            "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64.zip",
            "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64.zip.sha256",
            zipBytes.Length, "https://github.com/Majie-xixi/KeySense/releases/tag/v0.6.0");

        await Assert.ThrowsAsync<InvalidDataException>(() => updater.DownloadAndVerifyAsync(release));
    }

    [Fact]
    public void ZipSlipTraversalIsBlocked()
    {
        Directory.CreateDirectory(root);
        string zipPath = Path.Combine(root, "evil.zip");
        using (var archive = ZipFile.Open(zipPath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("../escape.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("bad");
        }
        Assert.Throws<InvalidDataException>(() => GitHubUpdater.ExtractSafely(zipPath, Path.Combine(root, "out")));
    }

    [Fact]
    public async Task NotFoundReturnsFriendlyMessage()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var updater = new GitHubUpdater(root, "0.5.0", httpClient: new HttpClient(handler));
        var result = await updater.CheckAsync();
        Assert.False(result.HasUpdate);
        Assert.Contains("尚未发布", result.Message);
    }

    sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }
}
