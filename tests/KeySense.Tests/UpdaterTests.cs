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
    public void VersionedApplicationResolvesOriginalInstallationRoot()
    {
        string dir = Path.Combine(root, "Application","0.12.0");
        Directory.CreateDirectory(dir);
        Assert.Throws<InvalidDataException>(()=>InstallLayout.ResolveRoot(dir));
        File.WriteAllText(Path.Combine(root,"KeySense.exe"),"fake");
        Assert.Equal(root, InstallLayout.ResolveRoot(dir));
        Assert.Equal(root, InstallLayout.ResolveRoot(root));
        Assert.Equal(root, InstallLayout.ResolveRoot(dir+Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.Combine(root,"Updates"));
        string pointer = Path.Combine(root,"Updates","current.json");
        File.WriteAllText(pointer,"""{"current":"0.13.0"}""");
        Assert.True(InstallLayout.ShouldRelaunch(dir));
        File.WriteAllText(pointer,"""{"current":"0.12.0"}""");
        Assert.False(InstallLayout.ShouldRelaunch(dir));
        Assert.False(InstallLayout.ShouldRelaunch(root));
    }

    [Fact]
    public void Layout2NeverUsesLegacyAssetAndRequiresChecksum()
    {
        string json = """
            {"tag_name":"v0.12.0","assets":[
            {"name":"KeySense-0.12.0-win-x64.zip","browser_download_url":"https://github.com/example/old.zip"}]}
            """;
        Assert.False(GitHubUpdater.ParseRelease(json,"0.11.0").HasUpdate);
        Assert.False(GitHubUpdater.ParseRelease(json.Replace("win-x64.zip","win-x64-layout2.zip"),"0.11.0").HasUpdate);
    }

    [Fact]
    public void OnlineUpdateExtractsOnlyTheExpectedApplication()
    {
        Directory.CreateDirectory(root);
        string zip = Path.Combine(root,"layout2.zip");
        using (var archive=ZipFile.Open(zip,ZipArchiveMode.Create))
        {
            archive.CreateEntry("KeySense.exe");
            archive.CreateEntry("Updates/current.json");
            archive.CreateEntry(@"Application\0.12.0\");
            archive.CreateEntry("Application/0.12.0/");
            archive.CreateEntry("Application/0.12.0/KeySense.App.exe");
        }
        string destination=GitHubUpdater.ExtractSafely(zip, Path.Combine(root,"output"),"0.12.0");
        Assert.False(File.Exists(Path.Combine(destination,"KeySense.exe")));
        Assert.False(Directory.Exists(Path.Combine(destination,"Updates")));
        Assert.True(File.Exists(Path.Combine(destination,"Application","0.12.0","KeySense.App.exe")));
        Assert.Throws<InvalidDataException>(()=>GitHubUpdater.ExtractSafely(zip,Path.Combine(root,"other"),"0.13.0"));
    }

    [Fact]
    public void ExtractNeverClearsAnExistingDirectory()
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root,"user.txt"),"keep");
        Assert.Throws<IOException>(()=>GitHubUpdater.ExtractSafely("missing.zip",root));
        Assert.Equal("keep", File.ReadAllText(Path.Combine(root,"user.txt")));
    }

    [Fact]
    public void UpdateCannotReplaceInstalledData()
    {
        var staging=Path.Combine(root,"Updates","staging-test");
        Directory.CreateDirectory(Path.Combine(staging,"Data"));
        File.WriteAllText(Path.Combine(staging,"KeySense.App.exe"),"test");
        Assert.Throws<InvalidDataException>(()=>new GitHubUpdater(root,"0.7.0")
            .LaunchApplyAndRestart(staging,root,Environment.ProcessId));
    }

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
                { "name": "KeySense-0.6.0-win-x64-layout2.zip", "browser_download_url": "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64-layout2.zip", "size": 5000 },
                { "name": "KeySense-0.6.0-win-x64-layout2.zip.sha256", "browser_download_url": "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64-layout2.zip.sha256", "size": 96 }
              ]
            }
            """;
        var result = GitHubUpdater.ParseRelease(json, "0.5.0");
        Assert.True(result.HasUpdate);
        Assert.Equal("0.6.0", result.Latest!.Version);
        Assert.Equal("KeySense-0.6.0-win-x64-layout2.zip", result.Latest.AssetName);
        Assert.NotNull(result.Latest.Sha256Url);

        const string footer = "**Full Changelog**: https://github.com/Majie-xixi/KeySense/compare/v0.6.2...v0.7.1";
        string Notes(string body) => GitHubUpdater.ParseRelease(json.Replace("Release notes here", body), "0.5.0").Latest!.Notes;
        Assert.Empty(Notes(footer));
        Assert.Equal("修复重复启动", Notes(@"修复重复启动\r\n\r\n" + footer));
        Assert.Equal("说明 https://github.com/example/docs", Notes("说明 https://github.com/example/docs"));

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
    public async Task PublishedPackageCanBeDownloadedAndVerifiedOffline()
    {
        // The release workflow supplies its freshly built ZIP to this test.
        string? file = Environment.GetEnvironmentVariable("KEYSENSE_TEST_ZIP");
        if (string.IsNullOrEmpty(file)) return;
        var version = typeof(GitHubUpdater).Assembly.GetName().Version!.ToString(3);
        var handler = new FakeHandler(req => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StreamContent(File.OpenRead(req.RequestUri!.AbsolutePath.EndsWith(".zip") ? file : file + ".sha256"))
        });
        var updater = new GitHubUpdater(root,"0.0.0",httpClient:new HttpClient(handler));
        var release = new ReleaseInfo(version,"v"+version,"",Path.GetFileName(file),
            "https://github.com/example/update.zip","https://github.com/example/update.zip.sha256",new FileInfo(file).Length,"");
        string dir = await updater.DownloadAndVerifyAsync(release);
        Assert.True(File.Exists(Path.Combine(dir,"KeySense.App.exe")));
        Assert.Empty(Directory.GetFiles(dir,"*.pdb"));
        Assert.False(File.Exists(Path.Combine(root,"Updates","current.json")));
        updater.Discard(dir);
        Assert.Empty(Directory.GetFileSystemEntries(Path.Combine(root,"Updates")));
    }

    [Fact]
    public async Task VerifiedButFlatPackageIsRejected()
    {
        byte[] zipBytes = CreateTestZip("KeySense-0.6.0-win-x64/");
        string hash = Convert.ToHexString(SHA256.HashData(zipBytes)).ToLowerInvariant();
        string checksum = $"{hash}  KeySense-0.6.0-win-x64-layout2.zip";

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
            "0.6.0", "v0.6.0", "notes", "KeySense-0.6.0-win-x64-layout2.zip",
            "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64-layout2.zip",
            "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64-layout2.zip.sha256",
            zipBytes.Length, "https://github.com/Majie-xixi/KeySense/releases/tag/v0.6.0");

        var error = await Assert.ThrowsAsync<InvalidDataException>(()=>updater.DownloadAndVerifyAsync(release));
        Assert.Contains("分层",error.Message);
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
            "0.6.0", "v0.6.0", "notes", "KeySense-0.6.0-win-x64-layout2.zip",
            "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64-layout2.zip",
            "https://github.com/Majie-xixi/KeySense/releases/download/v0.6.0/KeySense-0.6.0-win-x64-layout2.zip.sha256",
            zipBytes.Length, "https://github.com/Majie-xixi/KeySense/releases/tag/v0.6.0");

        var error = await Assert.ThrowsAsync<InvalidDataException>(() => updater.DownloadAndVerifyAsync(release));
        Assert.Contains("SHA-256",error.Message);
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

    [Theory]
    [InlineData(403, false, "拒绝")]
    [InlineData(403, true, "限流")]
    [InlineData(429, true, "限流")]
    public async Task RepeatedChecksRespectCooldown(int status,bool limited,string reason)
    {
        int calls=0;
        var handler=new FakeHandler(_=>{
            calls++;
            var response=new HttpResponseMessage((HttpStatusCode)status);
            if(limited) response.Headers.Add("Retry-After","120");
            return response;
        });
        var updater=new GitHubUpdater(root,"0.6.2",httpClient:new HttpClient(handler));
        var result=await updater.CheckAsync();
        Assert.Contains(reason,result.Message);
        Assert.Contains("重试",result.Message);
        Assert.Equal(result,await updater.CheckAsync());
        Assert.Equal(1,calls);
    }

    [Fact]
    public async Task ConcurrentChecksUseOneRequestAndShowResetTime()
    {
        var reset=DateTimeOffset.UtcNow.AddMinutes(12);
        int calls=0;
        var handler=new FakeHandler(_=>{
            calls++;
            var response=new HttpResponseMessage(HttpStatusCode.Forbidden);
            response.Headers.Add("X-RateLimit-Remaining","0");
            response.Headers.Add("X-RateLimit-Reset",reset.ToUnixTimeSeconds().ToString());
            return response;
        });
        var updater=new GitHubUpdater(root,"0.6.2",httpClient:new HttpClient(handler));
        var results=await Task.WhenAll(Enumerable.Range(0,8).Select(_=>Task.Run(()=>updater.CheckAsync())));
        Assert.Single(results.Distinct());
        Assert.Contains(reset.ToLocalTime().ToString("MM-dd HH:mm:ss"),results[0].Message);
        Assert.Equal(1,calls);
    }

    [Fact]
    public async Task NotFoundReturnsFriendlyMessage()
    {
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        var updater = new GitHubUpdater(root, "0.5.0", httpClient: new HttpClient(handler));
        var result = await updater.CheckAsync();
        Assert.False(result.HasUpdate);
        Assert.Contains("发布页", result.Message);
    }

    sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }
}
