using Velopack;
using Velopack.Sources;

namespace GazzettonaStudio.Services;

/// <summary>Автообновление через Velopack: новые версии берутся из релизов GitHub.</summary>
public static class Updater
{
    public const string RepoUrl = "https://github.com/murfivladi/gazzettona-studio";

    private static UpdateManager? _manager;
    private static UpdateManager Manager => _manager ??= new UpdateManager(new GithubSource(RepoUrl, null, false));

    /// <summary>Найденное за этот запуск обновление (чтобы не спрашивать GitHub при каждом открытии архива).</summary>
    public static UpdateInfo? Pending { get; private set; }
    public static bool Checked { get; private set; }

    /// <summary>Установлена ли программа установщиком (портативная копия из zip обновляться не умеет).</summary>
    public static bool IsInstalled
    {
        get
        {
            try { return Manager.IsInstalled; }
            catch (Exception) { return false; }
        }
    }

    public static string CurrentVersion
    {
        get
        {
            try
            {
                if (Manager.IsInstalled && Manager.CurrentVersion is { } v) return v.ToString();
            }
            catch (Exception) { }
            return typeof(Updater).Assembly.GetName().Version?.ToString(3) ?? "?";
        }
    }

    public static async Task<UpdateInfo?> CheckAsync()
    {
        Checked = true;
        if (!IsInstalled) return null;
        try
        {
            Pending = await Manager.CheckForUpdatesAsync();
            if (Pending != null) AppServices.Log($"Update available: {Pending.TargetFullRelease.Version}");
            return Pending;
        }
        catch (Exception ex)
        {
            AppServices.Log("Update check failed: " + ex.Message);
            return null;
        }
    }

    public static string? PendingVersion => Pending?.TargetFullRelease.Version.ToString();

    /// <summary>Скачивает обновление и перезапускает программу уже новой версией.</summary>
    public static async Task ApplyAsync(Action<int>? progress = null)
    {
        if (Pending == null) return;
        await Manager.DownloadUpdatesAsync(Pending, progress);
        AppServices.Log($"Applying update {Pending.TargetFullRelease.Version}");
        Manager.ApplyUpdatesAndRestart(Pending);
    }
}
