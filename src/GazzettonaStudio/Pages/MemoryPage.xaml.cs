using GazzettonaStudio.Core;
using GazzettonaStudio.Services;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Page = Microsoft.UI.Xaml.Controls.Page;

namespace GazzettonaStudio.Pages;

/// <summary>Память редакции: сквозные шутки (правятся вручную) и пересказы прошлых выпусков.</summary>
public sealed partial class MemoryPage : Page
{
    public MemoryPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        App.MainWindow?.SetPaneVisible(true);
        Reload();
    }

    private void Reload()
    {
        var memory = AppServices.Redazione.LoadMemory();
        NotesBox.Text = string.Join(Environment.NewLine, memory.Notes);
        SummariesPanel.Children.Clear();
        foreach (var s in memory.Summaries.OrderByDescending(s => s.Number))
        {
            var panel = new StackPanel { Spacing = 2 };
            panel.Children.Add(new TextBlock { Text = $"{L.IssueN} {s.Number} · {s.Date:dd.MM.yyyy}", FontWeight = FontWeights.SemiBold });
            panel.Children.Add(new TextBlock { Text = s.Summary, TextWrapping = TextWrapping.Wrap, IsTextSelectionEnabled = true });
            SummariesPanel.Children.Add(panel);
        }
        EmptyText.Visibility = memory.Summaries.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SaveNotes_Click(object sender, RoutedEventArgs e)
    {
        var store = AppServices.Redazione;
        var memory = store.LoadMemory();
        memory.Notes = NotesBox.Text
            .Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        store.SaveMemory(memory);
        ShowInfo(InfoBarSeverity.Success, L.Saved);
    }

    private async void Update_Click(object sender, RoutedEventArgs e)
    {
        if (!AppServices.HasApiKey) { ShowInfo(InfoBarSeverity.Error, L.NoKey); return; }
        SaveNotes_Click(sender, e);
        UpdateButton.IsEnabled = false;
        Ring.IsActive = true;
        var issues = AppServices.Store.LoadAll().OrderBy(i => i.Number).ToList();
        var memory = AppServices.Redazione.LoadMemory();
        // пересказываем только новые и изменённые после прошлого пересказа выпуски
        var todo = issues.Where(i => memory.Summaries.FirstOrDefault(s => s.Number == i.Number) is not { } s || s.UpdatedAt < i.UpdatedAt).ToList();
        try
        {
            for (int k = 0; k < todo.Count; k++)
            {
                ProgressText.Text = $"{k + 1}/{todo.Count} · {L.IssueN} {todo[k].Number}";
                await AppServices.UpdateMemoryAsync(todo[k]);
            }
            ShowInfo(InfoBarSeverity.Success, L.Done);
        }
        catch (Exception ex)
        {
            AppServices.Log("Memory update failed: " + ex);
            ShowInfo(InfoBarSeverity.Error, ex.Message);
        }
        finally
        {
            ProgressText.Text = "";
            Ring.IsActive = false;
            UpdateButton.IsEnabled = true;
            Reload();
        }
    }

    private void ShowInfo(InfoBarSeverity severity, string message)
    {
        Info.Severity = severity;
        Info.Title = severity == InfoBarSeverity.Error ? L.Error : L.Done;
        Info.Message = message;
        Info.IsOpen = true;
    }
}
