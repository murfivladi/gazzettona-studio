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
    public AiEditor(IChatModel model) => _model = model;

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
            new("system", SystemPrompt(issue, lang) +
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
            new("system", SystemPrompt(issue, lang) +
                $"\nРубрика: {rubric.NameRu}. Тон рубрики: {rubric.Tone}. " + JsonInstruction),
            new("user",
                $"Текущий материал блока (может быть пустым):\n{current.ToJsonString(new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping })}\n\nЗадание: {task}")
        };
        var reply = await _model.CompleteAsync(messages, ct).ConfigureAwait(false);
        return ParseDraft(reply);
    }

    public static string SystemPrompt(Issue issue, string lang) =>
        "Ты редактор и автор семейной юмористической газеты «La Gazzettona di Vladone», " +
        $"которая выходит в городе {issue.City} (Сицилия). Номер выпуска: {issue.Number}, дата: {Renderer.FormatDate(issue.Date, Lang.Ru)}. " +
        $"Пиши на языке: {Lang.Name(lang)}. Пиши живо и смешно, но по-доброму. " +
        "Не выдумывай реальных новостей о реальных публичных людях. " +
        "Абзацы в тексте разделяй пустой строкой.";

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
