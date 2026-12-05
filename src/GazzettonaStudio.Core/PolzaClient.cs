using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GazzettonaStudio.Core;

public sealed record ChatMessage(string Role, string Content);

public sealed record ModelInfo(string Id, string Name, string Type);

public sealed class PolzaException : Exception
{
    public int? StatusCode { get; }
    public PolzaException(string message, int? statusCode = null) : base(message) => StatusCode = statusCode;
}

/// <summary>Клиент OpenAI-совместимого API Polza (https://polza.ai/api/v1).</summary>
public sealed class PolzaClient
{
    public const string DefaultBaseUrl = "https://polza.ai/api/v1/";

    private readonly HttpClient _http;
    private readonly string _apiKey;
    private readonly Action<double>? _onCost;

    /// <summary>Пауза между опросами долгой генерации картинки (в тестах — ноль).</summary>
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(4);

    /// <param name="onCost">Вызывается со стоимостью каждого запроса в рублях (из usage.cost).</param>
    public PolzaClient(string apiKey, HttpClient? http = null, string? baseUrl = null, Action<double>? onCost = null)
    {
        _apiKey = apiKey;
        _onCost = onCost;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        if (_http.BaseAddress == null) _http.BaseAddress = new Uri(baseUrl ?? DefaultBaseUrl);
    }

