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


public sealed class PackageNameLabelFormatterTests
{
    [Theory]
    [InlineData("com.google.android.safetycore", "Safety Core")]
    [InlineData("com.google.android.accessibility.switchaccess", "Switch Access")]
    [InlineData("com.google.android.apps.carrier.carrierwifi", "Carrier Wi-Fi")]
    [InlineData("com.android.settings", "Settings")]
    public void ToReadableName_UsesRecognisableWordsFromPackageSuffix(string packageName, string expected)
    {
        Assert.Equal(expected, PackageNameLabelFormatter.ToReadableName(packageName));
    }

    [Fact]
    public void InstalledPackage_ExplainsWhenDisplayNameIsPackageDerived()
    {
        var package = new InstalledPackage(
            "com.google.android.safetycore",
            "/data/app/example/base.apk",
            10371,
            IsSystem: true);

        Assert.Equal("Safety Core", package.DisplayLabel);
        Assert.Equal("Package ID-derived", package.NameSourceDisplay);
        Assert.Contains("Package ID com.google.android.safetycore", package.AccessibleSummary, StringComparison.Ordinal);
        Assert.Contains("readable name derived", package.AccessibleHelpText, StringComparison.Ordinal);
    }

    [Fact]
    public void InstalledPackage_PrefersActualAndroidLabelWhenAvailable()
    {
        var package = new InstalledPackage(
            "com.example.reader",
            "/data/app/example/base.apk",
            10234,
            IsSystem: false,
            AppLabel: "Reader");

        Assert.Equal("Reader", package.DisplayLabel);
        Assert.Equal("Android app label", package.NameSourceDisplay);
    }
}


public sealed class PackageNameLabelFormatterKnownPackageTests
{
    [Theory]
    [InlineData("com.google.android.safetycore", "Safety Core")]
    [InlineData("com.google.android.accessibility.switchaccess", "Switch Access")]
    [InlineData("com.google.android.apps.carrier.carrierwifi", "Carrier Wi-Fi")]
    [InlineData("com.android.settings", "Settings")]
    [InlineData("com.google.android.gms", "Google Play services")]
    public void ToReadableName_UsesKnownAndroidPackageNames(string packageName, string expected)
    {
        Assert.Equal(expected, PackageNameLabelFormatter.ToReadableName(packageName));
        Assert.True(PackageNameLabelFormatter.IsKnownPackage(packageName));
    }

    [Fact]
    public void InstalledPackage_ToStringIsAShortScreenReaderFriendlyRowName()
    {
        var package = new InstalledPackage(
            "com.google.android.safetycore",
            "/data/app/example/base.apk",
            10371,
            IsSystem: true,
            VersionCode: 32090);

        Assert.Equal(
            "Safety Core. System app. Package ID com.google.android.safetycore.",
            package.ToString());
        Assert.DoesNotContain("InstalledPackage {", package.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("/data/app/", package.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void InstalledPackage_UsesRealAndroidLabelBeforeKnownPackageMapping()
    {
        var package = new InstalledPackage(
            "com.google.android.safetycore",
            "/data/app/example/base.apk",
            10371,
            IsSystem: true,
            AppLabel: "Android Safety");

        Assert.Equal("Android Safety", package.DisplayLabel);
        Assert.Equal("Android app label", package.NameSourceDisplay);
    }
}
