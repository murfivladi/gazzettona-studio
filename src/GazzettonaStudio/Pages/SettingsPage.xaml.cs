using GazzettonaStudio.Core;
using GazzettonaStudio.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;

using Page = Microsoft.UI.Xaml.Controls.Page;

namespace GazzettonaStudio.Pages;

public sealed partial class SettingsPage : Page
{
    private bool _loading;

    public SettingsPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        _loading = true;
        var s = AppServices.Settings;
        FolderText.Text = s.IssuesFolder;
        ModelBox.Text = s.TextModel;
        UiLangBox.SelectedIndex = s.UiLanguage == "it" ? 1 : 0;
        KeyStatus.Text = AppServices.HasApiKey ? L.KeySaved : "";
        _loading = false;
    }

    private void SaveKey_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(KeyBox.Password)) return;
        AppServices.SaveApiKey(KeyBox.Password);
        KeyBox.Password = "";
        KeyStatus.Text = L.KeySaved;
    }

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(KeyBox.Password))
        {
            AppServices.SaveApiKey(KeyBox.Password);
            KeyBox.Password = "";
        }
        var polza = AppServices.CreatePolza();
        if (polza == null)
        {
            KeyStatus.Text = L.NoKey;
            return;
        }
        CheckRing.IsActive = true;
        try
        {
            var models = await polza.ListModelsAsync();
            var chat = models.Where(m => m.Type is "chat" or "text" or "").Select(m => m.Id).ToList();
            if (chat.Count == 0) chat = models.Select(m => m.Id).ToList();
            var current = AppServices.Settings.TextModel;
            _loading = true;
            ModelBox.ItemsSource = chat;
            ModelBox.Text = current;
            if (chat.Contains(current)) ModelBox.SelectedItem = current;
            _loading = false;
            KeyStatus.Text = L.KeyOk + models.Count;
        }
        catch (Exception ex)
        {
            KeyStatus.Text = $"{L.Error}: {ex.Message}";
        }
        finally
        {
            CheckRing.IsActive = false;
        }
    }

    private void ModelBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ModelBox.SelectedItem is not string id) return;
        AppServices.Settings.TextModel = id;
        AppServices.SaveSettings();
    }

    private void ModelBox_TextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Text)) return;
        AppServices.Settings.TextModel = args.Text.Trim();
        AppServices.SaveSettings();
    }

    private async void ChangeFolder_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
        var folder = await picker.PickSingleFolderAsync();
        if (folder == null) return;
        AppServices.Settings.IssuesFolder = folder.Path;
        AppServices.SaveSettings();
        FolderText.Text = folder.Path;
    }

    private void UiLang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || UiLangBox.SelectedItem is not ComboBoxItem item) return;
        AppServices.Settings.UiLanguage = (string)item.Tag;
        AppServices.SaveSettings();
        RestartText.Visibility = Visibility.Visible;
    }
}
