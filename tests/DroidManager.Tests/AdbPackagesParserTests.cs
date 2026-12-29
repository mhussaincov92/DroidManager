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
    public void Parse_RejectsNullInput()
    {
        Assert.Throws<ArgumentNullException>(() => AdbPackagesParser.Parse(null!, isSystem: false));
    }
}
