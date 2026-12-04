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

    public static string LogPath => Path.Combine(DataFolder, "log.txt");

    /// <summary>Журнал для диагностики: %LOCALAPPDATA%\GazzettonaStudio\log.txt (последние ~200 КБ).</summary>
    public static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(DataFolder);
            if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 200_000) File.Delete(LogPath);
            File.AppendAllText(LogPath, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}{Environment.NewLine}");
        }
        catch (Exception) { /* журнал не должен ронять приложение */ }
    }

    /// <summary>
    /// Своя папка данных WebView2 для каждого запуска: зависший процесс браузера от прошлого запуска
    /// не сможет заблокировать новый. Старые папки удаляются при старте (занятые — пропускаются).
    /// </summary>
    public static string WebViewFolder(string suffix = "") =>
        Path.Combine(DataFolder, "WebView2", Environment.ProcessId + suffix);

    /// <summary>
    /// Завершает процессы msedgewebview2, запущенные этой программой (их --user-data-dir лежит в нашей папке).
    /// Чужие WebView2 (Outlook, виджеты и т.п.) не трогаем.
    /// </summary>
    public static void KillOwnBrowserProcesses()
    {
        var marker = Path.Combine(DataFolder, "WebView2");
        try
        {
            using var searcher = new System.Management.ManagementObjectSearcher(
                "SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name = 'msedgewebview2.exe'");
            foreach (var obj in searcher.Get())
            {
                var cmd = obj["CommandLine"] as string;
                if (cmd == null || !cmd.Contains(marker, StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    using var p = System.Diagnostics.Process.GetProcessById(Convert.ToInt32(obj["ProcessId"]));
                    p.Kill(entireProcessTree: true);
                }
                catch (Exception) { /* уже завершился */ }
            }
        }
        catch (Exception ex)
        {
            Log("Kill browser processes failed: " + ex.Message);
        }
    }

    public static void CleanOldWebViewFolders()
    {
        KillOwnBrowserProcesses();
        Thread.Sleep(300); // дать Windows отпустить файлы
        var root = Path.Combine(DataFolder, "WebView2");
        if (!Directory.Exists(root)) return;
        foreach (var dir in Directory.GetDirectories(root))
        {
            if (Path.GetFileName(dir).StartsWith(Environment.ProcessId.ToString(), StringComparison.Ordinal)) continue;
            try { Directory.Delete(dir, recursive: true); }
            catch (Exception) { /* папка занята живым процессом — оставим */ }
        }
        // файлы старой общей папки (до версии 0.2.1) лежали прямо в корне
        foreach (var file in Directory.GetFiles(root))
        {
            try { File.Delete(file); } catch (Exception) { }
        }
    }

    /// <summary>Сообщение, которое редактор покажет после перехода (например, ошибки мастера).</summary>
    public static string? PendingMessage { get; set; }

    public static HttpClient Http { get; } = new() { Timeout = TimeSpan.FromSeconds(30) };

    /// <param name="onCost">Куда записывать стоимость каждого запроса (обычно — в расход выпуска).</param>
    public static PolzaClient? CreatePolza(Action<double>? onCost = null)
    {
        var key = LoadApiKey();
        return string.IsNullOrWhiteSpace(key) ? null : new PolzaClient(key, onCost: onCost);
    }

    /// <summary>Персонажи и память редакции лежат рядом с выпусками.</summary>
    public static EditorialStore Redazione => new(Store.RedazioneFolder);

    public static AiEditor? CreateAi(Action<double>? onCost = null)
    {
        var polza = CreatePolza(onCost);
        return polza == null ? null : new AiEditor(new PolzaChatModel(polza, Settings.TextModel), Redazione.LoadContext());
    }

    public static WizardEngine? CreateWizard(Action<double>? onCost = null)
    {
        var polza = CreatePolza(onCost);
        return polza == null ? null : new WizardEngine(new PolzaChatModel(polza, Settings.TextModel), Redazione.LoadContext());
    }

    /// <summary>Обновляет пересказ выпуска и сквозные шутки в памяти редакции.</summary>
    public static async Task UpdateMemoryAsync(Issue issue, Action<double>? onCost = null)
    {
        var ai = CreateAi(onCost);
        if (ai == null || !issue.AllBlocks.Any(b => !b.IsEmpty(Settings.EditorLanguage))) return;
        var (summary, notes) = await ai.SummarizeAsync(issue, Settings.EditorLanguage);
        var red = Redazione;
        var memory = red.LoadMemory();
        if (!string.IsNullOrWhiteSpace(summary)) memory.SetSummary(issue, summary);
        memory.AddNotes(notes);
        red.SaveMemory(memory);
        Log($"Memory updated for issue {issue.Number}");
    }

    /// <summary>Сохраняет картинку из байтов в images/ выпуска, расширение — по сигнатуре файла.</summary>
    public static string SaveImageBytes(Issue issue, byte[] bytes)
    {
        var ext = bytes.Length > 4 && bytes[0] == 0x89 && bytes[1] == 0x50 ? ".png"
            : bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 ? ".jpg"
            : bytes.Length > 12 && bytes[8] == 0x57 && bytes[9] == 0x45 ? ".webp"
            : ".png";
        var dir = Store.ImagesFolder(issue);
        Directory.CreateDirectory(dir);
        var name = $"ai_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..6]}{ext}";
        File.WriteAllBytes(Path.Combine(dir, name), bytes);
        return $"images/{name}";
    }

    /// <summary>Погода на дату выпуска + шутка ИИ (если есть ключ). Ошибки сети не мешают работе.</summary>
    public static async Task<WeatherInfo?> FetchWeatherAsync(DateTime date, Action<double>? onCost = null)
    {
        WeatherInfo? weather;
        try { weather = await WeatherService.FetchAsync(Http, date); }
        catch (Exception) { return null; }
        if (weather == null) return null;
        var ai = CreateAi(onCost);
        if (ai != null)
        {
            try { weather.Comment = await ai.WeatherCommentAsync(weather); }
            catch (Exception) { /* без шутки тоже можно */ }
        }
        return weather;
    }
}
