using System.Globalization;
using System.Net;
using System.Text;

namespace GazzettonaStudio.Core;

public sealed class RenderOptions
{
    /// <summary>Режим редактора: contenteditable, подсказки, выделение.</summary>
    public bool Editable { get; init; }
    /// <summary>Адрес папки выпуска для картинок (например https://issue.gazzettona/).</summary>
    public string IssueBaseUrl { get; init; } = "";
    /// <summary>Адрес папки со скриптом и стилями редактора (https://app.gazzettona/).</summary>
    public string AppBaseUrl { get; init; } = "";
    /// <summary>Брать уменьшенные копии картинок из _light/ (для лёгкого PDF).</summary>
    public bool LightImages { get; init; }
    /// <summary>Чёрно-белая версия для домашнего принтера: чёрный текст на белом, без цветных плашек, фото в оттенках серого.</summary>
    public bool BlackWhite { get; init; }

    public static string LightImagePath(string imageFile) => "_light/" + imageFile + ".jpg";
}

/// <summary>Собирает HTML-вёрстку выпуска: страницы A4, шапка, рубрики по сетке темы.</summary>
public static class Renderer
{
    public const string FontsUrl =
        "https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&family=Old+Standard+TT:ital,wght@0,400;0,700;1,400&family=Oswald:wght@500;700&family=Playfair+Display:ital,wght@0,700;0,900;1,700;1,900&family=UnifrakturMaguntia&display=swap";

    public static string Render(Issue issue, string lang, RenderOptions options)
    {
        var sb = new StringBuilder();
        sb.Append("<!doctype html><html lang=\"").Append(lang).Append("\"><head><meta charset=\"utf-8\">");
        sb.Append("<title>").Append(E($"La Gazzettona · N. {issue.Number}")).Append("</title>");
        sb.Append("<link rel=\"stylesheet\" href=\"").Append(E(FontsUrl)).Append("\">");
        // шрифты своих тем — отдельными ссылками, чтобы один неудачный не ломал остальные
        foreach (var param in issue.CustomThemes.SelectMany(t => t.FontNames()).Distinct()
                     .Select(n => Fonts.Get(n).GoogleParam).Where(p => p != null).Distinct())
            sb.Append("<link rel=\"stylesheet\" href=\"").Append(E("https://fonts.googleapis.com/css2?" + param + "&display=swap")).Append("\">");
        sb.Append("<style>").Append(Css.Base).Append(Css.Themes).Append(Css.Mastheads);
        foreach (var t in issue.CustomThemes) sb.Append(t.ToCss());
        if (options.BlackWhite) sb.Append(Css.BlackWhite);
        sb.Append("</style>");
        sb.Append("</head><body class=\"").Append(options.Editable ? "editable" : "static").Append("\">");

        for (int i = 0; i < issue.Pages.Count; i++)
            RenderPage(sb, issue, issue.Pages[i], i, lang, options);

        if (!string.IsNullOrEmpty(options.AppBaseUrl))
            sb.Append("<script src=\"").Append(E(options.AppBaseUrl)).Append("editor.js\"></script>");
        sb.Append("</body></html>");
        return sb.ToString();
    }

    private static void RenderPage(StringBuilder sb, Issue issue, Page page, int index, string lang, RenderOptions o)
    {
        var theme = page.ThemeId ?? issue.ThemeId;
        sb.Append("<section class=\"page ").Append(E(ThemeCatalog.PageClass(issue, theme))).Append("\" data-page=\"").Append(E(page.Id))
          .Append("\" data-index=\"").Append(index).Append("\">");

        if (index == 0) RenderMasthead(sb, issue, lang, o);
        else
        {
            sb.Append("<div class=\"running\"><span>La Gazzettona di Vladone</span><span>")
              .Append(E(IssueLabel(issue, lang))).Append("</span><span>")
              .Append(E(lang == Lang.Ru ? $"стр. {index + 1}" : $"pag. {index + 1}"))
              .Append("</span></div>");
        }

        if (page.Free) FreeCanvas.EnsureFrames(page, index);
        sb.Append(page.Free ? "<div class=\"grid free\">" : "<div class=\"grid\">");
        for (int b = 0; b < page.Blocks.Count; b++)
            RenderBlock(sb, page.Blocks[b], lang, o, lead: index == 0 && b == 0 && !page.Free, free: page.Free);
        sb.Append("</div></section>");
    }

