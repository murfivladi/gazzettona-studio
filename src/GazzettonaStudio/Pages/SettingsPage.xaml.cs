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
        ImageModelBox.Text = s.ImageModel;
        SttModelBox.Text = s.TranscribeModel;
        LimitBox.Value = s.IssueLimitRub;
        UiLangBox.SelectedIndex = s.UiLanguage == "it" ? 1 : 0;
        KeyStatus.Text = AppServices.HasApiKey ? L.KeySaved : "";
        VersionText.Text = $"{L.Version} {Updater.CurrentVersion}";
        TrayToggle.IsOn = s.CloseToTray;
        HotkeyText.Text = App.Tray?.HotkeyText is { Length: > 0 } hk ? string.Format(L.HotkeyHint, hk) : L.HotkeyUnavailable;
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
            var images = models.Where(m => m.Type == "image").Select(m => m.Id).ToList();
            var stt = models.Where(m => m.Type is "audio" or "stt" or "transcription" ||
                                        m.Id.Contains("whisper") || m.Id.Contains("transcribe") || m.Id.Contains("speech-to-text") || m.Id.Contains("asr"))
                            .Select(m => m.Id).Distinct().ToList();
            _loading = true;
            Fill(ModelBox, chat, AppServices.Settings.TextModel);
            Fill(ImageModelBox, images, AppServices.Settings.ImageModel);
            Fill(SttModelBox, stt, AppServices.Settings.TranscribeModel);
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

    private static void Fill(ComboBox box, List<string> items, string current)
    {
        box.ItemsSource = items;
        box.Text = current;
        if (items.Contains(current)) box.SelectedItem = current;
    }

    private void ImageModelBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ImageModelBox.SelectedItem is not string id) return;
        AppServices.Settings.ImageModel = id;
        AppServices.SaveSettings();
    }

    private void ImageModelBox_TextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Text)) return;
        AppServices.Settings.ImageModel = args.Text.Trim();
        AppServices.SaveSettings();
    }

    private void SttModelBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || SttModelBox.SelectedItem is not string id) return;
        AppServices.Settings.TranscribeModel = id;
        AppServices.SaveSettings();
    }

    private void SttModelBox_TextSubmitted(ComboBox sender, ComboBoxTextSubmittedEventArgs args)
    {
        if (string.IsNullOrWhiteSpace(args.Text)) return;
        AppServices.Settings.TranscribeModel = args.Text.Trim();
        AppServices.SaveSettings();
    }

    private void LimitBox_ValueChanged(NumberBox sender, NumberBoxValueChangedEventArgs args)
    {
        if (_loading || double.IsNaN(args.NewValue)) return;
        AppServices.Settings.IssueLimitRub = Math.Max(0, args.NewValue);
        AppServices.SaveSettings();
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

    private void TrayToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        AppServices.Settings.CloseToTray = TrayToggle.IsOn;
        AppServices.SaveSettings();
    }

    private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
    {
        if (!Updater.IsInstalled)
        {
            UpdateText.Text = L.PortableNoUpdates;
            return;
        }
        UpdateText.Text = L.Checking;
        await Updater.CheckAsync();
        if (Updater.PendingVersion is not { } version)
        {
            UpdateText.Text = L.UpToDate;
            return;
        }
        UpdateText.Text = $"{L.UpdateAvailable}: {version}. {L.Downloading}…";
        try
        {
            await Updater.ApplyAsync(p => DispatcherQueue.TryEnqueue(() => UpdateText.Text = $"{L.Downloading} {p}%"));
        }
        catch (Exception ex)
        {
            AppServices.Log("Update failed: " + ex);
            UpdateText.Text = $"{L.Error}: {ex.Message}";
        }
    }

    private void OpenLog_Click(object sender, RoutedEventArgs e)
    {
        AppServices.Log("Log opened from settings");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("notepad.exe", $"\"{AppServices.LogPath}\"") { UseShellExecute = true });
    }

    private void UiLang_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || UiLangBox.SelectedItem is not ComboBoxItem item) return;
        AppServices.Settings.UiLanguage = (string)item.Tag;
        AppServices.SaveSettings();
        RestartText.Visibility = Visibility.Visible;
    }
}
