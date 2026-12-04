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

    public PolzaClient(string apiKey, HttpClient? http = null, string? baseUrl = null)
    {
        _apiKey = apiKey;
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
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

    private static string? Str(JsonNode? n) =>
        n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static string ErrorMessage(string body, int status)
    {
        try
        {
            var node = JsonNode.Parse(body);
            var msg = Str(node?["error"]?["message"]) ?? Str(node?["message"]) ?? Str(node?["error"]);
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