    private static void RenderBlock(StringBuilder sb, Block block, string lang, RenderOptions o, bool lead, bool free = false)
    {
        var f = free ? block.Frame : null;
        var span = f != null ? FreeCanvas.SpanOf(f) : Math.Clamp(block.Span, 1, 3);
        sb.Append("<article class=\"block rubric-").Append(E(block.Rubric)).Append(" span-").Append(span)
          .Append(lead ? " lead" : "").Append("\" style=\"--span:").Append(span);
        if (f != null)
            sb.Append(";left:").Append(Mm(f.X)).Append(";top:").Append(Mm(f.Y)).Append(";width:").Append(Mm(f.W))
              .Append(";height:").Append(Mm(f.H)).Append(";z-index:").Append(f.Z)
              .Append(";transform:rotate(").Append(f.Rotate.ToString("0.#", CultureInfo.InvariantCulture)).Append("deg)");
        sb.Append("\" data-block=\"").Append(E(block.Id)).Append("\">");

        Field(sb, "div", "kicker", block.Kicker.Get(lang), o, lang == Lang.Ru ? "Рубрика" : "Rubrica");

        if (!string.IsNullOrEmpty(block.ImageFile))
        {
            sb.Append("<figure class=\"img\"><img alt=\"\" src=\"")
              .Append(E(o.IssueBaseUrl + (o.LightImages ? RenderOptions.LightImagePath(block.ImageFile) : block.ImageFile))).Append("\"></figure>");
        }

        Field(sb, "h2", "headline", block.Headline.Get(lang), o, lang == Lang.Ru ? "Заголовок" : "Titolo");

        if (block.Game != null) RenderGame(sb, block.Game, lang, answersMode: false);

        var body = block.Body.Get(lang);
        if (o.Editable || !string.IsNullOrWhiteSpace(body))
        {
            sb.Append("<div class=\"body\" data-field=\"body\"");
            if (o.Editable)
                sb.Append(" contenteditable=\"true\" spellcheck=\"true\" data-ph=\"")
                  .Append(lang == Lang.Ru ? "Текст статьи" : "Testo dell'articolo").Append('"');
            sb.Append('>');
            foreach (var para in Paragraphs(body))
                sb.Append("<p>").Append(E(para)).Append("</p>");
            sb.Append("</div>");
        }
        sb.Append("</article>");
    }

    // ───────────── Игры ─────────────

    private static void RenderGame(StringBuilder sb, GameData game, string lang, bool answersMode)
    {
        bool ru = lang == Lang.Ru;
        switch (game.Kind)
        {
            case GameKinds.Crossword when game.Crossword(lang) is { Entries.Count: > 0 } xw:
                RenderCrossword(sb, xw, lang, withLetters: answersMode);
                if (!answersMode) RenderClues(sb, xw, lang);
                break;

            case GameKinds.Sudoku when game.Sudoku != null:
                RenderSudoku(sb, answersMode ? game.Sudoku.Solution : game.Sudoku.Puzzle);
                break;

            case GameKinds.Answers when game.Answers != null:
                sb.Append("<div class=\"answers\">");
                foreach (var g in game.Answers)
                {
                    var title = g.Kind == GameKinds.Crossword ? (ru ? "Кроссворд" : "Cruciverba") : (ru ? "Судоку" : "Sudoku");
                    sb.Append("<div class=\"ans-title\">").Append(E(title)).Append("</div>");
                    RenderGame(sb, g, lang, answersMode: true);
                }
                sb.Append("</div>");
                break;
        }
    }

