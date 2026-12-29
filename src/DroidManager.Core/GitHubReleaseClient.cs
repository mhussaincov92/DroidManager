using System.Net;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DroidManager.Core;

public sealed record GitHubReleaseAsset(string Name, Uri DownloadUrl, long Size);

public sealed record GitHubRelease(
    string TagName,
    string Name,
    string Body,
    Uri HtmlUrl,
    IReadOnlyList<GitHubReleaseAsset> Assets);

/// <summary>
/// Reads the latest published stable release from the public DroidManager GitHub repository.
/// It never downloads or installs an update by itself.
/// </summary>
public sealed class GitHubReleaseClient : IDisposable
{
    public const string LatestReleaseApiUrl =
        "https://api.github.com/repos/mhussaincov92/DroidManager/releases/latest";

    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    public GitHubReleaseClient(HttpClient? httpClient = null)
    {
        _ownsHttpClient = httpClient is null;
        _httpClient = httpClient ?? new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(15)
        };

        if (_httpClient.DefaultRequestHeaders.UserAgent.Count == 0)
        {
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("DroidManager-UpdateChecker/1.0");
        }

        if (!_httpClient.DefaultRequestHeaders.Accept.Any())
        {
            _httpClient.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        }
    }

    public async Task<GitHubRelease?> GetLatestStableReleaseAsync(
        CancellationToken cancellationToken = default)
    {
        using var response = await _httpClient.GetAsync(
            LatestReleaseApiUrl,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        var release = await JsonSerializer.DeserializeAsync<GitHubReleaseDto>(
            stream,
            cancellationToken: cancellationToken);

        if (release is null || string.IsNullOrWhiteSpace(release.TagName))
        {
            throw new InvalidDataException("GitHub returned release information without a version tag.");
        }

        if (release.Draft || release.Prerelease)
        {
            return null;
        }

        var releasePage = GetGitHubUri(release.HtmlUrl)
            ?? throw new InvalidDataException("GitHub returned an invalid release page address.");

        var assets = (release.Assets ?? [])
            .Select(asset =>
            {
                var downloadUrl = GetGitHubUri(asset.BrowserDownloadUrl);
                return downloadUrl is null || string.IsNullOrWhiteSpace(asset.Name)
                    ? null
                    : new GitHubReleaseAsset(asset.Name, downloadUrl, Math.Max(0, asset.Size));
            })
            .Where(asset => asset is not null)
            .Cast<GitHubReleaseAsset>()
            .ToArray();

        return new GitHubRelease(
            release.TagName,
            string.IsNullOrWhiteSpace(release.Name) ? release.TagName : release.Name,
            release.Body ?? string.Empty,
            releasePage,
            assets);
    }

    public static GitHubReleaseAsset? FindWindowsPackageAsset(
        GitHubRelease release,
        Architecture architecture)
    {
        var expectedName = architecture switch
        {
            Architecture.X64 => "DroidManager-win-x64.zip",
            Architecture.Arm64 => "DroidManager-win-arm64.zip",
            _ => null
        };

        return expectedName is null
            ? null
            : release.Assets.FirstOrDefault(asset =>
                asset.Name.Equals(expectedName, StringComparison.OrdinalIgnoreCase));
    }

    public static bool IsNewerVersion(string installedVersion, string releaseTag)
    {
        if (!TryParseVersion(installedVersion, out var installed, out var installedIsPrerelease)
            || !TryParseVersion(releaseTag, out var latest, out var latestIsPrerelease))
        {
            return false;
        }

        var comparison = latest.CompareTo(installed);
        return comparison > 0 || (comparison == 0 && installedIsPrerelease && !latestIsPrerelease);
    }

    private static bool TryParseVersion(
        string value,
        out Version parsedVersion,
        out bool isPrerelease)
    {
        parsedVersion = new Version(0, 0, 0);
        isPrerelease = false;

        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim();
        if (normalized.StartsWith('v') || normalized.StartsWith('V'))
        {
            normalized = normalized[1..];
        }

        var metadataIndex = normalized.IndexOf('+');
        if (metadataIndex >= 0)
        {
            normalized = normalized[..metadataIndex];
        }

        var prereleaseIndex = normalized.IndexOf('-');
        if (prereleaseIndex >= 0)
        {
            isPrerelease = true;
            normalized = normalized[..prereleaseIndex];
        }

        if (!Version.TryParse(normalized, out var parsed) || parsed.Build < 0)
        {
            return false;
        }

        parsedVersion = parsed;
        return true;
    }

    private static Uri? GetGitHubUri(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
                ? uri
                : null;
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
        {
            _httpClient.Dispose();
        }
    }

    private sealed class GitHubReleaseDto
    {
        [JsonPropertyName("tag_name")]
        public string? TagName { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("body")]
        public string? Body { get; set; }

        [JsonPropertyName("html_url")]
        public string? HtmlUrl { get; set; }

        [JsonPropertyName("draft")]
        public bool Draft { get; set; }

        [JsonPropertyName("prerelease")]
        public bool Prerelease { get; set; }

        [JsonPropertyName("assets")]
        public List<GitHubReleaseAssetDto>? Assets { get; set; }
    }

    private sealed class GitHubReleaseAssetDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }

        [JsonPropertyName("browser_download_url")]
        public string? BrowserDownloadUrl { get; set; }

        [JsonPropertyName("size")]
        public long Size { get; set; }
    }
}
