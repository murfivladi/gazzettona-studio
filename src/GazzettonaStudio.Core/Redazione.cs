using System.Globalization;
using System.Text;
using System.Text.Json;

namespace GazzettonaStudio.Core;

/// <summary>Персонаж газеты: друг, родственник, кот — тот, о ком пишет ИИ.</summary>
public sealed class Persona
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    /// <summary>Кто это: «мама», «кот», «сосед-рыбак».</summary>
    public string Role { get; set; } = "";
    /// <summary>Характер, привычки, любимые шутки.</summary>
    public string Description { get; set; } = "";
    /// <summary>День рождения в формате дд.мм (год не нужен), для персонального гороскопа.</summary>
    public string Birthday { get; set; } = "";
    /// <summary>Фото относительно папки _redazione (photos/...).</summary>
    public string? PhotoFile { get; set; }

    public string? ZodiacRu => Zodiac.FromBirthday(Birthday, Lang.Ru);
}

/// <summary>Быстрая заметка из трея: идея для следующего выпуска.</summary>
public sealed class QuickNote
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Text { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    /// <summary>В какой выпуск заметка уже ушла (null — ещё ждёт).</summary>
    public int? UsedInIssue { get; set; }
}

public sealed class IssueSummary
{
    public int Number { get; set; }
    public DateTime Date { get; set; }
    public string Summary { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Память редакции: сквозные шутки и сюжеты + краткие пересказы прошлых выпусков.</summary>
public sealed class EditorialMemory
{
    public List<string> Notes { get; set; } = new();
    public List<IssueSummary> Summaries { get; set; } = new();

    public void AddNotes(IEnumerable<string> notes)
    {
        foreach (var n in notes.Select(n => n.Trim()).Where(n => n.Length > 0))
            if (!Notes.Any(x => string.Equals(x, n, StringComparison.OrdinalIgnoreCase)))
                Notes.Add(n);
    }

    public void SetSummary(Issue issue, string summary)
    {
        Summaries.RemoveAll(s => s.Number == issue.Number);
        Summaries.Add(new IssueSummary { Number = issue.Number, Date = issue.Date, Summary = summary.Trim(), UpdatedAt = DateTime.Now });
        Summaries.Sort((a, b) => a.Number.CompareTo(b.Number));
    }
}

/// <summary>Хранит персонажей и память в папке выпусков (_redazione), чтобы они переезжали вместе с выпусками.</summary>
public sealed class EditorialStore
{
    public string Folder { get; }
    private string PersonasPath => Path.Combine(Folder, "personas.json");
    private string MemoryPath => Path.Combine(Folder, "memory.json");
    private string NotesPath => Path.Combine(Folder, "notes.json");
    private string ThemesPath => Path.Combine(Folder, "themes.json");

    /// <summary>Библиотека своих тем — общая для всех выпусков.</summary>
    public List<CustomTheme> LoadThemes() => Read<List<CustomTheme>>(ThemesPath) ?? new List<CustomTheme>();
    public void SaveThemes(List<CustomTheme> themes) => Write(ThemesPath, themes);

    public void UpsertTheme(CustomTheme theme)
    {
        theme.Normalize();
        var all = LoadThemes();
        var i = all.FindIndex(t => t.Id == theme.Id);
        if (i >= 0) all[i] = theme.Clone(); else all.Add(theme.Clone());
        SaveThemes(all);
    }

    public void DeleteTheme(string id)
    {
        var all = LoadThemes();
        if (all.RemoveAll(t => t.Id == id) > 0) SaveThemes(all);
    }
    public string PhotosFolder => Path.Combine(Folder, "photos");

    public EditorialStore(string folder) => Folder = folder;

    public List<Persona> LoadPersonas() => Read<List<Persona>>(PersonasPath) ?? new List<Persona>();
    public void SavePersonas(List<Persona> personas) => Write(PersonasPath, personas);
    public EditorialMemory LoadMemory() => Read<EditorialMemory>(MemoryPath) ?? new EditorialMemory();
    public void SaveMemory(EditorialMemory memory) => Write(MemoryPath, memory);

    public List<QuickNote> LoadNotes() => Read<List<QuickNote>>(NotesPath) ?? new List<QuickNote>();
    public void SaveNotes(List<QuickNote> notes) => Write(NotesPath, notes);

    public List<QuickNote> PendingNotes() => LoadNotes().Where(n => n.UsedInIssue == null).OrderBy(n => n.CreatedAt).ToList();

    public QuickNote AddNote(string text)
    {
        var notes = LoadNotes();
        var note = new QuickNote { Text = text.Trim() };
        notes.Add(note);
        SaveNotes(notes);
        return note;
    }

    public void MarkNotesUsed(IEnumerable<string> ids, int issueNumber)
    {
        var set = ids.ToHashSet();
        var notes = LoadNotes();
        foreach (var n in notes.Where(n => set.Contains(n.Id))) n.UsedInIssue = issueNumber;
        SaveNotes(notes);
    }

    public string ImportPhoto(string sourcePath)
    {
        Directory.CreateDirectory(PhotosFolder);
        var name = $"{Guid.NewGuid().ToString("N")[..10]}{Path.GetExtension(sourcePath).ToLowerInvariant()}";
        File.Copy(sourcePath, Path.Combine(PhotosFolder, name));
        return $"photos/{name}";
    }

    public EditorialContext LoadContext() => new(LoadPersonas(), LoadMemory());

    private static T? Read<T>(string path) where T : class
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<T>(File.ReadAllText(path), IssueStore.Json) : null;
        }
        catch (JsonException) { return null; }
    }

