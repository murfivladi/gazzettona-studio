namespace GazzettonaStudio.Core;

public sealed record RubricInfo(string Id, string NameRu, string NameIt, string KickerIt, string KickerRu, string Tone, int DefaultSpan, string ImageStyle);

/// <summary>Справочник рубрик газеты.</summary>
public static class Rubrics
{
    public const string News = "news";
    public const string Humor = "humor";
    public const string Horoscope = "horoscope";
    public const string Weather = "weather";
    public const string Games = "games";
    public const string Recipe = "recipe";
    public const string Tips = "tips";
    public const string Agenda = "agenda";
    public const string Custom = "custom";

    public static readonly IReadOnlyList<RubricInfo> All = new List<RubricInfo>
    {
        new(News, "Новости / главная тема", "Notizie", "Cronaca", "Хроника",
            "ироничный псевдосерьёзный газетный стиль: важным тоном о забавных мелочах", 3, "vintage newspaper engraving, black and white cross-hatching"),
        new(Humor, "Юмор и карикатуры", "Umorismo", "Umorismo", "Юмор",
            "смешной, абсурдный, добрый юмор", 1, "funny cartoon caricature, bold clean ink lines, light watercolor"),
        new(Horoscope, "Гороскоп", "Oroscopo", "L'oroscopo", "Гороскоп",
            "шуточный и тёплый, короткие предсказания", 1, "vintage astrological illustration, engraving style, stars and zodiac ornaments"),
        new(Weather, "Погода", "Meteo", "Meteo", "Погода",
            "короткий прогноз с шуточным комментарием", 1, "retro weather map illustration, sun and clouds over Taormina, playful"),
        new(Games, "Игры", "Giochi", "Giochi", "Игры",
            "игривый: загадки, викторина, ребус словами", 1, "playful puzzle illustration, ink drawing"),
        new(Recipe, "Рецепт", "Ricetta", "La ricetta", "Рецепт",
            "тёплый, домашний, по шагам", 1, "warm watercolor food illustration on paper"),
        new(Tips, "Советы", "Consigli", "Consigli", "Советы",
            "дружеский, практичный, с лёгкой иронией", 1, "simple charming ink illustration"),
        new(Agenda, "Афиша", "Agenda", "Agenda", "Афиша",
            "бодрый анонс событий", 1, "vintage Italian poster illustration"),
        new(Custom, "Своя рубрика", "Rubrica", "Rubrica", "Рубрика",
            "живой газетный стиль", 1, "vintage newspaper illustration"),
    };

    public static RubricInfo Get(string id) => All.FirstOrDefault(r => r.Id == id) ?? All[^1];

    public static Block NewBlock(string rubricId)
    {
        var r = Get(rubricId);
        return new Block
        {
            Rubric = r.Id,
            Kicker = new LocalizedText(r.KickerIt, r.KickerRu),
            Span = r.DefaultSpan
        };
    }
}

public sealed record ThemeInfo(string Id, string Name);

public static class Themes
{
    public const string Classica = "classica";
    public const string Moderna = "moderna";
    public const string Tabloid = "tabloid";

    public static readonly IReadOnlyList<ThemeInfo> All = new List<ThemeInfo>
    {
        new(Classica, "Classica"),
        new(Moderna, "Moderna"),
        new(Tabloid, "Tabloid"),
    };
}

public static class Mastheads
{
    public const string Classica = "classica";
    public const string Moderna = "moderna";
    public const string Tabloid = "tabloid";

    public static readonly IReadOnlyList<ThemeInfo> All = new List<ThemeInfo>
    {
        new(Classica, "A · Classica"),
        new(Moderna, "B · Moderna"),
        new(Tabloid, "C · Tabloid"),
    };
}

public static class IssueFactory
{
    /// <summary>Пустой выпуск со стартовым набором рубрик на 5 страницах.</summary>
    public static Issue CreateDefault(int number)
    {
        var issue = new Issue { Number = number, Date = DateTime.Today };
        issue.Pages.Add(PageOf(Rubrics.News, Rubrics.Weather, Rubrics.Humor, Rubrics.Horoscope));
        issue.Pages.Add(PageOf(Rubrics.News, Rubrics.News, Rubrics.Tips));
        issue.Pages.Add(PageOf(Rubrics.Humor, Rubrics.Humor, Rubrics.Humor));
        issue.Pages.Add(PageOf(Rubrics.Horoscope, Rubrics.Games, Rubrics.Games));
        issue.Pages.Add(PageOf(Rubrics.Recipe, Rubrics.Tips, Rubrics.Agenda));
        return issue;
    }

    /// <summary>Новый выпуск на основе существующего: та же структура, тема и шапка.</summary>
    public static Issue DuplicateAsBase(Issue source, int number)
    {
        var issue = new Issue
        {
            Number = number,
            Date = DateTime.Today,
            ThemeId = source.ThemeId,
            CustomThemes = source.CustomThemes.Select(t => t.Clone()).ToList(),
            MastheadId = source.MastheadId,
            Motto = source.Motto.Clone(),
            Price = source.Price.Clone(),
            City = source.City
        };
        foreach (var p in source.Pages)
        {
            var np = new Page { ThemeId = p.ThemeId, Free = p.Free };
            foreach (var b in p.Blocks)
            {
                if (b.Game?.Kind == GameKinds.Answers) continue; // ответы к старым играм не повторяем
                np.Blocks.Add(b.CloneBlock()); // картинки копирует IssueStore.Duplicate; игры — новые
            }
            issue.Pages.Add(np);
        }
        return issue;
    }

    private static Page PageOf(params string[] rubrics)
    {
        var page = new Page();
        foreach (var r in rubrics) page.Blocks.Add(Rubrics.NewBlock(r));
        return page;
    }
}
