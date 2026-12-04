using System.Security.Cryptography;
using System.Text;
using GazzettonaStudio.Core;

namespace GazzettonaStudio.Services;

/// <summary>Общие сервисы приложения: настройки, хранилище выпусков, ключ Polza.</summary>
public static class AppServices
{
    public static string DataFolder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GazzettonaStudio");

    private static string SettingsPath => Path.Combine(DataFolder, "settings.json");
    private static string KeyPath => Path.Combine(DataFolder, "polza.key");

    public static AppSettings Settings { get; private set; } = new();
    public static IssueStore Store { get; private set; } = null!;

    public static void Initialize()
    {
        Directory.CreateDirectory(DataFolder);
        Settings = AppSettings.Load(SettingsPath);
        if (string.IsNullOrWhiteSpace(Settings.IssuesFolder))
        {
            Settings.IssuesFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Gazzettona");
            Settings.Save(SettingsPath);
        }
        Store = new IssueStore(Settings.IssuesFolder);
        L.Language = Settings.UiLanguage;
    }

    public static void SaveSettings()
    {
        Settings.Save(SettingsPath);
        if (!string.Equals(Store.Root, Settings.IssuesFolder, StringComparison.OrdinalIgnoreCase))
            Store = new IssueStore(Settings.IssuesFolder);
    }

    /// <summary>Ключ хранится зашифрованным DPAPI: расшифровать его может только этот пользователь Windows.</summary>
    public static string? LoadApiKey()
    {
        try
        {
            if (!File.Exists(KeyPath)) return null;
            var bytes = ProtectedData.Unprotect(File.ReadAllBytes(KeyPath), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(bytes);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    public static void SaveApiKey(string key)
    {
        Directory.CreateDirectory(DataFolder);
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(KeyPath, bytes);
    }

    public static bool HasApiKey => !string.IsNullOrWhiteSpace(LoadApiKey());

    public static PolzaClient? CreatePolza()
    {
        var key = LoadApiKey();
        return string.IsNullOrWhiteSpace(key) ? null : new PolzaClient(key);
    }

    public static AiEditor? CreateAi()
    {
        var polza = CreatePolza();
        return polza == null ? null : new AiEditor(new PolzaChatModel(polza, Settings.TextModel));
    }
}
