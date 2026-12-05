using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace GazzettonaStudio.Core;

/// <summary>Шрифт для вёрстки: Google Fonts или системный.</summary>
public sealed record FontInfo(string Name, string Css, string? GoogleParam, bool Cyrillic);

public static class Fonts
{
    public static readonly IReadOnlyList<FontInfo> All = new List<FontInfo>
    {
        G("Old Standard TT", "ital,wght@0,400;0,700;1,400", serif: true),
        G("Playfair Display", "ital,wght@0,400;0,700;0,900;1,700", serif: true),
        G("PT Serif", "ital,wght@0,400;0,700;1,400", serif: true),
        G("Lora", "ital,wght@0,400;0,700;1,400", serif: true),
        G("Merriweather", "ital,wght@0,400;0,700;0,900;1,400", serif: true),
        G("Cormorant Garamond", "ital,wght@0,400;0,700;1,400", serif: true),
        G("Spectral", "ital,wght@0,400;0,700;1,400", serif: true),
        G("Alegreya", "ital,wght@0,400;0,700;0,900;1,400", serif: true),
        G("Roboto Slab", "wght@400;700;900", serif: true),
        G("IBM Plex Serif", "ital,wght@0,400;0,700;1,400", serif: true),
        G("Libre Baskerville", "ital,wght@0,400;0,700;1,400", serif: true, cyr: false),
        G("Abril Fatface", null, serif: true, cyr: false),
        G("Inter", "wght@400;500;600;700;900"),
        G("PT Sans", "ital,wght@0,400;0,700;1,400"),
        G("Montserrat", "ital,wght@0,400;0,700;0,900;1,400"),
        G("Rubik", "ital,wght@0,400;0,700;0,900;1,400"),
        G("Oswald", "wght@400;500;700"),
        G("Russo One", null),
        G("Unbounded", "wght@400;700;900"),
        G("Comfortaa", "wght@400;700"),
        G("Lobster", null),
        G("Bebas Neue", null, cyr: false),
        G("UnifrakturMaguntia", null, cyr: false),
        S("Georgia", "Georgia,serif"),
        S("Times New Roman", "'Times New Roman',serif"),
        S("Segoe UI", "'Segoe UI',sans-serif"),
        S("Arial", "Arial,sans-serif"),
        S("Impact", "Impact,sans-serif"),
        S("Comic Sans MS", "'Comic Sans MS',cursive"),
        S("Consolas", "Consolas,monospace"),
    };

    private static FontInfo G(string name, string? weights, bool serif = false, bool cyr = true) =>
        new(name, $"'{name}',{(serif ? "Georgia,serif" : "'Segoe UI',sans-serif")}",
            "family=" + name.Replace(' ', '+') + (weights == null ? "" : ":" + weights), cyr);

    private static FontInfo S(string name, string css) => new(name, css, null, true);

    public static FontInfo Get(string? name) => All.FirstOrDefault(f => f.Name == name) ?? All[0];
}

/// <summary>Своя тема: цвета, шрифты и размеры поверх одной из встроенных тем.</summary>
public sealed class CustomTheme
{
    public string Id { get; set; } = "my-" + Guid.NewGuid().ToString("N")[..6];
    public string Name { get; set; } = "Моя тема";
    /// <summary>Встроенная тема, от которой берутся линейки и характер вёрстки.</summary>
    public string BaseId { get; set; } = Themes.Classica;
    public string Paper { get; set; } = "#FBF8F1";
    public string Ink { get; set; } = "#1F1A14";
    public string Accent { get; set; } = "#9E1B1B";
    /// <summary>Плашка под рубрикой (в стиле таблоида); пусто — без плашки.</summary>
    public string Highlight { get; set; } = "";
    public string HeadFont { get; set; } = "Playfair Display";
    public string BodyFont { get; set; } = "PT Serif";
    public string KickerFont { get; set; } = "Inter";
    public int HeadWeight { get; set; } = 700;
    public bool HeadItalic { get; set; }
    public bool HeadUppercase { get; set; }
    public double HeadScale { get; set; } = 1.0;
    public double BodyScale { get; set; } = 1.0;
    /// <summary>Линейки: double, solid, thick, none.</summary>
    public string Rule { get; set; } = "solid";
    public string LeadAlign { get; set; } = "left";
    /// <summary>Шрифт заголовка газеты в шапке; пусто — как у шапки.</summary>
    public string? MastheadFont { get; set; }

