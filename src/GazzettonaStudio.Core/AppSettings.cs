using System.Text.Json;

namespace GazzettonaStudio.Core;

public sealed class AppSettings
{
    public string IssuesFolder { get; set; } = "";
    public string TextModel { get; set; } = "openai/gpt-4o";
    public string ImageModel { get; set; } = "openai/gpt-image-1";
    public string TranscribeModel { get; set; } = "openai/whisper-1";
    /// <summary>Лимит расходов на один выпуск, ₽ (0 — без лимита). При превышении — только предупреждение.</summary>
    public double IssueLimitRub { get; set; }
    /// <summary>Мастер сам генерирует картинки к материалам.</summary>
    public bool WizardImages { get; set; } = true;
    /// <summary>Крестик прячет окно в трей вместо выхода.</summary>
    public bool CloseToTray { get; set; } = true;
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
