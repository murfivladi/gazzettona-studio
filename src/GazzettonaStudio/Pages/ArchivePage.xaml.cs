using System.Diagnostics;
using GazzettonaStudio.Core;
using GazzettonaStudio.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;

using Page = Microsoft.UI.Xaml.Controls.Page;

namespace GazzettonaStudio.Pages;

public sealed class IssueCard
{
    public string Id { get; init; } = "";
    public string Title { get; init; } = "";
    public string Meta { get; init; } = "";
    public string Folio { get; init; } = "";
    public string Headline { get; init; } = "";
    public ImageSource? Thumb { get; init; }
    public Visibility FallbackVisibility => Thumb == null ? Visibility.Visible : Visibility.Collapsed;
}

public sealed partial class ArchivePage : Page
{
    public ArchivePage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        App.MainWindow?.SetPaneVisible(true);
        Reload();
        LoadBalance();
        var notes = AppServices.Redazione.PendingNotes().Count;
        NotesLink.Content = string.Format(L.PendingNotes, notes);
        NotesLink.Visibility = notes > 0 ? Visibility.Visible : Visibility.Collapsed;
        CheckUpdates();
    }

    private void Reload()
    {
        var store = AppServices.Store;
        var cards = new List<IssueCard>();
        foreach (var issue in store.LoadAll())
        {
            var cover = store.CoverPath(issue);
            ImageSource? thumb = null;
            if (File.Exists(cover))
            {
                thumb = new BitmapImage
                {
                    CreateOptions = BitmapCreateOptions.IgnoreImageCache,
                    UriSource = new Uri(cover)
                };
            }
            var headline = issue.AllBlocks
                .Select(b => b.Headline.Get(AppServices.Settings.EditorLanguage))
                .FirstOrDefault(h => !string.IsNullOrWhiteSpace(h)) ?? "…";
            cards.Add(new IssueCard
            {
                Id = issue.Id,
                Title = $"{L.IssueN} {issue.Number}",
                Meta = $"{issue.Date:dd.MM.yyyy} · {issue.Pages.Count} {L.PagesShort} · IT + RU",
                Folio = $"N. {issue.Number} · {issue.City} · {issue.Date:dd.MM.yyyy}",
                Headline = headline,
                Thumb = thumb
            });
        }
        Issues.ItemsSource = cards;
        EmptyText.Visibility = cards.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void NewIssue_Click(SplitButton sender, SplitButtonClickEventArgs e) => App.MainWindow?.OpenWizard();

    private void WizardItem_Click(object sender, RoutedEventArgs e) => App.MainWindow?.OpenWizard();

    private void EmptyIssue_Click(object sender, RoutedEventArgs e)
    {
        var issue = AppServices.Store.CreateNew();
        App.MainWindow?.OpenEditor(issue.Id);
    }

    private async void CheckUpdates()
    {
        if (!Updater.Checked) await Updater.CheckAsync();
        if (Updater.PendingVersion is not { } version) return;

        var button = new Button { Content = L.UpdateNow };
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try
            {
                await Updater.ApplyAsync(p => DispatcherQueue.TryEnqueue(() => UpdateBar.Message = $"{L.Downloading} {p}%"));
            }
            catch (Exception ex)
            {
                AppServices.Log("Update failed: " + ex);
                UpdateBar.Severity = InfoBarSeverity.Error;
                UpdateBar.Message = ex.Message;
                button.IsEnabled = true;
            }
        };
        UpdateBar.Title = L.UpdateAvailable;
        UpdateBar.Message = $"{Updater.CurrentVersion} → {version}";
        UpdateBar.ActionButton = button;
        UpdateBar.IsOpen = true;
    }

    private async void LoadBalance()
    {
        var polza = AppServices.CreatePolza();
        if (polza == null) { BalanceText.Text = ""; return; }
        try
        {
            var available = await polza.GetBalanceAsync();
            BalanceText.Text = $"{L.Balance}: {available:0.00} ₽";
        }
        catch (Exception)
        {
            BalanceText.Text = "";
        }
    }

    private void Issues_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is IssueCard card) App.MainWindow?.OpenEditor(card.Id);
    }

    private void OpenItem_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is string id) App.MainWindow?.OpenEditor(id);
    }

    private void Duplicate_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string id) return;
        var source = AppServices.Store.Load(id);
        if (source == null) return;
        var copy = AppServices.Store.Duplicate(source);
        App.MainWindow?.OpenEditor(copy.Id);
    }

    private void NotesLink_Click(object sender, RoutedEventArgs e) => App.MainWindow?.ShowMemory();

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppServices.Store.Root);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{AppServices.Store.Root}\"") { UseShellExecute = true });
    }
}
