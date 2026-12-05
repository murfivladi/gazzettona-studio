using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GazzettonaStudio.Core;

public sealed record WizardQuestion(string Text, IReadOnlyList<string> Options, bool Multi);

public sealed class WizardAnswer
{
    public string Question { get; set; } = "";
    public List<string> Selected { get; set; } = new();
    public string Text { get; set; } = "";
    /// <summary>Фото, приложенные к ответу (пути относительно папки выпуска).</summary>
    public List<string> Photos { get; set; } = new();

    public bool IsEmpty => Selected.Count == 0 && string.IsNullOrWhiteSpace(Text) && Photos.Count == 0;
}

/// <summary>Что мастер знает о будущем выпуске до вопросов.</summary>
public sealed class WizardContext
{
    public int Number { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public string City { get; set; } = "Taormina";
    public string Idea { get; set; } = "";
    /// <summary>Язык вопросов мастера (язык интерфейса): ru или it.</summary>
    public string QuestionLanguage { get; set; } = Lang.Ru;
    public WeatherInfo? Weather { get; set; }
    public List<string> RecentHeadlines { get; set; } = new();
    /// <summary>Быстрые заметки автора, накопленные к этому выпуску.</summary>
    public List<string> Notes { get; set; } = new();
}

public sealed class PlanBlock
{
    public string Rubric { get; set; } = Rubrics.News;
    public int Span { get; set; } = 1;
    public string Kicker { get; set; } = "";
    public string Headline { get; set; } = "";
    public string Body { get; set; } = "";
    public string? ImagePrompt { get; set; }
    /// <summary>Номер приложенного фото (с 1), если ИИ поставил его в этот материал.</summary>
    public int? Photo { get; set; }
}

public sealed class IssuePlan
{
    public string? ThemeId { get; set; }
    public string? MastheadId { get; set; }
    public List<List<PlanBlock>> Pages { get; set; } = new();
}

/// <summary>Мастер выпуска: ИИ задаёт вопросы под конкретный номер и собирает план полос.</summary>
public sealed class WizardEngine
{
    private readonly IChatModel _model;
    private readonly EditorialContext _ctx;

    public WizardEngine(IChatModel model, EditorialContext? context = null)
    {
        _model = model;
        _ctx = context ?? EditorialContext.Empty;
    }

    public async Task<IReadOnlyList<WizardQuestion>> QuestionsAsync(WizardContext ctx, CancellationToken ct = default)
    {
        var lang = ctx.QuestionLanguage == Lang.It ? "итальянском" : "русском";
        var messages = new List<ChatMessage>
        {
            new("system",
                "Ты главный редактор семейной юмористической газеты «La Gazzettona di Vladone» (Таормина, Сицилия). " +
                "Готовится новый выпуск. Задай автору от 6 до 10 вопросов, чтобы понять, о чём писать: главная тема, " +
                "события и люди, над чем пошутить, какие рубрики нужны, сколько страниц, особый повод. " +
                "Вопросы должны опираться на идею и контекст выпуска, без общих мест. " +
                "Если в контексте есть персонажи и сквозные сюжеты редакции — спрашивай и про них. " +
                $"Пиши вопросы на {lang} языке. К каждому вопросу дай 2–5 коротких вариантов ответа. " +
                "Ответь ТОЛЬКО JSON: {\"questions\":[{\"text\":\"…\",\"options\":[\"…\"],\"multi\":false}]}"),
            new("user", ContextText(ctx) + MemoryText())
        };
        var reply = await _model.CompleteAsync(messages, ct).ConfigureAwait(false);
        return ParseQuestions(reply);
    }