    private void Write<T>(string path, T value)
    {
        Directory.CreateDirectory(Folder);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(value, IssueStore.Json));
        File.Move(tmp, path, overwrite: true);
    }
}

/// <summary>Что ИИ должен знать о редакции: персонажи, сквозные шутки, прошлые выпуски.</summary>
public sealed class EditorialContext
{
    public const int MaxChars = 4000;
    public IReadOnlyList<Persona> Personas { get; }
    public EditorialMemory Memory { get; }

    public EditorialContext(IReadOnlyList<Persona> personas, EditorialMemory memory)
    {
        Personas = personas;
        Memory = memory;
    }

    public static EditorialContext Empty => new(new List<Persona>(), new EditorialMemory());

    public bool IsEmpty => Personas.Count == 0 && Memory.Notes.Count == 0 && Memory.Summaries.Count == 0;

    /// <summary>Текст для системного промпта, не длиннее MaxChars (свежие выпуски важнее старых).</summary>
    public string ToPromptText()
    {
        if (IsEmpty) return "";
        var sb = new StringBuilder();
        if (Personas.Count > 0)
        {
            sb.AppendLine("Персонажи газеты (реальные люди и звери из жизни автора — пиши о них тепло и узнаваемо):");
            foreach (var p in Personas)
            {
                var sign = p.ZodiacRu is { } z ? $", знак зодиака: {z}" : "";
                var role = string.IsNullOrWhiteSpace(p.Role) ? "" : $" ({p.Role.Trim()})";
                sb.AppendLine($"- {p.Name.Trim()}{role}{sign}: {p.Description.Trim()}");
            }
        }
        if (Memory.Notes.Count > 0)
        {
            sb.AppendLine("Сквозные шутки и сюжеты редакции (можно продолжать и обыгрывать):");
            foreach (var n in Memory.Notes) sb.AppendLine($"- {n}");
        }
        var summaries = new List<string>();
        foreach (var s in Memory.Summaries.OrderByDescending(s => s.Number).Take(8))
            summaries.Insert(0, $"- № {s.Number} ({s.Date:dd.MM.yyyy}): {s.Summary}");
        if (summaries.Count > 0)
        {
            sb.AppendLine("Прошлые выпуски (кратко):");
            foreach (var line in summaries) sb.AppendLine(line);
        }
        var text = sb.ToString();
        return text.Length <= MaxChars ? text : text[..MaxChars] + "…";
    }
}

public static class Zodiac
{
    private static readonly (int Month, int Day, string It, string Ru)[] Starts =
    {
        (1, 20, "Acquario", "Водолей"), (2, 19, "Pesci", "Рыбы"), (3, 21, "Ariete", "Овен"),
        (4, 20, "Toro", "Телец"), (5, 21, "Gemelli", "Близнецы"), (6, 21, "Cancro", "Рак"),
        (7, 23, "Leone", "Лев"), (8, 23, "Vergine", "Дева"), (9, 23, "Bilancia", "Весы"),
        (10, 23, "Scorpione", "Скорпион"), (11, 22, "Sagittario", "Стрелец"), (12, 22, "Capricorno", "Козерог"),
    };

    /// <summary>Знак по дате «дд.мм» (или «дд.мм.гггг»); null — дата не распознана.</summary>
    public static string? FromBirthday(string? birthday, string lang)
    {
        if (string.IsNullOrWhiteSpace(birthday)) return null;
        var parts = birthday.Trim().Split('.', '/', '-', ' ');
        if (parts.Length < 2 ||
            !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var day) ||
            !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var month) ||
            month < 1 || month > 12 || day < 1 || day > 31) return null;

        // знак, начавшийся последним до этой даты; до 20 января — Козерог
        var sign = Starts[^1];
        foreach (var s in Starts)
            if (month > s.Month || (month == s.Month && day >= s.Day)) sign = s;
        if (month == 1 && day < 20) sign = Starts[^1];
        return lang == Lang.Ru ? sign.Ru : sign.It;
    }
}
