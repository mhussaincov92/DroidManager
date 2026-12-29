using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Data;
using DroidManager.App.Services;
using DroidManager.Core;

namespace DroidManager.App;

public partial class MainWindow : Window
{
    private readonly AdbCli _adb = new();
    private bool _isRefreshing;
    private bool _isCheckingForUpdates;
    private bool _isLoadingPackages;
    private bool _isLoadingPackageDetails;
    private bool _isLoadingPackagePermissions;
    private string? _packageInventorySerial;
    private string? _permissionsPackageName;
    private string _packageSearchText = string.Empty;

    private readonly CollectionViewSource _userPackagesSource = new();
    private readonly CollectionViewSource _systemPackagesSource = new();

    public ObservableCollection<AndroidDevice> Devices { get; } = new();
    public ObservableCollection<InstalledPackage> Packages { get; } = new();
    public ObservableCollection<InstalledPackagePermission> PackagePermissions { get; } = new();
    public ICollectionView UserPackagesView => _userPackagesSource.View;
    public ICollectionView SystemPackagesView => _systemPackagesSource.View;

    public MainWindow()
    {
        InitializeComponent();

        _userPackagesSource.Source = Packages;
        _userPackagesSource.Filter += (_, args) =>
            args.Accepted = args.Item is InstalledPackage package
                && !package.IsSystem
                && InstalledPackageSearch.Matches(package, _packageSearchText);

        _systemPackagesSource.Source = Packages;
        _systemPackagesSource.Filter += (_, args) =>
            args.Accepted = args.Item is InstalledPackage package
                && package.IsSystem
                && InstalledPackageSearch.Matches(package, _packageSearchText);

        DataContext = this;
        Loaded += async (_, _) => await RefreshDevicesAsync();
    }

