using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using MonitorControl.Services;

namespace MonitorControl.Tests;

/// <summary>
/// GitHubUpdateService の最新リリース判定およびアセット選択ロジックを検証する単体テストです。
/// </summary>
public sealed class GitHubUpdateServiceTests
{
    [Fact]
    public async Task CheckForUpdateAsync_ReturnsUpdateInfo_WhenNewerVersionWithZipExists()
    {
        const string json = """
            {
              "tag_name": "v99.1.0",
              "html_url": "https://github.com/harunyan/MonitorControl/releases/tag/v99.1.0",
              "assets": [
                {
                  "name": "MonitorControl-99.1.0-osx-arm64.zip",
                  "browser_download_url": "https://example.com/osx.zip"
                },
                {
                  "name": "MonitorControl-99.1.0-win-x64.zip",
                  "browser_download_url": "https://example.com/win.zip"
                }
              ]
            }
            """;

        using var service = new GitHubUpdateService(new StubHttpMessageHandler(HttpStatusCode.OK, json));
        var info = await service.CheckForUpdateAsync();

        Assert.NotNull(info);
        Assert.Equal(new Version(99, 1, 0), info.LatestVersion);
        Assert.Equal("v99.1.0", info.TagName);
        Assert.Equal("https://example.com/win.zip", info.DownloadUrl);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ReturnsNull_WhenVersionIsOlderOrEqual()
    {
        const string json = """
            {
              "tag_name": "0.0.1",
              "assets": [
                {
                  "name": "MonitorControl-0.0.1-win-x64.zip",
                  "browser_download_url": "https://example.com/win.zip"
                }
              ]
            }
            """;

        using var service = new GitHubUpdateService(new StubHttpMessageHandler(HttpStatusCode.OK, json));
        var info = await service.CheckForUpdateAsync();

        Assert.Null(info);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ReturnsNull_WhenApiFails()
    {
        using var service = new GitHubUpdateService(new StubHttpMessageHandler(HttpStatusCode.ServiceUnavailable, "{}"));
        var info = await service.CheckForUpdateAsync();

        Assert.Null(info);
    }

    [Fact]
    public async Task CheckForUpdateAsync_ReturnsNull_OnInvalidPayloadOrMissingZipOrException()
    {
        using (var badTag = new GitHubUpdateService(new StubHttpMessageHandler(HttpStatusCode.OK, """{"tag_name":"invalid"}""")))
        {
            Assert.Null(await badTag.CheckForUpdateAsync());
        }

        using (var noAssets = new GitHubUpdateService(new StubHttpMessageHandler(HttpStatusCode.OK, """{"tag_name":"v99.0.0"}""")))
        {
            Assert.Null(await noAssets.CheckForUpdateAsync());
        }

        using (var noZip = new GitHubUpdateService(new StubHttpMessageHandler(HttpStatusCode.OK, """{"tag_name":"v99.0.0","assets":[{"name":"readme.txt","browser_download_url":"https://example.com/r.txt"}]}""")))
        {
            Assert.Null(await noZip.CheckForUpdateAsync());
        }

        using (var throwing = new GitHubUpdateService(new ThrowingHttpMessageHandler()))
        {
            Assert.Null(await throwing.CheckForUpdateAsync());
        }
    }

    [Fact]
    public async Task ApplyUpdateAndRestartAsync_Throws_WhenNotBuiltExecutable()
    {
        using var service = new GitHubUpdateService(new StubHttpMessageHandler(HttpStatusCode.OK, "{}"));
        var update = new UpdateInfo(new Version(99, 0, 0), "v99.0.0", "https://example.com/app.zip", "https://example.com/release");

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.ApplyUpdateAndRestartAsync(update));
    }

    [Theory]
    [InlineData("v1.2.3-beta", true, "1.2.3")]
    [InlineData("0.6.10", true, "0.6.10")]
    [InlineData("invalid", false, "")]
    public void TryParseVersion_ParsesExpectedVersions(string input, bool expectedSuccess, string expectedVer)
    {
        var ok = GitHubUpdateService.TryParseVersion(input, out var version);

        Assert.Equal(expectedSuccess, ok);
        if (expectedSuccess)
        {
            Assert.Equal(Version.Parse(expectedVer), version);
        }
    }

    [Fact]
    public void HelperMethods_HandlePathsScriptsAndMacAssets()
    {
        var sanitized = GitHubUpdateService.SanitizeFileName("v0.6:10/test");
        Assert.DoesNotContain(":", sanitized);
        Assert.DoesNotContain("/", sanitized);

        var bundle = GitHubUpdateService.TryResolveMacAppBundlePath("/Applications/MonitorControl.app/Contents/MacOS/MonitorControl");
        Assert.Equal("/Applications/MonitorControl.app", bundle?.Replace('\\', '/'));
        Assert.Null(GitHubUpdateService.TryResolveMacAppBundlePath("/usr/local/bin/MonitorControl"));

        const string macJson = """
            [
              { "name": "MonitorControl-0.6.10-win-x64.zip", "browser_download_url": "https://example.com/win.zip" },
              { "name": "MonitorControl-0.6.10-osx-arm64.zip", "browser_download_url": "https://example.com/arm64.zip" },
              { "name": "MonitorControl-0.6.10-osx-x64.zip", "browser_download_url": "https://example.com/x64.zip" }
            ]
            """;
        using var doc = JsonDocument.Parse(macJson);
        var macUrl = GitHubUpdateService.FindMacZipAssetUrl(doc.RootElement);
        Assert.NotNull(macUrl);

        var winScript = GitHubUpdateService.BuildWindowsUpdaterScript(123, @"C:\src'dir", @"C:\dst'dir", @"C:\dst'dir\MonitorControl.exe", @"C:\tmp");
        Assert.Contains("Wait-Process -Id 123", winScript);
        Assert.Contains(@"C:\src''dir", winScript);
        Assert.DoesNotContain(@"MonitorControl.exe' -Force", winScript);

        var winMigrateScript = GitHubUpdateService.BuildWindowsUpdaterScript(
            123,
            @"C:\src",
            @"C:\dst",
            @"C:\dst\MoniCon.exe",
            @"C:\tmp",
            @"C:\dst\MonitorControl.exe");
        Assert.Contains(@"Remove-Item -Path 'C:\dst\MonitorControl.exe' -Force", winMigrateScript);
        Assert.Contains(@"Start-Process -FilePath 'C:\dst\MoniCon.exe'", winMigrateScript);

        var macAppScript = GitHubUpdateService.BuildMacAppUpdaterScript(456, "/tmp/src'app", "/Applications/MoniCon.app", "/tmp/work", "/Applications/MonitorControl.app");
        Assert.Contains("kill -0 456", macAppScript);
        Assert.Contains("/usr/bin/ditto", macAppScript);
        Assert.Contains("rm -rf '/Applications/MonitorControl.app'", macAppScript);
        Assert.Contains("/usr/bin/open -n '/Applications/MoniCon.app'", macAppScript);

        var macBinScript = GitHubUpdateService.BuildMacBinaryUpdaterScript(789, "/tmp/srcBin", "/usr/local/bin/MonitorControl", null, "/tmp/work");
        Assert.Contains("kill -0 789", macBinScript);
        Assert.Contains("chmod +x", macBinScript);

        var tempDir = Path.Combine(Path.GetTempPath(), "mc-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(tempDir);
            var binPath = Path.Combine(tempDir, "MonitorControl.Mac");
            File.WriteAllText(binPath, "bin");
            Assert.Equal(binPath, GitHubUpdateService.FindMacBinary(tempDir));
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    [Fact]
    public async Task CheckForUpdateAsync_SelectsFrameworkDependentOrSelfContained_BasedOnRuntimeAvailability()
    {
        const string json = """
            {
              "tag_name": "v99.2.0",
              "html_url": "https://github.com/harunyan/MonitorControl/releases/tag/v99.2.0",
              "assets": [
                {
                  "name": "MonitorControl-99.2.0-win-x64.zip",
                  "browser_download_url": "https://example.com/win-sc.zip"
                },
                {
                  "name": "MonitorControl-99.2.0-win-x64-fd.zip",
                  "browser_download_url": "https://example.com/win-fd.zip"
                }
              ]
            }
            """;

        using (var withRuntime = new GitHubUpdateService(new StubHttpMessageHandler(HttpStatusCode.OK, json), () => true))
        {
            var info = await withRuntime.CheckForUpdateAsync();
            Assert.NotNull(info);
            Assert.Equal("https://example.com/win-fd.zip", info.DownloadUrl);
        }

        using (var withoutRuntime = new GitHubUpdateService(new StubHttpMessageHandler(HttpStatusCode.OK, json), () => false))
        {
            var info = await withoutRuntime.CheckForUpdateAsync();
            Assert.NotNull(info);
            Assert.Equal("https://example.com/win-sc.zip", info.DownloadUrl);
        }
    }

    [Fact]
    public void IsWindowsDesktopRuntimeInstalled_DetectsSharedRuntimeAndHostFxr()
    {
        var root = Path.Combine(Path.GetTempPath(), "mc-dotnet-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            Assert.False(GitHubUpdateService.IsWindowsDesktopRuntimeInstalled(root, 10));

            Directory.CreateDirectory(Path.Combine(root, "shared", "Microsoft.WindowsDesktop.App", "9.0.5"));
            Directory.CreateDirectory(Path.Combine(root, "host", "fxr", "9.0.5"));
            Assert.False(GitHubUpdateService.IsWindowsDesktopRuntimeInstalled(root, 10));

            Directory.CreateDirectory(Path.Combine(root, "shared", "Microsoft.WindowsDesktop.App", "10.0.1"));
            Assert.False(GitHubUpdateService.IsWindowsDesktopRuntimeInstalled(root, 10));

            Directory.CreateDirectory(Path.Combine(root, "host", "fxr", "10.0.1"));
            Assert.True(GitHubUpdateService.IsWindowsDesktopRuntimeInstalled(root, 10));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private sealed class StubHttpMessageHandler(HttpStatusCode statusCode, string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(statusCode)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        }
    }

    private sealed class ThrowingHttpMessageHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("network offline");
    }
}
