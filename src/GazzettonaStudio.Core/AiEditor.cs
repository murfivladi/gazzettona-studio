using System.Text.Json;
using System.Text.Json.Nodes;

namespace GazzettonaStudio.Core;

/// <summary>Черновик блока от ИИ: поля, которые модель вернула (null — не менять).</summary>
public sealed record BlockDraft(string? Kicker, string? Headline, string? Body);

/// <summary>Абстракция над чатом модели, чтобы ИИ-редактор можно было тестировать без сети.</summary>
public interface IChatModel
{
    Task<string> CompleteAsync(IReadOnlyList<ChatMessage> messages, CancellationToken ct);
}

public sealed class PolzaChatModel : IChatModel
{
    private readonly PolzaClient _client;
    private readonly string _model;
    public PolzaChatModel(PolzaClient client, string model) { _client = client; _model = model; }
    public Task<string> CompleteAsync(IReadOnlyList<ChatMessage> messages, CancellationToken ct) =>
        _client.ChatAsync(_model, messages, ct: ct);
}

/// <summary>Редакционные операции ИИ над блоками выпуска.</summary>
public sealed class AiEditor
{
    private readonly IChatModel _model;
    private readonly EditorialContext _ctx;

    public AiEditor(IChatModel model, EditorialContext? context = null)
    {
        _model = model;
        _ctx = context ?? EditorialContext.Empty;
    }

    public Task<BlockDraft> WriteAsync(Issue issue, Block block, string lang, string topic, CancellationToken ct = default) =>
        AskAsync(issue, block, lang,
            $"Напиши материал для этой рубрики на тему: {topic}. Длина текста — по ширине блока ({LengthHint(block)}).", ct);

    public Task<BlockDraft> RewriteAsync(Issue issue, Block block, string lang, string instruction, CancellationToken ct = default) =>
        AskAsync(issue, block, lang,
            $"Перепиши текущий материал по указанию редактора: {instruction}", ct);

    public Task<BlockDraft> ShortenAsync(Issue issue, Block block, string lang, CancellationToken ct = default) =>
        AskAsync(issue, block, lang,
            "Сократи текст примерно на треть, сохрани смысл, шутки и стиль. Заголовок можно оставить.", ct);

    public Task<BlockDraft> HeadlineAsync(Issue issue, Block block, string lang, CancellationToken ct = default) =>
        AskAsync(issue, block, lang,
            "Придумай новый, более яркий заголовок к этому тексту. Текст не меняй: верни только kicker и headline.", ct);

    /// <summary>Описание иллюстрации к материалу (на английском) для модели картинок.</summary>
    public async Task<string> ImagePromptAsync(Issue issue, Block block, string lang, CancellationToken ct = default)
    {
        var messages = new List<ChatMessage>
        {
            new("system", SystemPrompt(issue, lang, _ctx) +
                "\nТы арт-директор газеты. Опиши одну иллюстрацию к материалу: одна фраза на АНГЛИЙСКОМ, до 40 слов, " +
                "что изображено и композиция. Без текста и надписей на картинке. Ответь только этой фразой."),
            new("user", $"Рубрика: {Rubrics.Get(block.Rubric).NameRu}\nЗаголовок: {block.Headline.Get(lang)}\nТекст: {block.Body.Get(lang)}")
        };
        var reply = await _model.CompleteAsync(messages, ct).ConfigureAwait(false);
        return reply.Trim().Trim('"', '«', '»').Trim();
    }

    /// <summary>Итоговый промпт для модели картинок: описание + стиль рубрики.</summary>
    public static string FullImagePrompt(Block block, string prompt)
    {
        var style = Rubrics.Get(block.Rubric).ImageStyle;
        var wide = Math.Clamp(block.Span, 1, 3) >= 2 ? "Wide horizontal composition. " : "";
        return $"{prompt.Trim().TrimEnd('.')}. {wide}Style: {style}. No text, no letters, no captions.";
    }

    /// <summary>Шуточный комментарий к прогнозу погоды в двух языках.</summary>
    public async Task<LocalizedText> WeatherCommentAsync(WeatherInfo weather, CancellationToken ct = default)
    {
        var messages = new List<ChatMessage>
        {
            new("system",
                "Ты шутник семейной газеты «La Gazzettona di Vladone» из Таормины. " +
                "Придумай очень короткий (до 8 слов) шуточный совет по погоде. " +
                "Ответь ТОЛЬКО JSON: {\"it\": \"по-итальянски\", \"ru\": \"тот же смысл по-русски\"}."),
            new("user", WeatherService.ForPrompt(weather))
        };
        var reply = await _model.CompleteAsync(messages, ct).ConfigureAwait(false);
        var obj = ParseObject(reply);
        return new LocalizedText(obj == null ? "" : Str(obj, "it") ?? "", obj == null ? "" : Str(obj, "ru") ?? "");
    }

