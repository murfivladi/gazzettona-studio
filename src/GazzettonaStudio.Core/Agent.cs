using System.Text.Json;
using System.Text.Json.Nodes;

namespace GazzettonaStudio.Core;

/// <summary>Модель с поддержкой вызова инструментов.</summary>
public interface IToolChatModel
{
    Task<JsonObject> StepAsync(JsonArray messages, JsonArray tools, CancellationToken ct);
}

public sealed class PolzaToolModel : IToolChatModel
{
    private readonly PolzaClient _client;
    private readonly string _model;
    public PolzaToolModel(PolzaClient client, string model) { _client = client; _model = model; }
    public Task<JsonObject> StepAsync(JsonArray messages, JsonArray tools, CancellationToken ct) =>
        _client.ChatWithToolsAsync(_model, messages, tools, ct);
}

/// <summary>То, что агент не может сделать сам с моделью выпуска: картинки, кроссворд, экспорт, замечания вёрстки.</summary>
public interface IAgentHost
{
    Task<string> GenerateImageAsync(Block block, string prompt, CancellationToken ct);
    Task<string> MakeCrosswordAsync(Block block, string theme, CancellationToken ct);
    Task<string> ExportAsync(CancellationToken ct);
    IReadOnlyList<string> LayoutWarnings();
    void AddMemoryNote(string note);
    IReadOnlyList<Persona> Personas();
}

/// <summary>Запись о вызове инструмента — для показа в чате.</summary>
public sealed record AgentStep(string Tool, string Arguments, string Result);

/// <summary>
/// ИИ-агент редактора: модель сама вызывает инструменты (OpenAI tool calling), агент выполняет их
/// над выпуском и возвращает результаты, пока модель не ответит текстом.
/// </summary>
public sealed class IssueAgent
{
    public const int MaxSteps = 25;

    private readonly IToolChatModel _model;
    private readonly IAgentHost _host;
    private readonly EditorialContext _ctx;
    private readonly JsonArray _history = new();

    public Issue Issue { get; set; }
    /// <summary>Выпуск изменился и его нужно перерисовать и сохранить.</summary>
    public bool Changed { get; private set; }

    public IssueAgent(IToolChatModel model, IAgentHost host, Issue issue, EditorialContext? ctx = null)
    {
        _model = model;
        _host = host;
        Issue = issue;
        _ctx = ctx ?? EditorialContext.Empty;
    }

    public async Task<string> RunAsync(string userText, string lang, string? selectedBlockId,
        Action<AgentStep>? onStep = null, CancellationToken ct = default)
    {
        Changed = false;
        var messages = new JsonArray { Msg("system", SystemPrompt(lang, selectedBlockId)) };
        foreach (var h in _history) messages.Add(h!.DeepClone());
        var user = Msg("user", userText);
        messages.Add(user.DeepClone());

        for (int step = 0; step < MaxSteps; step++)
        {
            var reply = await _model.StepAsync(messages, Tools, ct);
            reply["role"] = "assistant";
            messages.Add(reply);

            if (reply["tool_calls"] is not JsonArray calls || calls.Count == 0)
            {
                var text = Text(reply["content"]);
                _history.Add(user);
                _history.Add(Msg("assistant", text));
                while (_history.Count > 12) _history.RemoveAt(0);
                return text;
            }

            foreach (var call in calls.OfType<JsonObject>())
            {
                var id = Str(call["id"]) ?? "";
                var name = Str(call["function"]?["name"]) ?? "";
                var args = Str(call["function"]?["arguments"]) ?? "{}";
                string result;
                try { result = await ExecuteAsync(name, ParseArgs(args), ct); }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { result = "Ошибка: " + ex.Message; }
                onStep?.Invoke(new AgentStep(name, args, result));
                messages.Add(new JsonObject { ["role"] = "tool", ["tool_call_id"] = id, ["content"] = result });
            }
        }
        return "Остановился: слишком много шагов подряд. Напишите, что продолжить.";
    }

    public void ResetConversation() => _history.Clear();

    private string SystemPrompt(string lang, string? selected)
    {
        var sel = selected != null && Issue.FindBlock(selected) != null
            ? $"Сейчас в редакторе выделен блок {selected} — «это», «этот блок» обычно про него."
            : "Блок не выделен.";
        return AiEditor.SystemPrompt(Issue, lang, _ctx) +
               "\n\nТы — агент-редактор внутри Gazzettona Studio. Ты можешь всё делать с выпуском через инструменты: " +
               "читать, писать и переводить тексты, добавлять, удалять и двигать блоки и страницы, менять ширину, тему, шапку, " +
               "рисовать картинки, ставить кроссворд и судоку, проверять вёрстку, экспортировать. " +
               "Сначала посмотри выпуск (get_issue), потом действуй. У выпуска две версии: it и ru — " +
               "если меняешь текст, обычно обнови обе (переведи сам). Не удаляй ничего, о чём не просили. " +
               $"Текущий язык в редакторе: {lang}. {sel} " +
               "Когда закончил — коротко отчитайся по-русски, что сделал.";
    }

