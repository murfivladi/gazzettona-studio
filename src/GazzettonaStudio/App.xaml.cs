using GazzettonaStudio.Services;
using Microsoft.UI.Xaml;

namespace GazzettonaStudio;

public partial class App : Application
{
    public static MainWindow? MainWindow { get; private set; }
    public static TrayService? Tray { get; private set; }
    private static QuickNoteWindow? _quickNote;

    public App()
    {
        AppServices.Initialize();
        AppServices.Log($"Start {typeof(App).Assembly.GetName().Version}, OS {Environment.OSVersion}");
        InitializeComponent();
        UnhandledException += (_, e) => AppServices.Log("Unhandled: " + e.Exception);
        AppServices.CleanOldWebViewFolders();
    }

    public static void ShowQuickNote()
    {
        if (_quickNote != null)
        {
            _quickNote.Activate();
            return;
        }
        _quickNote = new QuickNoteWindow();
        _quickNote.Closed += (_, _) => _quickNote = null;
        _quickNote.Activate();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        MainWindow = new MainWindow();
        MainWindow.Closed += (_, _) =>
        {
            Tray?.Dispose();
            _quickNote?.Close();
            // браузер полосы не должен переживать программу и держать её папку
            AppServices.KillOwnBrowserProcesses();
            AppServices.Log("Exit");
        };
        MainWindow.Activate();

        try
        {
            Tray = new TrayService(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico"),
                "Gazzettona Studio", L.TrayOpen, L.QuickNote, L.TrayExit);
            Tray.OpenRequested += () => MainWindow?.ShowFromTray();
            Tray.QuickNoteRequested += ShowQuickNote;
            Tray.ExitRequested += () => MainWindow?.ExitApp();
            AppServices.Log("Tray ready, hotkey: " + (Tray.HotkeyText.Length == 0 ? "none" : Tray.HotkeyText));
        }
        catch (Exception ex)
        {
            Tray = null;
            AppServices.Log("Tray failed: " + ex);
        }
    }
}
