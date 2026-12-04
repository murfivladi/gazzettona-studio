using GazzettonaStudio.Core;

namespace GazzettonaStudio.Core.Tests;

public class StoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "gz-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    [Fact]
    public void CreateNew_NumbersIssuesSequentially_AndRoundTrips()
    {
        var store = new IssueStore(_root);
        var first = store.CreateNew();
        var second = store.CreateNew();

        Assert.Equal(1, first.Number);
        Assert.Equal(2, second.Number);
        Assert.Equal(5, first.Pages.Count);

        first.Pages[0].Blocks[0].Headline.Set(Lang.Ru, "Война за тунца");
        store.Save(first);

        var loaded = store.Load(first.Id)!;
        Assert.Equal("Война за тунца", loaded.Pages[0].Blocks[0].Headline.Ru);
        Assert.Equal(new[] { 2, 1 }, store.LoadAll().Select(i => i.Number));
    }

    [Fact]
    public void Duplicate_KeepsStructureThemeAndImages()
    {
        var store = new IssueStore(_root);
        var src = store.CreateNew();
        src.ThemeId = Themes.Tabloid;
        src.MastheadId = Mastheads.Moderna;
        var img = Path.Combine(_root, "photo.jpg");
        File.WriteAllBytes(img, new byte[] { 1, 2, 3 });
        src.Pages[0].Blocks[0].ImageFile = store.ImportImage(src, img);
        store.Save(src);

        var copy = store.Duplicate(src);

        Assert.Equal(2, copy.Number);
        Assert.NotEqual(src.Id, copy.Id);
        Assert.Equal(Themes.Tabloid, copy.ThemeId);
        Assert.Equal(Mastheads.Moderna, copy.MastheadId);
        Assert.Equal(src.Pages.Count, copy.Pages.Count);
        Assert.True(File.Exists(Path.Combine(store.FolderOf(copy), copy.Pages[0].Blocks[0].ImageFile!)));
    }

    [Fact]
    public void Snapshot_KeepsAtMostLimit()
    {
        var store = new IssueStore(_root);
        var issue = store.CreateNew();
        var t = new DateTime(2026, 12, 1, 10, 0, 0);
        for (int i = 0; i < IssueStore.MaxSnapshots + 5; i++)
            store.Snapshot(issue, t.AddSeconds(i));
        Assert.Equal(IssueStore.MaxSnapshots, store.Snapshots(issue).Count);
    }
}

public class RendererTests
{
    private static Issue Sample()
    {
        var issue = IssueFactory.CreateDefault(7);
        issue.Date = new DateTime(2026, 12, 24);
        var b = issue.Pages[0].Blocks[0];
        b.Headline.Set(Lang.It, "Guerra del tonno <al> mercato");
        b.Body.Set(Lang.It, "Primo paragrafo.\n\nSecondo paragrafo.");
        return issue;
    }

    [Fact]
    public void Render_EscapesTextAndSplitsParagraphs()
    {
        var html = Renderer.Render(Sample(), Lang.It, new RenderOptions());
        Assert.Contains("Guerra del tonno &lt;al&gt; mercato", html);
        Assert.Contains("<p>Primo paragrafo.</p><p>Secondo paragrafo.</p>", html);
        Assert.Equal(5, CountOf(html, "class=\"page "));
        Assert.DoesNotContain("contenteditable", html);
    }

    [Fact]
    public void Render_EditableAddsEditorHooks()
    {
        var html = Renderer.Render(Sample(), Lang.It, new RenderOptions { Editable = true, AppBaseUrl = "https://app.gazzettona/" });
        Assert.Contains("contenteditable=\"true\"", html);
        Assert.Contains("https://app.gazzettona/editor.js", html);
        Assert.Contains("class=\"editable\"", html);
    }

    [Theory]
    [InlineData(Mastheads.Classica, "mh-classica")]
    [InlineData(Mastheads.Moderna, "mh-moderna")]
    [InlineData(Mastheads.Tabloid, "mh-tabloid")]
    public void Render_UsesChosenMasthead(string masthead, string cssClass)
    {
        var issue = Sample();
        issue.MastheadId = masthead;
        var html = Renderer.Render(issue, Lang.It, new RenderOptions());
        Assert.Contains(cssClass, html);
    }

    [Fact]
    public void Render_PageThemeOverridesIssueTheme()
    {
        var issue = Sample();
        issue.ThemeId = Themes.Classica;
        issue.Pages[2].ThemeId = Themes.Tabloid;
        var html = Renderer.Render(issue, Lang.It, new RenderOptions());
        Assert.Contains("page theme-tabloid", html);
        Assert.Contains("page theme-classica", html);
    }

    [Fact]
    public void Dates_AreLocalized()
    {
        var d = new DateTime(2026, 12, 24);
        Assert.Equal("24 dicembre 2026", Renderer.FormatDate(d, Lang.It));
        Assert.Equal("24 декабря 2026", Renderer.FormatDate(d, Lang.Ru));
    }

    [Fact]
    public void Roman_Works() => Assert.Equal("XIV", Renderer.Roman(14));

    private static int CountOf(string s, string sub)
    {
        int n = 0, i = 0;
        while ((i = s.IndexOf(sub, i, StringComparison.Ordinal)) >= 0) { n++; i += sub.Length; }
        return n;
    }
}

public class AiEditorTests
{
    private sealed class FakeModel : IChatModel
    {
        public string Reply = "";
        public IReadOnlyList<ChatMessage>? Last;
        public Task<string> CompleteAsync(IReadOnlyList<ChatMessage> messages, CancellationToken ct)
        {
            Last = messages;
            return Task.FromResult(Reply);
        }
    }

    [Theory]
    [InlineData("{\"headline\":\"H\",\"body\":\"B\"}", null, "H", "B")]
    [InlineData("Ecco:\n```json\n{\"kicker\":\"K\",\"headline\":\"H\"}\n```", "K", "H", null)]
    [InlineData("просто текст", null, null, "просто текст")]
    public void ParseDraft_HandlesModelReplies(string reply, string? k, string? h, string? b)
    {
        var d = AiEditor.ParseDraft(reply);
        Assert.Equal(k, d.Kicker);
        Assert.Equal(h, d.Headline);
        Assert.Equal(b, d.Body);
    }

    [Fact]
    public async Task Translate_WritesIntoOtherLanguage()
    {
        var model = new FakeModel { Reply = "{\"kicker\":\"Хроника\",\"headline\":\"Война за тунца\",\"body\":\"Текст\"}" };
        var ai = new AiEditor(model);
        var block = Rubrics.NewBlock(Rubrics.News);
        block.Headline.Set(Lang.It, "Guerra del tonno");

        var draft = await ai.TranslateAsync(block, Lang.It);
        AiEditor.Apply(block, Lang.Ru, draft);

        Assert.Equal("Война за тунца", block.Headline.Ru);
        Assert.Equal("Guerra del tonno", block.Headline.It);
        Assert.Contains("Guerra del tonno", model.Last![1].Content);
    }

    [Fact]
    public void ParseModels_ReadsIds()
    {
        var models = PolzaClient.ParseModels("{\"data\":[{\"id\":\"openai/gpt-4o\",\"name\":\"GPT-4o\",\"type\":\"chat\"},{\"id\":\"x\"}]}");
        Assert.Equal(new[] { "openai/gpt-4o", "x" }, models.Select(m => m.Id));
    }
}