    public CustomTheme Clone() => (CustomTheme)MemberwiseClone();

    public void Normalize()
    {
        if (!Themes.All.Any(t => t.Id == BaseId)) BaseId = Themes.Classica;
        Paper = Color(Paper, "#FFFFFF"); Ink = Color(Ink, "#111111"); Accent = Color(Accent, Ink);
        Highlight = string.IsNullOrWhiteSpace(Highlight) ? "" : Color(Highlight, "");
        HeadFont = Fonts.Get(HeadFont).Name; BodyFont = Fonts.Get(BodyFont).Name; KickerFont = Fonts.Get(KickerFont).Name;
        if (MastheadFont != null && Fonts.All.All(f => f.Name != MastheadFont)) MastheadFont = null;
        HeadWeight = HeadWeight >= 850 ? 900 : HeadWeight >= 550 ? 700 : 400;
        HeadScale = Math.Clamp(HeadScale, 0.6, 1.6);
        BodyScale = Math.Clamp(BodyScale, 0.8, 1.3);
        if (Rule is not ("double" or "solid" or "thick" or "none")) Rule = "solid";
        if (LeadAlign is not ("left" or "center")) LeadAlign = "left";
        if (string.IsNullOrWhiteSpace(Name)) Name = "Моя тема";
        Id = Regex.Replace(Id ?? "", "[^a-zA-Z0-9-]", "");
        if (!Id.StartsWith("my-")) Id = "my-" + Guid.NewGuid().ToString("N")[..6];
    }

    private static string Color(string? c, string fallback) =>
        c != null && Regex.IsMatch(c.Trim(), "^#([0-9a-fA-F]{6}|[0-9a-fA-F]{3})$") ? c.Trim().ToUpperInvariant() : fallback;

    public static CustomTheme From(string baseId) => baseId switch
    {
        Themes.Moderna => new() { BaseId = baseId, Name = "Moderna (копия)", Paper = "#FFFFFF", Ink = "#1B1B1B", Accent = "#9E1B1B", HeadFont = "Playfair Display", BodyFont = "Inter", KickerFont = "Inter", Rule = "solid" },
        Themes.Tabloid => new() { BaseId = baseId, Name = "Tabloid (копия)", Paper = "#FFFFFF", Ink = "#111111", Accent = "#C8102E", Highlight = "#FFD400", HeadFont = "Oswald", BodyFont = "Inter", KickerFont = "Oswald", HeadUppercase = true, Rule = "thick" },
        _ => new() { BaseId = Themes.Classica, Name = "Classica (копия)", Paper = "#FBF8F1", Ink = "#1F1A14", Accent = "#1F1A14", HeadFont = "Old Standard TT", BodyFont = "Old Standard TT", KickerFont = "Old Standard TT", Rule = "double", LeadAlign = "center" },
    };

