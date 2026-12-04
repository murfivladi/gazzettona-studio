using GazzettonaStudio.Services;
using Microsoft.UI.Xaml;

namespace GazzettonaStudio;

public partial class App : Application
{
    public static MainWindow? MainWindow { get; private set; }

    public App()
    {
        // Данные WebView2 — в профиле пользователя, а не рядом с .exe (папка программы может быть только для чтения)
        Environment.SetEnvironmentVariable("WEBVIEW2_USER_DATA_FOLDER",
            Path.Combine(AppServices.DataFolder, "WebView2"));
        AppServices.Initialize();
        AppServices.Log($"Start {typeof(App).Assembly.GetName().Version}, OS {Environment.OSVersion}");
        InitializeComponent();
        UnhandledException += (_, e) => AppServices.Log("Unhandled: " + e.Exception);
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow();
        MainWindow.Activate();
    }
}
