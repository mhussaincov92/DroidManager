using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DroidManager.Core;

/// <summary>
/// Portable metadata for one completed APK-only backup.
/// The manifest intentionally has no device serial-number field.
/// </summary>
public sealed record ApkBackupManifest(
    string FormatIdentifier,
    int FormatVersion,
    DateTimeOffset ExportedAtUtc,
    string PackageName,
    string AppLabel,
    string? VersionName,
    long? VersionCode,
    string DeviceAlias,
    string DeviceModel,
    IReadOnlyList<ApkBackupFile> Files,
    bool IsComplete,
    string DroidManagerVersion);

/// <summary>
/// File metadata stored in the backup manifest.
/// </summary>
public sealed record ApkBackupFile(
    string FileName,
    string SourcePath,
    string Component,
    long SizeBytes,
    string Sha256);

/// <summary>
/// Creates the manifest, checksum list and plain-language information file
/// after all expected APKs have been copied into a staging directory.
/// </summary>
public static class ApkBackupManifestWriter
{
    public const string FormatIdentifier = "droidmanager-apk-backup";
    public const int CurrentFormatVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true
    };

    public static async Task<ApkBackupManifest> WriteAsync(
        string backupDirectory,
        string packageName,
        string appLabel,
        string? versionName,
        long? versionCode,
        string deviceAlias,
        string deviceModel,
        IReadOnlyList<InstalledApkPath> expectedApks,
        string droidManagerVersion,
        DateTimeOffset? exportedAtUtc = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(backupDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);
        ArgumentException.ThrowIfNullOrWhiteSpace(appLabel);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceAlias);
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceModel);
        ArgumentException.ThrowIfNullOrWhiteSpace(droidManagerVersion);
        ArgumentNullException.ThrowIfNull(expectedApks);

        if (!Directory.Exists(backupDirectory))
        {
            throw new DirectoryNotFoundException("The backup staging folder does not exist.");
        }

        ValidatePackageName(packageName);

        if (expectedApks.Count == 0
            || expectedApks.Count(apk => apk.Component == InstalledApkComponent.Base) != 1)
        {
            throw new InvalidOperationException("A complete backup must contain exactly one base APK.");
        }

        var expectedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var apk in expectedApks)
        {
            ValidateExpectedApk(apk);
            if (!expectedNames.Add(apk.FileName))
            {
                throw new InvalidOperationException("The discovered APK list contains duplicate or conflicting filenames.");
            }
        }

        var actualApkNames = Directory.EnumerateFiles(backupDirectory, "*", SearchOption.TopDirectoryOnly)
            .Where(path => Path.GetExtension(path).Equals(".apk", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileName)
            .Where(name => name is not null)
            .Cast<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (!actualApkNames.SetEquals(expectedNames))
        {
            throw new InvalidOperationException("The copied APK files do not exactly match the discovered base and split APK set.");
        }

        var files = new List<ApkBackupFile>(expectedApks.Count);
        foreach (var apk in expectedApks.OrderBy(
            item => item.Component == InstalledApkComponent.Base ? 0 : 1))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var localPath = Path.Combine(backupDirectory, apk.FileName);
            if (!File.Exists(localPath))
            {
                throw new FileNotFoundException($"The expected APK file is missing: {apk.FileName}", localPath);
            }

            var before = new FileInfo(localPath);
            before.Refresh();
            var initialLength = before.Length;
            var initialWriteTime = before.LastWriteTimeUtc;
            if (initialLength <= 0)
            {
                throw new InvalidOperationException($"The APK file is empty: {apk.FileName}");
            }

            await using var stream = new FileStream(
                localPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 1024 * 1024,
                options: FileOptions.Asynchronous | FileOptions.SequentialScan);

            var hashBytes = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
            var hashedLength = stream.Length;

            var after = new FileInfo(localPath);
            after.Refresh();
            if (hashedLength != initialLength
                || after.Length != initialLength
                || after.LastWriteTimeUtc != initialWriteTime)
            {
                throw new IOException($"The APK file changed while its checksum was being calculated: {apk.FileName}");
            }

            files.Add(new ApkBackupFile(
                apk.FileName,
                apk.SourcePath,
                apk.Component == InstalledApkComponent.Base ? "base" : "split",
                hashedLength,
                Convert.ToHexString(hashBytes).ToLowerInvariant()));
        }

        var timestamp = (exportedAtUtc ?? DateTimeOffset.UtcNow).ToUniversalTime();
        var manifest = new ApkBackupManifest(
            FormatIdentifier,
            CurrentFormatVersion,
            timestamp,
            packageName,
            appLabel,
            versionName,
            versionCode,
            deviceAlias,
            deviceModel,
            files,
            IsComplete: true,
            droidManagerVersion);

        var checksums = string.Join(
            Environment.NewLine,
            files.Select(file => $"{file.Sha256}  {file.FileName}")) + Environment.NewLine;

        var information = string.Join(
            Environment.NewLine,
            [
                "DroidManager APK backup",
                $"App: {appLabel}",
                $"Package: {packageName}",
                $"Version name: {versionName ?? "Not reported"}",
                $"Version code: {versionCode?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "Not reported"}",
                $"Device: {deviceAlias} ({deviceModel})",
                $"Exported (UTC): {timestamp:O}",
                $"Installer files: {files.Count}",
                "Included: base APK and all reported installed split APKs.",
                "Not included: app-private data, accounts, databases, settings or login sessions.",
                "The SHA-256 values are recorded in checksums.sha256."
            ]) + Environment.NewLine;

        await WriteNewFileAsync(
            Path.Combine(backupDirectory, "checksums.sha256"),
            checksums,
            cancellationToken).ConfigureAwait(false);
        await WriteNewFileAsync(
            Path.Combine(backupDirectory, "backup-info.txt"),
            information,
            cancellationToken).ConfigureAwait(false);

        var manifestPath = Path.Combine(backupDirectory, "manifest.json");
        var json = JsonSerializer.Serialize(manifest, JsonOptions) + Environment.NewLine;
        await WriteNewFileAsync(manifestPath, json, cancellationToken).ConfigureAwait(false);

        return manifest;
    }

    private static async Task WriteNewFileAsync(
        string path,
        string content,
        CancellationToken cancellationToken)
    {
        if (File.Exists(path))
        {
            throw new IOException($"The backup metadata file already exists: {Path.GetFileName(path)}");
        }

        await File.WriteAllTextAsync(
            path,
            content,
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false),
            cancellationToken).ConfigureAwait(false);
    }

    private static void ValidateExpectedApk(InstalledApkPath apk)
    {
        if (apk is null
            || string.IsNullOrWhiteSpace(apk.FileName)
            || string.IsNullOrWhiteSpace(apk.SourcePath)
            || !IsSafeWindowsFileName(apk.FileName)
            || apk.SourcePath[0] != '/'
            || !apk.SourcePath.EndsWith('/' + apk.FileName, StringComparison.Ordinal)
            || apk.SourcePath.Any(character => char.IsControl(character)
                || char.IsWhiteSpace(character)
                || character == '\\')
            || apk.SourcePath.Split('/').Skip(1).Any(segment =>
                segment.Length == 0 || segment == "." || segment == ".."))
        {
            throw new InvalidOperationException("The discovered APK entry contains an unsafe filename or source path.");
        }

        var shouldBeBase = apk.FileName.Equals("base.apk", StringComparison.OrdinalIgnoreCase);
        if (shouldBeBase != (apk.Component == InstalledApkComponent.Base))
        {
            throw new InvalidOperationException("The APK component type does not match its filename.");
        }
    }

    private static bool IsSafeWindowsFileName(string fileName)
    {
        if (fileName is "." or ".."
            || fileName.EndsWith(" ", StringComparison.Ordinal)
            || fileName.EndsWith(".", StringComparison.Ordinal)
            || fileName.Any(character =>
                char.IsControl(character)
                || character is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*'))
        {
            return false;
        }

        var stem = fileName.Split('.')[0];
        return !new[] { "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5",
            "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5",
            "LPT6", "LPT7", "LPT8", "LPT9" }.Contains(stem, StringComparer.OrdinalIgnoreCase);
    }

    private static void ValidatePackageName(string packageName)
    {
        if (packageName.Split('.').Any(segment =>
            segment.Length == 0
            || segment.Any(character => !char.IsAsciiLetterOrDigit(character) && character != '_')))
        {
            throw new ArgumentException("A valid Android package name is required.", nameof(packageName));
        }
    }
}
