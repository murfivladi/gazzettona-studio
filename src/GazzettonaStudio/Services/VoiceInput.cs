using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Media.Capture;
using Windows.Media.MediaProperties;
using Windows.Storage;

namespace GazzettonaStudio.Services;

/// <summary>Запись голоса с микрофона в WAV-файл.</summary>
public sealed class VoiceRecorder
{
    private MediaCapture? _capture;
    private string? _path;

    public bool IsRecording => _capture != null;

    public async Task StartAsync()
    {
        var dir = Path.Combine(AppServices.DataFolder, "voice");
        Directory.CreateDirectory(dir);
        var folder = await StorageFolder.GetFolderFromPathAsync(dir);
        var file = await folder.CreateFileAsync($"voice_{DateTime.Now:yyyyMMddHHmmss}.wav", CreationCollisionOption.ReplaceExisting);
        _path = file.Path;
        var capture = new MediaCapture();
        try
        {
            await capture.InitializeAsync(new MediaCaptureInitializationSettings { StreamingCaptureMode = StreamingCaptureMode.Audio });
            await capture.StartRecordToStorageFileAsync(MediaEncodingProfile.CreateWav(AudioEncodingQuality.Medium), file);
        }
        catch
        {
            capture.Dispose();
            throw;
        }
        _capture = capture;
    }

    public async Task<byte[]> StopAsync()
    {
        if (_capture == null || _path == null) return Array.Empty<byte>();
        try { await _capture.StopRecordAsync(); }
        finally
        {
            _capture.Dispose();
            _capture = null;
        }
        var bytes = await File.ReadAllBytesAsync(_path);
        try { File.Delete(_path); } catch (IOException) { /* временный файл удалится в следующий раз */ }
        return bytes;
    }
}

/// <summary>Кнопка-микрофон: нажал — говоришь, нажал ещё раз — текст появляется в поле.</summary>
public static class VoiceInput
{
    public static void Attach(ToggleButton button, TextBox target, Func<Action<double>?> costSink, Action<string> onError)
    {
        var recorder = new VoiceRecorder();
        ToolTipService.SetToolTip(button, L.Dictate);
        button.Click += async (_, _) =>
        {
            if (button.IsChecked == true)
            {
                if (!AppServices.HasApiKey)
                {
                    button.IsChecked = false;
                    onError(L.NoKey);
                    return;
                }
                try { await recorder.StartAsync(); }
                catch (Exception ex)
                {
                    button.IsChecked = false;
                    onError($"{L.MicError} ({ex.Message})");
                }
                return;
            }

            if (!recorder.IsRecording) return;
            button.IsEnabled = false;
            try
            {
                var audio = await recorder.StopAsync();
                if (audio.Length < 2000) return; // нажали случайно
                var polza = AppServices.CreatePolza(costSink());
                if (polza == null) { onError(L.NoKey); return; }
                var text = await polza.TranscribeAsync(audio, "audio/wav", AppServices.Settings.TranscribeModel);
                if (text.Length == 0) return;
                target.Text = string.IsNullOrWhiteSpace(target.Text) ? text : target.Text.TrimEnd() + " " + text;
                target.SelectionStart = target.Text.Length;
            }
            catch (Exception ex)
            {
                onError(ex.Message);
            }
            finally
            {
                button.IsEnabled = true;
            }
        };
    }
}
