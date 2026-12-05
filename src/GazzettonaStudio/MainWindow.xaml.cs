using GazzettonaStudio.Pages;
using GazzettonaStudio.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Graphics;

namespace GazzettonaStudio;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        SystemBackdrop = new MicaBackdrop();

        AppWindow.Resize(new SizeInt32(1440, 920));
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);
        if (AppWindow.Presenter is OverlappedPresenter p) p.Maximize();

        Nav.SelectedItem = ArchiveItem;

        // крестик прячет окно в трей (если включено) — программа ждёт быстрых заметок
        AppWindow.Closing += (_, e) =>
        {
            if (_exiting || !AppServices.Settings.CloseToTray || App.Tray == null) return;
            e.Cancel = true;
            AppWindow.Hide();
        };
    }

    private bool _exiting;

    public void ShowFromTray()
    {
        AppWindow.Show();
        Activate();
    }

    /// <summary>Настоящий выход (из меню трея).</summary>
    public void ExitApp()
    {
        _exiting = true;
        Close();
        Application.Current.Exit();
    }

    public Frame Frame => ContentFrame;

    /// <summary>Скрывает боковое меню в редакторе, чтобы полосе было больше места.</summary>
    public void SetPaneVisible(bool visible)
    {
        Nav.IsPaneVisible = visible;
    }

    public void OpenEditor(string issueId)
    {
        SetPaneVisible(false);
        // без анимации: WebView2 внутри анимированного перехода может так и остаться невидимым
        ContentFrame.Navigate(typeof(EditorPage), issueId, new SuppressNavigationTransitionInfo());
    }

    public void OpenWizard()
    {
        SetPaneVisible(false);
        ContentFrame.Navigate(typeof(WizardPage), null, new DrillInNavigationTransitionInfo());
    }

    public void ShowMemory() => Nav.SelectedItem = MemoryItem;

    public void ShowArchive()
    {
        SetPaneVisible(true);
        if (Nav.SelectedItem != ArchiveItem) Nav.SelectedItem = ArchiveItem;
        else ContentFrame.Navigate(typeof(ArchivePage), null, new DrillInNavigationTransitionInfo());
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var tag = (args.SelectedItem as NavigationViewItem)?.Tag as string;
        var target = tag switch
        {
            "settings" => typeof(SettingsPage),
            "personas" => typeof(PersonasPage),
            "memory" => typeof(MemoryPage),
            _ => typeof(ArchivePage)
        };
        ContentFrame.Navigate(target, null, new EntranceNavigationTransitionInfo());
    }
}
