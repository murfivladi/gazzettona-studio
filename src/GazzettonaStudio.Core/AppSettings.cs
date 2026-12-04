using System.Text.Json;

namespace GazzettonaStudio.Core;

public sealed class AppSettings
{
    public string IssuesFolder { get; set; } = "";
    public string TextModel { get; set; } = "openai/gpt-4o";
    /// <summary>Язык интерфейса: ru или it.</summary>
    public string UiLanguage { get; set; } = "ru";
    /// <summary>Язык, с которого редактор открывает выпуск.</summary>
    public string EditorLanguage { get; set; } = Lang.It;

    public static AppSettings Load(string path)
    {
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), IssueStore.Json) ?? new AppSettings();
        }
        catch (JsonException) { }
        return new AppSettings();
    }

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, IssueStore.Json));
    }
}
