using System.Diagnostics;
using System.Windows;
using DroidManager.Core;

namespace DroidManager.App;

public partial class UpdateAvailableWindow : Window
{
    private readonly GitHubRelease _release;
    private readonly GitHubReleaseAsset? _packageAsset;

    public UpdateAvailableWindow(
        string currentVersion,
        GitHubRelease release,
        GitHubReleaseAsset? packageAsset)
    {
        InitializeComponent();

        _release = release;
        _packageAsset = packageAsset;

        CurrentVersionText.Text = $"Installed version: {currentVersion}";
        LatestVersionText.Text = $"Latest published version: {release.Name} ({release.TagName})";
        ReleaseNotesText.Text = string.IsNullOrWhiteSpace(release.Body)
            ? "No release notes were provided."
            : release.Body;

        if (_packageAsset is null)
        {
            PackageStatusText.Text =
                "No compatible x64 or ARM64 Windows package was attached to this release. Open the release page to inspect its files.";
            DownloadButton.Visibility = Visibility.Collapsed;
        }
        else
        {
            PackageStatusText.Text = $"Compatible Windows download: {_packageAsset.Name}";
            DownloadButton.Content = $"Download {_packageAsset.Name}";
        }
    }

    private void DownloadButton_Click(object sender, RoutedEventArgs e)
    {
        if (_packageAsset is null)
        {
            return;
        }

        OpenGitHubPage(_packageAsset.DownloadUrl);
    }

    private void OpenReleasePageButton_Click(object sender, RoutedEventArgs e)
    {
        OpenGitHubPage(_release.HtmlUrl);
    }

    private void OpenGitHubPage(Uri address)
    {
        try
        {
            Process.Start(new ProcessStartInfo(address.AbsoluteUri)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Could not open the GitHub page. {ex.Message}",
                "Open GitHub",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
