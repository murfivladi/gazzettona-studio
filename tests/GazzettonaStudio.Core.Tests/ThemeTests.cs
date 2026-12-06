using System.Text.Json.Nodes;
using GazzettonaStudio.Core;

namespace GazzettonaStudio.Core.Tests;

public class ThemeTests
{
    [Fact]
    public void Normalize_FixesBadValues()
    {
        var t = new CustomTheme { Id = "x y", BaseId = "nope", Paper = "red", HeadFont = "Unknown", HeadScale = 9, Rule = "wavy", HeadWeight = 650 };
        t.Normalize();
        Assert.StartsWith("my-", t.Id);
        Assert.Equal(Themes.Classica, t.BaseId);
        Assert.Equal("#FFFFFF", t.Paper);
        Assert.Equal(Fonts.All[0].Name, t.HeadFont);
        Assert.Equal(1.6, t.HeadScale);
        Assert.Equal("solid", t.Rule);
        Assert.Equal(700, t.HeadWeight);
    }

    [Fact]
    public void Render_CustomTheme_InheritsBaseAndLoadsFonts()
    {
        var issue = IssueFactory.CreateDefault(1);
        var t = CustomTheme.From(Themes.Tabloid);
        t.Id = "my-test"; t.HeadFont = "Unbounded"; t.Accent = "#123456"; t.HeadScale = 1.2;
        ThemeCatalog.Put(issue, t);
        issue.ThemeId = t.Id;
        var html = Renderer.Render(issue, Lang.Ru, new RenderOptions());
        Assert.Contains("page theme-tabloid theme-my-test", html);
        Assert.Contains(".theme-my-test{--paper:", html);
        Assert.Contains("--accent:#123456", html);
        Assert.Contains("family=Unbounded", html);
        Assert.Contains("font-size:18pt", html); // 15pt × 1.2
    }

    [Fact]
    public void Prune_RemovesUnusedThemes()
    {
        var issue = IssueFactory.CreateDefault(1);
        ThemeCatalog.Put(issue, new CustomTheme { Id = "my-a" });
        ThemeCatalog.Put(issue, new CustomTheme { Id = "my-b" });
        issue.Pages[2].ThemeId = "my-b";
        ThemeCatalog.Prune(issue);
        Assert.Equal(new[] { "my-b" }, issue.CustomThemes.Select(t => t.Id));
    }

    [Fact]
    public void Store_ThemeLibraryRoundTrip()
    {
        var dir = Path.Combine(Path.GetTempPath(), "gz-themes-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new EditorialStore(dir);
            store.UpsertTheme(new CustomTheme { Id = "my-1", Name = "Sole" });
            store.UpsertTheme(new CustomTheme { Id = "my-1", Name = "Sole 2" });
            Assert.Equal("Sole 2", Assert.Single(store.LoadThemes()).Name);
            store.DeleteTheme("my-1");
            Assert.Empty(store.LoadThemes());
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }

    [Fact]
    public async Task Agent_DesignTheme_CreatesAndApplies()
    {
        var issue = IssueFactory.CreateDefault(1);
        var host = new AgentTests.FakeHost();
        var agent = new IssueAgent(new NoModel(), host, issue);
        var r = await agent.ExecuteAsync("design_theme", new JsonObject
        {
            ["name"] = "Etna", ["base"] = "moderna", ["paper"] = "#1a1a1a", ["ink"] = "#f5f5f5", ["accent"] = "#ff5500",
            ["head_font"] = "Russo One", ["head_uppercase"] = true, ["apply"] = "page", ["page"] = 2
        });
        Assert.StartsWith("ok", r);
        var t = Assert.Single(issue.CustomThemes);
        Assert.Equal(t.Id, issue.Pages[1].ThemeId);
        Assert.Equal("#1A1A1A", t.Paper);
        Assert.Single(host.Library);

        Assert.StartsWith("ok", await agent.ExecuteAsync("set_theme", new JsonObject { ["theme"] = t.Id }));
        Assert.Equal(t.Id, issue.ThemeId);
    }

    private sealed class NoModel : IToolChatModel
    {
        public Task<JsonObject> StepAsync(JsonArray messages, JsonArray tools, CancellationToken ct) =>
            Task.FromResult(new JsonObject { ["role"] = "assistant", ["content"] = "ok" });
    }
}

public class BlackWhiteTests
{
    [Fact]
    public void Render_BlackWhite_AddsOverridesOnlyWhenAsked()
    {
        var issue = IssueFactory.CreateDefault(1);
        issue.ThemeId = Themes.Tabloid;
        Assert.DoesNotContain("grayscale(1)", Renderer.Render(issue, Lang.It, new RenderOptions()));
        var html = Renderer.Render(issue, Lang.It, new RenderOptions { BlackWhite = true });
        Assert.Contains("--accent:#000!important", html);
        Assert.Contains("grayscale(1)", html);
    }
}
