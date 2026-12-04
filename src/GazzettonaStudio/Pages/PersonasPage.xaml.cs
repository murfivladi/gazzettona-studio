using GazzettonaStudio.Core;
using GazzettonaStudio.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;
using Page = Microsoft.UI.Xaml.Controls.Page;

namespace GazzettonaStudio.Pages;

/// <summary>Справочник персонажей: о ком пишет газета и для кого персональный гороскоп.</summary>
public sealed partial class PersonasPage : Page
{
    private EditorialStore _store = null!;
    private List<Persona> _personas = new();
    private Persona? _current;
    private bool _loading;

    public PersonasPage()
    {
        InitializeComponent();
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        App.MainWindow?.SetPaneVisible(true);
        _store = AppServices.Redazione;
        _personas = _store.LoadPersonas();
        RefreshList();
        Select(_personas.FirstOrDefault());
    }

    private void RefreshList()
    {
        _loading = true;
        PersonaList.ItemsSource = _personas.Select(p => string.IsNullOrWhiteSpace(p.Name) ? "…" : p.Name + (string.IsNullOrWhiteSpace(p.Role) ? "" : $" · {p.Role}")).ToList();
        PersonaList.SelectedIndex = _current == null ? -1 : _personas.IndexOf(_current);
        _loading = false;
    }

    private void Select(Persona? persona)
    {
        _current = persona;
        EditPanel.Visibility = persona == null ? Visibility.Collapsed : Visibility.Visible;
        NoPersonaText.Visibility = persona == null ? Visibility.Visible : Visibility.Collapsed;
        if (persona == null) return;

        _loading = true;
        NameBox.Text = persona.Name;
        RoleBox.Text = persona.Role;
        BirthdayBox.Text = persona.Birthday;
        DescriptionBox.Text = persona.Description;
        _loading = false;
        UpdateZodiac();
        PhotoBrush.ImageSource = persona.PhotoFile == null ? null : LoadImage(Path.Combine(_store.Folder, persona.PhotoFile));
        _loading = true;
        PersonaList.SelectedIndex = _personas.IndexOf(persona);
        _loading = false;
    }

    private static BitmapImage? LoadImage(string path) =>
        File.Exists(path) ? new BitmapImage { CreateOptions = BitmapCreateOptions.IgnoreImageCache, UriSource = new Uri(path) } : null;

    private void UpdateZodiac()
    {
        var sign = Zodiac.FromBirthday(BirthdayBox.Text, L.Language == "it" ? Lang.It : Lang.Ru);
        ZodiacText.Text = sign ?? "";
    }

    private void PersonaList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || PersonaList.SelectedIndex < 0) return;
        Select(_personas[PersonaList.SelectedIndex]);
    }

    private void Add_Click(object sender, RoutedEventArgs e)
    {
        var persona = new Persona();
        _personas.Add(persona);
        Save();
        _current = persona;
        RefreshList();
        Select(persona);
        NameBox.Focus(FocusState.Programmatic);
    }

    private void Field_Changed(object sender, TextChangedEventArgs e)
    {
        if (_loading || _current == null) return;
        _current.Name = NameBox.Text;
        _current.Role = RoleBox.Text;
        _current.Birthday = BirthdayBox.Text;
        _current.Description = DescriptionBox.Text;
        UpdateZodiac();
        Save();
        if (sender == NameBox || sender == RoleBox) RefreshList();
    }

    private async void Photo_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) return;
        var picker = new FileOpenPicker();
        foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".webp" }) picker.FileTypeFilter.Add(ext);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
        var file = await picker.PickSingleFileAsync();
        if (file == null) return;
        _current.PhotoFile = _store.ImportPhoto(file.Path);
        Save();
        PhotoBrush.ImageSource = LoadImage(Path.Combine(_store.Folder, _current.PhotoFile));
    }

    private async void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_current == null) return;
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Content = L.ConfirmDeletePersona,
            PrimaryButtonText = L.Yes,
            CloseButtonText = L.Cancel,
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;
        _personas.Remove(_current);
        Save();
        _current = null;
        RefreshList();
        Select(_personas.FirstOrDefault());
    }

    private void Save()
    {
        try { _store.SavePersonas(_personas); }
        catch (IOException ex) { AppServices.Log("Save personas failed: " + ex.Message); }
    }
}
