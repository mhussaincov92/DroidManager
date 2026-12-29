using System.Net;
using System.Runtime.InteropServices;
using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class GitHubReleaseClientTests
{
    [Fact]
    public async Task GetLatestStableReleaseAsync_ParsesReleaseNotesAndArchitectureAssets()
    {
        const string json = """
            {
              "tag_name": "v0.2.0",
              "name": "DroidManager 0.2.0",
              "body": "Bug fixes and accessibility improvements.",
              "html_url": "https://github.com/mhussaincov92/DroidManager/releases/tag/v0.2.0",
              "draft": false,
              "prerelease": false,
              "assets": [
                {
                  "name": "DroidManager-win-x64.zip",
                  "browser_download_url": "https://github.com/mhussaincov92/DroidManager/releases/download/v0.2.0/DroidManager-win-x64.zip",
                  "size": 1234
                },
                {
                  "name": "DroidManager-win-arm64.zip",
                  "browser_download_url": "https://github.com/mhussaincov92/DroidManager/releases/download/v0.2.0/DroidManager-win-arm64.zip",
                  "size": 2345
                }
              ]
            }
            """;

        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            _ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json)
            }));
        using var releaseClient = new GitHubReleaseClient(httpClient);

        var release = await releaseClient.GetLatestStableReleaseAsync();

        Assert.NotNull(release);
        Assert.Equal("v0.2.0", release.TagName);
        Assert.Equal("Bug fixes and accessibility improvements.", release.Body);
        Assert.Equal(
            "DroidManager-win-x64.zip",
            GitHubReleaseClient.FindWindowsPackageAsset(release, Architecture.X64)?.Name);
        Assert.Equal(
            "DroidManager-win-arm64.zip",
            GitHubReleaseClient.FindWindowsPackageAsset(release, Architecture.Arm64)?.Name);
    }

    [Fact]
    public async Task GetLatestStableReleaseAsync_ReturnsNullWhenNoReleaseHasBeenPublished()
    {
        using var httpClient = new HttpClient(new StubHttpMessageHandler(
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)));
        using var releaseClient = new GitHubReleaseClient(httpClient);

        var release = await releaseClient.GetLatestStableReleaseAsync();

        Assert.Null(release);
    }

    [Theory]
    [InlineData("0.1.0-preview.1", "v0.1.0", true)]
    [InlineData("0.1.0", "v0.1.1", true)]
    [InlineData("0.1.0", "v0.1.0", false)]
    [InlineData("0.2.0", "v0.1.9", false)]
    [InlineData("not-a-version", "v0.2.0", false)]
    public void IsNewerVersion_ComparesDevelopmentAndStableVersions(
        string installed,
        string release,
        bool expected)
    {
        Assert.Equal(expected, GitHubReleaseClient.IsNewerVersion(installed, release));
    }

    private sealed class StubHttpMessageHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(responseFactory(request));
        }
    }
}
