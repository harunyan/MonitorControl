using System.Net;
using System.Net.Http;
using System.Text;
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
}