    private void PackageSearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        _packageSearchText = PackageSearchBox.Text;
        UserPackagesView.Refresh();
        SystemPackagesView.Refresh();
        UpdatePackageSearchSummary();
    }

    private void UpdatePackageSearchSummary()
    {
        if (Packages.Count == 0)
        {
            PackageSearchResultsText.Text = "Search filters both tabs by package name, APK path or Android UID.";
            return;
        }

        var userTotal = Packages.Count(package => !package.IsSystem);
        var systemTotal = Packages.Count - userTotal;
        var userVisible = UserPackagesView.Cast<InstalledPackage>().Count();
        var systemVisible = SystemPackagesView.Cast<InstalledPackage>().Count();

        PackageSearchResultsText.Text = string.IsNullOrWhiteSpace(_packageSearchText)
            ? $"Showing {userVisible} user apps and {systemVisible} system apps."
            : $"Search results: {userVisible} of {userTotal} user apps and {systemVisible} of {systemTotal} system apps.";
    }

    private void ClearPackageInventory()
    {
        Packages.Clear();
        PackagePermissions.Clear();
        _permissionsPackageName = null;
        UpdatePackageSearchSummary();
        SetLiveText(PackagePermissionsStatusText, "No permission results are loaded. Load an app inventory and select an app first.");
    }

    private async void RefreshDevicesButton_Click(object sender, RoutedEventArgs e)
    {
        await RefreshDevicesAsync();
    }

    private void AboutButton_Click(object sender, RoutedEventArgs e)
    {
        var aboutWindow = new AboutWindow
        {
            Owner = this
        };

        aboutWindow.ShowDialog();
    }

    private async void CheckForUpdatesButton_Click(object sender, RoutedEventArgs e)
    {
        await CheckForUpdatesAsync();
    }

    private async void LoadInstalledAppsButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadInstalledAppsAsync();
    }

    private void PackageTypeTabs_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, PackageTypeTabs))
        {
            return;
        }

        var selected = GetSelectedPackage();
        PackageDetailsStatusText.Text = selected is null
            ? "Select an app in the active User apps or System apps tab to read its version details."
            : $"Selected {selected.DisplayLabel}. Choose Read details for selected app to inspect its version information.";
        ResetPermissionResultsForSelection(selected);
    }

    private void PackageGrid_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        var selected = GetSelectedPackage();

        if (selected is not null)
        {
            PackageDetailsStatusText.Text =
                $"Selected {selected.DisplayLabel}. Choose Read details for selected app to inspect its version information.";
        }

        ResetPermissionResultsForSelection(selected);
    }

    private async void LoadSelectedPackageDetailsButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadSelectedPackageDetailsAsync();
    }

    private async void LoadPackagePermissionsButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadSelectedPackagePermissionsAsync();
    }

    private void ResetPermissionResultsForSelection(InstalledPackage? selected)
    {
        if (string.Equals(_permissionsPackageName, selected?.PackageName, StringComparison.Ordinal))
        {
            return;
        }

        PackagePermissions.Clear();
        _permissionsPackageName = null;
        SetLiveText(
            PackagePermissionsStatusText,
            selected is null
                ? "No app selected. Open Installed apps, select an app row, then return to Permissions Explorer."
                : $"Selected {selected.DisplayLabel}. Choose Read permissions for selected app to inspect its Android permissions.");
    }

    private InstalledPackage? GetSelectedPackage()
    {
        return PackageTypeTabs.SelectedIndex == 0
            ? UserPackagesGrid.SelectedItem as InstalledPackage
            : SystemPackagesGrid.SelectedItem as InstalledPackage;
    }

    private void ReplacePackage(InstalledPackage original, InstalledPackage updated)
    {
        var index = Packages.IndexOf(original);
        if (index < 0)
        {
            return;
        }

        Packages[index] = updated;
        UserPackagesView.Refresh();
        SystemPackagesView.Refresh();

        if (updated.IsSystem)
        {
            SystemPackagesGrid.SelectedItem = updated;
        }
        else
        {
            UserPackagesGrid.SelectedItem = updated;
        }
    }

    private static void SetLiveText(System.Windows.Controls.TextBlock target, string value)
    {
        target.Text = value;
        System.Windows.Automation.AutomationProperties.SetName(target, value);
        var peer = UIElementAutomationPeer.FromElement(target)
            ?? UIElementAutomationPeer.CreatePeerForElement(target);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private async Task LoadInstalledAppsAsync()
    {
        if (_isLoadingPackages)
        {
            return;
        }

        if (DevicesGrid.SelectedItem is not AndroidDevice device)
        {
            SetLiveText(PackagesStatusText, "No device selected. Open the Devices tab and select one authorised device first.");
            SetLiveText(FooterStatusText, "Installed apps were not loaded because no device is selected.");
            return;
        }

        if (_isRefreshing)
        {
            SetLiveText(PackagesStatusText, "Wait for the device scan to finish before loading installed apps.");
            return;
        }

        if (!device.IsAuthorised)
        {
            SetLiveText(PackagesStatusText, $"The selected device is {device.State}. Authorise it with USB debugging before loading apps.");
            SetLiveText(FooterStatusText, "Installed apps were not loaded because the selected device is not authorised.");
            return;
        }

        _isLoadingPackages = true;
        _packageInventorySerial = null;
        PackageDetailsStatusText.Text = "Load an app inventory and select an app to read version details.";
        ClearPackageInventory();
        PackageSearchBox.Clear();
        SetLiveText(PackagesStatusText, $"Reading installed apps from {device.DisplayModel}…");
        SetLiveText(FooterStatusText, "Running read-only Android package queries for the selected device.");

        try
        {
            var userResult = await _adb.RunPackagesAsync(device.Serial, includeSystemPackages: false);
            if (!userResult.Success)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(userResult.StandardError)
                        ? "ADB could not read user-installed packages."
                        : userResult.StandardError);
            }

            var systemResult = await _adb.RunPackagesAsync(device.Serial, includeSystemPackages: true);
            if (!systemResult.Success)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(systemResult.StandardError)
                        ? "ADB could not read system packages."
                        : systemResult.StandardError);
            }

            var found = AdbPackagesParser.Parse(userResult.StandardOutput, isSystem: false)
                .Concat(AdbPackagesParser.Parse(systemResult.StandardOutput, isSystem: true))
                .OrderBy(package => package.PackageName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(package => package.IsSystem)
                .ToArray();

            foreach (var package in found)
            {
                Packages.Add(package);
            }

            _packageInventorySerial = device.Serial;
            var userCount = found.Count(package => !package.IsSystem);
            var systemCount = found.Length - userCount;
            UpdatePackageSearchSummary();
            SetLiveText(PackagesStatusText,
                $"Loaded {found.Length} packages: {userCount} user apps and {systemCount} system apps from {device.DisplayModel}.");
            SetLiveText(FooterStatusText,
                $"Read-only package scan complete for {device.Serial}. No apps were installed, removed, disabled or changed.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            _packageInventorySerial = null;
                ClearPackageInventory();
            SetLiveText(PackagesStatusText, $"Could not load installed apps: {ex.Message}");
            SetLiveText(FooterStatusText, "Package scan failed. No changes were made to the Android device.");
        }
        finally
        {
            _isLoadingPackages = false;
        }
    }

    private async Task LoadSelectedPackageDetailsAsync()
    {
        if (_isLoadingPackageDetails)
        {
            return;
        }

        var package = GetSelectedPackage();
        if (package is null)
        {
            SetLiveText(PackageDetailsStatusText, "No app selected. Select a row in User apps or System apps first.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_packageInventorySerial))
        {
            SetLiveText(PackageDetailsStatusText, "The inventory device is no longer selected. Reload the app inventory before reading details.");
            return;
        }

        _isLoadingPackageDetails = true;
        SetLiveText(PackageDetailsStatusText, $"Reading version details for {package.DisplayLabel} from the selected Android device…");

        try
        {
            var result = await _adb.RunPackageDetailsAsync(_packageInventorySerial, package.PackageName);
            if (!result.Success)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(result.StandardError)
                        ? "Android could not return details for this package."
                        : result.StandardError);
            }

            var details = AdbPackageDetailsParser.Parse(result.StandardOutput);
            var updated = package with
            {
                AppLabel = details.AppLabel ?? package.AppLabel,
                VersionName = details.VersionName,
                VersionCode = details.VersionCode ?? package.VersionCode
            };
            ReplacePackage(package, updated);

            var labelMessage = details.AppLabel is null
                ? "Android did not expose a plain-text app label in this package dump, so the package identifier is shown as the app name."
                : $"App label: {details.AppLabel}.";
            var versionName = string.IsNullOrWhiteSpace(details.VersionName)
                ? "not reported by Android"
                : details.VersionName;
            var versionCode = updated.VersionCode?.ToString(System.Globalization.CultureInfo.InvariantCulture)
                ?? "not reported by Android";

            SetLiveText(
                PackageDetailsStatusText,
                $"{labelMessage} Package: {updated.PackageName}. Version name: {versionName}. Version code: {versionCode}. Details were read only.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            SetLiveText(PackageDetailsStatusText, $"Could not read app details: {ex.Message}. No changes were made to the phone.");
        }
        finally
        {
            _isLoadingPackageDetails = false;
        }
    }

    private async Task LoadSelectedPackagePermissionsAsync()
    {
        if (_isLoadingPackagePermissions)
        {
            return;
        }

        var package = GetSelectedPackage();
        if (package is null)
        {
            PackagePermissions.Clear();
            _permissionsPackageName = null;
            SetLiveText(PackagePermissionsStatusText, "No app selected. Open Installed apps, select an app row, then return to Permissions Explorer.");
            return;
        }

        if (string.IsNullOrWhiteSpace(_packageInventorySerial))
        {
            PackagePermissions.Clear();
            _permissionsPackageName = null;
            SetLiveText(PackagePermissionsStatusText, "No app inventory is loaded. Select an authorised device and load its installed apps first.");
            return;
        }

        _isLoadingPackagePermissions = true;
        PackagePermissions.Clear();
        _permissionsPackageName = null;
        SetLiveText(PackagePermissionsStatusText, $"Reading requested and granted permissions for {package.DisplayLabel} from device {_packageInventorySerial}…");

        try
        {
            var result = await _adb.RunPackagePermissionsAsync(_packageInventorySerial, package.PackageName);
            if (!result.Success)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(result.StandardError)
                        ? "Android could not return permission information for this package."
                        : result.StandardError);
            }

            if (result.StandardOutput.Contains("Unable to find package", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Android could not find the selected package on the inventory device.");
            }

            var found = AdbPackagePermissionsParser.Parse(result.StandardOutput);
            foreach (var permission in found)
            {
                PackagePermissions.Add(permission);
            }

            _permissionsPackageName = package.PackageName;

            if (found.Count == 0)
            {
                SetLiveText(PackagePermissionsStatusText,
                    $"Android did not expose requested or grant records for {package.DisplayLabel} ({package.PackageName}). No permission state was inferred.");
            }
            else
            {
                var granted = found.Count(permission => permission.IsGranted == true);
                var notGranted = found.Count(permission => permission.IsGranted == false);
                var noGrantRecord = found.Count(permission => permission.IsGranted is null);
                SetLiveText(PackagePermissionsStatusText,
                    $"Read {found.Count} permission entries for {package.DisplayLabel} ({package.PackageName}) from device {_packageInventorySerial}. Granted: {granted}. Not granted: {notGranted}. No grant entry reported: {noGrantRecord}. Runtime entries are shown per Android user. Requested does not mean granted. This screen is read-only.");
            }

            SetLiveText(FooterStatusText, $"Permission inspection for {package.PackageName} completed. No permissions were changed on {_packageInventorySerial}.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            PackagePermissions.Clear();
            _permissionsPackageName = null;
            SetLiveText(PackagePermissionsStatusText, $"Could not read permissions: {ex.Message}. No permissions were changed.");
            SetLiveText(FooterStatusText, "Permission inspection failed. No changes were made to the Android device.");
        }
        finally
        {
            _isLoadingPackagePermissions = false;
        }
    }

    private async Task CheckForUpdatesAsync()
    {
        if (_isCheckingForUpdates)
        {
            return;
        }

        _isCheckingForUpdates = true;
        SetLiveText(FooterStatusText, "Checking GitHub for the latest stable DroidManager release…");

        try
        {
            using var releaseClient = new GitHubReleaseClient();
            var release = await releaseClient.GetLatestStableReleaseAsync();

            if (release is null)
            {
                const string message =
                    "No stable GitHub release has been published yet. This development preview cannot be updated until the first release is available.";
                SetLiveText(FooterStatusText, message);
                MessageBox.Show(this, message, "DroidManager updates", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var installedVersion = AppVersion.Current;
            if (!GitHubReleaseClient.IsNewerVersion(installedVersion, release.TagName))
            {
                var message = $"DroidManager is up to date. Installed version: {installedVersion}. Latest stable release: {release.TagName}.";
                SetLiveText(FooterStatusText, message);
                MessageBox.Show(this, message, "DroidManager updates", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var packageAsset = GitHubReleaseClient.FindWindowsPackageAsset(
                release,
                System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture);

            SetLiveText(
                FooterStatusText,
                $"DroidManager {release.TagName} is available. Update details are open; no files have been installed.");

            var updateWindow = new UpdateAvailableWindow(installedVersion, release, packageAsset)
            {
                Owner = this
            };

            updateWindow.ShowDialog();

            SetLiveText(FooterStatusText, $"Update information displayed for DroidManager {release.TagName}. No update was installed.");
        }
        catch (HttpRequestException ex)
        {
            var message = $"Could not check GitHub Releases. Check your internet connection and try again. Details: {ex.Message}";
            SetLiveText(FooterStatusText, "GitHub update check failed. No software was downloaded or installed.");
            MessageBox.Show(this, message, "DroidManager update check failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        catch (TaskCanceledException)
        {
            const string message = "The GitHub update check timed out. Check your connection and try again.";
            SetLiveText(FooterStatusText, message);
            MessageBox.Show(this, message, "DroidManager update check timed out", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (InvalidDataException ex)
        {
            var message = $"GitHub returned release information that DroidManager could not use. {ex.Message}";
            SetLiveText(FooterStatusText, "GitHub returned invalid release information. No software was changed.");
            MessageBox.Show(this, message, "DroidManager update check failed", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            _isCheckingForUpdates = false;
        }
    }

    private async Task RefreshDevicesAsync()
    {
        if (_isRefreshing || _isLoadingPackages)
        {
            if (_isLoadingPackages)
            {
                SetLiveText(FooterStatusText, "Wait for the installed-app scan to finish before refreshing the device list.");
            }

            return;
        }

        _isRefreshing = true;
        SetLiveText(ConnectionStatusText, "Checking ADB and connected devices…");
        SetLiveText(FooterStatusText, "Running read-only command: adb devices -l");

        try
        {
            var result = await _adb.RunDevicesAsync();
            if (!result.Success)
            {
                SetLiveText(ConnectionStatusText, result.StandardError);
                SetLiveText(FooterStatusText, "Device scan did not complete. No changes were made to the phone.");
                Devices.Clear();
                ClearPackageInventory();
                _packageInventorySerial = null;
                        PackageDetailsStatusText.Text = "Device refresh failed. Reload the app inventory before reading details.";
                return;
            }

            var found = AdbDevicesParser.Parse(result.StandardOutput);
            Devices.Clear();
            foreach (var device in found)
            {
                Devices.Add(device);
            }

            ClearPackageInventory();
            _packageInventorySerial = null;
                PackageDetailsStatusText.Text = "Select an app after loading its inventory to read version details.";
            SetLiveText(PackagesStatusText,
                "Device list refreshed. Select an authorised device, then load its installed apps.");

            var authorised = found.Count(device => device.IsAuthorised);
            var other = found.Count - authorised;
            SetLiveText(ConnectionStatusText, found.Count == 0
                ? "ADB is available, but no Android devices were found. Check USB debugging and the USB connection."
                : $"Found {found.Count} device(s): {authorised} authorised, {other} needing attention.");
            SetLiveText(FooterStatusText, "Scan complete. DroidManager has not installed, removed, disabled or changed anything.");
        }
        catch (Exception ex)
        {
            SetLiveText(ConnectionStatusText, $"Device scan failed: {ex.Message}");
            SetLiveText(FooterStatusText, "No device changes were performed.");
        }
        finally
        {
            _isRefreshing = false;
        }
    }
}
