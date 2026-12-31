using System.Windows;
using System.Windows.Threading;

namespace SubtitleCompare.App;

public partial class App : System.Windows.Application
{
    public App()
    {
        // Update helper switches run before any UI exists, then exit.
        var args = Environment.GetCommandLineArgs().Skip(1).ToArray();
        if (UpdateChecker.TryRunHelper(args))
            Environment.Exit(0);
        UpdateChecker.BeginHelperCleanup(args);

        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        Theme.Initialize();
        FocusCues.Install();
        base.OnStartup(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Theme.Shutdown();
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            e.Exception.Message,
            "Subtitle Compare",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
