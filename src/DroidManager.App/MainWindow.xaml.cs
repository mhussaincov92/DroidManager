using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Data;
using DroidManager.App.Services;
using DroidManager.Core;

namespace DroidManager.App;

public partial class MainWindow : Window, INotifyPropertyChanged
{
    private readonly AdbCli _adb = new();
    private bool _isRefreshing;
    private bool _isCheckingForUpdates;
    private bool _isLoadingPackages;
    private bool _isUninstallingPackage;
    private bool _isLoadingPackageDetails;
    private bool _isLoadingPackagePermissions;
    private bool _isChangingPackagePermission;
    private bool _isInspectingApkSet;
    private bool _isBackingUpApkSet;
    private CancellationTokenSource? _apkBackupCancellation;
    private string? _apkBackupPackageName;
    private string? _packageInventorySerial;
    private int? _packageInventoryUserId;
    private string? _permissionsPackageName;
    private string _packageSearchText = string.Empty;
    private bool _showSystemApps;
    private bool _showPackageIdsInInstalledApps = true;
    private AppSettings _settings = new();

    private readonly CollectionViewSource _packagesSource = new();

    public ObservableCollection<AndroidDevice> Devices { get; } = new();
    public ObservableCollection<InstalledPackage> Packages { get; } = new();
    public ObservableCollection<InstalledPackagePermission> PackagePermissions { get; } = new();
    public ObservableCollection<InstalledApkPath> ApkBackupFiles { get; } = new();
    public ICollectionView PackagesView => _packagesSource.View;

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool ShowPackageIdsInInstalledApps
    {
        get => _showPackageIdsInInstalledApps;
        private set
        {
            if (_showPackageIdsInInstalledApps == value)
            {
                return;
            }

            _showPackageIdsInInstalledApps = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ShowPackageIdsInInstalledApps)));
        }
    }

    public MainWindow()
    {
        InitializeComponent();

        _settings = AppSettingsStore.Load();
        ShowPackageIdsInInstalledApps = _settings.ShowPackageIdsInInstalledApps;

        _packagesSource.Source = Packages;
        _packagesSource.Filter += (_, args) =>
            args.Accepted = args.Item is InstalledPackage package
                && package.IsSystem == _showSystemApps
                && InstalledPackageSearch.Matches(package, _packageSearchText);

        DataContext = this;
        Loaded += async (_, _) => await RefreshDevicesAsync();
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if ((Keyboard.Modifiers & ModifierKeys.Control) == 0)
        {
            return;
        }

        if (key == Key.Tab)
        {
            var direction = (Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? -1 : 1;
            var count = MainSections.Items.Count;
            var nextIndex = (MainSections.SelectedIndex + direction + count) % count;

            MainSections.SelectedIndex = nextIndex;
            e.Handled = true;

            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
            {
                if (MainSections.ItemContainerGenerator.ContainerFromIndex(nextIndex) is TabItem tab)
                {
                    tab.Focus();
                }
                else
                {
                    MainSections.Focus();
                }
            }));
            return;
        }

        // Installed apps uses one list and two ordinary radio filters; there
        // is no nested tab control to trap keyboard focus.
    }

    private void PackageSearchBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        _packageSearchText = PackageSearchBox.Text;
        PackagesView.Refresh();
        var visiblePackages = PackagesView.Cast<InstalledPackage>().ToHashSet();
        foreach (var hiddenPackage in Packages.Where(package => package.IsChecked && !visiblePackages.Contains(package))) hiddenPackage.IsChecked = false;
        UpdatePackageSearchSummary();
    }

    private void UpdatePackageSearchSummary()
    {
        if (Packages.Count == 0)
        {
            PackageSearchResultsText.Text = "Search filters the selected app list by friendly name, package ID or Android UID.";
            PackageSelectionSummaryText.Text = "No apps checked. Use Space on an app checkbox to select it; several apps can be checked for a bulk action.";
            return;
        }

        var category = _showSystemApps ? "system apps" : "user apps";
        var total = Packages.Count(package => package.IsSystem == _showSystemApps);
        var visible = PackagesView.Cast<InstalledPackage>().Count();

        PackageSearchResultsText.Text = string.IsNullOrWhiteSpace(_packageSearchText)
            ? $"Showing {visible} {category}."
            : $"Search results: {visible} of {total} {category}.";
        var checkedCount = PackagesView.Cast<InstalledPackage>().Count(package => package.IsChecked);
        PackageSelectionSummaryText.Text = checkedCount == 0
            ? "No apps checked. Use Space on an app checkbox to select it; several apps can be checked for a bulk action."
            : $"{checkedCount} visible app(s) checked. Bulk actions apply only to these checked items.";
    }

    private void ClearPackageInventory()
    {
        _packageInventoryUserId = null;
        Packages.Clear();
        PackagePermissions.Clear();
        _permissionsPackageName = null;
        ApkBackupFiles.Clear();
        _apkBackupPackageName = null;
        SetLiveText(ApkBackupStatusText, "No APK set is inspected. Select an app, then choose Inspect APK set.");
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

    private void SettingsButton_Click(object sender, RoutedEventArgs e)
    {
        var settingsWindow = new SettingsWindow(_settings)
        {
            Owner = this
        };

        if (settingsWindow.ShowDialog() != true)
        {
            return;
        }

        var updatedSettings = _settings with
        {
            ShowPackageIdsInInstalledApps = settingsWindow.ShowPackageIdsInInstalledApps,
            AdvancedModeEnabled = settingsWindow.AdvancedModeEnabled
        };

        try
        {
            AppSettingsStore.Save(updatedSettings);
            _settings = updatedSettings;
            ShowPackageIdsInInstalledApps = updatedSettings.ShowPackageIdsInInstalledApps;
            var advancedModeStatus = updatedSettings.AdvancedModeEnabled
                ? "Advanced Mode is enabled; system-package changes still need individual confirmation."
                : "Advanced Mode is off.";
            SetLiveText(
                FooterStatusText,
                $"Settings saved. {advancedModeStatus} "
                + (ShowPackageIdsInInstalledApps
                    ? "Android package IDs will appear beneath friendly app names."
                    : "The installed-app list will show friendly app names without package IDs."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            MessageBox.Show(
                this,
                $"Settings could not be saved. Your previous settings remain active. {ex.Message}",
                "Could not save settings",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void LoadInstalledAppsButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadInstalledAppsAsync();
    }

    private void PackageTypeFilter_Checked(object sender, RoutedEventArgs e)
    {
        if (sender is not RadioButton filter || filter.Tag is not string tag)
        {
            return;
        }

        _showSystemApps = tag.Equals("System", StringComparison.Ordinal);
        foreach (var package in Packages) package.IsChecked = false;
        UpdatePackageSearchSummary();
        if (!IsLoaded)
        {
            return;
        }

        PackagesView.Refresh();
        PackagesList.SelectedItem = null;
        var category = _showSystemApps ? "system apps" : "user apps";
        PackageDetailsStatusText.Text = $"Showing {category}. Select an app in the list, then choose Read details for selected app.";
        ResetPermissionResultsForSelection(null);
        UpdatePackageSearchSummary();
        SetLiveText(PackagesStatusText, $"The app list now shows {category}. Use the other radio button to switch categories.");
    }

    private void PackageCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        UpdatePackageSearchSummary();
        var checkedPackages = GetCheckedPackages();
        if (checkedPackages.Count == 1)
        {
            SetLiveText(PackageDetailsStatusText, $"Checked {checkedPackages[0].DisplayLabel}. Single-app actions will target this checked app.");
            ResetPermissionResultsForSelection(checkedPackages[0]);
        }
        else if (checkedPackages.Count > 1)
        {
            SetLiveText(PackageDetailsStatusText, $"{checkedPackages.Count} apps checked. Single-app details and backup actions require exactly one checked app.");
            ResetPermissionResultsForSelection(null);
        }
        else ResetPermissionResultsForSelection(null);
    }

    private void PackageList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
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

    private async void UninstallSelectedUserAppButton_Click(object sender, RoutedEventArgs e)
    {
        await UninstallSelectedUserAppAsync();
    }

    private async void LoadPackagePermissionsButton_Click(object sender, RoutedEventArgs e)
    {
        await LoadSelectedPackagePermissionsAsync();
    }

    private async void ChangeSelectedPermissionButton_Click(object sender, RoutedEventArgs e)
    {
        await ChangeSelectedRuntimePermissionAsync();
    }

    private async void OpenSpecialAccessSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        await OpenSelectedSpecialAccessSettingsAsync();
    }

    private async void InspectSelectedApkSetButton_Click(object sender, RoutedEventArgs e)
    {
        await InspectSelectedApkSetAsync();
    }

    private async void CreateApkBackupButton_Click(object sender, RoutedEventArgs e)
    {
        await CreateApkBackupAsync();
    }

    private void CancelApkBackupButton_Click(object sender, RoutedEventArgs e)
    {
        if (_apkBackupCancellation is null)
        {
            SetLiveText(ApkBackupStatusText, "No APK backup is running.");
            return;
        }

        SetLiveText(ApkBackupStatusText, "Cancellation requested. The current ADB transfer will be stopped and its incomplete files removed.");
        _apkBackupCancellation.Cancel();
    }

    private void PackagePermissionsList_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        if (PackagePermissionsList.SelectedItem is not InstalledPackagePermission permission)
        {
            return;
        }

        var label = string.IsNullOrWhiteSpace(permission.PermissionLabel)
            ? string.Empty
            : $" Android label: {permission.PermissionLabel}.";
        var description = string.IsNullOrWhiteSpace(permission.PermissionDescription)
            ? string.Empty
            : $" Description: {permission.PermissionDescription}.";
        var settingsRoute = permission.SpecialAccessSettingsRoute is { } route
            ? $" Settings route: {route.DisplayName}. {route.Guidance}"
            : " No mapped special-access Settings route is available for this permission.";
        SetLiveText(
            PackagePermissionsStatusText,
            $"{permission.PermissionName}. Protection: {permission.ProtectionLevelDisplay}. Group: {permission.PermissionGroupDisplay}. {permission.ChangeReadinessDisplay}.{label}{description}{settingsRoute}");
    }

    private void ResetPermissionResultsForSelection(InstalledPackage? selected)
    {
        if (string.Equals(_permissionsPackageName, selected?.PackageName, StringComparison.Ordinal))
        {
            return;
        }

        PackagePermissions.Clear();
        _permissionsPackageName = null;
        ApkBackupFiles.Clear();
        _apkBackupPackageName = null;
        SetLiveText(
            ApkBackupStatusText,
            selected is null
                ? "No app selected. Open Installed apps, select an app row, then inspect its APK set."
                : $"Selected {selected.DisplayLabel}. Choose Inspect APK set to list its base and split APK files.");
        SetLiveText(
            PackagePermissionsStatusText,
            selected is null
                ? "No app selected. Open Installed apps, select an app row, then return to Permissions Explorer."
                : $"Selected {selected.DisplayLabel}. Choose Read permissions for selected app to inspect its Android permissions.");
    }

    private IReadOnlyList<InstalledPackage> GetCheckedPackages() =>
        PackagesView.Cast<InstalledPackage>().Where(package => package.IsChecked).ToArray();

    private InstalledPackage? GetSelectedPackage()
    {
        var selected = GetCheckedPackages();
        return selected.Count == 1 ? selected[0] : null;
    }

    private async Task UninstallSelectedUserAppAsync()
    {
        await ApplyCheckedPackageActionAsync(AndroidSystemPackageAction.UninstallForUser, requireSingle: true);
    }

    private async void ManageCheckedPackagesButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string tag }
            || !Enum.TryParse<AndroidSystemPackageAction>(tag, true, out var action))
        {
            SetLiveText(PackagesStatusText, "Unknown package action. No command was sent.");
            return;
        }
        await ApplyCheckedPackageActionAsync(action, requireSingle: false);
    }

    private async Task ApplyCheckedPackageActionAsync(AndroidSystemPackageAction action, bool requireSingle)
    {
        if (_isUninstallingPackage) return;
        if (_isLoadingPackages || _isLoadingPackageDetails || _isLoadingPackagePermissions
            || _isChangingPackagePermission || _isInspectingApkSet || _isBackingUpApkSet)
        {
            SetLiveText(PackagesStatusText, "Wait for the current device or app operation to finish before changing packages.");
            return;
        }
        var selectedPackages = GetCheckedPackages();
        if (selectedPackages.Count == 0)
        {
            SetLiveText(PackagesStatusText, "No app selected. Check one or more apps in the Installed apps list first.");
            return;
        }
        if (requireSingle && selectedPackages.Count != 1)
        {
            SetLiveText(PackagesStatusText, $"Exactly one app must be checked for this action. {selectedPackages.Count} apps are currently checked.");
            return;
        }
        if ((action is AndroidSystemPackageAction.Disable or AndroidSystemPackageAction.Enable or AndroidSystemPackageAction.RestoreFromSystemImage)
            && selectedPackages.Any(package => !package.IsSystem))
        {
            SetLiveText(PackagesStatusText, "This action is for system packages only. Switch to System apps and check only system packages.");
            return;
        }
        var hasSystemPackages = selectedPackages.Any(package => package.IsSystem);
        if (hasSystemPackages && !_settings.AdvancedModeEnabled)
        {
            SetLiveText(PackagesStatusText, "System-package changes are disabled. Open Settings, enable Advanced Mode and acknowledge its warning first.");
            return;
        }
        if (DevicesList.SelectedItem is not AndroidDevice device || !device.IsAuthorised)
        {
            SetLiveText(PackagesStatusText, "No authorised device is checked. Check the authorised phone that supplied this app inventory.");
            return;
        }
        if (string.IsNullOrWhiteSpace(_packageInventorySerial)
            || !string.Equals(_packageInventorySerial, device.Serial, StringComparison.Ordinal)
            || _packageInventoryUserId is null)
        {
            SetLiveText(PackagesStatusText, "The checked phone or Android user does not match the loaded app inventory. Reload installed apps before changing packages.");
            return;
        }

        _isUninstallingPackage = true;
        var sectionsWasEnabled = MainSections.IsEnabled;
        var refreshWasEnabled = RefreshDevicesButton.IsEnabled;
        var settingsWasEnabled = SettingsButton.IsEnabled;
        var updatesWasEnabled = CheckForUpdatesButton.IsEnabled;
        MainSections.IsEnabled = false;
        RefreshDevicesButton.IsEnabled = false;
        SettingsButton.IsEnabled = false;
        CheckForUpdatesButton.IsEnabled = false;
        var commandMayHaveRun = false;
        var completed = 0;
        try
        {
            SetLiveText(PackagesStatusText, $"Checking the selected phone, Android user and {selectedPackages.Count} checked package(s)…");
            var currentUser = await _adb.RunCurrentUserIdAsync(device.Serial);
            if (!currentUser.Success || !AndroidCurrentUserParser.TryParse(currentUser.StandardOutput, out var androidUserId)
                || androidUserId != _packageInventoryUserId.Value)
            {
                SetLiveText(PackagesStatusText, "Package action cancelled. The active Android user changed or could not be verified. Reload the inventory.");
                return;
            }

            var beforeStates = new Dictionary<string, (bool Known, bool Installed, bool Disabled)>(StringComparer.Ordinal);
            foreach (var package in selectedPackages)
            {
                var state = await ReadPackageUserStateAsync(device, androidUserId, package, action);
                var valid = action switch
                {
                    AndroidSystemPackageAction.Disable => state.Known && state.Installed && !state.Disabled,
                    AndroidSystemPackageAction.Enable => state.Known && state.Installed && state.Disabled,
                    AndroidSystemPackageAction.UninstallForUser => state.Known && state.Installed,
                    AndroidSystemPackageAction.RestoreFromSystemImage => state.Known && !state.Installed,
                    _ => false
                };
                if (!valid)
                {
                    SetLiveText(PackagesStatusText, $"Package action cancelled. The state of {package.PackageName} does not match the requested action. Refresh and review it first.");
                    return;
                }
                beforeStates[package.PackageName] = state;
            }

            var actionDescription = action switch
            {
                AndroidSystemPackageAction.Disable => "Disable for this Android user",
                AndroidSystemPackageAction.Enable => "Enable for this Android user",
                AndroidSystemPackageAction.UninstallForUser => "Uninstall for this Android user",
                AndroidSystemPackageAction.RestoreFromSystemImage => "Restore existing system package for this Android user",
                _ => "Change package state"
            };
            var targetLines = string.Join(Environment.NewLine, selectedPackages.Select(package =>
                $"- {package.DisplayLabel} [{package.PackageName}] — {package.PackageType}; {package.PackageStateDisplay}"));
            var targetDetails = $"Phone: {device.DisplayModel}\nDevice serial: {device.Serial}\nAndroid user: {androidUserId}\nAction: {actionDescription}\nPackages ({selectedPackages.Count}):\n{targetLines}";
            bool confirmed;
            if (hasSystemPackages)
            {
                var warning = "WARNING — YOU ARE MODIFYING ANDROID SYSTEM SOFTWARE\n\n"
                    + "Some system packages are essential for startup, the launcher, Settings, calls, permissions, accessibility, connectivity, updates and core services. Disabling or uninstalling an essential package can remove important functions, prevent normal startup or leave the phone unusable.\n\n"
                    + "Recovery may require a factory reset from Android Recovery (which erases personal data) or reinstalling the manufacturer's firmware. DroidManager cannot guarantee that your device can be recovered.\n\n"
                    + "These commands are scoped to the Android user shown above. They do not root the phone or delete the protected system-partition copy. Restore uses Package Manager install-existing and only works if the original system package is still present and supported by this Android build. It does not restore private app data.\n\n"
                    + "Review every package ID, back up important data and continue only if you accept responsibility for this change.";
                var expected = selectedPackages.Count == 1 ? selectedPackages[0].PackageName : $"APPLY {selectedPackages.Count} PACKAGES";
                var instruction = selectedPackages.Count == 1
                    ? "Type the exact package ID shown above to confirm this system-package action."
                    : $"Type exactly {expected} to confirm this itemised bulk operation. Packages run one at a time; the batch stops at the first unverified result.";
                confirmed = ShowTypedPackageConfirmation("Confirm Android system-package change", warning, targetDetails, instruction, expected);
            }
            else if (selectedPackages.Count > 1)
            {
                var expected = $"UNINSTALL {selectedPackages.Count} APPS";
                confirmed = ShowTypedPackageConfirmation("Confirm bulk app uninstall",
                    "This removes each checked app for the Android user shown below and deletes that user's app data. APK backups do not include private app data, logins or local databases. The batch stops at the first unverified result.",
                    targetDetails, $"Type exactly {expected} to confirm this itemised bulk uninstall.", expected);
            }
            else
            {
                var package = selectedPackages[0];
                confirmed = MessageBox.Show(this,
                    $"Uninstall {package.DisplayLabel} from this Android user?\n\n{targetDetails}\n\nThis removes that user's app data. Other Android users are not targeted. Back up the APK and save important app data first. An APK backup does not include private app data.",
                    "Confirm uninstall for this Android user", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
            }
            if (!confirmed)
            {
                SetLiveText(PackagesStatusText, "Package action cancelled. No command was sent and the phone was not changed.");
                return;
            }

            var checkedAfterPrompt = GetCheckedPackages().Select(package => package.PackageName).OrderBy(name => name, StringComparer.Ordinal).ToArray();
            var checkedBeforePrompt = selectedPackages.Select(package => package.PackageName).OrderBy(name => name, StringComparer.Ordinal).ToArray();
            if (DevicesList.SelectedItem is not AndroidDevice deviceAfterPrompt
                || !string.Equals(deviceAfterPrompt.Serial, device.Serial, StringComparison.Ordinal)
                || !checkedAfterPrompt.SequenceEqual(checkedBeforePrompt, StringComparer.Ordinal))
            {
                SetLiveText(PackagesStatusText, "Package action cancelled. The checked phone or app selection changed during confirmation. No command was sent.");
                return;
            }
            var finalUser = await _adb.RunCurrentUserIdAsync(device.Serial);
            if (!finalUser.Success || !AndroidCurrentUserParser.TryParse(finalUser.StandardOutput, out var finalUserId)
                || finalUserId != androidUserId)
            {
                SetLiveText(PackagesStatusText, "Package action cancelled. The Android user changed during confirmation. No command was sent.");
                return;
            }
            foreach (var package in selectedPackages)
            {
                var state = await ReadPackageUserStateAsync(device, androidUserId, package, action);
                if (!state.Equals(beforeStates[package.PackageName]))
                {
                    SetLiveText(PackagesStatusText, $"Package action cancelled. {package.PackageName} changed after confirmation. No commands were sent.");
                    return;
                }
            }

            foreach (var package in selectedPackages)
            {
                var userCheck = await _adb.RunCurrentUserIdAsync(device.Serial);
                if (!userCheck.Success || !AndroidCurrentUserParser.TryParse(userCheck.StandardOutput, out var activeUser)
                    || activeUser != androidUserId)
                {
                    SetLiveText(PackagesStatusText, $"Batch stopped before {package.PackageName}; the active Android user can no longer be verified. Earlier items may already have changed.");
                    break;
                }
                var before = beforeStates[package.PackageName];
                var previousState = !before.Installed ? "Not installed for user" : before.Disabled ? "Disabled for user" : "Enabled for user";
                SetLiveText(PackagesStatusText, $"{actionDescription}: {package.DisplayLabel} ({completed + 1} of {selectedPackages.Count})…");
                AdbCommandResult commandResult;
                if (action == AndroidSystemPackageAction.UninstallForUser && !package.IsSystem)
                    commandResult = await _adb.RunUninstallPackageForUserAsync(device.Serial, package, androidUserId);
                else
                {
                    var freshPackage = package with { IsInstalledForUser = before.Installed, IsDisabledForUser = before.Disabled };
                    commandResult = await _adb.RunSystemPackageActionForUserAsync(device.Serial, freshPackage, androidUserId, action, _settings.AdvancedModeEnabled);
                }
                commandMayHaveRun = true;
                var output = string.Join(Environment.NewLine, new[] { commandResult.StandardOutput.Trim(), commandResult.StandardError.Trim() }.Where(value => value.Length > 0));
                if (!commandResult.Success)
                {
                    RecordPackageAction(device, androidUserId, action, package, previousState, "Command failed or unconfirmed", false,
                        string.IsNullOrWhiteSpace(output) ? "ADB command failed." : output);
                    SetLiveText(PackagesStatusText, $"Batch stopped at {package.PackageName}. Android did not confirm the action. {output} Earlier items may already have changed; refresh and review every item.");
                    break;
                }

                var after = await ReadPackageUserStateAsync(device, androidUserId, package, action);
                var verified = action switch
                {
                    AndroidSystemPackageAction.Disable => after.Installed && after.Disabled,
                    AndroidSystemPackageAction.Enable => after.Installed && !after.Disabled,
                    AndroidSystemPackageAction.UninstallForUser => !after.Installed,
                    AndroidSystemPackageAction.RestoreFromSystemImage => after.Installed,
                    _ => false
                };
                var resultingState = !after.Installed ? "Not installed for user" : after.Disabled ? "Disabled for user" : "Enabled for user";
                RecordPackageAction(device, androidUserId, action, package, previousState, resultingState, verified,
                    verified ? "Package Manager state was re-read and matched the requested result."
                        : "The command returned successfully, but the follow-up Package Manager state did not match.");
                if (!verified)
                {
                    SetLiveText(PackagesStatusText, $"Batch stopped after {package.PackageName}. Android did not report the expected state. Earlier items may already have changed; refresh and review every package.");
                    break;
                }
                completed++;
            }

            foreach (var package in Packages) package.IsChecked = false;
            PackagesList.SelectedItem = null;
            ResetPermissionResultsForSelection(null);
            await LoadInstalledAppsAsync();
            SetLiveText(PackagesStatusText, completed == selectedPackages.Count
                ? $"Android confirmed {completed} package action(s) for user {androidUserId}. The inventory has been refreshed."
                : $"The batch completed {completed} of {selectedPackages.Count} package action(s). Review refreshed package states and local history before trying again.");
            SetLiveText(FooterStatusText, $"Package actions are recorded locally at {PackageActionHistoryStore.DefaultFilePath}. No root or protected system-partition modification was performed.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception or UnauthorizedAccessException)
        {
            var recovery = commandMayHaveRun ? " A package command was sent; check the phone's package list before retrying." : " No package command was sent.";
            SetLiveText(PackagesStatusText, $"Package action did not complete: {ex.Message}.{recovery}");
            SetLiveText(FooterStatusText, "Review Android's current package state. DroidManager cannot reverse a command Android may already have applied.");
        }
        finally
        {
            MainSections.IsEnabled = sectionsWasEnabled;
            RefreshDevicesButton.IsEnabled = refreshWasEnabled;
            SettingsButton.IsEnabled = settingsWasEnabled;
            CheckForUpdatesButton.IsEnabled = updatesWasEnabled;
            _isUninstallingPackage = false;
        }
    }

    private async Task<(bool Known, bool Installed, bool Disabled)> ReadPackageUserStateAsync(
        AndroidDevice device, int androidUserId, InstalledPackage package, AndroidSystemPackageAction action)
    {
        var installedResult = await _adb.RunPackagesForUserAsync(device.Serial, package.IsSystem, androidUserId);
        if (!installedResult.Success)
            throw new InvalidOperationException($"Android could not verify {package.PackageName}: {installedResult.StandardError}");
        var installed = AdbPackagesParser.Parse(installedResult.StandardOutput, package.IsSystem)
            .Any(item => string.Equals(item.PackageName, package.PackageName, StringComparison.Ordinal));
        var known = installed;
        if (package.IsSystem && action == AndroidSystemPackageAction.RestoreFromSystemImage)
        {
            var knownResult = await _adb.RunPackagesForUserAsync(device.Serial, true, androidUserId, includeUninstalled: true, onlyDisabled: false);
            if (!knownResult.Success)
                throw new InvalidOperationException($"Android could not check for a system-image copy of {package.PackageName}: {knownResult.StandardError}");
            known = AdbPackagesParser.Parse(knownResult.StandardOutput, true)
                .Any(item => string.Equals(item.PackageName, package.PackageName, StringComparison.Ordinal));
        }
        var disabled = false;
        if (package.IsSystem)
        {
            var disabledResult = await _adb.RunPackagesForUserAsync(device.Serial, true, androidUserId, includeUninstalled: false, onlyDisabled: true);
            if (!disabledResult.Success)
                throw new InvalidOperationException($"Android could not verify disabled state for {package.PackageName}: {disabledResult.StandardError}");
            disabled = AdbPackagesParser.Parse(disabledResult.StandardOutput, true)
                .Any(item => string.Equals(item.PackageName, package.PackageName, StringComparison.Ordinal));
        }
        return (known, installed, disabled);
    }

    private void RecordPackageAction(AndroidDevice device, int androidUserId, AndroidSystemPackageAction action,
        InstalledPackage package, string previousState, string resultingState, bool success, string detail)
    {
        try
        {
            var suffix = device.Serial.Length <= 4 ? "****" : device.Serial[^4..];
            PackageActionHistoryStore.Append(new PackageActionHistoryEntry(
                DateTimeOffset.UtcNow, action.ToString(), device.DisplayModel, suffix, androidUserId,
                package.DisplayLabel, package.PackageName, previousState, resultingState, success, detail));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            SetLiveText(FooterStatusText, $"Package action history could not be written: {ex.Message}. The Android operation result is reported separately.");
        }
    }

    private bool ShowTypedPackageConfirmation(string title, string warning, string targetDetails, string instruction, string expectedText)
    {
        var dialog = new Window
        {
            Title = title, Owner = this, Width = 700, MinWidth = 560,
            SizeToContent = SizeToContent.Height, MaxHeight = 760,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            ResizeMode = ResizeMode.CanResize, ShowInTaskbar = false
        };
        AutomationProperties.SetName(dialog, title);
        var panel = new StackPanel { Margin = new Thickness(18) };
        var warningText = new TextBox
        {
            Text = warning, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
            Focusable = true, IsTabStop = true, MinHeight = 130, MaxHeight = 220,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            Margin = new Thickness(0, 0, 0, 12)
        };
        AutomationProperties.SetName(warningText, warning);
        AutomationProperties.SetHelpText(warningText, warning);
        panel.Children.Add(warningText);
        var detailsText = new TextBox
        {
            Text = targetDetails, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
            Focusable = true, IsTabStop = true, MinHeight = 90, MaxHeight = 180,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            Margin = new Thickness(0, 0, 0, 12)
        };
        AutomationProperties.SetName(detailsText, targetDetails);
        AutomationProperties.SetHelpText(detailsText, targetDetails);
        panel.Children.Add(detailsText);
        var instructionText = new TextBox
        {
            Text = instruction, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
            Focusable = true, IsTabStop = true, MinHeight = 52, MaxHeight = 80,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderThickness = new Thickness(0), Background = Brushes.Transparent,
            Margin = new Thickness(0, 0, 0, 6)
        };
        AutomationProperties.SetName(instructionText, instruction);
        panel.Children.Add(instructionText);
        var input = new TextBox { MinWidth = 440, Margin = new Thickness(0, 0, 0, 14) };
        AutomationProperties.SetName(input, "Type the exact confirmation text");
        AutomationProperties.SetHelpText(input, instruction);
        panel.Children.Add(input);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var confirm = new Button { Content = "Confirm package action", MinWidth = 160, IsDefault = true, IsEnabled = false, Margin = new Thickness(0, 0, 8, 0) };
        AutomationProperties.SetName(confirm, "Confirm Android package action");
        var cancel = new Button { Content = "Cancel", MinWidth = 100, IsCancel = true };
        AutomationProperties.SetName(cancel, "Cancel Android package action");
        input.TextChanged += (_, _) => confirm.IsEnabled = string.Equals(input.Text, expectedText, StringComparison.Ordinal);
        confirm.Click += (_, _) => dialog.DialogResult = true;
        buttons.Children.Add(confirm);
        buttons.Children.Add(cancel);
        panel.Children.Add(buttons);
        dialog.Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        dialog.Loaded += (_, _) => warningText.Focus();
        return dialog.ShowDialog() == true;
    }

    private bool TryGetApkBackupTarget(out AndroidDevice? device, out InstalledPackage? package)
    {
        device = null;
        package = GetSelectedPackage();
        if (package is null)
        {
            SetLiveText(ApkBackupStatusText, "No app selected. Open Installed apps and select one app row first.");
            return false;
        }

        if (DevicesList.SelectedItem is not AndroidDevice selectedDevice)
        {
            SetLiveText(ApkBackupStatusText, "No device selected. Open Devices, select one authorised phone, and load its installed apps.");
            return false;
        }

        if (!selectedDevice.IsAuthorised)
        {
            SetLiveText(ApkBackupStatusText, $"The selected device is {selectedDevice.State}. Authorise it with USB debugging before inspecting APK files.");
            return false;
        }

        if (!string.Equals(_packageInventorySerial, selectedDevice.Serial, StringComparison.Ordinal))
        {
            SetLiveText(ApkBackupStatusText, "The app inventory does not belong to the currently selected device. Reload installed apps before continuing.");
            return false;
        }

        device = selectedDevice;
        return true;
    }

    private async Task<InstalledPackageDetails> ReadSelectedPackageDetailsAsync(
        AndroidDevice device,
        InstalledPackage package,
        CancellationToken cancellationToken)
    {
        var result = await _adb.RunPackageDetailsAsync(device.Serial, package.PackageName, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(result.StandardError)
                    ? "Android could not return the app version details needed to verify this backup."
                    : result.StandardError);
        }

        var details = AdbPackageDetailsParser.Parse(result.StandardOutput);
        if (details.VersionCode is null)
        {
            throw new InvalidOperationException("Android did not report a version code. DroidManager cannot verify that the app stayed on the same version during export, so the backup was stopped.");
        }

        return details;
    }

    private async Task<IReadOnlyList<InstalledApkPath>> ReadSelectedApkPathsAsync(
        AndroidDevice device,
        InstalledPackage package,
        CancellationToken cancellationToken)
    {
        var result = await _adb.RunPackageApkPathsAsync(device.Serial, package.PackageName, cancellationToken);
        if (!result.Success)
        {
            throw new InvalidOperationException(
                string.IsNullOrWhiteSpace(result.StandardError)
                    ? "Android could not return the installed APK paths for this app."
                    : result.StandardError);
        }

        var apks = AdbPackageApkPathParser.Parse(result.StandardOutput);
        if (apks.Count == 0)
        {
            throw new InvalidOperationException("Android did not report any installed APK files for this package.");
        }

        return apks;
    }

    private async Task InspectSelectedApkSetAsync()
    {
        if (_isInspectingApkSet || _isBackingUpApkSet)
        {
            return;
        }

        if (!TryGetApkBackupTarget(out var device, out var package)
            || device is null
            || package is null)
        {
            return;
        }

        _isInspectingApkSet = true;
        ApkBackupFiles.Clear();
        _apkBackupPackageName = null;
        SetLiveText(ApkBackupStatusText, $"Reading the installed APK list for {package.DisplayLabel} from {device.DisplayModel}…");

        try
        {
            var apks = await ReadSelectedApkPathsAsync(device, package, CancellationToken.None);
            EnsureBackupSelectionStillMatches(device, package);

            foreach (var apk in apks)
            {
                ApkBackupFiles.Add(apk);
            }

            _apkBackupPackageName = package.PackageName;
            SetLiveText(
                ApkBackupStatusText,
                $"Found {apks.Count} installer APK file(s) for {package.DisplayLabel}: one base APK and {apks.Count - 1} split APK(s). This was an inspection only; no files have been copied.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException or IOException or ArgumentException or System.ComponentModel.Win32Exception)
        {
            ApkBackupFiles.Clear();
            _apkBackupPackageName = null;
            SetLiveText(ApkBackupStatusText, $"Could not inspect the APK set: {ex.Message}");
        }
        finally
        {
            _isInspectingApkSet = false;
        }
    }

    private async Task CreateApkBackupAsync()
    {
        if (_isBackingUpApkSet || _isInspectingApkSet)
        {
            return;
        }

        if (!TryGetApkBackupTarget(out var device, out var package)
            || device is null
            || package is null)
        {
            return;
        }

        _isBackingUpApkSet = true;
        using var cancellation = new CancellationTokenSource();
        _apkBackupCancellation = cancellation;
        string? stagingDirectory = null;

        try
        {
            ApkBackupFiles.Clear();
            _apkBackupPackageName = null;
            SetLiveText(ApkBackupStatusText, $"Checking the installed app version and APK set for {package.DisplayLabel} before export…");

            var initialDetails = await ReadSelectedPackageDetailsAsync(device, package, cancellation.Token);
            EnsureBackupSelectionStillMatches(device, package);
            var backupAppLabel = initialDetails.AppLabel ?? package.DisplayLabel;

            var expectedApks = await ReadSelectedApkPathsAsync(device, package, cancellation.Token);
            EnsureBackupSelectionStillMatches(device, package);

            foreach (var apk in expectedApks)
            {
                ApkBackupFiles.Add(apk);
            }

            _apkBackupPackageName = package.PackageName;

            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var initialDirectory = Directory.Exists(documents)
                ? documents
                : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            var folderDialog = new OpenFolderDialog
            {
                Title = "Choose the folder where DroidManager should save this APK backup",
                InitialDirectory = initialDirectory,
                Multiselect = false
            };

            if (folderDialog.ShowDialog(this) != true)
            {
                SetLiveText(ApkBackupStatusText, "Backup cancelled before copying. No APK files were written.");
                return;
            }

            cancellation.Token.ThrowIfCancellationRequested();
            EnsureBackupSelectionStillMatches(device, package);

            var outputRoot = Path.GetFullPath(folderDialog.FolderName);
            var safeDeviceAlias = SafeWindowsFolderName(device.DisplayModel, "Android device");
            var safeAppName = SafeWindowsFolderName(backupAppLabel, "Android app");
            var deviceDirectory = Path.Combine(outputRoot, safeDeviceAlias);
            Directory.CreateDirectory(deviceDirectory);

            var appFolderName = $"{safeAppName} [{package.PackageName}]";
            var finalDirectory = GetAvailableBackupDirectory(deviceDirectory, appFolderName);
            stagingDirectory = Path.Combine(
                deviceDirectory,
                $".{package.PackageName}.{Guid.NewGuid():N}.partial");
            Directory.CreateDirectory(stagingDirectory);

            for (var index = 0; index < expectedApks.Count; index++)
            {
                cancellation.Token.ThrowIfCancellationRequested();
                EnsureBackupSelectionStillMatches(device, package);

                var apk = expectedApks[index];
                var localPath = Path.Combine(stagingDirectory, apk.FileName);
                SetLiveText(
                    ApkBackupStatusText,
                    $"Copying APK {index + 1} of {expectedApks.Count}: {apk.FileName}. Large files may take several minutes.");

                var pull = await _adb.RunPullApkAsync(
                    device.Serial,
                    apk,
                    localPath,
                    cancellation.Token);

                if (!pull.Success)
                {
                    throw new IOException(
                        string.IsNullOrWhiteSpace(pull.StandardError)
                            ? $"ADB could not copy {apk.FileName} from the phone."
                            : pull.StandardError);
                }

                var copiedFile = new FileInfo(localPath);
                copiedFile.Refresh();
                if (!copiedFile.Exists || copiedFile.Length <= 0)
                {
                    throw new IOException($"ADB did not create a non-empty local file for {apk.FileName}.");
                }
            }

            cancellation.Token.ThrowIfCancellationRequested();
            EnsureBackupSelectionStillMatches(device, package);
            SetLiveText(ApkBackupStatusText, "All APK files were copied. Checking that Android's installed APK set has not changed…");

            var finalDetails = await ReadSelectedPackageDetailsAsync(device, package, cancellation.Token);
            if (initialDetails.VersionCode != finalDetails.VersionCode
                || !string.Equals(initialDetails.VersionName, finalDetails.VersionName, StringComparison.Ordinal))
            {
                throw new IOException("The app version changed during the copy. The export has been cancelled so it cannot mix files from different app versions.");
            }

            var finalApks = await ReadSelectedApkPathsAsync(device, package, cancellation.Token);
            if (!SameApkSet(expectedApks, finalApks))
            {
                throw new IOException("The installed APK list changed during the copy. The export has been cancelled so it cannot be mistaken for a consistent backup.");
            }

            EnsureBackupSelectionStillMatches(device, package);
            SetLiveText(ApkBackupStatusText, "Calculating SHA-256 hashes and writing the backup manifest…");

            await ApkBackupManifestWriter.WriteAsync(
                stagingDirectory,
                package.PackageName,
                backupAppLabel,
                initialDetails.VersionName,
                initialDetails.VersionCode,
                safeDeviceAlias,
                device.DisplayModel,
                expectedApks,
                AppVersion.Current,
                cancellationToken: cancellation.Token);

            cancellation.Token.ThrowIfCancellationRequested();
            EnsureBackupSelectionStillMatches(device, package);
            Directory.Move(stagingDirectory, finalDirectory);
            stagingDirectory = null;

            SetLiveText(
                ApkBackupStatusText,
                $"APK backup complete for {backupAppLabel}. Saved {expectedApks.Count} file(s), including every reported split. The manifest and SHA-256 checksums were written. Folder: {finalDirectory}. App-private data and login sessions are not included.");
            SetLiveText(FooterStatusText, $"Completed APK-only backup for {package.PackageName}. No app settings or private data were copied.");
        }
        catch (OperationCanceledException)
        {
            var cleanupMessage = TryDeleteStagingDirectory(stagingDirectory);
            stagingDirectory = null;
            SetLiveText(
                ApkBackupStatusText,
                string.IsNullOrWhiteSpace(cleanupMessage)
                    ? "APK backup cancelled. Incomplete temporary files were removed; no complete backup was added."
                    : $"APK backup cancelled. Temporary files could not be removed and remain marked as incomplete at {cleanupMessage}");
        }
        catch (Exception ex)
        {
            var cleanupMessage = TryDeleteStagingDirectory(stagingDirectory);
            stagingDirectory = null;
            SetLiveText(
                ApkBackupStatusText,
                string.IsNullOrWhiteSpace(cleanupMessage)
                    ? $"APK backup failed. Incomplete files were removed and no complete backup was added. {ex.Message}"
                    : $"APK backup failed. The incomplete staging folder could not be removed: {cleanupMessage}. It has no completed backup status. {ex.Message}");
            SetLiveText(FooterStatusText, "APK export did not complete. No Android app permissions, settings or private data were changed.");
        }
        finally
        {
            _apkBackupCancellation = null;
            _isBackingUpApkSet = false;
        }
    }

    private void EnsureBackupSelectionStillMatches(AndroidDevice device, InstalledPackage package)
    {
        if (DevicesList.SelectedItem is not AndroidDevice currentDevice
            || !currentDevice.IsAuthorised
            || !string.Equals(currentDevice.Serial, device.Serial, StringComparison.Ordinal)
            || !string.Equals(_packageInventorySerial, device.Serial, StringComparison.Ordinal)
            || !string.Equals(GetSelectedPackage()?.PackageName, package.PackageName, StringComparison.Ordinal))
        {
            throw new OperationCanceledException("The selected device or app changed during the backup.");
        }
    }

    private static bool SameApkSet(
        IReadOnlyList<InstalledApkPath> first,
        IReadOnlyList<InstalledApkPath> second)
    {
        return first.Count == second.Count
            && first.Select(apk => apk.SourcePath).ToHashSet(StringComparer.Ordinal)
                .SetEquals(second.Select(apk => apk.SourcePath));
    }

    private static string SafeWindowsFolderName(string value, string fallback)
    {
        var invalid = new HashSet<char>(new[] { '<', '>', ':', '"', '/', '\\', '|', '?', '*' });
        var safe = new string(value
            .Select(character => char.IsControl(character) || invalid.Contains(character) ? '_' : character)
            .ToArray())
            .Trim()
            .TrimEnd('.', ' ');

        if (string.IsNullOrWhiteSpace(safe))
        {
            safe = fallback;
        }

        var stem = safe.Split('.')[0];
        if (new[]
            {
                "CON", "PRN", "AUX", "NUL",
                "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
                "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
            }.Contains(stem, StringComparer.OrdinalIgnoreCase))
        {
            safe = "_" + safe;
        }

        return safe;
    }

    private static string GetAvailableBackupDirectory(string parent, string baseName)
    {
        var candidate = Path.Combine(parent, baseName);
        for (var suffix = 2; Directory.Exists(candidate) || File.Exists(candidate); suffix++)
        {
            candidate = Path.Combine(parent, $"{baseName} ({suffix})");
        }

        return candidate;
    }

    private static string? TryDeleteStagingDirectory(string? stagingDirectory)
    {
        if (string.IsNullOrWhiteSpace(stagingDirectory) || !Directory.Exists(stagingDirectory))
        {
            return null;
        }

        try
        {
            Directory.Delete(stagingDirectory, recursive: true);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return stagingDirectory;
        }
    }

    private void ReplacePackage(InstalledPackage original, InstalledPackage updated)
    {
        var index = Packages.IndexOf(original);
        if (index < 0)
        {
            return;
        }

        Packages[index] = updated;
        PackagesView.Refresh();
        if (updated.IsSystem == _showSystemApps)
        {
            PackagesList.SelectedItem = updated;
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
        if (_isLoadingPackages) return;
        if (DevicesList.SelectedItem is not AndroidDevice device)
        {
            SetLiveText(PackagesStatusText, "No device selected. Check one authorised device on the Devices tab first.");
            SetLiveText(FooterStatusText, "Installed apps were not loaded because no device is checked.");
            return;
        }
        if (_isRefreshing)
        {
            SetLiveText(PackagesStatusText, "Wait for the device scan to finish before loading installed apps.");
            return;
        }
        if (!device.IsAuthorised)
        {
            SetLiveText(PackagesStatusText, $"The checked device is {device.State}. Authorise it with USB debugging before loading apps.");
            SetLiveText(FooterStatusText, "Installed apps were not loaded because the checked device is not authorised.");
            return;
        }

        _isLoadingPackages = true;
        _packageInventorySerial = null;
        _packageInventoryUserId = null;
        PackageDetailsStatusText.Text = "Load an app inventory and check an app to read version details.";
        ClearPackageInventory();
        PackageSearchBox.Clear();
        SetLiveText(PackagesStatusText, $"Reading installed apps and per-user package state from {device.DisplayModel}…");
        SetLiveText(FooterStatusText, "Running read-only, device-pinned Package Manager queries for the active Android user.");

        try
        {
            var userResult = await _adb.RunCurrentUserIdAsync(device.Serial);
            if (!userResult.Success || !AndroidCurrentUserParser.TryParse(userResult.StandardOutput, out var androidUserId))
                throw new InvalidOperationException("Android did not return one unambiguous active-user ID.");

            var userApps = await _adb.RunPackagesForUserAsync(device.Serial, false, androidUserId);
            var systemApps = await _adb.RunPackagesForUserAsync(device.Serial, true, androidUserId);
            var disabledUserApps = await _adb.RunPackagesForUserAsync(device.Serial, false, androidUserId, includeUninstalled: false, onlyDisabled: true);
            var knownSystemApps = await _adb.RunPackagesForUserAsync(device.Serial, true, androidUserId, includeUninstalled: true, onlyDisabled: false);
            var disabledSystemApps = await _adb.RunPackagesForUserAsync(device.Serial, true, androidUserId, includeUninstalled: false, onlyDisabled: true);
            foreach (var result in new[] { userApps, systemApps, disabledUserApps, knownSystemApps, disabledSystemApps })
            {
                if (!result.Success)
                    throw new InvalidOperationException(string.IsNullOrWhiteSpace(result.StandardError)
                        ? "Android could not return a complete per-user package inventory."
                        : result.StandardError.Trim());
            }

            var installedSystemNames = AdbPackagesParser.Parse(systemApps.StandardOutput, true)
                .Select(package => package.PackageName).ToHashSet(StringComparer.Ordinal);
            var disabledUserNames = AdbPackagesParser.Parse(disabledUserApps.StandardOutput, false)
                .Select(package => package.PackageName).ToHashSet(StringComparer.Ordinal);
            var disabledSystemNames = AdbPackagesParser.Parse(disabledSystemApps.StandardOutput, true)
                .Select(package => package.PackageName).ToHashSet(StringComparer.Ordinal);
            var userPackages = AdbPackagesParser.Parse(userApps.StandardOutput, false)
                .Select(package => package with { IsDisabledForUser = disabledUserNames.Contains(package.PackageName) });
            var systemPackages = AdbPackagesParser.Parse(knownSystemApps.StandardOutput, true)
                .Select(package => package with
                {
                    IsInstalledForUser = installedSystemNames.Contains(package.PackageName),
                    IsDisabledForUser = disabledSystemNames.Contains(package.PackageName)
                });
            var found = userPackages
                .Concat(systemPackages)
                .GroupBy(package => package.PackageName, StringComparer.Ordinal)
                .Select(group => group.First())
                .OrderBy(package => package.PackageName, StringComparer.OrdinalIgnoreCase)
                .ToArray();

            foreach (var package in found) Packages.Add(package);
            _packageInventorySerial = device.Serial;
            _packageInventoryUserId = androidUserId;
            var userCount = found.Count(package => !package.IsSystem);
            var systemCount = found.Length - userCount;
            var notInstalled = found.Count(package => package.IsSystem && !package.IsInstalledForUser);
            var disabled = found.Count(package => package.IsSystem && package.IsDisabledForUser);
            UpdatePackageSearchSummary();
            SetLiveText(PackagesStatusText,
                $"Loaded {found.Length} package entries for Android user {androidUserId}: {userCount} user apps and {systemCount} system packages. {disabled} system packages are disabled and {notInstalled} are not installed for this user.");
            SetLiveText(FooterStatusText,
                $"Package inventory is tied to {device.Serial}, Android user {androidUserId}. System restore entries come from Package Manager's known system-package list; restore is not guaranteed.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            _packageInventorySerial = null;
            _packageInventoryUserId = null;
            ClearPackageInventory();
            SetLiveText(PackagesStatusText, $"Could not load installed apps: {ex.Message}");
            SetLiveText(FooterStatusText, "Package scan failed. No changes were made to the Android device.");
        }
        finally { _isLoadingPackages = false; }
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
            SetLiveText(PackageDetailsStatusText, "No app selected. Select a row in the installed-app list first.");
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
                VersionCode = details.VersionCode ?? package.VersionCode,
                IsChecked = package.IsChecked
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
        if (_isLoadingPackagePermissions || _isChangingPackagePermission)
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
        PackagePermissionsList.SelectedItem = null;
        _permissionsPackageName = null;
        SetLiveText(PackagePermissionsStatusText, $"Reading permission state and protection metadata for {package.DisplayLabel} from device {_packageInventorySerial}…");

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

            var details = AdbPackageDetailsParser.Parse(result.StandardOutput);
            var catalogueResult = await _adb.RunPermissionCatalogAsync(_packageInventorySerial);
            var definitions = catalogueResult.Success
                ? AndroidPermissionCatalogParser.Parse(catalogueResult.StandardOutput)
                : new Dictionary<string, AndroidPermissionDefinition>(StringComparer.Ordinal);

            var found = AdbPackagePermissionsParser.Parse(
                result.StandardOutput,
                definitions,
                details.TargetSdkVersion);

            foreach (var permission in found)
            {
                PackagePermissions.Add(permission);
            }

            _permissionsPackageName = package.PackageName;

            var granted = found.Count(permission => permission.IsGranted == true);
            var notGranted = found.Count(permission => permission.IsGranted == false);
            var noGrantRecord = found.Count(permission => permission.IsGranted is null);
            var eligible = found.Count(permission => permission.CanChangeRuntimePermission);
            var catalogueNote = !catalogueResult.Success || definitions.Count == 0
                ? " Android did not provide usable protection-level metadata; permission changes are unavailable."
                : " Protection levels came from this device's own permission catalogue.";
            var targetSdkNote = details.TargetSdkVersion is int targetSdk
                ? $" App target SDK: {targetSdk}."
                : " App target SDK was not reported; permission changes are unavailable.";

            SetLiveText(
                PackagePermissionsStatusText,
                $"Read {found.Count} permission entries for {package.DisplayLabel} ({package.PackageName}) from device {_packageInventorySerial}. Granted: {granted}. Not granted: {notGranted}. No grant entry reported: {noGrantRecord}. Eligible for an individual change: {eligible}.{targetSdkNote}{catalogueNote} Only exact dangerous runtime permissions that pass the app, user and policy checks can be changed. AppOps or special app access may still restrict actual feature access.");
            SetLiveText(
                FooterStatusText,
                $"Permission inspection for {package.PackageName} completed. No permissions were changed.");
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

    private async Task OpenSelectedSpecialAccessSettingsAsync()
    {
        if (_isLoadingPackagePermissions || _isChangingPackagePermission)
        {
            SetLiveText(PackagePermissionsStatusText, "Wait for the current permission operation to finish.");
            return;
        }

        var package = GetSelectedPackage();
        if (package is null)
        {
            SetLiveText(PackagePermissionsStatusText, "No app selected. Select an app in Installed apps first.");
            return;
        }

        if (PackagePermissionsList.SelectedItem is not InstalledPackagePermission permission)
        {
            SetLiveText(PackagePermissionsStatusText, "No permission selected. Select one permission in the Permissions Explorer list first.");
            return;
        }

        if (!string.Equals(_permissionsPackageName, package.PackageName, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(_packageInventorySerial))
        {
            SetLiveText(PackagePermissionsStatusText, "The permission report does not match the selected app. Read permissions again before opening Settings.");
            return;
        }

        if (DevicesList.SelectedItem is not AndroidDevice device
            || !device.IsAuthorised
            || !string.Equals(device.Serial, _packageInventorySerial, StringComparison.Ordinal))
        {
            SetLiveText(PackagePermissionsStatusText, "The original authorised device is no longer selected. Select it again and reload the app inventory before opening Settings.");
            return;
        }

        var route = permission.SpecialAccessSettingsRoute;
        if (route is null)
        {
            SetLiveText(
                PackagePermissionsStatusText,
                $"No Settings route is mapped for {permission.PermissionName}. No command was sent and no permission was changed.");
            return;
        }

        SetLiveText(
            PackagePermissionsStatusText,
            $"Opening {route.DisplayName} on {device.DisplayModel} for {package.DisplayLabel}…");

        try
        {
            var result = await _adb.RunOpenSpecialAccessSettingsAsync(
                device.Serial,
                package.PackageName,
                permission.PermissionName);

            var commandOutput = $"{result.StandardOutput}\n{result.StandardError}";
            var reportsLaunchError =
                commandOutput.Contains("Error:", StringComparison.OrdinalIgnoreCase)
                || commandOutput.Contains("Exception", StringComparison.OrdinalIgnoreCase)
                || commandOutput.Contains("does not exist", StringComparison.OrdinalIgnoreCase)
                || commandOutput.Contains("unable to resolve", StringComparison.OrdinalIgnoreCase);

            if (!result.Success || reportsLaunchError)
            {
                var detail = string.IsNullOrWhiteSpace(result.StandardError)
                    ? result.StandardOutput.Trim()
                    : result.StandardError.Trim();
                SetLiveText(
                    PackagePermissionsStatusText,
                    $"Android could not open {route.DisplayName}. {detail} No permission was changed. This Settings route may not exist on this Android version or device.");
                SetLiveText(FooterStatusText, "Special-access Settings did not open. No permission was changed.");
                return;
            }

            SetLiveText(
                PackagePermissionsStatusText,
                $"Opened {route.DisplayName} for {package.DisplayLabel} ({package.PackageName}). {route.Guidance} DroidManager only opened Settings; it did not change the permission. Return here and read permissions again after making any change on the phone.");
            SetLiveText(
                FooterStatusText,
                $"Opened Android special-access Settings for {package.PackageName} on {device.Serial}. No permission was changed by DroidManager.");
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            SetLiveText(
                PackagePermissionsStatusText,
                $"Could not open Android special-access Settings: {ex.Message}. No permission was changed.");
            SetLiveText(FooterStatusText, "Special-access Settings did not open. No permission was changed.");
        }
    }

    private async Task ChangeSelectedRuntimePermissionAsync()
    {
        if (_isChangingPackagePermission || _isLoadingPackagePermissions)
        {
            SetLiveText(PackagePermissionsStatusText, "Wait for the current permission operation to finish.");
            return;
        }

        var package = GetSelectedPackage();
        if (package is null)
        {
            SetLiveText(PackagePermissionsStatusText, "No app selected. Select an app in Installed apps first.");
            return;
        }

        if (PackagePermissionsList.SelectedItem is not InstalledPackagePermission selectedPermission)
        {
            SetLiveText(PackagePermissionsStatusText, "No permission selected. Select one permission in the Permissions Explorer list first.");
            return;
        }

        if (!string.Equals(_permissionsPackageName, package.PackageName, StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(_packageInventorySerial))
        {
            SetLiveText(PackagePermissionsStatusText, "The permission report does not match the selected app. Read permissions again before making a change.");
            return;
        }

        if (DevicesList.SelectedItem is not AndroidDevice device
            || !device.IsAuthorised
            || !string.Equals(device.Serial, _packageInventorySerial, StringComparison.Ordinal))
        {
            SetLiveText(PackagePermissionsStatusText, "The original authorised device is no longer selected. Select it again and reload the app inventory before changing a permission.");
            return;
        }

        if (!selectedPermission.CanChangeRuntimePermission)
        {
            SetLiveText(PackagePermissionsStatusText, $"No change was made. {selectedPermission.ChangeReadinessDisplay}. Only eligible dangerous runtime permissions can be changed.");
            return;
        }

        _isChangingPackagePermission = true;
        var commandWasSent = false;

        try
        {
            SetLiveText(
                PackagePermissionsStatusText,
                $"Checking the current permission state again for {selectedPermission.PermissionName} on {device.DisplayModel}…");

            // Re-read both sources immediately before confirmation. This prevents a stale
            // list item, changed app target SDK, or changed permission grant from driving an action.
            var beforeDump = await _adb.RunPackagePermissionsAsync(device.Serial, package.PackageName);
            if (!beforeDump.Success)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(beforeDump.StandardError)
                        ? "Android could not refresh this app's permission state."
                        : beforeDump.StandardError);
            }

            var beforeCatalogue = await _adb.RunPermissionCatalogAsync(device.Serial);
            if (!beforeCatalogue.Success)
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(beforeCatalogue.StandardError)
                        ? "Android did not provide protection-level metadata. No permission change was attempted."
                        : beforeCatalogue.StandardError);
            }

            var beforeDefinitions = AndroidPermissionCatalogParser.Parse(beforeCatalogue.StandardOutput);
            if (beforeDefinitions.Count == 0)
            {
                throw new InvalidOperationException("Android returned no permission protection metadata. No permission change was attempted.");
            }

            var beforeDetails = AdbPackageDetailsParser.Parse(beforeDump.StandardOutput);
            var beforePermissions = AdbPackagePermissionsParser.Parse(
                beforeDump.StandardOutput,
                beforeDefinitions,
                beforeDetails.TargetSdkVersion);

            var selectedPackageAfterChecks = GetSelectedPackage();
            var selectedRowAfterChecks = PackagePermissionsList.SelectedItem as InstalledPackagePermission;
            if (!string.Equals(selectedPackageAfterChecks?.PackageName, package.PackageName, StringComparison.Ordinal)
                || !string.Equals(selectedRowAfterChecks?.PermissionName, selectedPermission.PermissionName, StringComparison.Ordinal)
                || selectedRowAfterChecks?.AndroidUserId != selectedPermission.AndroidUserId
                || !string.Equals(selectedRowAfterChecks?.GrantCategory, selectedPermission.GrantCategory, StringComparison.Ordinal))
            {
                SetLiveText(
                    PackagePermissionsStatusText,
                    "The selected app or permission item changed while Android was being checked. No change was sent. Select the intended row and try again.");
                return;
            }

            var currentPermission = beforePermissions.FirstOrDefault(permission =>
                permission.PermissionName == selectedPermission.PermissionName
                && permission.GrantCategory == "Runtime"
                && permission.AndroidUserId == selectedPermission.AndroidUserId);

            if (currentPermission is null)
            {
                SetLiveText(PackagePermissionsStatusText, "Android no longer reports this runtime permission for the selected user. Refresh the permission report; no change was sent.");
                return;
            }

            if (!currentPermission.CanChangeRuntimePermission)
            {
                RefreshPermissionRows(package.PackageName, beforePermissions, currentPermission.PermissionName, currentPermission.AndroidUserId);
                SetLiveText(PackagePermissionsStatusText, $"No change was made. Android's latest information says: {currentPermission.ChangeReadinessDisplay}.");
                return;
            }

            if (currentPermission.IsGranted != selectedPermission.IsGranted)
            {
                RefreshPermissionRows(package.PackageName, beforePermissions, currentPermission.PermissionName, currentPermission.AndroidUserId);
                SetLiveText(PackagePermissionsStatusText, "The permission state changed since the report was read. The list has been refreshed; review the new state before trying again. No change was sent.");
                return;
            }

            var grant = currentPermission.IsGranted == false;
            var action = grant ? "GRANT" : "REVOKE";
            var message =
                $"Permission change confirmation\n\n" +
                $"Action: {action}\n" +
                $"Device: {device.DisplayModel}\n" +
                $"Device serial: {device.Serial}\n" +
                $"App: {package.DisplayLabel}\n" +
                $"Package: {package.PackageName}\n" +
                $"Permission: {currentPermission.PermissionName}\n" +
                $"Protection level: {currentPermission.ProtectionLevelDisplay}\n" +
                $"Android user: {currentPermission.AndroidUserDisplay}\n" +
                $"Current state: {currentPermission.GrantStateDisplay}\n" +
                $"Meaning: {currentPermission.PermissionLabel ?? currentPermission.PermissionName}\n" +
                $"Description: {currentPermission.PermissionDescription ?? "Android did not provide a description."}\n\n" +
                "Granting may let this app access the protected data or feature for this Android user. " +
                "Revoking may cause part of the app to stop working. " +
                "This changes only this one runtime permission for this one user. " +
                "Android AppOps or special app access may still restrict the feature after a grant. " +
                "No other permissions will be changed.\n\nContinue?";

            var confirmation = MessageBox.Show(
                this,
                message,
                "Confirm Android permission change",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (confirmation != MessageBoxResult.Yes)
            {
                SetLiveText(PackagePermissionsStatusText, "Permission change cancelled. The phone was not changed.");
                return;
            }

            SetLiveText(
                PackagePermissionsStatusText,
                $"{action} request sent for {currentPermission.PermissionName}, Android user {currentPermission.AndroidUserId}. Verifying Android's reported state…");

            commandWasSent = true;
            var changeResult = await _adb.RunRuntimePermissionChangeAsync(
                device.Serial,
                package.PackageName,
                currentPermission.PermissionName,
                currentPermission.AndroidUserId!.Value,
                grant);

            var afterDump = await _adb.RunPackagePermissionsAsync(device.Serial, package.PackageName);
            if (!afterDump.Success)
            {
                throw new InvalidOperationException(
                    "The permission command was sent, but Android's state could not be re-read. Do not retry blindly; refresh the report and check the phone first. " +
                    afterDump.StandardError);
            }

            var afterDetails = AdbPackageDetailsParser.Parse(afterDump.StandardOutput);
            var verifiedPermissions = AdbPackagePermissionsParser.Parse(
                afterDump.StandardOutput,
                beforeDefinitions,
                afterDetails.TargetSdkVersion);
            var verifiedPermission = verifiedPermissions.FirstOrDefault(permission =>
                permission.PermissionName == currentPermission.PermissionName
                && permission.GrantCategory == "Runtime"
                && permission.AndroidUserId == currentPermission.AndroidUserId);

            if (verifiedPermission is null)
            {
                throw new InvalidOperationException(
                    "The permission command was sent, but Android did not return a matching permission item during verification. Refresh before retrying.");
            }

            RefreshPermissionRows(
                package.PackageName,
                verifiedPermissions,
                verifiedPermission.PermissionName,
                verifiedPermission.AndroidUserId);

            if (changeResult.Success && verifiedPermission.IsGranted == grant)
            {
                var resultText = grant ? "granted" : "revoked";
                SetLiveText(
                    PackagePermissionsStatusText,
                    $"Verified: Android Package Manager now reports {verifiedPermission.PermissionName} as {resultText} for {verifiedPermission.AndroidUserDisplay}. AppOps or special app access may still prevent the app from using the protected feature.");
                SetLiveText(
                    FooterStatusText,
                    $"Verified one permission change for {package.PackageName} on {device.Serial}. No other permission was changed.");
            }
            else if (verifiedPermission.IsGranted == grant)
            {
                SetLiveText(
                    PackagePermissionsStatusText,
                    $"Android now reports the requested state for {verifiedPermission.PermissionName}, but ADB reported an error: {changeResult.StandardError}. The state was re-read successfully; check the device before another action.");
            }
            else
            {
                SetLiveText(
                    PackagePermissionsStatusText,
                    $"Android did not confirm the requested state. Current state: {verifiedPermission.GrantStateDisplay}. ADB result: {changeResult.StandardError}. No further action was taken.");
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or IOException or System.ComponentModel.Win32Exception)
        {
            var recovery = commandWasSent
                ? " The command may have reached Android, but its final state was not verified. Refresh the report before attempting anything else."
                : " No permission change was sent.";
            SetLiveText(PackagePermissionsStatusText, $"Permission change could not be completed: {ex.Message}.{recovery}");
            SetLiveText(FooterStatusText, "Permission operation did not complete cleanly. Check the current phone state before retrying.");
        }
        finally
        {
            _isChangingPackagePermission = false;
        }
    }

    private void RefreshPermissionRows(
        string packageName,
        IReadOnlyList<InstalledPackagePermission> permissions,
        string selectedPermissionName,
        int? selectedUserId)
    {
        PackagePermissions.Clear();
        foreach (var permission in permissions)
        {
            PackagePermissions.Add(permission);
        }

        _permissionsPackageName = packageName;
        PackagePermissionsList.SelectedItem = PackagePermissions.FirstOrDefault(permission =>
            permission.PermissionName == selectedPermissionName
            && permission.AndroidUserId == selectedUserId
            && permission.GrantCategory == "Runtime");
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