    /// <summary>CSS темы: переменные и поправки поверх базовой темы.</summary>
    public string ToCss()
    {
        string I(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        string Pt(double v) => I(v) + "pt";
        var c = $".theme-{Id}";
        var rule = Rule switch
        {
            "double" => $"3px double {Ink}", "thick" => $"4px solid {Accent}", "none" => "0", _ => $"2px solid {Accent}"
        };
        var thin = Rule == "none" ? "0" : $"1px solid {(Rule == "double" ? Ink : Mix(Ink))}";
        var sb = new StringBuilder();
        sb.Append(c).Append("{--paper:").Append(Paper).Append(";--ink:").Append(Ink).Append(";--accent:").Append(Accent)
          .Append(";--font-head:").Append(Fonts.Get(HeadFont).Css).Append(";--font-body:").Append(Fonts.Get(BodyFont).Css)
          .Append(";--font-kicker:").Append(Fonts.Get(KickerFont).Css).Append(";--head-weight:").Append(HeadWeight)
          .Append(";--rule:").Append(rule).Append(";--rule-thin:").Append(thin).Append(";--lead-align:").Append(LeadAlign).Append("}\n");
        sb.Append(c).Append(" .headline{font-style:").Append(HeadItalic ? "italic" : "normal")
          .Append(";text-transform:").Append(HeadUppercase ? "uppercase" : "none").Append(";font-size:").Append(Pt(15 * HeadScale)).Append("}\n");
        sb.Append(c).Append(" .span-2 .headline{font-size:").Append(Pt(19 * HeadScale)).Append("}\n");
        sb.Append(c).Append(" .span-3 .headline{font-size:").Append(Pt(24 * HeadScale)).Append("}\n");
        sb.Append(c).Append(" .lead .headline{font-size:").Append(Pt((BaseId == Themes.Tabloid ? 44 : 30) * HeadScale)).Append("}\n");
        sb.Append(c).Append(" .body{font-size:").Append(Pt(9.5 * BodyScale)).Append(";color:var(--ink)}\n");
        sb.Append(c).Append(" .running{color:var(--ink)}\n");
        if (BaseId == Themes.Tabloid)
            sb.Append(c).Append(" .block{border-top-color:").Append(Rule == "none" ? "transparent" : Accent).Append("}\n");
        sb.Append(c).Append(" .kicker{");
        if (Highlight.Length > 0) sb.Append("background:").Append(Highlight).Append(";color:").Append(Ink).Append(";align-self:flex-start;padding:0 1.5mm");
        else sb.Append("background:none;color:var(--accent);padding:0");
        sb.Append("}\n");
        if (MastheadFont != null)
            sb.Append(c).Append(" .mh-title{font-family:").Append(Fonts.Get(MastheadFont).Css).Append("}\n");
        sb.Append(c).Append(" .mh,").Append(c).Append(" .mh-classica .mh-rule{color:var(--ink);border-color:var(--ink)}\n");
        return sb.ToString();
    }

    /// <summary>Светлая версия цвета текста для тонких линеек.</summary>
    private static string Mix(string hex)
    {
        if (hex.Length == 4) hex = "#" + string.Concat(hex[1..].Select(ch => $"{ch}{ch}"));
        int P(int i) => (int.Parse(hex.Substring(i, 2), NumberStyles.HexNumber) + 2 * 0xDD) / 3;
        return $"#{P(1):X2}{P(3):X2}{P(5):X2}";
    }

    public IEnumerable<string> FontNames() =>
        new[] { HeadFont, BodyFont, KickerFont, MastheadFont }.Where(f => f != null).Distinct()!;
}

public static class ThemeCatalog
{
    /// <summary>Темы, из которых можно выбрать в выпуске: встроенные и свои (из выпуска и библиотеки).</summary>
    public static List<ThemeInfo> Available(Issue issue, IEnumerable<CustomTheme>? library = null)
    {
        var list = new List<ThemeInfo>(Themes.All);
        foreach (var t in issue.CustomThemes.Concat(library ?? Array.Empty<CustomTheme>()))
            if (list.All(x => x.Id != t.Id)) list.Add(new ThemeInfo(t.Id, "★ " + t.Name));
        return list;
    }

    public static bool Exists(Issue issue, string? id) =>
        id != null && (Themes.All.Any(t => t.Id == id) || issue.CustomThemes.Any(t => t.Id == id));

    public static CustomTheme? Custom(Issue issue, string? id) => issue.CustomThemes.FirstOrDefault(t => t.Id == id);

    /// <summary>Класс страницы: своя тема наследует базовую.</summary>
    public static string PageClass(Issue issue, string themeId) =>
        Custom(issue, themeId) is { } c ? $"theme-{c.BaseId} theme-{c.Id}" : $"theme-{themeId}";

    /// <summary>Кладёт тему в выпуск (или обновляет копию), чтобы выпуск открывался без библиотеки.</summary>
    public static void Put(Issue issue, CustomTheme theme)
    {
        theme.Normalize();
        var i = issue.CustomThemes.FindIndex(t => t.Id == theme.Id);
        if (i >= 0) issue.CustomThemes[i] = theme.Clone(); else issue.CustomThemes.Add(theme.Clone());
    }

    /// <summary>Убирает из выпуска свои темы, которые нигде не используются.</summary>
    public static void Prune(Issue issue)
    {
        var used = issue.Pages.Select(p => p.ThemeId).Append(issue.ThemeId).ToHashSet();
        issue.CustomThemes.RemoveAll(t => !used.Contains(t.Id));
    }
}
