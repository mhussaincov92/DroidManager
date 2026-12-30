using System.Diagnostics;
using System.IO;
using DroidManager.Core;

namespace DroidManager.App.Services;

internal sealed class AdbCli
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromSeconds(20);

    public Task<AdbCommandResult> RunDevicesAsync(CancellationToken cancellationToken = default) =>
        RunAsync(["devices", "-l"], cancellationToken);

    public Task<AdbCommandResult> RunPackagesAsync(
        string serial,
        bool includeSystemPackages,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serial))
        {
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        }

        var packageFilter = includeSystemPackages ? "-s" : "-3";
        return RunAsync(
            ["-s", serial, "shell", "pm", "list", "packages", packageFilter, "-f", "-U", "--show-versioncode", "-i"],
            cancellationToken);
    }

    public Task<AdbCommandResult> RunCurrentUserIdAsync(
        string serial,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serial))
        {
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        }

        return RunAsync(["-s", serial, "shell", "am", "get-current-user"], cancellationToken);
    }

    public Task<AdbCommandResult> RunPackagesForUserAsync(
        string serial,
        bool includeSystemPackages,
        int androidUserId,
        CancellationToken cancellationToken = default) =>
        RunPackagesForUserAsync(serial, includeSystemPackages, androidUserId,
            includeUninstalled: false, onlyDisabled: false, cancellationToken);

    public Task<AdbCommandResult> RunPackagesForUserAsync(
        string serial,
        bool includeSystemPackages,
        int androidUserId,
        bool includeUninstalled,
        bool onlyDisabled,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serial))
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        if (androidUserId < 0)
            throw new ArgumentOutOfRangeException(nameof(androidUserId), "Android user ID cannot be negative.");
        if (includeUninstalled && onlyDisabled)
            throw new ArgumentException("A Package Manager query cannot request both uninstalled and disabled-only package sets.");

        var packageFilter = includeSystemPackages ? "-s" : "-3";
        var arguments = new List<string> { "-s", serial, "shell", "pm", "list", "packages" };
        if (includeUninstalled) arguments.Add("-u");
        if (onlyDisabled) arguments.Add("-d");
        arguments.Add(packageFilter);
        arguments.Add("--user");
        arguments.Add(androidUserId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        arguments.AddRange(["-f", "-U", "--show-versioncode", "-i"]);
        return RunAsync(arguments, cancellationToken);
    }

    public Task<AdbCommandResult> RunSystemPackageActionForUserAsync(
        string serial,
        InstalledPackage package,
        int androidUserId,
        AndroidSystemPackageAction action,
        bool advancedModeEnabled,
        CancellationToken cancellationToken = default)
    {
        var arguments = AndroidSystemPackageActionCommandBuilder.Build(
            serial, package, androidUserId, action, advancedModeEnabled);
        return RunAsync(arguments, cancellationToken, TimeSpan.FromMinutes(2));
    }

    public Task<AdbCommandResult> RunUninstallPackageForUserAsync(
        string serial,
        InstalledPackage package,
        int androidUserId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serial))
        {
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        }

        ArgumentNullException.ThrowIfNull(package);
        if (package.IsSystem)
        {
            throw new InvalidOperationException("System packages are protected and cannot be uninstalled by this action.");
        }

        if (!IsSafePackageName(package.PackageName))
        {
            throw new ArgumentException("A valid Android package name is required.", nameof(package));
        }

        if (androidUserId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(androidUserId), "Android user ID cannot be negative.");
        }

        var arguments = new List<string>
        {
            "-s", serial, "shell", "pm", "uninstall", "--user",
            androidUserId.ToString(System.Globalization.CultureInfo.InvariantCulture)
        };

        if (package.VersionCode is long versionCode)
        {
            arguments.Add("--versionCode");
            arguments.Add(versionCode.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        arguments.Add(package.PackageName);
        return RunAsync(arguments, cancellationToken, TimeSpan.FromMinutes(2));
    }

    public Task<AdbCommandResult> RunPackageDetailsAsync(
        string serial,
        string packageName,
        CancellationToken cancellationToken = default) =>
        RunPackageDumpAsync(serial, packageName, cancellationToken);

    public Task<AdbCommandResult> RunPackagePermissionsAsync(
        string serial,
        string packageName,
        CancellationToken cancellationToken = default) =>
        RunPackageDumpAsync(serial, packageName, cancellationToken);

    public Task<AdbCommandResult> RunPermissionCatalogAsync(
        string serial,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serial))
        {
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        }

        return RunAsync(
            ["-s", serial, "shell", "pm", "list", "permissions", "-g", "-f"],
            cancellationToken);
    }

    public Task<AdbCommandResult> RunPackageApkPathsAsync(
        string serial,
        string packageName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serial))
        {
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        }

        if (!IsSafePackageName(packageName))
        {
            throw new ArgumentException("A valid Android package name is required.", nameof(packageName));
        }

        return RunAsync(["-s", serial, "shell", "pm", "path", packageName], cancellationToken);
    }

    public Task<AdbCommandResult> RunPullApkAsync(
        string serial,
        InstalledApkPath apk,
        string destinationPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serial))
        {
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        }

        ArgumentNullException.ThrowIfNull(apk);
        if (!IsSafeRemoteApk(apk))
        {
            throw new ArgumentException("The APK source path or filename is not safe to copy.", nameof(apk));
        }

        if (string.IsNullOrWhiteSpace(destinationPath))
        {
            throw new ArgumentException("Choose a local destination for the APK file.", nameof(destinationPath));
        }

        var fullDestination = Path.GetFullPath(destinationPath);
        if (!Path.GetFileName(fullDestination).Equals(apk.FileName, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The local APK destination filename must match the discovered APK filename.", nameof(destinationPath));
        }

        return RunAsync(
            ["-s", serial, "pull", apk.SourcePath, fullDestination],
            cancellationToken,
            TimeSpan.FromMinutes(10));
    }

    public Task<AdbCommandResult> RunRuntimePermissionChangeAsync(
        string serial,
        string packageName,
        string permissionName,
        int androidUserId,
        bool grant,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serial))
        {
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        }

        if (string.IsNullOrWhiteSpace(packageName) || packageName.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("A valid Android package name is required.", nameof(packageName));
        }

        if (string.IsNullOrWhiteSpace(permissionName)
            || !permissionName.Contains('.', StringComparison.Ordinal)
            || permissionName.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("A valid Android permission name is required.", nameof(permissionName));
        }

        if (androidUserId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(androidUserId), "Android user ID cannot be negative.");
        }

        return RunAsync(
            ["-s", serial, "shell", "pm", grant ? "grant" : "revoke",
             "--user", androidUserId.ToString(System.Globalization.CultureInfo.InvariantCulture),
             packageName, permissionName],
            cancellationToken);
    }

    public Task<AdbCommandResult> RunOpenSpecialAccessSettingsAsync(
        string serial,
        string packageName,
        string permissionName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(serial))
        {
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        }

        if (string.IsNullOrWhiteSpace(packageName) || packageName.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("A valid Android package name is required.", nameof(packageName));
        }

        var route = AndroidSpecialAccessSettingsRouter.Resolve(permissionName);
        if (route is null || !AndroidSpecialAccessSettingsRouter.IsAllowedAction(route.IntentAction))
        {
            throw new InvalidOperationException("DroidManager has no verified Settings route for this permission.");
        }

        var arguments = new List<string>
        {
            "-s", serial, "shell", "am", "start", "-a", route.IntentAction
        };

        if (route.IncludePackageUri)
        {
            arguments.Add("-d");
            arguments.Add($"package:{packageName}");
        }

        return RunAsync(arguments, cancellationToken);
    }

    private Task<AdbCommandResult> RunPackageDumpAsync(
        string serial,
        string packageName,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(serial))
        {
            throw new ArgumentException("Select an authorised Android device first.", nameof(serial));
        }

        if (string.IsNullOrWhiteSpace(packageName) || packageName.Any(char.IsWhiteSpace))
        {
            throw new ArgumentException("A valid Android package name is required.", nameof(packageName));
        }

        return RunAsync(
            ["-s", serial, "shell", "dumpsys", "package", packageName],
            cancellationToken);
    }

    private async Task<AdbCommandResult> RunAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        TimeSpan? timeoutOverride = null)
    {
        var executable = FindAdbExecutable();
        if (executable is null)
        {
            return new AdbCommandResult(
                Success: false,
                StandardOutput: string.Empty,
                StandardError: "ADB was not found. Install Android SDK Platform-Tools, then add adb.exe to PATH.",
                ExitCode: null);
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = executable,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                return new AdbCommandResult(false, string.Empty, "Windows could not start ADB.", null);
            }

            var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
            var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var commandTimeout = timeoutOverride ?? CommandTimeout;
            var timeoutDescription = commandTimeout >= TimeSpan.FromMinutes(1)
                ? $"{commandTimeout.TotalMinutes:0.#} minute(s)"
                : $"{commandTimeout.TotalSeconds:0} seconds";
            timeout.CancelAfter(commandTimeout);

            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                TryStop(process);
                return new AdbCommandResult(
                    false,
                    string.Empty,
                    $"ADB did not respond within {timeoutDescription}.",
                    null);
            }

            var stdout = await stdoutTask.ConfigureAwait(false);
            var stderr = await stderrTask.ConfigureAwait(false);
            return new AdbCommandResult(process.ExitCode == 0, stdout, stderr, process.ExitCode);
        }
        catch (OperationCanceledException)
        {
            TryStop(process);
            throw;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            TryStop(process);
            return new AdbCommandResult(false, string.Empty, $"Could not run ADB: {ex.Message}", null);
        }
    }

    private static bool IsSafeRemoteApk(InstalledApkPath apk)
    {
        if (string.IsNullOrWhiteSpace(apk.FileName)
            || string.IsNullOrWhiteSpace(apk.SourcePath)
            || apk.SourcePath[0] != '/'
            || !apk.SourcePath.EndsWith('/' + apk.FileName, StringComparison.Ordinal)
            || !apk.FileName.EndsWith(".apk", StringComparison.OrdinalIgnoreCase)
            || apk.FileName is "." or ".."
            || apk.FileName.EndsWith(" ", StringComparison.Ordinal)
            || apk.FileName.EndsWith(".", StringComparison.Ordinal)
            || apk.FileName.Any(character => char.IsControl(character)
                || char.IsWhiteSpace(character)
                || character is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*')
            || apk.SourcePath.Any(character => char.IsControl(character)
                || char.IsWhiteSpace(character)
                || character == '\\')
            || apk.SourcePath.Split('/').Skip(1).Any(segment =>
                segment.Length == 0 || segment == "." || segment == ".."))
        {
            return false;
        }

        var stem = apk.FileName.Split('.')[0];
        return !new[]
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
        }.Contains(stem, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsSafePackageName(string? packageName)
    {
        if (string.IsNullOrWhiteSpace(packageName))
        {
            return false;
        }

        return packageName.Split('.').All(segment =>
            segment.Length > 0
            && segment.All(character => char.IsAsciiLetterOrDigit(character) || character == '_'));
    }

    private static string? FindAdbExecutable()
    {
        var candidates = new List<string>();

        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            candidates.Add(Path.Combine(localAppData, "Android", "Sdk", "platform-tools", "adb.exe"));
        }

        foreach (var variable in new[] { "ANDROID_SDK_ROOT", "ANDROID_HOME" })
        {
            var sdk = Environment.GetEnvironmentVariable(variable);
            if (!string.IsNullOrWhiteSpace(sdk))
            {
                candidates.Add(Path.Combine(sdk, "platform-tools", "adb.exe"));
            }
        }

        var path = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrWhiteSpace(path))
        {
            candidates.AddRange(path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Select(folder => Path.Combine(folder.Trim(), "adb.exe")));
        }

        return candidates.FirstOrDefault(File.Exists);
    }

    private static void TryStop(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // Best-effort cleanup after a timeout or cancellation.
        }
    }
}

internal sealed record AdbCommandResult(
    bool Success,
    string StandardOutput,
    string StandardError,
    int? ExitCode);