    // ───────────── Инструменты ─────────────

    private static readonly string[] RubricIds = Rubrics.All.Select(r => r.Id).ToArray();

    public static readonly JsonArray Tools = BuildTools();

    private static JsonArray BuildTools()
    {
        JsonObject P(string type, string desc, string[]? enumValues = null)
        {
            var o = new JsonObject { ["type"] = type, ["description"] = desc };
            if (enumValues != null) o["enum"] = new JsonArray(enumValues.Select(v => (JsonNode)v).ToArray());
            return o;
        }
        JsonObject Fn(string name, string desc, JsonObject props, params string[] required) => new()
        {
            ["type"] = "function",
            ["function"] = new JsonObject
            {
                ["name"] = name,
                ["description"] = desc,
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = props,
                    ["required"] = new JsonArray(required.Select(r => (JsonNode)r).ToArray())
                }
            }
        };
        var langs = new[] { Lang.It, Lang.Ru };
        var themes = Themes.All.Select(t => t.Id).ToArray();
        return new JsonArray(
            Fn("get_issue", "Обзор выпуска: страницы, блоки (id, рубрика, ширина, заголовки на обоих языках, картинка, игра), тема, шапка.", new JsonObject()),
            Fn("get_block", "Полные тексты блока на обоих языках.", new JsonObject { ["block_id"] = P("string", "id блока") }, "block_id"),
            Fn("set_block_text", "Записать текст блока на одном языке. Передай только поля, которые меняешь. Абзацы в body — через пустую строку.",
                new JsonObject
                {
                    ["block_id"] = P("string", "id блока"), ["lang"] = P("string", "язык", langs),
                    ["kicker"] = P("string", "название рубрики над заголовком"), ["headline"] = P("string", "заголовок"), ["body"] = P("string", "текст")
                }, "block_id", "lang"),
            Fn("add_block", "Добавить блок с рубрикой на страницу. Возвращает id нового блока.",
                new JsonObject
                {
                    ["page"] = P("integer", "номер страницы с 1"), ["rubric"] = P("string", "рубрика", RubricIds),
                    ["span"] = P("integer", "ширина 1–3 колонки"), ["position"] = P("integer", "место на странице с 1 (по умолчанию в конец)")
                }, "page", "rubric"),
            Fn("delete_block", "Удалить блок.", new JsonObject { ["block_id"] = P("string", "id блока") }, "block_id"),
            Fn("move_block", "Перенести блок на страницу и место.",
                new JsonObject { ["block_id"] = P("string", "id"), ["page"] = P("integer", "страница с 1"), ["position"] = P("integer", "место с 1") }, "block_id", "page"),
            Fn("set_block_span", "Ширина блока в колонках.", new JsonObject { ["block_id"] = P("string", "id"), ["span"] = P("integer", "1–3") }, "block_id", "span"),
            Fn("add_page", "Добавить пустую страницу.", new JsonObject { ["position"] = P("integer", "номер новой страницы с 1 (по умолчанию в конец)") }),
            Fn("delete_page", "Удалить страницу со всеми блоками.", new JsonObject { ["page"] = P("integer", "страница с 1") }, "page"),
            Fn("set_theme", "Тема оформления выпуска или одной страницы.",
                new JsonObject { ["theme"] = P("string", "тема", themes), ["page"] = P("integer", "страница с 1; без неё — весь выпуск") }, "theme"),
            Fn("set_masthead", "Шапка выпуска.", new JsonObject { ["masthead"] = P("string", "шапка", Mastheads.All.Select(m => m.Id).ToArray()) }, "masthead"),
            Fn("set_issue_text", "Девиз или шуточная цена в шапке.",
                new JsonObject { ["field"] = P("string", "поле", new[] { "motto", "price" }), ["lang"] = P("string", "язык", langs), ["value"] = P("string", "текст") }, "field", "lang", "value"),
            Fn("generate_image", "Нарисовать картинку к блоку (занимает до минуты, стоит денег).",
                new JsonObject { ["block_id"] = P("string", "id"), ["prompt"] = P("string", "что нарисовать, по-английски, без текста на картинке") }, "block_id", "prompt"),
            Fn("remove_image", "Убрать картинку из блока.", new JsonObject { ["block_id"] = P("string", "id") }, "block_id"),
            Fn("make_crossword", "Поставить в блок кроссворд (слова на обоих языках придумываются автоматически).",
                new JsonObject { ["block_id"] = P("string", "id"), ["theme"] = P("string", "тема кроссворда") }, "block_id"),
            Fn("make_sudoku", "Поставить в блок судоку.",
                new JsonObject { ["block_id"] = P("string", "id"), ["level"] = P("string", "сложность", new[] { "easy", "medium", "hard" }) }, "block_id"),
            Fn("remove_game", "Убрать игру из блока.", new JsonObject { ["block_id"] = P("string", "id") }, "block_id"),
            Fn("get_layout_warnings", "Замечания вёрстки: где текст не влезает, какие блоки пустые.", new JsonObject()),
            Fn("get_personas", "Персонажи газеты (друзья, семья) с описаниями.", new JsonObject()),
            Fn("add_memory_note", "Запомнить сквозную шутку или сюжет для будущих выпусков.", new JsonObject { ["note"] = P("string", "короткая фраза") }, "note"),
            Fn("export_issue", "Экспорт выпуска в PDF и PNG (обе версии).", new JsonObject())
        );
    }

    public async Task<string> ExecuteAsync(string name, JsonObject a, CancellationToken ct = default)
    {
        switch (name)
        {
            case "get_issue": return Overview();
            case "get_block":
            {
                var b = BlockArg(a);
                return new JsonObject
                {
                    ["id"] = b.Id, ["rubric"] = b.Rubric, ["span"] = b.Span, ["image"] = b.ImageFile, ["image_prompt"] = b.ImagePrompt,
                    ["game"] = b.Game?.Kind,
                    ["it"] = new JsonObject { ["kicker"] = b.Kicker.It, ["headline"] = b.Headline.It, ["body"] = b.Body.It },
                    ["ru"] = new JsonObject { ["kicker"] = b.Kicker.Ru, ["headline"] = b.Headline.Ru, ["body"] = b.Body.Ru }
                }.ToJsonString(JsonOpts);
            }
            case "set_block_text":
            {
                var b = BlockArg(a);
                var lang = Str(a["lang"]) == Lang.Ru ? Lang.Ru : Lang.It;
                foreach (var f in new[] { "kicker", "headline", "body" })
                    if (a[f] is JsonValue) b.Field(f).Set(lang, Str(a[f]) ?? "");
                Changed = true;
                return "ok";
            }
            case "add_block":
            {
                var page = PageAt(a, "page");
                var rubric = Str(a["rubric"]);
                var b = Rubrics.NewBlock(RubricIds.Contains(rubric) ? rubric! : Rubrics.Custom);
                if (Int(a["span"]) is int span) b.Span = Math.Clamp(span, 1, 3);
                var pos = Int(a["position"]) is int p ? Math.Clamp(p - 1, 0, page.Blocks.Count) : page.Blocks.Count;
                page.Blocks.Insert(pos, b);
                Changed = true;
                return $"ok, id={b.Id}";
            }
            case "delete_block":
            {
                var b = BlockArg(a);
                Issue.PageOf(b.Id)!.Blocks.Remove(b);
                Changed = true;
                return "ok";
            }
            case "move_block":
            {
                var b = BlockArg(a);
                var target = PageAt(a, "page");
                Issue.PageOf(b.Id)!.Blocks.Remove(b);
                var pos = Int(a["position"]) is int p ? Math.Clamp(p - 1, 0, target.Blocks.Count) : target.Blocks.Count;
                target.Blocks.Insert(pos, b);
                Changed = true;
                return "ok";
            }
            case "set_block_span":
                BlockArg(a).Span = Math.Clamp(Int(a["span"]) ?? 1, 1, 3);
                Changed = true;
                return "ok";
            case "add_page":
            {
                var pos = Int(a["position"]) is int p ? Math.Clamp(p - 1, 0, Issue.Pages.Count) : Issue.Pages.Count;
                Issue.Pages.Insert(pos, new Page());
                Changed = true;
                return $"ok, страница {pos + 1}";
            }
            case "delete_page":
            {
                if (Issue.Pages.Count <= 1) return "Ошибка: нельзя удалить единственную страницу";
                Issue.Pages.Remove(PageAt(a, "page"));
                Changed = true;
                return "ok";
            }
            case "set_theme":
            {
                var theme = Str(a["theme"]);
                if (!Themes.All.Any(t => t.Id == theme)) return "Ошибка: неизвестная тема";
                if (a["page"] != null) PageAt(a, "page").ThemeId = theme;
                else Issue.ThemeId = theme!;
                Changed = true;
                return "ok";
            }
            case "set_masthead":
            {
                var m = Str(a["masthead"]);
                if (!Mastheads.All.Any(x => x.Id == m)) return "Ошибка: неизвестная шапка";
                Issue.MastheadId = m!;
                Changed = true;
                return "ok";
            }
            case "set_issue_text":
            {
                var lang = Str(a["lang"]) == Lang.Ru ? Lang.Ru : Lang.It;
                var field = Str(a["field"]) == "price" ? Issue.Price : Issue.Motto;
                field.Set(lang, Str(a["value"]) ?? "");
                Changed = true;
                return "ok";
            }
            case "generate_image":
            {
                var b = BlockArg(a);
                var prompt = Str(a["prompt"]) ?? b.ImagePrompt ?? "";
                if (prompt.Length == 0) return "Ошибка: нужно описание картинки";
                b.ImagePrompt = prompt;
                var r = await _host.GenerateImageAsync(b, prompt, ct);
                Changed = true;
                return r;
            }
            case "remove_image":
                BlockArg(a).ImageFile = null;
                Changed = true;
                return "ok";
            case "make_crossword":
            {
                var r = await _host.MakeCrosswordAsync(BlockArg(a), Str(a["theme"]) ?? "", ct);
                Changed = true;
                return r;
            }
            case "make_sudoku":
                GameMaker.Apply(BlockArg(a), GameMaker.Sudoku(Str(a["level"]) ?? "medium"));
                Changed = true;
                return "ok";
            case "remove_game":
                BlockArg(a).Game = null;
                Changed = true;
                return "ok";
            case "get_layout_warnings":
            {
                var w = _host.LayoutWarnings();
                return w.Count == 0 ? "замечаний нет" : string.Join("\n", w);
            }
            case "get_personas":
            {
                var ps = _host.Personas();
                return ps.Count == 0 ? "персонажей нет" : string.Join("\n", ps.Select(p => $"{p.Name} ({p.Role}, {p.ZodiacRu}): {p.Description}"));
            }
            case "add_memory_note":
                _host.AddMemoryNote(Str(a["note"]) ?? "");
                return "ok";
            case "export_issue":
                return await _host.ExportAsync(ct);
            default:
                return $"Ошибка: неизвестный инструмент {name}";
        }
    }

    private string Overview()
    {
        var pages = new JsonArray();
        for (int i = 0; i < Issue.Pages.Count; i++)
        {
            var p = Issue.Pages[i];
            pages.Add(new JsonObject
            {
                ["page"] = i + 1,
                ["theme"] = p.ThemeId,
                ["blocks"] = new JsonArray(p.Blocks.Select(b => (JsonNode)new JsonObject
                {
                    ["id"] = b.Id, ["rubric"] = b.Rubric, ["span"] = b.Span,
                    ["kicker_it"] = b.Kicker.It, ["headline_it"] = b.Headline.It, ["headline_ru"] = b.Headline.Ru,
                    ["body_words_it"] = Words(b.Body.It), ["body_words_ru"] = Words(b.Body.Ru),
                    ["image"] = b.ImageFile != null, ["game"] = b.Game?.Kind
                }).ToArray())
            });
        }
        return new JsonObject
        {
            ["number"] = Issue.Number, ["date"] = Issue.Date.ToString("yyyy-MM-dd"),
            ["theme"] = Issue.ThemeId, ["masthead"] = Issue.MastheadId,
            ["motto_it"] = Issue.Motto.It, ["price_it"] = Issue.Price.It,
            ["pages"] = pages
        }.ToJsonString(JsonOpts);
    }

    private static int Words(string s) => s.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    private Block BlockArg(JsonObject a)
    {
        var id = Str(a["block_id"]) ?? throw new ArgumentException("нужен block_id");
        return Issue.FindBlock(id) ?? throw new ArgumentException($"блок {id} не найден");
    }

    private Page PageAt(JsonObject a, string key)
    {
        var n = Int(a[key]) ?? throw new ArgumentException($"нужен {key}");
        if (n < 1 || n > Issue.Pages.Count) throw new ArgumentException($"страницы {n} нет (всего {Issue.Pages.Count})");
        return Issue.Pages[n - 1];
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private static JsonObject Msg(string role, string content) => new() { ["role"] = role, ["content"] = content };

    private static JsonObject ParseArgs(string args)
    {
        try { return JsonNode.Parse(string.IsNullOrWhiteSpace(args) ? "{}" : args) as JsonObject ?? new JsonObject(); }
        catch (JsonException) { return new JsonObject(); }
    }

    private static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static int? Int(JsonNode? n)
    {
        if (n is not JsonValue v) return null;
        if (v.TryGetValue<int>(out var i)) return i;
        if (v.TryGetValue<double>(out var d)) return (int)d;
        return v.TryGetValue<string>(out var s) && int.TryParse(s, out i) ? i : null;
    }

    private static string Text(JsonNode? content) => content switch
    {
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        JsonArray parts => string.Concat(parts.Select(p => Str(p?["text"]) ?? "")),
        _ => ""
    };
}
