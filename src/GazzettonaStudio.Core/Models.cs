using System.Text.Json.Serialization;

namespace GazzettonaStudio.Core;

/// <summary>Текст в двух языковых версиях выпуска.</summary>
public sealed class LocalizedText
{
    public string It { get; set; } = "";
    public string Ru { get; set; } = "";

    public LocalizedText() { }
    public LocalizedText(string it, string ru) { It = it; Ru = ru; }

    public string Get(string lang) => lang == Lang.Ru ? Ru : It;

    public void Set(string lang, string value)
    {
        if (lang == Lang.Ru) Ru = value; else It = value;
    }

    public LocalizedText Clone() => new(It, Ru);
}

public static class Lang
{
    public const string It = "it";
    public const string Ru = "ru";
    public static string Other(string lang) => lang == Ru ? It : Ru;
    public static string Name(string lang) => lang == Ru ? "русский" : "итальянский";
}

public sealed class Issue
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public int Number { get; set; } = 1;
    public DateTime Date { get; set; } = DateTime.Today;
    public string ThemeId { get; set; } = Themes.Classica;
    public string MastheadId { get; set; } = Mastheads.Classica;
    public LocalizedText Motto { get; set; } = new("Quotidiano irregolare di verità discutibili", "Нерегулярная газета сомнительных истин");
    public LocalizedText Price { get; set; } = new("Prezzo: un cannolo", "Цена: один канноло");
    public string City { get; set; } = "Taormina";
    public List<Page> Pages { get; set; } = new();
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
    /// <summary>Погода в Таормине на дату выпуска (Open-Meteo) и шутка от ИИ.</summary>
    public WeatherInfo? Weather { get; set; }
    /// <summary>Сколько рублей Polza потрачено на этот выпуск.</summary>
    public double SpentRub { get; set; }
    /// <summary>Свои темы, использованные в выпуске (копии из библиотеки).</summary>
    public List<CustomTheme> CustomThemes { get; set; } = new();

    [JsonIgnore]
    public IEnumerable<Block> AllBlocks => Pages.SelectMany(p => p.Blocks);

    public Block? FindBlock(string id) => AllBlocks.FirstOrDefault(b => b.Id == id);

    public Page? PageOf(string blockId) => Pages.FirstOrDefault(p => p.Blocks.Any(b => b.Id == blockId));
}

public sealed class Page
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    /// <summary>Тема страницы; пусто — тема выпуска.</summary>
    public string? ThemeId { get; set; }
    /// <summary>Свободный холст: блоки стоят по своим рамкам (Block.Frame), а не по сетке.</summary>
    public bool Free { get; set; }
    public List<Block> Blocks { get; set; } = new();
}

public sealed class Block
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..10];
    public string Rubric { get; set; } = Rubrics.News;
    public LocalizedText Kicker { get; set; } = new();
    public LocalizedText Headline { get; set; } = new();
    public LocalizedText Body { get; set; } = new();
    /// <summary>Путь к картинке относительно папки выпуска (images/...).</summary>
    public string? ImageFile { get; set; }
    /// <summary>Описание картинки для генерации (на английском).</summary>
    public string? ImagePrompt { get; set; }
    /// <summary>Ширина в колонках: 1–3.</summary>
    public int Span { get; set; } = 1;
    /// <summary>Игра в блоке (кроссворд, судоку или ответы к прошлому выпуску).</summary>
    public GameData? Game { get; set; }
    /// <summary>Положение на свободном холсте (используется, только если страница в режиме Free).</summary>
    public BlockFrame? Frame { get; set; }

    public LocalizedText Field(string field) => field switch
    {
        "kicker" => Kicker,
        "headline" => Headline,
        "body" => Body,
        _ => throw new ArgumentException($"Unknown field {field}")
    };

    public bool IsEmpty(string lang) =>
        string.IsNullOrWhiteSpace(Headline.Get(lang)) && string.IsNullOrWhiteSpace(Body.Get(lang));

    public Block CloneBlock() => new()
    {
        Rubric = Rubric,
        Kicker = Kicker.Clone(),
        Headline = Headline.Clone(),
        Body = Body.Clone(),
        ImageFile = ImageFile,
        ImagePrompt = ImagePrompt,
        Span = Span,
        Frame = Frame?.Clone()
    };
}
