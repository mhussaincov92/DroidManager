using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation.Peers;
using DroidManager.App.Services;
using DroidManager.Core;

namespace DroidManager.App;

public partial class MainWindow : Window
{
    private readonly AdbCli _adb = new();
    private bool _isRefreshing;
    private bool _isCheckingForUpdates;

    public ObservableCollection<AndroidDevice> Devices { get; } = new();

    public MainWindow()
    {
        InitializeComponent();
        DataContext = this;
        Loaded += async (_, _) => await RefreshDevicesAsync();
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

    private static void SetLiveText(System.Windows.Controls.TextBlock target, string value)
    {
        target.Text = value;
        var peer = UIElementAutomationPeer.FromElement(target)
            ?? UIElementAutomationPeer.CreatePeerForElement(target);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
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
        if (_isRefreshing)
        {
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
                return;
            }

            var found = AdbDevicesParser.Parse(result.StandardOutput);
            Devices.Clear();
            foreach (var device in found)
            {
                Devices.Add(device);
            }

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
