using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Navigation;
using Microsoft.Win32;
using SubtitleCompare.App.Diagnostics;
using SubtitleCompare.Core.Diagnostics;
using SubtitleCompare.Core.Releases;
using SubtitleCompare.Core.Ui;

namespace SubtitleCompare.App;

public partial class AboutWindow : Window
{
    public bool UpdateWasInstalled { get; private set; }
    private bool _initializing = true;

    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = AboutInfo.VersionLine(AppVersion.Current);
        ProjectLink.NavigateUri = new Uri(AboutInfo.ProjectUrl);
        CreditLink.NavigateUri = new Uri(AboutInfo.CreditUrl);
        LicenseLink.NavigateUri = new Uri(AboutInfo.LicenseUrl);
        CheckUpdatesAtLaunchCheckBox.IsChecked = UpdateSettings.LoadCheckAtLaunch();
        DebugPrivacyNote.Text = DebugReport.PrivacyNote;
        _initializing = false;
    }

    private void OnSourceInitialized(object? sender, EventArgs e) => Theme.AttachCaption(this);

    private void OnCheckUpdatesAtLaunchChanged(object sender, RoutedEventArgs e)
    {
        if (_initializing)
            return;
        UpdateSettings.SaveCheckAtLaunch(CheckUpdatesAtLaunchCheckBox.IsChecked == true);
    }

    private void SetStatus(string? text)
    {
        UpdateStatus.Text = text ?? string.Empty;
        UpdateStatus.Visibility = string.IsNullOrWhiteSpace(text) ? Visibility.Collapsed : Visibility.Visible;
    }

    private void OnNavigate(object sender, RequestNavigateEventArgs e)
    {
        Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
        e.Handled = true;
    }

    private void OnSaveDebugClick(object sender, RoutedEventArgs e)
    {
        var dlg = new SaveFileDialog
        {
            FileName = $"SubtitleCompare-debug-{DateTime.Now:yyyy-MM-dd-HHmmss}.txt",
            DefaultExt = ".txt",
            Filter = "Text files (*.txt)|*.txt",
        };
        if (dlg.ShowDialog(this) != true)
            return;

        try
        {
            File.WriteAllText(dlg.FileName, DebugReport.Build());
            SetStatus("Saved.");
        }
        catch (Exception ex)
        {
            SetStatus(Anon.Text(ex.Message));
        }
    }

    private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        CheckUpdatesButton.IsEnabled = false;
        SetStatus("Checking…");
        try
        {
            var info = await Task.Run(UpdateChecker.Check).ConfigureAwait(true);
            if (info.Error is not null && !info.IsNewer)
            {
                SetStatus(info.Error);
                return;
            }

            if (!info.IsNewer)
            {
                SetStatus($"You're on the latest version ({AppVersion.Current}).");
                return;
            }

            SetStatus($"Version {info.RemoteVersion} is available.");
            CheckUpdatesButton.Content = "Update now";
            CheckUpdatesButton.Click -= OnCheckUpdatesClick;
            CheckUpdatesButton.Click += OnUpdateNowClick;
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message);
        }
        finally
        {
            CheckUpdatesButton.IsEnabled = true;
        }
    }

    private async void OnUpdateNowClick(object sender, RoutedEventArgs e)
    {
        CheckUpdatesButton.IsEnabled = false;
        SetStatus("Downloading. The app will restart when it is ready.");
        try
        {
            await Task.Run(UpdateChecker.DownloadAndRestart).ConfigureAwait(true);
            UpdateWasInstalled = true;
            Application.Current.Shutdown();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message);
            CheckUpdatesButton.IsEnabled = true;
        }
    }
}
