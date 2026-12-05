using System.Text.Json;
using System.Text.Json.Serialization;

namespace GazzettonaStudio.Core;

/// <summary>
/// Хранит выпуски в обычной папке: одна подпапка на выпуск
/// (issue.json, images/, export/, history/).
/// </summary>
public sealed class IssueStore
{
    public const string IssueFileName = "issue.json";
    public const string CoverFileName = "cover.png";
    public const int MaxSnapshots = 50;

    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public string Root { get; }

    public IssueStore(string root)
    {
        Root = root;
        Directory.CreateDirectory(Root);
    }

    public string FolderOf(Issue issue) => Path.Combine(Root, FolderName(issue));
    public string ImagesFolder(Issue issue) => Path.Combine(FolderOf(issue), "images");
    public string ExportFolder(Issue issue) => Path.Combine(FolderOf(issue), "export");
    public string HistoryFolder(Issue issue) => Path.Combine(FolderOf(issue), "history");
    public string CoverPath(Issue issue) => Path.Combine(FolderOf(issue), CoverFileName);

    public static string FolderName(Issue issue) => $"{issue.Number:D3}_{issue.Id[..6]}";

    public IReadOnlyList<Issue> LoadAll()
    {
        var list = new List<Issue>();
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            var file = Path.Combine(dir, IssueFileName);
            if (!File.Exists(file)) continue;
            try
            {
                var issue = JsonSerializer.Deserialize<Issue>(File.ReadAllText(file), Json);
                if (issue != null) list.Add(issue);
            }
            catch (JsonException)
            {
                // повреждённый файл пропускаем, остальные выпуски должны открыться
            }
        }
        return list.OrderByDescending(i => i.Number).ThenByDescending(i => i.Date).ToList();
    }

    public Issue? Load(string id) => LoadAll().FirstOrDefault(i => i.Id == id);

    public int NextNumber() => LoadAll().Select(i => i.Number).DefaultIfEmpty(0).Max() + 1;

    public void Save(Issue issue)
    {
        issue.UpdatedAt = DateTime.Now;
        var folder = FolderOf(issue);
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, IssueFileName);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(issue, Json));
        File.Move(tmp, path, overwrite: true);
    }

    /// <summary>Снимок для истории версий; старые снимки сверх лимита удаляются.</summary>
    public string Snapshot(Issue issue, DateTime? at = null)
    {
        var dir = HistoryFolder(issue);
        Directory.CreateDirectory(dir);
        var stamp = (at ?? DateTime.Now).ToString("yyyyMMdd-HHmmss");
        var path = Path.Combine(dir, $"{stamp}.json");
        File.WriteAllText(path, JsonSerializer.Serialize(issue, Json));
        foreach (var old in Directory.GetFiles(dir, "*.json").OrderByDescending(f => f).Skip(MaxSnapshots))
            File.Delete(old);
        return path;
    }

    /// <summary>Читает снимок из истории; null — файл повреждён или чужой.</summary>
    public static Issue? LoadSnapshot(string path)
    {
        try { return JsonSerializer.Deserialize<Issue>(File.ReadAllText(path), Json); }
        catch (Exception ex) when (ex is JsonException or IOException) { return null; }
    }

    /// <summary>Время снимка из имени файла (yyyyMMdd-HHmmss.json).</summary>
    public static DateTime? SnapshotTime(string path) =>
        DateTime.TryParseExact(Path.GetFileNameWithoutExtension(path), "yyyyMMdd-HHmmss",
            System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var t) ? t : null;

    public IReadOnlyList<string> Snapshots(Issue issue)
    {
        var dir = HistoryFolder(issue);
        return Directory.Exists(dir)
            ? Directory.GetFiles(dir, "*.json").OrderByDescending(f => f).ToList()
            : new List<string>();
    }

    public Issue CreateNew()
    {
        var issue = IssueFactory.CreateDefault(NextNumber());
        GameAnswers.AppendFromPrevious(issue, Previous(issue.Number));
        Save(issue);
        return issue;
    }

    /// <summary>Последний выпуск с номером меньше заданного.</summary>
    public Issue? Previous(int number) =>
        LoadAll().Where(i => i.Number < number).OrderByDescending(i => i.Number).FirstOrDefault();

    public string RedazioneFolder => Path.Combine(Root, "_redazione");

    public Issue Duplicate(Issue source)
    {
        var copy = IssueFactory.DuplicateAsBase(source, NextNumber());
        GameAnswers.AppendFromPrevious(copy, Previous(copy.Number));
        var srcImages = ImagesFolder(source);
        if (Directory.Exists(srcImages))
        {
            var dst = ImagesFolder(copy);
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(srcImages))
                File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), overwrite: true);
        }
        Save(copy);
        return copy;
    }

    /// <summary>Копирует картинку в папку выпуска и возвращает относительный путь.</summary>
    public string ImportImage(Issue issue, string sourcePath)
    {
        var dir = ImagesFolder(issue);
        Directory.CreateDirectory(dir);
        var ext = Path.GetExtension(sourcePath).ToLowerInvariant();
        var name = $"{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..6]}{ext}";
        File.Copy(sourcePath, Path.Combine(dir, name));
        return $"images/{name}";
    }
}