    public async Task<string> ChatAsync(string model, IReadOnlyList<ChatMessage> messages, double temperature = 0.8, CancellationToken ct = default)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["temperature"] = temperature,
            ["messages"] = new JsonArray(messages.Select(m => (JsonNode)new JsonObject
            {
                ["role"] = m.Role,
                ["content"] = m.Content
            }).ToArray())
        };

        using var req = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);

        using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new PolzaException(ErrorMessage(text, (int)resp.StatusCode), (int)resp.StatusCode);

        var json = JsonNode.Parse(text);
        ReportCost(json);
        var content = json?["choices"]?[0]?["message"]?["content"];
        if (content is JsonValue v && v.TryGetValue<string>(out var s)) return s;
        // некоторые модели отдают content массивом частей
        if (content is JsonArray parts)
            return string.Concat(parts.Select(p => Str(p?["text"]) ?? ""));
        throw new PolzaException("Пустой ответ модели");
    }

    public async Task<IReadOnlyList<ModelInfo>> ListModelsAsync(CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, "models");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new PolzaException(ErrorMessage(text, (int)resp.StatusCode), (int)resp.StatusCode);
        return ParseModels(text);
    }

    /// <summary>Один шаг чата с инструментами (OpenAI tool calling). Возвращает сообщение ассистента целиком.</summary>
    public async Task<JsonObject> ChatWithToolsAsync(string model, JsonArray messages, JsonArray tools, CancellationToken ct = default)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["temperature"] = 0.4,
            ["messages"] = messages.DeepClone(),
            ["tools"] = tools.DeepClone(),
            ["tool_choice"] = "auto"
        };
        var json = await SendJsonAsync(HttpMethod.Post, "chat/completions", body, ct).ConfigureAwait(false);
        ReportCost(json);
        var msg = At(At(json, "choices") is JsonArray c && c.Count > 0 ? c[0] : null, "message") as JsonObject;
        return msg?.DeepClone() as JsonObject ?? throw new PolzaException("Пустой ответ модели");
    }

    /// <summary>Генерация картинки. Возвращает байты изображения (PNG/JPEG/WebP).</summary>
    public async Task<byte[]> GenerateImageAsync(string model, string prompt, CancellationToken ct = default)
    {
        var body = new JsonObject { ["model"] = model, ["prompt"] = prompt, ["n"] = 1 };
        var json = await SendJsonAsync(HttpMethod.Post, "images/generations", body, ct).ConfigureAwait(false);

        // долгая генерация: Polza отвечает status=pending и id, результат забираем опросом
        var deadline = DateTime.UtcNow.AddMinutes(5);
        while (Str(At(json, "status")) is "pending" or "processing")
        {
            var id = Str(At(json, "id")) ?? throw new PolzaException("Polza: нет id генерации");
            if (DateTime.UtcNow > deadline) throw new PolzaException("Polza: картинка генерируется слишком долго");
            await Task.Delay(PollInterval, ct).ConfigureAwait(false);
            json = await SendJsonAsync(HttpMethod.Get, $"media/{id}", null, ct).ConfigureAwait(false);
        }
        if (Str(At(json, "status")) is "failed" or "cancelled")
            throw new PolzaException("Polza: " + (Str(At(At(json, "error"), "message")) ?? "генерация не удалась"));

        ReportCost(json);
        var data = At(json, "data");
        var item = data is JsonArray arr ? arr.FirstOrDefault() : data;
        var b64 = Str(At(item, "b64_json"));
        if (!string.IsNullOrEmpty(b64)) return Convert.FromBase64String(b64);
        var url = Str(At(item, "url")) ?? throw new PolzaException("Polza: в ответе нет картинки");
        if (url.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            return Convert.FromBase64String(url[(url.IndexOf(',') + 1)..]);
        // ссылка на хранилище открывается без ключа
        return await _http.GetByteArrayAsync(url, ct).ConfigureAwait(false);
    }

    /// <summary>Распознавание речи. Аудио передаётся как data URL.</summary>
    public async Task<string> TranscribeAsync(byte[] audio, string mimeType, string model, string? language = null, CancellationToken ct = default)
    {
        var body = new JsonObject
        {
            ["model"] = model,
            ["file"] = $"data:{mimeType};base64,{Convert.ToBase64String(audio)}"
        };
        if (!string.IsNullOrEmpty(language)) body["language"] = language;
        var json = await SendJsonAsync(HttpMethod.Post, "audio/transcriptions", body, ct).ConfigureAwait(false);
        ReportCost(json);
        return (Str(At(json, "text")) ?? "").Trim();
    }

    /// <summary>Сколько рублей можно потратить сейчас (поле available из /api/v2/balance).</summary>
    public async Task<double> GetBalanceAsync(CancellationToken ct = default)
    {
        var url = new Uri(_http.BaseAddress!, "../v2/balance");
        var json = await SendJsonAsync(HttpMethod.Get, url.ToString(), null, ct).ConfigureAwait(false);
        var value = Str(At(json, "available")) ?? Str(At(json, "amount"));
        return double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)
            ? d
            : At(json, "available") is JsonValue v && v.TryGetValue<double>(out var n) ? n : 0;
    }

    private async Task<JsonNode?> SendJsonAsync(HttpMethod method, string path, JsonObject? body, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(method, path);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        if (body != null) req.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        using var resp = await _http.SendAsync(req, ct).ConfigureAwait(false);
        var text = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new PolzaException(ErrorMessage(text, (int)resp.StatusCode), (int)resp.StatusCode);
        return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);
    }

    private void ReportCost(JsonNode? json)
    {
        var cost = CostOf(json);
        if (cost > 0) _onCost?.Invoke(cost);
    }

    public static double CostOf(JsonNode? json)
    {
        var usage = At(json, "usage");
        foreach (var key in new[] { "cost_rub", "cost" })
        {
            if (At(usage, key) is JsonValue v)
            {
                if (v.TryGetValue<double>(out var d)) return d;
                if (v.TryGetValue<string>(out var s) &&
                    double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d)) return d;
            }
        }
        return 0;
    }

    public static IReadOnlyList<ModelInfo> ParseModels(string json)
    {
        var list = new List<ModelInfo>();
        if (JsonNode.Parse(json)?["data"] is not JsonArray data) return list;
        foreach (var m in data)
        {
            var id = Str(m?["id"]);
            if (string.IsNullOrEmpty(id)) continue;
            var name = Str(m?["name"]) ?? id;
            var type = Str(m?["type"]) ?? "chat";
            list.Add(new ModelInfo(id, name, type));
        }
        return list.OrderBy(m => m.Id, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static JsonNode? At(JsonNode? n, string key) => n is JsonObject o ? o[key] : null;

    private static string? Str(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static string ErrorMessage(string body, int status)
    {
        try
        {
            var node = JsonNode.Parse(body);
            var msg = Str(At(At(node, "error"), "message")) ?? Str(At(node, "message")) ?? Str(At(node, "error"));
            if (!string.IsNullOrWhiteSpace(msg)) return $"Polza {status}: {msg}";
        }
        catch (JsonException) { }
        return status switch
        {
            401 => "Polza: неверный API-ключ",
            402 => "Polza: недостаточно средств на балансе",
            429 => "Polza: слишком много запросов, попробуйте позже",
            _ => $"Polza: ошибка {status}"
        };
    }
}
