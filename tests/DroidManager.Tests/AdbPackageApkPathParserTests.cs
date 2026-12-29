using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class AdbPackageApkPathParserTests
{
    [Fact]
    public void Parse_IdentifiesSingleBaseApk()
    {
        const string output = "package:/data/app/com.example.reader/base.apk\n";

        var apk = Assert.Single(AdbPackageApkPathParser.Parse(output));

        Assert.Equal("/data/app/com.example.reader/base.apk", apk.SourcePath);
        Assert.Equal("base.apk", apk.FileName);
        Assert.Equal(InstalledApkComponent.Base, apk.Component);
    }

    [Fact]
    public void Parse_PreservesEverySplitApkAndOrdersBaseFirst()
    {
        const string output = """
            package:/data/app/com.example.reader/split_config.en.apk
            package:/data/app/com.example.reader/split_config.arm64_v8a.apk
            package:/data/app/com.example.reader/base.apk
            """;

        var apks = AdbPackageApkPathParser.Parse(output);

        Assert.Equal(3, apks.Count);
        Assert.Equal("base.apk", apks[0].FileName);
        Assert.Equal(InstalledApkComponent.Base, apks[0].Component);
        Assert.Equal(
            new[] { "split_config.en.apk", "split_config.arm64_v8a.apk" },
            apks.Skip(1).Select(apk => apk.FileName));
        Assert.All(apks.Skip(1), apk => Assert.Equal(InstalledApkComponent.Split, apk.Component));
    }

    [Fact]
    public void Parse_AcceptsExpandedStoragePaths()
    {
        const string output = "package:/mnt/expand/1234-abcd/app/com.example.reader/base.apk";

        var apk = Assert.Single(AdbPackageApkPathParser.Parse(output));

        Assert.StartsWith("/mnt/expand/", apk.SourcePath, StringComparison.Ordinal);
    }

    [Fact]
    public void Parse_IgnoresNonPackageOutputAndReturnsEmptyWhenNoPathsAreReported()
    {
        const string output = """
            Package manager response:
            Error: package com.example.missing was not found
            """;

        Assert.Empty(AdbPackageApkPathParser.Parse(output));
    }

    [Fact]
    public void Parse_RejectsRelativePaths()
    {
        Assert.Throws<FormatException>(() =>
            AdbPackageApkPathParser.Parse("package:data/app/example/base.apk"));
    }

    [Theory]
    [InlineData("package:/data/app/../base.apk")]
    [InlineData("package:/data//app/base.apk")]
    [InlineData("package:/data/app folder/base.apk")]
    [InlineData("package:/data/app/base.apk/")]
    [InlineData("package:/data/app/base.zip")]
    [InlineData("package:/data/app/./base.apk")]
    public void Parse_RejectsUnsafeOrNonApkPaths(string output)
    {
        Assert.Throws<FormatException>(() => AdbPackageApkPathParser.Parse(output));
    }

    [Fact]
    public void Parse_RejectsDuplicateSourcePaths()
    {
        const string output = """
            package:/data/app/com.example.reader/base.apk
            package:/data/app/com.example.reader/base.apk
            """;

        Assert.Throws<FormatException>(() => AdbPackageApkPathParser.Parse(output));
    }

    [Fact]
    public void Parse_RejectsWindowsFilenameCollisions()
    {
        const string output = """
            package:/data/app/one/base.apk
            package:/data/app/two/BASE.APK
            """;

        Assert.Throws<FormatException>(() => AdbPackageApkPathParser.Parse(output));
    }

    [Fact]
    public void Parse_RejectsMissingBaseApk()
    {
        const string output = "package:/data/app/com.example.reader/split_config.en.apk";

        Assert.Throws<FormatException>(() => AdbPackageApkPathParser.Parse(output));
    }

    [Fact]
    public void Parse_RejectsMoreThanOneBaseApk()
    {
        const string output = """
            package:/data/app/one/base.apk
            package:/data/app/two/base.apk
            """;

        Assert.Throws<FormatException>(() => AdbPackageApkPathParser.Parse(output));
    }


    [Theory]
    [InlineData("package:/data/app/example/bad:name.apk")]
    [InlineData("package:/data/app/example/CON.apk")]
    [InlineData("package:/data/app/example/trailing-dot.apk.")]
    public void Parse_RejectsFilenamesUnsafeOnWindows(string output)
    {
        Assert.Throws<FormatException>(() => AdbPackageApkPathParser.Parse(output));
    }

    [Fact]
    public void Parse_RejectsNullOutput()
    {
        Assert.Throws<ArgumentNullException>(() => AdbPackageApkPathParser.Parse(null!));
    }
}
