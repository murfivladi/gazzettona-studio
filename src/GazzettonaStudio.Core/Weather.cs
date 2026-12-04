using System.Globalization;
using System.Text.Json.Nodes;

namespace GazzettonaStudio.Core;

public sealed class WeatherInfo
{
    public DateTime Date { get; set; }
    public double TempMin { get; set; }
    public double TempMax { get; set; }
    /// <summary>Код погоды WMO из Open-Meteo.</summary>
    public int Code { get; set; }
    /// <summary>Шуточный комментарий ИИ в двух языках (может быть пустым).</summary>
    public LocalizedText Comment { get; set; } = new();
}

/// <summary>Реальный прогноз для Таормины из бесплатного API Open-Meteo (без ключа).</summary>
public static class WeatherService
{
    public const double Latitude = 37.8516;
    public const double Longitude = 15.2853;

    public static string BuildUrl(DateTime date)
    {
        var d = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return "https://api.open-meteo.com/v1/forecast" +
               $"?latitude={Latitude.ToString(CultureInfo.InvariantCulture)}&longitude={Longitude.ToString(CultureInfo.InvariantCulture)}" +
               "&daily=weather_code,temperature_2m_max,temperature_2m_min&timezone=Europe%2FRome" +
               $"&start_date={d}&end_date={d}";
    }

    /// <summary>Open-Meteo отдаёт прогноз примерно на 16 дней вперёд и историю в пределах ~3 месяцев.</summary>
    public static bool IsAvailableFor(DateTime date, DateTime today) =>
        date.Date >= today.Date.AddDays(-90) && date.Date <= today.Date.AddDays(15);

    public static async Task<WeatherInfo?> FetchAsync(HttpClient http, DateTime date, CancellationToken ct = default)
    {
        if (!IsAvailableFor(date, DateTime.Today)) return null;
        var json = await http.GetStringAsync(BuildUrl(date), ct).ConfigureAwait(false);
        return Parse(json, date);
    }

    public static WeatherInfo? Parse(string json, DateTime date)
    {
        var daily = JsonNode.Parse(json)?["daily"];
        if (daily == null) return null;
        double? First(string key) => daily[key] is JsonArray a && a.Count > 0 && a[0] is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;
        var max = First("temperature_2m_max");
        var min = First("temperature_2m_min");
        var code = First("weather_code");
        if (max == null || min == null || code == null) return null;
        return new WeatherInfo { Date = date.Date, TempMax = max.Value, TempMin = min.Value, Code = (int)code.Value };
    }

    public static string Describe(int code, string lang)
    {
        bool ru = lang == Lang.Ru;
        return code switch
        {
            0 => ru ? "ясно" : "sereno",
            1 or 2 => ru ? "переменная облачность" : "poco nuvoloso",
            3 => ru ? "пасмурно" : "coperto",
            45 or 48 => ru ? "туман" : "nebbia",
            >= 51 and <= 57 => ru ? "морось" : "pioviggine",
            >= 61 and <= 67 => ru ? "дождь" : "pioggia",
            >= 71 and <= 77 => ru ? "снег" : "neve",
            >= 80 and <= 82 => ru ? "ливни" : "rovesci",
            85 or 86 => ru ? "снегопад" : "nevicate",
            >= 95 => ru ? "гроза" : "temporale",
            _ => ru ? "погода непредсказуема" : "tempo imprevedibile"
        };
    }

    /// <summary>Короткая строка для шапки: «sereno, 14–19 °C — «шутка»».</summary>
    public static string Short(WeatherInfo w, string lang, bool withComment = true)
    {
        var text = $"{Describe(w.Code, lang)}, {Math.Round(w.TempMin):0}–{Math.Round(w.TempMax):0} °C";
        var comment = w.Comment.Get(lang);
        return withComment && !string.IsNullOrWhiteSpace(comment) ? $"{text} — «{comment.Trim().Trim('«', '»', '"')}»" : text;
    }

    /// <summary>Описание прогноза для ИИ (на русском, модели всё равно).</summary>
    public static string ForPrompt(WeatherInfo w) =>
        $"Прогноз в Таормине на {w.Date:dd.MM.yyyy}: {Describe(w.Code, Lang.Ru)}, от {Math.Round(w.TempMin):0} до {Math.Round(w.TempMax):0} °C.";
}
