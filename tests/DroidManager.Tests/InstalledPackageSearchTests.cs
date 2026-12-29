using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class InstalledPackageSearchTests
{
    private static readonly InstalledPackage Example = new(
        "com.example.reader",
        "/data/app/~~sample/com.example.reader/base.apk",
        10234,
        false);

    [Theory]
    [InlineData("reader")]
    [InlineData("READER")]
    [InlineData("com.example")]
    public void MatchesPackageNameWithoutCaseSensitivity(string query)
    {
        Assert.True(InstalledPackageSearch.Matches(Example, query));
    }

    [Fact]
    public void MatchesApkPath()
    {
        Assert.True(InstalledPackageSearch.Matches(Example, "/data/app/"));
    }

    [Fact]
    public void MatchesAndroidUid()
    {
        Assert.True(InstalledPackageSearch.Matches(Example, "10234"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void EmptySearchShowsEveryPackage(string? query)
    {
        Assert.True(InstalledPackageSearch.Matches(Example, query));
    }

    [Fact]
    public void DoesNotMatchUnrelatedText()
    {
        Assert.False(InstalledPackageSearch.Matches(Example, "camera"));
    }
}
