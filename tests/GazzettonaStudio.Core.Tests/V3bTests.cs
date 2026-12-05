using GazzettonaStudio.Core;

namespace GazzettonaStudio.Core.Tests;

public class QuickNotesAndHistoryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "gz-v3b-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    [Fact]
    public void Notes_PendingUntilUsed()
    {
        var store = new EditorialStore(_root);
        var a = store.AddNote("  рыбный рынок, спор о тунце ");
        store.AddNote("день рождения бабушки");
        Assert.Equal(2, store.PendingNotes().Count);
        Assert.Equal("рыбный рынок, спор о тунце", store.PendingNotes()[0].Text);

        store.MarkNotesUsed(new[] { a.Id }, 7);
        var pending = store.PendingNotes();
        Assert.Single(pending);
        Assert.Equal("день рождения бабушки", pending[0].Text);
        Assert.Equal(7, store.LoadNotes().Single(n => n.Id == a.Id).UsedInIssue);
    }

    [Fact]
    public void WizardContext_IncludesNotes()
    {
        var text = WizardEngine.ContextText(new WizardContext { Number = 8, Notes = { "кот Гаспаре на выборах" } });
        Assert.Contains("кот Гаспаре на выборах", text);
        Assert.Contains("обязательно используй", text);
    }

    [Fact]
    public void Snapshot_CanBeLoadedBack()
    {
        var store = new IssueStore(_root);
        var issue = store.CreateNew();
        issue.Pages[0].Blocks[0].Headline.It = "Prima versione";
        var path = store.Snapshot(issue, new DateTime(2026, 12, 5, 7, 50, 12));
        issue.Pages[0].Blocks[0].Headline.It = "Seconda versione";

        var restored = IssueStore.LoadSnapshot(path)!;
        Assert.Equal("Prima versione", restored.Pages[0].Blocks[0].Headline.It);
        Assert.Equal(issue.Id, restored.Id);
        Assert.Equal(new DateTime(2026, 12, 5, 7, 50, 12), IssueStore.SnapshotTime(path));
        Assert.Null(IssueStore.SnapshotTime("broken.json"));
    }
}
