using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class AdbPackagesParserTests
{
    [Fact]
    public void Parse_ReadsPackagePathNameAndUid()
    {
        const string output =
            "package:/data/app/~~token/com.example.reader-abc/base.apk=com.example.reader uid:10123\n";

        var package = Assert.Single(AdbPackagesParser.Parse(output, isSystem: false));

        Assert.Equal("com.example.reader", package.PackageName);
        Assert.Equal("/data/app/~~token/com.example.reader-abc/base.apk", package.ApkPath);
        Assert.Equal(10123, package.Uid);
        Assert.Equal("User app", package.PackageType);
        Assert.False(package.IsSystem);
    }

    [Fact]
    public void Parse_PreservesEqualsSignsInsideAndroid16ObfuscatedApkPaths()
    {
        const string output = """
            package:/data/app/~~yczXti5rpMZbNy2lz0K7Dg==/com.google.android.safetycore-PEsI3byZqhVT30nmfEbpAg==/base.apk=com.google.android.safetycore uid:10371 versionCode:32090 installer=com.android.vending
            """;

        var package = Assert.Single(AdbPackagesParser.Parse(output, isSystem: true));

        Assert.Equal("com.google.android.safetycore", package.PackageName);
        Assert.Equal(
            "/data/app/~~yczXti5rpMZbNy2lz0K7Dg==/com.google.android.safetycore-PEsI3byZqhVT30nmfEbpAg==/base.apk",
            package.ApkPath);
        Assert.Equal(10371, package.Uid);
        Assert.Equal(32090, package.VersionCode);
        Assert.Equal("com.android.vending", package.InstallerPackageName);
    }

    [Fact]
    public void Parse_HandlesPackageLinesWithoutOptionalMetadata()
    {
        const string output = "package:android\n";

        var package = Assert.Single(AdbPackagesParser.Parse(output, isSystem: true));

        Assert.Equal("android", package.PackageName);
        Assert.Null(package.ApkPath);
        Assert.Null(package.Uid);
        Assert.Equal("System app", package.PackageType);
    }

    [Fact]
    public void Parse_IgnoresHeadersAndMalformedLines()
    {
        const string output = """
            Listing packages:
            package:
            package:com.example.valid uid:10001
            package:two words
            random output
            """;

        var packages = AdbPackagesParser.Parse(output, isSystem: false);

        Assert.Single(packages);
        Assert.Equal("com.example.valid", packages[0].PackageName);
    }

    [Fact]
    public void Parse_ReadsVersionCodeAndInstallerMetadata()
    {
        const string output =
            "package:/data/app/~~token/com.example.reader-abc/base.apk=com.example.reader versionCode:420 installer=com.android.vending uid:10123\n";

        var package = Assert.Single(AdbPackagesParser.Parse(output, isSystem: false));

        Assert.Equal(420, package.VersionCode);
        Assert.Equal("com.android.vending", package.InstallerPackageName);
        Assert.Equal(10123, package.Uid);
        Assert.Equal("com.example.reader", package.PackageName);
    }

    [Fact]
    public void Parse_TreatsNullInstallerAsMissing()
    {
        const string output = "package:com.example.reader installer=null versionCode:5\n";

        var package = Assert.Single(AdbPackagesParser.Parse(output, isSystem: false));

        Assert.Null(package.InstallerPackageName);
        Assert.Equal(5, package.VersionCode);
    }

    [Fact]
    public void Parse_RejectsNullInput()
    {
        Assert.Throws<ArgumentNullException>(() => AdbPackagesParser.Parse(null!, isSystem: false));
    }
}

public sealed class AdbPackageDetailsParserTests
{
    [Fact]
    public void Parse_ReadsVersionAndPlainTextLabel()
    {
        const string output = """
            Package [com.example.reader] (abc123):
              versionCode=420 minSdk=26 targetSdk=35
              versionName=4.2.0
              labelRes=0x0 nonLocalizedLabel=Reader App icon=0x0
            """;

        var details = AdbPackageDetailsParser.Parse(output);

        Assert.Equal("Reader App", details.AppLabel);
        Assert.Equal("4.2.0", details.VersionName);
        Assert.Equal(420, details.VersionCode);
        Assert.Equal(35, details.TargetSdkVersion);
    }

    [Fact]
    public void Parse_DoesNotInventLabelWhenOnlyResourceLabelIsPresent()
    {
        const string output = """
            Package [com.example.reader] (abc123):
              versionCode=420 minSdk=26 targetSdk=35
              versionName=4.2.0
              labelRes=0x7f010001 nonLocalizedLabel=null icon=0x0
            """;

        var details = AdbPackageDetailsParser.Parse(output);

        Assert.Null(details.AppLabel);
        Assert.Equal("4.2.0", details.VersionName);
        Assert.Equal(420, details.VersionCode);
    }

    [Fact]
    public void Parse_HandlesMissingVersionMetadata()
    {
        var details = AdbPackageDetailsParser.Parse("Package [com.example.reader] (abc123):");

        Assert.Null(details.AppLabel);
        Assert.Null(details.VersionName);
        Assert.Null(details.VersionCode);
        Assert.Null(details.TargetSdkVersion);
    }

    [Fact]
    public void Parse_RejectsNullOutput()
    {
        Assert.Throws<ArgumentNullException>(() => AdbPackageDetailsParser.Parse(null!));
    }
}
