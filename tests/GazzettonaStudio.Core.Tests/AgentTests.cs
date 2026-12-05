using System.Text.Json.Nodes;
using GazzettonaStudio.Core;

namespace GazzettonaStudio.Core.Tests;

public class AgentTests
{
    /// <summary>Модель по сценарию: отдаёт заранее заданные ответы и запоминает, что ей прислали.</summary>
    private sealed class ScriptedModel : IToolChatModel
    {
        private readonly Queue<JsonObject> _replies = new();
        public readonly List<JsonArray> Seen = new();
        public ScriptedModel Call(string name, object args)
        {
            var id = "call_" + _replies.Count;
            _replies.Enqueue(new JsonObject
            {
                ["content"] = null,
                ["tool_calls"] = new JsonArray(new JsonObject
                {
                    ["id"] = id, ["type"] = "function",
                    ["function"] = new JsonObject { ["name"] = name, ["arguments"] = System.Text.Json.JsonSerializer.Serialize(args) }
                })
            });
            return this;
        }
        public ScriptedModel Say(string text)
        {
            _replies.Enqueue(new JsonObject { ["content"] = text });
            return this;
        }
        public Task<JsonObject> StepAsync(JsonArray messages, JsonArray tools, CancellationToken ct)
        {
            Seen.Add((JsonArray)messages.DeepClone());
            return Task.FromResult(_replies.Dequeue());
        }
    }

    internal sealed class FakeHost : IAgentHost
    {
        public readonly List<string> Notes = new();
        public Task<string> GenerateImageAsync(Block block, string prompt, CancellationToken ct)
        {
            block.ImageFile = "images/fake.png";
            return Task.FromResult("ok, картинка готова");
        }
        public Task<string> MakeCrosswordAsync(Block block, string theme, CancellationToken ct) => Task.FromResult("ok");
        public Task<string> ExportAsync(CancellationToken ct) => Task.FromResult("ok, экспорт");
        public IReadOnlyList<string> LayoutWarnings() => new[] { "стр. 1: текст не влезает" };
        public List<CustomTheme> Library { get; } = new();
        public IReadOnlyList<CustomTheme> ThemeLibrary() => Library;
        public void SaveThemeToLibrary(CustomTheme theme) { Library.RemoveAll(t => t.Id == theme.Id); Library.Add(theme.Clone()); }
        public void AddMemoryNote(string note) => Notes.Add(note);
        public IReadOnlyList<Persona> Personas() => new List<Persona>();
    }

    [Fact]
    public async Task Agent_ExecutesToolsAndAnswers()
    {
        var issue = IssueFactory.CreateDefault(5);
        var lead = issue.Pages[0].Blocks[0];
        var model = new ScriptedModel()
            .Call("get_issue", new { })
            .Call("set_block_text", new { block_id = lead.Id, lang = "it", headline = "Guerra del tonno", body = "Uno.\n\nDue." })
            .Call("set_block_text", new { block_id = lead.Id, lang = "ru", headline = "Война за тунца" })
            .Call("add_block", new { page = 2, rubric = "humor", span = 2, position = 1 })
            .Call("set_theme", new { theme = "tabloid" })
            .Call("generate_image", new { block_id = lead.Id, prompt = "two fishmongers" })
            .Call("add_memory_note", new { note = "война за тунца" })
            .Say("Готово: заголовок, юмор на стр. 2, таблоид, картинка.");
        var host = new FakeHost();
        var agent = new IssueAgent(model, host, issue);
        var steps = new List<AgentStep>();

        var answer = await agent.RunAsync("Сделай главной темой войну за тунца", Lang.It, lead.Id, steps.Add);

        Assert.StartsWith("Готово", answer);
        Assert.True(agent.Changed);
        Assert.Equal("Guerra del tonno", lead.Headline.It);
        Assert.Equal("Война за тунца", lead.Headline.Ru);
        Assert.Equal(Rubrics.Humor, issue.Pages[1].Blocks[0].Rubric);
        Assert.Equal(2, issue.Pages[1].Blocks[0].Span);
        Assert.Equal(Themes.Tabloid, issue.ThemeId);
        Assert.Equal("images/fake.png", lead.ImageFile);
        Assert.Equal(new[] { "война за тунца" }, host.Notes);
        Assert.Equal(7, steps.Count);
        Assert.Contains("\"pages\"", steps[0].Result);

        // результат инструмента возвращается модели с правильным tool_call_id
        var last = model.Seen.Last();
        var toolMsg = last.OfType<JsonObject>().First(m => m["role"]?.GetValue<string>() == "tool");
        Assert.Equal("call_0", toolMsg["tool_call_id"]!.GetValue<string>());
        Assert.Contains(lead.Id, model.Seen[0][0]!["content"]!.GetValue<string>());
    }

    [Fact]
    public async Task Agent_ReportsToolErrorsToModel()
    {
        var issue = IssueFactory.CreateDefault(5);
        var model = new ScriptedModel()
            .Call("delete_block", new { block_id = "nope" })
            .Call("delete_page", new { page = 99 })
            .Say("Не нашёл такой блок.");
        var steps = new List<AgentStep>();
        var answer = await new IssueAgent(model, new FakeHost(), issue).RunAsync("удали блок", Lang.Ru, null, steps.Add);
        Assert.Equal("Не нашёл такой блок.", answer);
        Assert.All(steps, s => Assert.StartsWith("Ошибка", s.Result));
        Assert.Equal(5, issue.Pages.Count);
    }

    [Fact]
    public async Task Agent_RemembersConversation()
    {
        var model = new ScriptedModel().Say("Привет").Say("Ещё раз");
        var agent = new IssueAgent(model, new FakeHost(), IssueFactory.CreateDefault(1));
        await agent.RunAsync("первый", Lang.It, null);
        await agent.RunAsync("второй", Lang.It, null);
        var second = model.Seen[1];
        Assert.Contains(second.OfType<JsonObject>(), m => m["content"]?.ToString() == "первый");
        Assert.Contains(second.OfType<JsonObject>(), m => m["content"]?.ToString() == "Привет");
    }

    [Fact]
    public void Tools_HaveValidSchemas()
    {
        foreach (var t in IssueAgent.Tools.OfType<JsonObject>())
        {
            var fn = t["function"]!;
            Assert.False(string.IsNullOrEmpty(fn["name"]!.GetValue<string>()));
            Assert.Equal("object", fn["parameters"]!["type"]!.GetValue<string>());
        }
        Assert.True(IssueAgent.Tools.Count >= 20);
    }
}