    public async Task<IssuePlan> PlanAsync(WizardContext ctx, IReadOnlyList<WizardAnswer> answers, string lang, CancellationToken ct = default)
    {
        var rubrics = string.Join("\n", Rubrics.All.Select(r => $"- {r.Id}: {r.NameRu}; тон: {r.Tone}"));
        var messages = new List<ChatMessage>
        {
            new("system",
                AiEditor.SystemPrompt(new Issue { Number = ctx.Number, Date = ctx.Date, City = ctx.City }, lang, _ctx) +
                "\nСобери полный выпуск по ответам автора. Правила:\n" +
                "- 4–8 страниц, если автор не попросил другое; на странице 2–5 материалов.\n" +
                "- Первый материал первой страницы — главная тема номера, span 3.\n" +
                "- span — ширина в колонках из 3. Длина текста: span 1 — 60–100 слов, span 2 — 140–200, span 3 — 220–300.\n" +
                "- kicker — название рубрики (1–3 слова) на языке выпуска.\n" +
                "- image_prompt — одна фраза на английском для иллюстрации, без текста на картинке; ставь его 3–6 материалам, остальным пустую строку.\n" +
                "- photo — номер приложенного автором фото, если оно подходит к материалу, иначе null. Каждое фото используй не больше одного раза.\n" +
                "- theme: classica, moderna или tabloid; masthead: classica, moderna или tabloid — выбери по настроению выпуска.\n" +
                "Доступные рубрики (rubric):\n" + rubrics + "\n" +
                "Ответь ТОЛЬКО JSON: {\"theme\":\"…\",\"masthead\":\"…\",\"pages\":[{\"blocks\":[{\"rubric\":\"news\",\"span\":3," +
                "\"kicker\":\"…\",\"headline\":\"…\",\"body\":\"абзацы через пустую строку\",\"image_prompt\":\"…\",\"photo\":null}]}]}"),
            new("user", ContextText(ctx) + "\n\nОтветы автора:\n" + AnswersText(answers))
        };
        var reply = await _model.CompleteAsync(messages, ct).ConfigureAwait(false);
        var plan = ParsePlan(reply);
        if (plan.Pages.Count == 0) throw new PolzaException("ИИ не смог собрать план выпуска, попробуйте ещё раз");
        return plan;
    }

    private string MemoryText()
    {
        var text = _ctx.ToPromptText();
        return string.IsNullOrEmpty(text) ? "" : "\n" + text;
    }

    public static string ContextText(WizardContext ctx)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Выпуск № {ctx.Number}, дата {ctx.Date:dd.MM.yyyy}, город {ctx.City}.");
        if (ctx.Weather != null) sb.AppendLine(WeatherService.ForPrompt(ctx.Weather));
        if (!string.IsNullOrWhiteSpace(ctx.Idea)) sb.AppendLine($"Идея автора: {ctx.Idea.Trim()}");
        if (ctx.Notes.Count > 0)
        {
            sb.AppendLine("Заметки автора, накопленные к этому выпуску (обязательно используй их):");
            foreach (var n in ctx.Notes) sb.AppendLine($"- {n.Trim()}");
        }
        if (ctx.RecentHeadlines.Count > 0)
            sb.AppendLine("Заголовки прошлых выпусков (можно продолжить сквозные сюжеты): " + string.Join("; ", ctx.RecentHeadlines));
        return sb.ToString();
    }

    public static string AnswersText(IReadOnlyList<WizardAnswer> answers)
    {
        var sb = new StringBuilder();
        int photo = 0;
        foreach (var a in answers.Where(a => !a.IsEmpty))
        {
            sb.AppendLine($"В: {a.Question}");
            var parts = new List<string>(a.Selected);
            if (!string.IsNullOrWhiteSpace(a.Text)) parts.Add(a.Text.Trim());
            sb.AppendLine($"О: {(parts.Count == 0 ? "—" : string.Join("; ", parts))}");
            foreach (var _ in a.Photos) sb.AppendLine($"   [приложено фото № {++photo} к этому ответу]");
        }
        return sb.ToString();
    }

    public static IReadOnlyList<WizardQuestion> ParseQuestions(string reply)
    {
        var obj = AiEditor.ParseObject(reply);
        var list = new List<WizardQuestion>();
        if (obj?["questions"] is not JsonArray arr) return list;
        foreach (var q in arr.OfType<JsonObject>())
        {
            var text = AiEditor.Str(q, "text");
            if (text == null) continue;
            var options = q["options"] is JsonArray o
                ? o.OfType<JsonValue>().Select(v => v.TryGetValue<string>(out var s) ? s.Trim() : null).Where(s => !string.IsNullOrEmpty(s)).Cast<string>().Take(6).ToList()
                : new List<string>();
            var multi = q["multi"] is JsonValue m && m.TryGetValue<bool>(out var b) && b;
            list.Add(new WizardQuestion(text, options, multi));
        }
        return list;
    }

