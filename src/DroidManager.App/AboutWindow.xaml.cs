using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;

namespace DroidManager.App;

public partial class AboutWindow : Window
{
    private const string RepositoryUrl = "https://github.com/mhussaincov92/DroidManager";

    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = $"Version: {AppVersion.Current}";
        ArchitectureText.Text = $"Windows architecture: {RuntimeInformation.ProcessArchitecture}";
    }

    private void OpenRepositoryButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(RepositoryUrl)
            {
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Could not open the GitHub repository. {ex.Message}",
                "Open GitHub repository",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void CloseAboutButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
