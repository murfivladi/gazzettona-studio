using GazzettonaStudio.Services;
using Microsoft.UI.Xaml;

namespace GazzettonaStudio;

public partial class App : Application
{
    public static MainWindow? MainWindow { get; private set; }

    public App()
    {
        AppServices.Initialize();
        AppServices.Log($"Start {typeof(App).Assembly.GetName().Version}, OS {Environment.OSVersion}");
        InitializeComponent();
        UnhandledException += (_, e) => AppServices.Log("Unhandled: " + e.Exception);
        AppServices.CleanOldWebViewFolders();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow();
        MainWindow.Closed += (_, _) =>
        {
            // браузер полосы не должен переживать программу и держать её папку
            AppServices.KillOwnBrowserProcesses();
            AppServices.Log("Exit");
        };
        MainWindow.Activate();
    }
}