    private static void RenderCrossword(StringBuilder sb, CrosswordData xw, string lang, bool withLetters)
    {
        var grid = xw.Grid();
        var numbers = xw.Entries.GroupBy(e => (e.Row, e.Col)).ToDictionary(g => g.Key, g => g.First().Number);
        sb.Append("<div class=\"xw\" style=\"grid-template-columns:repeat(").Append(xw.Cols).Append(",1fr)\">");
        for (int r = 0; r < xw.Rows; r++)
        for (int c = 0; c < xw.Cols; c++)
        {
            if (grid[r, c] == '\0') { sb.Append("<i class=\"b\"></i>"); continue; }
            sb.Append("<i>");
            if (numbers.TryGetValue((r, c), out var n)) sb.Append("<span class=\"n\">").Append(n).Append("</span>");
            if (withLetters) sb.Append("<span class=\"l\">").Append(E(grid[r, c].ToString())).Append("</span>");
            sb.Append("</i>");
        }
        sb.Append("</div>");
    }

    private static void RenderClues(StringBuilder sb, CrosswordData xw, string lang)
    {
        bool ru = lang == Lang.Ru;
        sb.Append("<div class=\"clues\">");
        foreach (var across in new[] { true, false })
        {
            sb.Append("<b>").Append(across ? (ru ? "По горизонтали" : "Orizzontali") : (ru ? "По вертикали" : "Verticali")).Append("</b>");
            foreach (var e in xw.Entries.Where(e => e.Across == across).OrderBy(e => e.Number))
                sb.Append("<span>").Append(e.Number).Append(". ").Append(E(e.Clue)).Append(" (").Append(e.Answer.Length).Append(")</span>");
        }
        sb.Append("</div>");
    }

    private static void RenderSudoku(StringBuilder sb, string digits)
    {
        if (digits.Length != 81) return;
        sb.Append("<div class=\"sdk\">");
        for (int i = 0; i < 81; i++)
        {
            int r = i / 9, c = i % 9;
            var cls = (c is 2 or 5 ? "r" : "") + (r is 2 or 5 ? " d" : "");
            sb.Append("<i class=\"").Append(cls.Trim()).Append("\">");
            if (digits[i] != '0') sb.Append(digits[i]);
            sb.Append("</i>");
        }
        sb.Append("</div>");
    }

    private static void Field(StringBuilder sb, string tag, string field, string text, RenderOptions o, string placeholder)
    {
        if (!o.Editable && string.IsNullOrWhiteSpace(text)) return;
        sb.Append('<').Append(tag).Append(" class=\"").Append(field).Append("\" data-field=\"").Append(field).Append('"');
        if (o.Editable)
            sb.Append(" contenteditable=\"true\" spellcheck=\"true\" data-ph=\"").Append(E(placeholder)).Append('"');
        sb.Append('>').Append(E(text.Trim())).Append("</").Append(tag).Append('>');
    }

    private static void IssueField(StringBuilder sb, string field, string text, RenderOptions o)
    {
        sb.Append("<span data-scope=\"issue\" data-field=\"").Append(field).Append('"');
        if (o.Editable) sb.Append(" contenteditable=\"true\" data-ph=\"…\"");
        sb.Append('>').Append(E(text)).Append("</span>");
    }