    public static IssuePlan ParsePlan(string reply)
    {
        var plan = new IssuePlan();
        var obj = AiEditor.ParseObject(reply);
        if (obj == null) return plan;
        plan.ThemeId = Known(AiEditor.Str(obj, "theme"), Themes.All);
        plan.MastheadId = Known(AiEditor.Str(obj, "masthead"), Mastheads.All);
        if (obj["pages"] is not JsonArray pages) return plan;
        foreach (var p in pages)
        {
            var blocksNode = p is JsonObject po ? po["blocks"] : p;
            if (blocksNode is not JsonArray blocks) continue;
            var list = new List<PlanBlock>();
            foreach (var b in blocks.OfType<JsonObject>())
            {
                var rubric = AiEditor.Str(b, "rubric")?.ToLowerInvariant();
                list.Add(new PlanBlock
                {
                    Rubric = Rubrics.All.Any(r => r.Id == rubric) ? rubric! : Rubrics.Custom,
                    Span = b["span"] is JsonValue sv && sv.TryGetValue<int>(out var span) ? Math.Clamp(span, 1, 3) : 1,
                    Kicker = AiEditor.Str(b, "kicker") ?? "",
                    Headline = AiEditor.Str(b, "headline") ?? "",
                    Body = AiEditor.Str(b, "body") ?? "",
                    ImagePrompt = AiEditor.Str(b, "image_prompt"),
                    Photo = b["photo"] is JsonValue pv && pv.TryGetValue<int>(out var ph) && ph > 0 ? ph : null
                });
            }
            if (list.Count > 0) plan.Pages.Add(list);
        }
        return plan;
    }

    private static string? Known(string? id, IReadOnlyList<ThemeInfo> list)
    {
        var lower = id?.ToLowerInvariant();
        return list.Any(t => t.Id == lower) ? lower : null;
    }

    /// <summary>Переносит план в выпуск: страницы, тексты на языке lang, фото по номерам.</summary>
    public static void ApplyPlan(Issue issue, IssuePlan plan, string lang, IReadOnlyList<string> photoFiles,
        string? themeOverride = null, string? mastheadOverride = null)
    {
        issue.ThemeId = themeOverride ?? plan.ThemeId ?? issue.ThemeId;
        issue.MastheadId = mastheadOverride ?? plan.MastheadId ?? issue.MastheadId;
        issue.Pages.Clear();
        var used = new HashSet<int>();
        foreach (var planPage in plan.Pages)
        {
            var page = new Page();
            foreach (var pb in planPage)
            {
                var block = Rubrics.NewBlock(pb.Rubric);
                block.Span = pb.Span;
                if (!string.IsNullOrWhiteSpace(pb.Kicker)) block.Kicker.Set(lang, pb.Kicker);
                block.Headline.Set(lang, pb.Headline);
                block.Body.Set(lang, pb.Body);
                block.ImagePrompt = string.IsNullOrWhiteSpace(pb.ImagePrompt) ? null : pb.ImagePrompt;
                if (pb.Photo is int n && n >= 1 && n <= photoFiles.Count && used.Add(n))
                    block.ImageFile = photoFiles[n - 1];
                page.Blocks.Add(block);
            }
            issue.Pages.Add(page);
        }
        // фото, которые ИИ никуда не поставил, не теряем: отдаём материалам без картинки
        var free = Enumerable.Range(1, photoFiles.Count).Where(n => !used.Contains(n)).ToList();
        foreach (var block in issue.AllBlocks.Where(b => b.ImageFile == null))
        {
            if (free.Count == 0) break;
            block.ImageFile = photoFiles[free[0] - 1];
            block.ImagePrompt = null;
            free.RemoveAt(0);
        }
    }
}
