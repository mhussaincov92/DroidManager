using System.Security.Cryptography;
using System.Text.Json;
using DroidManager.Core;
using Xunit;

namespace DroidManager.Tests;

public sealed class ApkBackupManifestWriterTests
{
    [Fact]
    public async Task WriteAsync_WritesCompleteManifestChecksumsAndPlainLanguageInfo()
    {
        using var folder = new TemporaryFolder();
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "base.apk"), [1, 2, 3, 4]);
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "split_config.en.apk"), [5, 6, 7]);

        var expected = new[]
        {
            new InstalledApkPath("/data/app/example/base.apk", "base.apk", InstalledApkComponent.Base),
            new InstalledApkPath("/data/app/example/split_config.en.apk", "split_config.en.apk", InstalledApkComponent.Split)
        };
        var timestamp = new DateTimeOffset(2026, 12, 29, 15, 0, 0, TimeSpan.Zero);

        var manifest = await ApkBackupManifestWriter.WriteAsync(
            folder.Path,
            "com.example.reader",
            "Reader App",
            "4.2.0",
            420,
            "moto-g55-5g",
            "Moto G55 5G",
            expected,
            "0.1.0-preview.1",
            timestamp);

        Assert.True(manifest.IsComplete);
        Assert.Equal(ApkBackupManifestWriter.FormatIdentifier, manifest.FormatIdentifier);
        Assert.Equal(1, manifest.FormatVersion);
        Assert.Equal(timestamp, manifest.ExportedAtUtc);
        Assert.Equal(2, manifest.Files.Count);
        Assert.Equal("base.apk", manifest.Files[0].FileName);
        Assert.Equal("base", manifest.Files[0].Component);
        Assert.Equal(4, manifest.Files[0].SizeBytes);
        Assert.Equal(
            Convert.ToHexString(SHA256.HashData([1, 2, 3, 4])).ToLowerInvariant(),
            manifest.Files[0].Sha256);
        Assert.Equal(3, manifest.Files[1].SizeBytes);

        var json = await File.ReadAllTextAsync(Path.Combine(folder.Path, "manifest.json"));
        using var document = JsonDocument.Parse(json);
        Assert.True(document.RootElement.GetProperty("isComplete").GetBoolean());
        Assert.Equal("com.example.reader", document.RootElement.GetProperty("packageName").GetString());
        Assert.Equal(2, document.RootElement.GetProperty("files").GetArrayLength());
        Assert.DoesNotContain("serial", json, StringComparison.OrdinalIgnoreCase);

        var checksums = await File.ReadAllTextAsync(Path.Combine(folder.Path, "checksums.sha256"));
        Assert.Contains($"{manifest.Files[0].Sha256}  base.apk", checksums, StringComparison.Ordinal);
        Assert.Contains($"{manifest.Files[1].Sha256}  split_config.en.apk", checksums, StringComparison.Ordinal);

        var information = await File.ReadAllTextAsync(Path.Combine(folder.Path, "backup-info.txt"));
        Assert.Contains("app-private data", information, StringComparison.Ordinal);
        Assert.Contains("login sessions", information, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WriteAsync_RejectsMissingSplitApk()
    {
        using var folder = new TemporaryFolder();
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "base.apk"), [1, 2, 3]);

        var expected = new[]
        {
            new InstalledApkPath("/data/app/example/base.apk", "base.apk", InstalledApkComponent.Base),
            new InstalledApkPath("/data/app/example/split_config.en.apk", "split_config.en.apk", InstalledApkComponent.Split)
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ApkBackupManifestWriter.WriteAsync(
                folder.Path, "com.example.reader", "Reader App", null, null,
                "test-device", "Test Device", expected, "0.1.0"));
        Assert.False(File.Exists(Path.Combine(folder.Path, "manifest.json")));
    }

    [Fact]
    public async Task WriteAsync_RejectsEmptyApk()
    {
        using var folder = new TemporaryFolder();
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "base.apk"), []);

        var expected = new[]
        {
            new InstalledApkPath("/data/app/example/base.apk", "base.apk", InstalledApkComponent.Base)
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ApkBackupManifestWriter.WriteAsync(
                folder.Path, "com.example.reader", "Reader App", null, null,
                "test-device", "Test Device", expected, "0.1.0"));
    }

    [Fact]
    public async Task WriteAsync_RejectsUnexpectedApkFiles()
    {
        using var folder = new TemporaryFolder();
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "base.apk"), [1, 2, 3]);
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "unreported.apk"), [4, 5, 6]);

        var expected = new[]
        {
            new InstalledApkPath("/data/app/example/base.apk", "base.apk", InstalledApkComponent.Base)
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ApkBackupManifestWriter.WriteAsync(
                folder.Path, "com.example.reader", "Reader App", null, null,
                "test-device", "Test Device", expected, "0.1.0"));
    }

    [Fact]
    public async Task WriteAsync_RejectsUnsafeSourcePathOrFilename()
    {
        using var folder = new TemporaryFolder();
        await File.WriteAllBytesAsync(Path.Combine(folder.Path, "base.apk"), [1]);

        var expected = new[]
        {
            new InstalledApkPath("/data/app/../base.apk", "base.apk", InstalledApkComponent.Base)
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ApkBackupManifestWriter.WriteAsync(
                folder.Path, "com.example.reader", "Reader App", null, null,
                "test-device", "Test Device", expected, "0.1.0"));
    }

    private sealed class TemporaryFolder : IDisposable
    {
        public TemporaryFolder()
        {
            Path = System.IO.Path.Combine(
                System.IO.Path.GetTempPath(),
                "DroidManagerTests",
                Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
