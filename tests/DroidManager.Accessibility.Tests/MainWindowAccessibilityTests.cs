using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Xunit;

namespace DroidManager.Accessibility.Tests;

public sealed class MainWindowAccessibilityTests
{
    [Fact]
    public void MainWindow_ExposesAccessibleNamesKeyboardFocusAndLiveStatus()
    {
        using var app = LaunchDroidManager();
        var window = WaitForMainWindow(app);

        Assert.Equal("DroidManager main window", window.Current.Name);
        Assert.Equal(ControlType.Window, window.Current.ControlType);

        var refresh = FindByName(window, "Refresh connected Android devices");
        Assert.Equal(ControlType.Button, refresh.Current.ControlType);
        Assert.True(refresh.Current.IsEnabled, "Refresh must remain enabled during an asynchronous scan so keyboard focus is not lost.");
        Assert.True(refresh.Current.IsKeyboardFocusable, $"The refresh button must be keyboard focusable. IsEnabled={refresh.Current.IsEnabled}; IsOffscreen={refresh.Current.IsOffscreen}; HasKeyboardFocus={refresh.Current.HasKeyboardFocus}.");
        Assert.Equal("RefreshDevicesButton", refresh.Current.AutomationId);
        Assert.False(string.IsNullOrWhiteSpace(refresh.Current.HelpText));

        var updateButton = FindByName(window, "Check for updates from GitHub Releases");
        Assert.Equal(ControlType.Button, updateButton.Current.ControlType);
        Assert.True(updateButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(updateButton.Current.HelpText));

        var settingsButton = FindByName(window, "Open DroidManager settings");
        Assert.Equal(ControlType.Button, settingsButton.Current.ControlType);
        Assert.True(settingsButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(settingsButton.Current.HelpText));
        AssertSettingsWindowIsAccessible(settingsButton);

        // Closing the modal Settings window can invalidate the earlier UIA root;
        // reacquire the main window before inspecting subsequent controls.
        window = WaitForMainWindow(app);
        var aboutButton = FindByAutomationId(window, "AboutButton");
        Assert.Equal("Open About DroidManager", aboutButton.Current.Name);
        Assert.Equal(ControlType.Button, aboutButton.Current.ControlType);
        Assert.True(aboutButton.Current.IsKeyboardFocusable);

        var sections = FindByName(window, "DroidManager sections");
        Assert.Equal(ControlType.Tab, sections.Current.ControlType);
        Assert.True(sections.Current.IsKeyboardFocusable);
        Assert.Contains("Ctrl+Tab", sections.Current.HelpText, StringComparison.Ordinal);
        Assert.Contains("Ctrl+Shift+Tab", sections.Current.HelpText, StringComparison.Ordinal);

        var expectedTabs = new[]
        {
            "Devices",
            "Installed apps",
            "Permissions Explorer",
            "APK backup",
            "Restore, planned",
            "Debloat, planned",
            "History, planned"
        };

        foreach (var tabName in expectedTabs)
        {
            var tab = FindByName(sections, tabName);
            Assert.Equal(ControlType.TabItem, tab.Current.ControlType);
            Assert.True(tab.Current.IsKeyboardFocusable);
        }

        var deviceList = FindByName(window, "Connected Android device list");
        Assert.Equal(ControlType.List, deviceList.Current.ControlType);
        Assert.False(string.IsNullOrWhiteSpace(deviceList.Current.HelpText));
        Assert.Contains("Up and Down arrows", deviceList.Current.HelpText, StringComparison.Ordinal);
        Assert.Contains("one device at a time", deviceList.Current.HelpText, StringComparison.Ordinal);
        Assert.Contains("checkbox", deviceList.Current.HelpText, StringComparison.OrdinalIgnoreCase);

        var installedAppsTab = FindByName(sections, "Installed apps");
        ((SelectionItemPattern)installedAppsTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();

        var loadAppsButton = FindByName(window, "Load installed apps for the selected Android device");
        Assert.Equal(ControlType.Button, loadAppsButton.Current.ControlType);
        Assert.True(loadAppsButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(loadAppsButton.Current.HelpText));

        var uninstallButton = FindByName(window, "Uninstall one checked app for the current Android user");
        Assert.Equal(ControlType.Button, uninstallButton.Current.ControlType);
        Assert.True(uninstallButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(uninstallButton.Current.HelpText));
        Assert.Contains("exactly one app", uninstallButton.Current.HelpText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Advanced Mode", uninstallButton.Current.HelpText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("data", uninstallButton.Current.HelpText, StringComparison.OrdinalIgnoreCase);
        ((InvokePattern)uninstallButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "InstalledAppsStatus", "No app selected"),
            "The uninstall action must explain how to select a user-installed app when none is selected.");

        var loadDetailsButton = FindByName(window, "Read details for the selected Android app");
        Assert.Equal(ControlType.Button, loadDetailsButton.Current.ControlType);
        Assert.True(loadDetailsButton.Current.IsKeyboardFocusable);
        Assert.True(loadDetailsButton.Current.IsEnabled, "Keep the details action keyboard reachable; it explains when no app is selected.");
        ((InvokePattern)loadDetailsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "PackageDetailsStatus", "No app selected"),
            "The details action must explain that an app row needs to be selected.");
        Assert.False(string.IsNullOrWhiteSpace(loadDetailsButton.Current.HelpText));

        var packageDetailsStatus = FindByAutomationId(window, "PackageDetailsStatus");
        Assert.False(string.IsNullOrWhiteSpace(packageDetailsStatus.Current.Name));

        var searchBox = FindByName(window, "Search installed Android apps");
        Assert.Equal(ControlType.Edit, searchBox.Current.ControlType);
        Assert.True(searchBox.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(searchBox.Current.HelpText));
        Assert.Equal("PackageSearchBox", searchBox.Current.AutomationId);

        var userAppsFilter = FindByName(window, "Show user apps");
        Assert.Equal(ControlType.RadioButton, userAppsFilter.Current.ControlType);
        Assert.True(userAppsFilter.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(userAppsFilter.Current.HelpText));

        var systemAppsFilter = FindByName(window, "Show system apps");
        Assert.Equal(ControlType.RadioButton, systemAppsFilter.Current.ControlType);
        Assert.True(systemAppsFilter.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(systemAppsFilter.Current.HelpText));

        var packagesList = FindByName(window, "Installed Android app list");
        Assert.Equal(ControlType.List, packagesList.Current.ControlType);
        Assert.False(string.IsNullOrWhiteSpace(packagesList.Current.HelpText));
        Assert.Contains("Up and Down arrows", packagesList.Current.HelpText, StringComparison.Ordinal);
        Assert.Contains("friendly name", packagesList.Current.HelpText, StringComparison.Ordinal);
        Assert.Contains("checkbox", packagesList.Current.HelpText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Space", packagesList.Current.HelpText, StringComparison.Ordinal);

        var disableSystemButton = FindByName(window, "Disable checked Android system apps");
        Assert.Equal(ControlType.Button, disableSystemButton.Current.ControlType);
        Assert.True(disableSystemButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(disableSystemButton.Current.HelpText));
        ((InvokePattern)disableSystemButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(WaitForText(window, "InstalledAppsStatus", "No app selected"));

        var enableSystemButton = FindByName(window, "Enable checked Android system apps");
        Assert.Equal(ControlType.Button, enableSystemButton.Current.ControlType);
        Assert.True(enableSystemButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(enableSystemButton.Current.HelpText));
        ((InvokePattern)enableSystemButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(WaitForText(window, "InstalledAppsStatus", "No app selected"));

        var uninstallBulkButton = FindByName(window, "Uninstall all checked Android apps for this user");
        Assert.Equal(ControlType.Button, uninstallBulkButton.Current.ControlType);
        Assert.True(uninstallBulkButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(uninstallBulkButton.Current.HelpText));
        ((InvokePattern)uninstallBulkButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(WaitForText(window, "InstalledAppsStatus", "No app selected"));

        var restoreSystemButton = FindByName(window, "Restore checked Android system apps from the device system image");
        Assert.Equal(ControlType.Button, restoreSystemButton.Current.ControlType);
        Assert.True(restoreSystemButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(restoreSystemButton.Current.HelpText));
        ((InvokePattern)restoreSystemButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(WaitForText(window, "InstalledAppsStatus", "No app selected"));

        ActivateRadioButton(systemAppsFilter);
        Assert.True(
            WaitForText(window, "InstalledAppsStatus", "system apps"),
            "Activating System apps must switch the single installed-app list and announce the category.");
        ActivateRadioButton(userAppsFilter);
        Assert.True(
            WaitForText(window, "InstalledAppsStatus", "user apps"),
            "Activating User apps must switch the same installed-app list back and announce the category.");

        packagesList.SetFocus();
        SendControlTab();
        var permissionsSectionForShortcut = FindByName(sections, "Permissions Explorer");
        Assert.True(WaitForSelection(permissionsSectionForShortcut, selected: true),
            "Ctrl+Tab must leave the installed-app list and move to the next main section.");
        SendControlTab(reverse: true);
        Assert.True(WaitForSelection(installedAppsTab, selected: true),
            "Ctrl+Shift+Tab must return to Installed apps from inside the installed-app list.");

        var permissionsTab = FindByName(sections, "Permissions Explorer");
        Assert.Equal(ControlType.TabItem, permissionsTab.Current.ControlType);
        Assert.True(permissionsTab.Current.IsKeyboardFocusable);
        ((SelectionItemPattern)permissionsTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();

        var loadPermissionsButton = FindByName(window, "Read permissions for the selected Android app");
        Assert.Equal(ControlType.Button, loadPermissionsButton.Current.ControlType);
        Assert.True(loadPermissionsButton.Current.IsEnabled, "The permissions action must remain reachable when no app is selected.");
        Assert.True(loadPermissionsButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(loadPermissionsButton.Current.HelpText));
        ((InvokePattern)loadPermissionsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "PackagePermissionsStatus", "No app selected"),
            "The permissions action must explain how to select an app when none is selected.");

        var permissionsList = FindByName(window, "Permissions for the selected Android app");
        Assert.Equal(ControlType.List, permissionsList.Current.ControlType);
        Assert.False(string.IsNullOrWhiteSpace(permissionsList.Current.HelpText));
        Assert.Contains("One permission per list item", permissionsList.Current.HelpText, StringComparison.Ordinal);
        Assert.Contains("Up and Down arrows", permissionsList.Current.HelpText, StringComparison.Ordinal);

        var openSettingsButton = FindByName(window, "Open Android special-access Settings for the selected permission");
        Assert.Equal(ControlType.Button, openSettingsButton.Current.ControlType);
        Assert.True(openSettingsButton.Current.IsEnabled, "The Settings route action must remain keyboard reachable when no app is selected.");
        Assert.True(openSettingsButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(openSettingsButton.Current.HelpText));
        ((InvokePattern)openSettingsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "PackagePermissionsStatus", "No app selected"),
            "The Settings route action must explain that an app must be selected first.");


        var apkBackupTab = FindByName(sections, "APK backup");
        Assert.Equal(ControlType.TabItem, apkBackupTab.Current.ControlType);
        Assert.True(apkBackupTab.Current.IsKeyboardFocusable);
        ((SelectionItemPattern)apkBackupTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();

        var inspectApkSetButton = FindByName(window, "Inspect APK set for the selected Android app");
        Assert.Equal(ControlType.Button, inspectApkSetButton.Current.ControlType);
        Assert.True(inspectApkSetButton.Current.IsEnabled, "The APK inspection action must remain keyboard reachable without an app selection.");
        Assert.True(inspectApkSetButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(inspectApkSetButton.Current.HelpText));
        ((InvokePattern)inspectApkSetButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "ApkBackupStatus", "No app selected"),
            "The APK inspection action must explain that an app must be selected first.");

        var createApkBackupButton = FindByName(window, "Create an APK-only backup for the selected Android app");
        Assert.Equal(ControlType.Button, createApkBackupButton.Current.ControlType);
        Assert.True(createApkBackupButton.Current.IsEnabled, "The APK backup action must remain keyboard reachable without an app selection.");
        Assert.True(createApkBackupButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(createApkBackupButton.Current.HelpText));
        ((InvokePattern)createApkBackupButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "ApkBackupStatus", "No app selected"),
            "The APK backup action must explain that an app must be selected first.");

        var cancelApkBackupButton = FindByName(window, "Cancel the running APK backup");
        Assert.Equal(ControlType.Button, cancelApkBackupButton.Current.ControlType);
        Assert.True(cancelApkBackupButton.Current.IsEnabled);
        Assert.True(cancelApkBackupButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(cancelApkBackupButton.Current.HelpText));
        ((InvokePattern)cancelApkBackupButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "ApkBackupStatus", "No APK backup is running"),
            "The cancel action must explain that no backup is running.");

        var apkBackupList = FindByName(window, "Installed APK files for the selected Android app");
        Assert.Equal(ControlType.List, apkBackupList.Current.ControlType);
        Assert.False(string.IsNullOrWhiteSpace(apkBackupList.Current.HelpText));
        Assert.Contains("One APK file per list item", apkBackupList.Current.HelpText, StringComparison.Ordinal);
        Assert.Contains("Up and Down arrows", apkBackupList.Current.HelpText, StringComparison.Ordinal);

        ((SelectionItemPattern)permissionsTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();

        var changePermissionButton = FindByName(window, "Change the selected Android runtime permission");
        Assert.Equal(ControlType.Button, changePermissionButton.Current.ControlType);
        Assert.True(changePermissionButton.Current.IsEnabled, "The permission-change action must remain keyboard reachable when no permission row is selected.");
        Assert.True(changePermissionButton.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(changePermissionButton.Current.HelpText));
        ((InvokePattern)changePermissionButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "PackagePermissionsStatus", "No app selected"),
            "Without a selected app in this test environment, the permission-change action must explain that an app must be selected first.");

        ((SelectionItemPattern)installedAppsTab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        ((InvokePattern)loadAppsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
        Assert.True(
            WaitForText(window, "InstalledAppsStatus", "No device selected"),
            "The app inventory must explain that a device must be selected before querying packages.");

        var connectionStatus = FindByAutomationId(window, "DeviceConnectionStatus");
        var applicationStatus = FindByAutomationId(window, "ApplicationStatus");
        Assert.Contains(
            "Installed apps were not loaded because no device is checked.",
            applicationStatus.Current.Name,
            StringComparison.OrdinalIgnoreCase);

        var remainingGrids = window.FindAll(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.DataGrid));
        Assert.Empty(remainingGrids.Cast<AutomationElement>());

        AssertLiveRegionAnnouncesRefresh(refresh, connectionStatus);
        AssertAboutWindowIsAccessible(aboutButton);
    }


    private const byte VkControl = 0x11;
    private const byte VkShift = 0x10;
    private const byte VkTab = 0x09;
    private const byte VkSpace = 0x20;
    private const uint KeyUp = 0x0002;

    [DllImport("user32.dll")]
    private static extern void keybd_event(byte virtualKey, byte scanCode, uint flags, UIntPtr extraInfo);

    private static void SendControlTab(bool reverse = false)
    {
        keybd_event(VkControl, 0, 0, UIntPtr.Zero);
        if (reverse)
        {
            keybd_event(VkShift, 0, 0, UIntPtr.Zero);
        }

        keybd_event(VkTab, 0, 0, UIntPtr.Zero);
        keybd_event(VkTab, 0, KeyUp, UIntPtr.Zero);

        if (reverse)
        {
            keybd_event(VkShift, 0, KeyUp, UIntPtr.Zero);
        }

        keybd_event(VkControl, 0, KeyUp, UIntPtr.Zero);
    }

    private static void ActivateRadioButton(AutomationElement radioButton)
    {
        radioButton.SetFocus();
        keybd_event(VkSpace, 0, 0, UIntPtr.Zero);
        keybd_event(VkSpace, 0, KeyUp, UIntPtr.Zero);
    }

    private static bool WaitForSelection(AutomationElement element, bool selected)
    {
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(5))
        {
            try
            {
                if (element.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var pattern)
                    && ((SelectionItemPattern)pattern).Current.IsSelected == selected)
                {
                    return true;
                }
            }
            catch (ElementNotAvailableException)
            {
                // WPF can recreate tab automation peers during focus navigation.
            }

            Thread.Sleep(100);
        }

        return false;
    }

    private static bool WaitForText(AutomationElement root, string automationId, string text)
    {
        var timeout = Stopwatch.StartNew();

        while (timeout.Elapsed < TimeSpan.FromSeconds(5))
        {
            var element = root.FindFirst(
                TreeScope.Descendants,
                new PropertyCondition(AutomationElement.AutomationIdProperty, automationId));

            if (element is not null)
            {
                var accessibleText = element.Current.Name;
                if (accessibleText.Contains(text, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            Thread.Sleep(100);
        }

        return false;
    }

    private static void AssertSettingsWindowIsAccessible(AutomationElement settingsButton)
    {
        ((InvokePattern)settingsButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();

        var settingsWindow = WaitForElementByName("DroidManager settings");
        Assert.Equal(ControlType.Window, settingsWindow.Current.ControlType);

        var packageIdsCheckBox = FindByAutomationId(settingsWindow, "ShowPackageIdsCheckBox");
        Assert.Equal(ControlType.CheckBox, packageIdsCheckBox.Current.ControlType);
        Assert.Equal(
            "Show Android package IDs in the installed-app list",
            packageIdsCheckBox.Current.Name);
        Assert.True(packageIdsCheckBox.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(packageIdsCheckBox.Current.HelpText));
        Assert.Contains("friendly app names", packageIdsCheckBox.Current.HelpText, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("search", packageIdsCheckBox.Current.HelpText, StringComparison.OrdinalIgnoreCase);

        var advancedMode = FindByAutomationId(settingsWindow, "AdvancedModeCheckBox");
        Assert.Equal(ControlType.CheckBox, advancedMode.Current.ControlType);
        Assert.Equal("Enable Advanced Mode for Android system packages", advancedMode.Current.Name);
        Assert.True(advancedMode.Current.IsKeyboardFocusable);
        Assert.False(string.IsNullOrWhiteSpace(advancedMode.Current.HelpText));
        Assert.Contains("system-package action", advancedMode.Current.HelpText, StringComparison.OrdinalIgnoreCase);

        var toggle = (TogglePattern)packageIdsCheckBox.GetCurrentPattern(TogglePattern.Pattern);
        var initialState = toggle.Current.ToggleState;
        packageIdsCheckBox.SetFocus();
        Assert.True(packageIdsCheckBox.Current.HasKeyboardFocus || packageIdsCheckBox.Current.IsKeyboardFocusable);
        toggle.Toggle();
        Assert.NotEqual(initialState, toggle.Current.ToggleState);

        var cancelButton = FindByName(settingsWindow, "Cancel settings changes");
        Assert.Equal(ControlType.Button, cancelButton.Current.ControlType);
        Assert.True(cancelButton.Current.IsKeyboardFocusable);
        ((InvokePattern)cancelButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    private static void AssertAboutWindowIsAccessible(AutomationElement aboutButton)
    {
        var invoke = (InvokePattern)aboutButton.GetCurrentPattern(InvokePattern.Pattern);
        invoke.Invoke();

        var aboutWindow = WaitForElementByName("About DroidManager");
        Assert.Equal(ControlType.Window, aboutWindow.Current.ControlType);
        Assert.Equal("DroidManager product name", FindByName(aboutWindow, "DroidManager product name").Current.Name);
        Assert.Equal("Developer: Majid Hussain", FindByName(aboutWindow, "Developer: Majid Hussain").Current.Name);
        Assert.Equal("Copyright © 2026 Majid Hussain", FindByName(aboutWindow, "Copyright © 2026 Majid Hussain").Current.Name);
        Assert.False(string.IsNullOrWhiteSpace(FindByName(aboutWindow, "DroidManager version").Current.Name));

        var closeButton = FindByName(aboutWindow, "Close About DroidManager window");
        Assert.True(closeButton.Current.IsKeyboardFocusable);
        ((InvokePattern)closeButton.GetCurrentPattern(InvokePattern.Pattern)).Invoke();
    }

    private static void AssertLiveRegionAnnouncesRefresh(
        AutomationElement refreshButton,
        AutomationElement liveStatus)
    {
        using var announced = new ManualResetEventSlim(false);
        AutomationEventHandler handler = (_, _) => announced.Set();

        Automation.AddAutomationEventHandler(
            AutomationElementIdentifiers.LiveRegionChangedEvent,
            liveStatus,
            TreeScope.Element,
            handler);

        try
        {
            var invoke = (InvokePattern)refreshButton.GetCurrentPattern(InvokePattern.Pattern);
            invoke.Invoke();

            Assert.True(
                announced.Wait(TimeSpan.FromSeconds(5)),
                "Refreshing devices should raise a UI Automation LiveRegionChanged event for the connection status.");
        }
        finally
        {
            Automation.RemoveAutomationEventHandler(
                AutomationElementIdentifiers.LiveRegionChangedEvent,
                liveStatus,
                handler);
        }
    }

    private static AutomationElement FindByAutomationId(AutomationElement root, string automationId)
    {
        var element = root.FindFirst(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.AutomationIdProperty, automationId));

        return element ?? throw new Xunit.Sdk.XunitException(
            $"The UI Automation tree did not contain an element with AutomationId '{automationId}'.");
    }

    private static AutomationElement FindByName(AutomationElement root, string name)
    {
        var element = root.FindFirst(
            TreeScope.Descendants,
            new PropertyCondition(AutomationElement.NameProperty, name));

        return element ?? throw new Xunit.Sdk.XunitException(
            $"The UI Automation tree did not contain an element named '{name}'.");
    }

    private static AutomationElement WaitForElementByName(string name)
    {
        var timeout = Stopwatch.StartNew();

        while (timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            var element = AutomationElement.RootElement.FindFirst(
                TreeScope.Descendants,
                new PropertyCondition(AutomationElement.NameProperty, name));

            if (element is not null)
            {
                return element;
            }

            Thread.Sleep(100);
        }

        throw new Xunit.Sdk.XunitException($"A UI Automation window named '{name}' did not appear.");
    }

    private static Process LaunchDroidManager()
    {
        var repositoryRoot = FindRepositoryRoot();
        var appPath = Path.Combine(
            repositoryRoot,
            "src",
            "DroidManager.App",
            "bin",
            "Release",
            "net10.0-windows",
            "DroidManager.exe");

        Assert.True(File.Exists(appPath), $"Build the WPF app before running accessibility tests. Expected: {appPath}");

        var process = Process.Start(new ProcessStartInfo
        {
            FileName = appPath,
            WorkingDirectory = repositoryRoot,
            UseShellExecute = false
        });

        return process ?? throw new Xunit.Sdk.XunitException("Windows did not start DroidManager.");
    }

    private static AutomationElement WaitForMainWindow(Process process)
    {
        var timeout = Stopwatch.StartNew();

        while (timeout.Elapsed < TimeSpan.FromSeconds(20))
        {
            process.Refresh();

            if (process.HasExited)
            {
                throw new Xunit.Sdk.XunitException(
                    $"DroidManager exited before its main window appeared. Exit code: {process.ExitCode}.");
            }

            if (process.MainWindowHandle != IntPtr.Zero)
            {
                return AutomationElement.FromHandle(process.MainWindowHandle);
            }

            Thread.Sleep(100);
        }

        throw new Xunit.Sdk.XunitException("DroidManager's main window did not appear within 20 seconds.");
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "DroidManager.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate DroidManager.sln from the test output directory.");
    }
}
