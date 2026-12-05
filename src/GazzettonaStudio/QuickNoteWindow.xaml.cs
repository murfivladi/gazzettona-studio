using GazzettonaStudio.Services;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace GazzettonaStudio;

/// <summary>Маленькое окно поверх всех: записать идею для следующего выпуска (текстом или голосом).</summary>
public sealed partial class QuickNoteWindow : Window
{
    public event Action? Saved;

    public QuickNoteWindow()
    {
        InitializeComponent();
        SystemBackdrop = new MicaBackdrop();
        AppWindow.Resize(new SizeInt32(520, 300));
        if (AppWindow.Presenter is OverlappedPresenter p)
        {
            p.IsAlwaysOnTop = true;
            p.IsMaximizable = false;
            p.IsMinimizable = false;
        }
        var icon = Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico");
        if (File.Exists(icon)) AppWindow.SetIcon(icon);
        CenterOnScreen();
        VoiceInput.Attach(Mic, NoteBox, () => null, message => StatusText.Text = message);
        Activated += (_, _) => NoteBox.Focus(FocusState.Programmatic);
    }

    private void CenterOnScreen()
    {
        var area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary).WorkArea;
        AppWindow.Move(new PointInt32(area.X + (area.Width - AppWindow.Size.Width) / 2, area.Y + (area.Height - AppWindow.Size.Height) / 3));
    }

    private void Save_Click(object sender, RoutedEventArgs e) => SaveAndClose();

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void NoteBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Ctrl+Enter — сохранить, Esc — закрыть
        var ctrl = Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(Windows.System.VirtualKey.Control)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);
        if (e.Key == Windows.System.VirtualKey.Enter && ctrl) { e.Handled = true; SaveAndClose(); }
        else if (e.Key == Windows.System.VirtualKey.Escape) { e.Handled = true; Close(); }
    }

    private void SaveAndClose()
    {
        var text = NoteBox.Text.Trim();
        if (text.Length == 0) { Close(); return; }
        try
        {
            AppServices.Redazione.AddNote(text);
            AppServices.Log("Quick note saved");
            Saved?.Invoke();
            Close();
        }
        catch (IOException ex)
        {
            StatusText.Text = ex.Message;
        }
    }
}
