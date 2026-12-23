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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ApplyReplacesOrRollsBackFiles(bool fail)
    {
        if (!OperatingSystem.IsWindows()) return;
        string src=Path.Combine(root,"staging-test","extracted"), dst=Path.Combine(root,"app");
        Directory.CreateDirectory(src);
        Directory.CreateDirectory(dst);
        File.WriteAllText(Path.Combine(dst,"a.dll"),"old");
        File.WriteAllText(Path.Combine(src,"a.dll"),"new");
        File.WriteAllText(Path.Combine(src,"b.dll"),"added");
        File.WriteAllText(Path.Combine(src,"c.dll"),"last");
        if(fail) Directory.CreateDirectory(Path.Combine(dst,"c.dll"));
        var script=Path.Combine(root,"apply.ps1");
        using var reader=new StreamReader(typeof(GitHubUpdater).Assembly.GetManifestResourceStream("ApplyUpdate.ps1")!);
        File.WriteAllText(script,"""
            $ErrorActionPreference='Stop'
            $targetPid=2147483647
            $self=$PSCommandPath
            $dst=Join-Path $PSScriptRoot 'app'
            $cleanup=Join-Path $PSScriptRoot 'staging-test'
            $src=Join-Path $cleanup 'extracted'
            function Start-Process { }
            """+Environment.NewLine+reader.ReadToEnd(),Encoding.UTF8);
        using var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo {
            FileName="powershell.exe",UseShellExecute=false,CreateNoWindow=true,
            ArgumentList={"-NoProfile","-ExecutionPolicy","Bypass","-File",script}
        })!;
        await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(45));
        Assert.Equal(fail?1:0,process.ExitCode);
        Assert.Equal(fail?"old":"new",File.ReadAllText(Path.Combine(dst,"a.dll")));
        Assert.Equal(!fail,File.Exists(Path.Combine(dst,"b.dll")));
        Assert.Equal(fail,Directory.Exists(src));
        Assert.Contains(fail?"Rollback complete: True":"Installed",File.ReadAllText(Path.Combine(root,"update.log")));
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