    private static void RenderMasthead(StringBuilder sb, Issue issue, string lang, RenderOptions o)
    {
        var date = FormatDate(issue.Date, lang);
        var label = IssueLabel(issue, lang);
        var meteo = issue.Weather == null ? null : (lang == Lang.Ru ? "Погода: " : "Meteo: ") + WeatherService.Short(issue.Weather, lang);
        switch (issue.MastheadId)
        {
            case Mastheads.Moderna:
                sb.Append("<header class=\"mh mh-moderna\"><div class=\"mh-logo\">G</div><div class=\"mh-text\">")
                  .Append("<div class=\"mh-title\">La Gazzettona</div><div class=\"mh-sub\">di Vladone · ")
                  .Append(E(issue.City)).Append(" · ").Append(E(label)).Append(" · ").Append(E(date))
                  .Append("</div><div class=\"mh-motto\">");
                IssueField(sb, "motto", issue.Motto.Get(lang), o);
                sb.Append(" · ");
                IssueField(sb, "price", issue.Price.Get(lang), o);
                sb.Append("</div>");
                if (meteo != null) sb.Append("<div class=\"mh-meteo\">").Append(E(meteo)).Append("</div>");
                sb.Append("</div></header>");
                break;

            case Mastheads.Tabloid:
                sb.Append("<header class=\"mh mh-tabloid\"><div class=\"mh-box\"><span class=\"mh-pre\">LA GAZZETTONA DI</span>")
                  .Append("<span class=\"mh-title\">VLADONE!</span></div><div class=\"mh-side\"><span class=\"mh-flag\">")
                  .Append(lang == Lang.Ru ? "ЭКСКЛЮЗИВ!" : "ESCLUSIVO!").Append("</span><span>")
                  .Append(E(label)).Append(" · ").Append(E(issue.City)).Append("</span><span>")
                  .Append(E(date)).Append("</span><span class=\"mh-red\">");
                IssueField(sb, "motto", issue.Motto.Get(lang), o);
                sb.Append("</span><span>");
                IssueField(sb, "price", issue.Price.Get(lang), o);
                sb.Append("</span>");
                if (meteo != null) sb.Append("<span class=\"mh-meteo\">").Append(E(meteo)).Append("</span>");
                sb.Append("</div></header>");
                break;

            default:
                sb.Append("<header class=\"mh mh-classica\"><div class=\"mh-folio\"><span>")
                  .Append(E(AnnoLabel(issue, lang))).Append(" · ").Append(E(label)).Append("</span><span>")
                  .Append(E(issue.City.ToUpperInvariant())).Append("</span><span>");
                IssueField(sb, "price", issue.Price.Get(lang), o);
                sb.Append("</span></div><div class=\"mh-title\">La Gazzettona di Vladone</div><div class=\"mh-rule\"><span>");
                IssueField(sb, "motto", issue.Motto.Get(lang), o);
                sb.Append("</span><span>").Append(E(date)).Append("</span></div>");
                if (meteo != null) sb.Append("<div class=\"mh-meteo\">").Append(E(meteo)).Append("</div>");
                sb.Append("</header>");
                break;
        }
    }

    public static string IssueLabel(Issue issue, string lang) =>
        lang == Lang.Ru ? $"№ {issue.Number}" : $"N. {issue.Number}";

    public static string AnnoLabel(Issue issue, string lang)
    {
        var year = Math.Max(1, issue.Date.Year - 2025);
        return (lang == Lang.Ru ? "Год " : "Anno ") + Roman(year);
    }

    public static string FormatDate(DateTime date, string lang)
    {
        var culture = CultureInfo.GetCultureInfo(lang == Lang.Ru ? "ru-RU" : "it-IT");
        return date.ToString("d MMMM yyyy", culture);
    }

    public static IEnumerable<string> Paragraphs(string text) =>
        (text ?? "").Replace("\r\n", "\n")
            .Split("\n\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p.Replace('\n', ' '));

    public static string Roman(int n)
    {
        var map = new (int v, string s)[] { (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"),
            (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I") };
        var sb = new StringBuilder();
        foreach (var (v, s) in map)
            while (n >= v) { sb.Append(s); n -= v; }
        return sb.ToString();
    }

    private static string Mm(double v) => v.ToString("0.#", CultureInfo.InvariantCulture) + "mm";

    private static string E(string s) => WebUtility.HtmlEncode(s ?? "");
}