    /// <summary>Достаёт первый JSON-объект из ответа модели.</summary>
    public static JsonObject? ParseObject(string reply)
    {
        var text = (reply ?? "").Trim();
        int start = text.IndexOf('{'), end = text.LastIndexOf('}');
        if (start < 0 || end <= start) return null;
        try { return JsonNode.Parse(text[start..(end + 1)]) as JsonObject; }
        catch (JsonException) { return null; }
    }

    /// <summary>Перевод блока с языка from на другой язык выпуска.</summary>
    public async Task<BlockDraft> TranslateAsync(Block block, string from, CancellationToken ct = default)
    {
        var to = Lang.Other(from);
        var source = new JsonObject
        {
            ["kicker"] = block.Kicker.Get(from),
            ["headline"] = block.Headline.Get(from),
            ["body"] = block.Body.Get(from)
        };
        var messages = new List<ChatMessage>
        {
            new("system",
                $"Ты переводчик семейной юмористической газеты «La Gazzettona di Vladone» (Таормина). " +
                $"Переведи материал с языка «{Lang.Name(from)}» на язык «{Lang.Name(to)}». " +
                "Сохрани юмор, игру слов передай по смыслу, имена и местные названия не переводи. " +
                "Абзацы разделяй пустой строкой. " + JsonInstruction),
            new("user", source.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        };
        var reply = await _model.CompleteAsync(messages, ct).ConfigureAwait(false);
        return ParseDraft(reply);
    }

    private async Task<BlockDraft> AskAsync(Issue issue, Block block, string lang, string task, CancellationToken ct)
    {
        var rubric = Rubrics.Get(block.Rubric);
        var current = new JsonObject
        {
            ["kicker"] = block.Kicker.Get(lang),
            ["headline"] = block.Headline.Get(lang),
            ["body"] = block.Body.Get(lang)
        };
        var messages = new List<ChatMessage>
        {
            new("system", SystemPrompt(issue, lang, _ctx) +
                $"\nРубрика: {rubric.NameRu}. Тон рубрики: {rubric.Tone}. " + JsonInstruction),
            new("user",
                $"Текущий материал блока (может быть пустым):\n{current.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })}\n\nЗадание: {task}")
        };
        var reply = await _model.CompleteAsync(messages, ct).ConfigureAwait(false);
        return ParseDraft(reply);
    }

    public static string SystemPrompt(Issue issue, string lang, EditorialContext? ctx = null)
    {
        var text = "Ты редактор и автор семейной юмористической газеты «La Gazzettona di Vladone», " +
            $"которая выходит в городе {issue.City} (Сицилия). Номер выпуска: {issue.Number}, дата: {Renderer.FormatDate(issue.Date, Lang.Ru)}. " +
            $"Пиши на языке: {Lang.Name(lang)}. Пиши живо и смешно, но по-доброму. " +
            "Не выдумывай реальных новостей о реальных публичных людях. " +
            "Абзацы в тексте разделяй пустой строкой.";
        var memory = ctx?.ToPromptText();
        return string.IsNullOrEmpty(memory) ? text : text + "\n\n" + memory;
    }

    /// <summary>Гороскоп: по 12 знакам или персональный для персонажей редакции.</summary>
    public Task<BlockDraft> HoroscopeAsync(Issue issue, Block block, string lang, bool personal, CancellationToken ct = default)
    {
        string task;
        var people = _ctx.Personas.Where(p => !string.IsNullOrWhiteSpace(p.Name)).ToList();
        if (personal && people.Count > 0)
        {
            var list = string.Join("; ", people.Select(p =>
                p.ZodiacRu is { } z ? $"{p.Name} ({z})" : p.Name));
            task = $"Напиши персональный шуточный гороскоп на этот выпуск для каждого: {list}. " +
                   "Учитывай их характер и сквозные шутки. Каждому 1–2 предложения, каждый — отдельным абзацем, " +
                   "абзац начинается с имени и тире.";
        }
        else
        {
            task = "Напиши шуточный гороскоп на этот выпуск для всех 12 знаков зодиака. " +
                   "Каждому знаку одно короткое предложение, каждый знак — отдельным абзацем, абзац начинается с названия знака и тире. " +
                   "Можно намекать на персонажей редакции и местные события.";
        }
        return AskAsync(issue, block, lang, task, ct);
    }

    /// <summary>Слова и подсказки для кроссворда на одном языке.</summary>
    public async Task<(string Title, List<(string Answer, string Clue)> Words)> CrosswordWordsAsync(
        Issue issue, string lang, string theme, CancellationToken ct = default)
    {
        var messages = new List<ChatMessage>
        {
            new("system", SystemPrompt(issue, lang, _ctx) +
                "\nСоставь слова для газетного кроссворда. Нужно 18 слов: только одиночные нарицательные или имена без пробелов и дефисов, " +
                "длиной от 3 до 10 букв, на языке выпуска. Подсказки короткие (до 8 слов), остроумные, на языке выпуска. " +
                "Хорошо, если слова разной длины и в них много общих букв. " +
                "Ответь ТОЛЬКО JSON: {\"title\":\"название кроссворда\",\"words\":[{\"answer\":\"…\",\"clue\":\"…\"}]}"),
            new("user", string.IsNullOrWhiteSpace(theme) ? "Тема — этот выпуск газеты и жизнь в Таормине." : $"Тема кроссворда: {theme}")
        };
        var reply = await _model.CompleteAsync(messages, ct).ConfigureAwait(false);
        var obj = ParseObject(reply);
        var words = new List<(string, string)>();
        if (obj?["words"] is JsonArray arr)
            foreach (var w in arr.OfType<JsonObject>())
                if (Str(w, "answer") is { } a && Str(w, "clue") is { } c) words.Add((a, c));
        return (obj == null ? "" : Str(obj, "title") ?? "", words);
    }

    /// <summary>Краткий пересказ выпуска и сквозные шутки — для памяти редакции.</summary>
    public async Task<(string Summary, List<string> Notes)> SummarizeAsync(Issue issue, string lang, CancellationToken ct = default)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var b in issue.AllBlocks.Where(b => !b.IsEmpty(lang)))
            sb.AppendLine($"[{b.Kicker.Get(lang)}] {b.Headline.Get(lang)}: {Trim(b.Body.Get(lang), 600)}");
        var messages = new List<ChatMessage>
        {
            new("system",
                "Ты ведёшь архив семейной газеты «La Gazzettona di Vladone». Перескажи выпуск в 2–3 предложениях по-русски: " +
                "главные темы, герои, шутки. Затем выпиши до 5 сквозных шуток или сюжетов, которые стоит продолжать в следующих номерах " +
                "(каждый — короткая фраза по-русски). Ответь ТОЛЬКО JSON: {\"summary\":\"…\",\"notes\":[\"…\"]}"),
            new("user", $"Выпуск № {issue.Number} от {issue.Date:dd.MM.yyyy}:\n{sb}")
        };
        var reply = await _model.CompleteAsync(messages, ct).ConfigureAwait(false);
        var obj = ParseObject(reply);
        var notes = obj?["notes"] is JsonArray n
            ? n.OfType<JsonValue>().Select(v => v.TryGetValue<string>(out var t) ? t : null).Where(t => !string.IsNullOrWhiteSpace(t)).Cast<string>().ToList()
            : new List<string>();
        return (obj == null ? reply.Trim() : Str(obj, "summary") ?? "", notes);
    }

    private static string Trim(string s, int max) => s.Length <= max ? s : s[..max] + "…";

    private const string JsonInstruction =
        "Ответь ТОЛЬКО JSON-объектом без пояснений и без markdown, ключи: " +
        "\"kicker\" (название рубрики, 1–3 слова), \"headline\" (заголовок), \"body\" (текст). " +
        "Если поле не нужно менять — не включай его.";

    private static string LengthHint(Block block) => Math.Clamp(block.Span, 1, 3) switch
    {
        3 => "около 220–300 слов",
        2 => "около 140–200 слов",
        _ => "около 60–100 слов"
    };

    /// <summary>Достаёт JSON из ответа модели (в том числе из ```json блока); иначе весь ответ — текст.</summary>
    public static BlockDraft ParseDraft(string reply)
    {
        var text = (reply ?? "").Trim();
        int start = text.IndexOf('{'), end = text.LastIndexOf('}');
        if (start >= 0 && end > start)
        {
            try
            {
                if (JsonNode.Parse(text[start..(end + 1)]) is JsonObject obj)
                    return new BlockDraft(Str(obj, "kicker"), Str(obj, "headline"), Str(obj, "body"));
            }
            catch (JsonException) { }
        }
        return new BlockDraft(null, null, string.IsNullOrWhiteSpace(text) ? null : text);
    }

    internal static string? Str(JsonObject obj, string key) =>
        obj[key] is JsonValue v && v.TryGetValue<string>(out var s) && !string.IsNullOrWhiteSpace(s) ? s.Trim() : null;

    /// <summary>Применяет черновик к блоку на указанном языке.</summary>
    public static void Apply(Block block, string lang, BlockDraft draft)
    {
        if (draft.Kicker != null) block.Kicker.Set(lang, draft.Kicker);
        if (draft.Headline != null) block.Headline.Set(lang, draft.Headline);
        if (draft.Body != null) block.Body.Set(lang, draft.Body);
    }
}
