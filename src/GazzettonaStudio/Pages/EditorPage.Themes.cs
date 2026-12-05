using GazzettonaStudio.Core;
using GazzettonaStudio.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Color = Windows.UI.Color;

namespace GazzettonaStudio.Pages;

/// <summary>Редактор своих тем: цвета, шрифты, размеры — с живым просмотром прямо на полосе.</summary>
public sealed partial class EditorPage
{
    private List<ThemeInfo> _themes = new(Themes.All);
    private bool _themeEditorOpen;
    private CustomTheme? _editTheme;
    private DispatcherQueueTimer? _themeTimer;
    private bool _themeUiLoading;

    // поля редактора
    private ComboBox _tEditBox = null!, _tBase = null!, _tHead = null!, _tBody = null!, _tKicker = null!, _tMast = null!,
        _tWeight = null!, _tRule = null!, _tAlign = null!;
    private TextBox _tName = null!;
    private ToggleSwitch _tItalic = null!, _tUpper = null!, _tHighlightOn = null!;
    private Slider _tHeadScale = null!, _tBodyScale = null!;
    private readonly Dictionary<string, (Button button, ColorPicker picker)> _tColors = new();
    private StackPanel _tFields = null!;
    private TextBlock _tUsage = null!;

    /// <summary>Списки тем в шапке и у страницы: встроенные + свои (выпуск и библиотека).</summary>
    private void RefreshThemeLists()
    {
        var wasLoading = _loading;
        _loading = true;
        _themes = ThemeCatalog.Available(_issue, AppServices.Redazione.LoadThemes());
        ThemeBox.ItemsSource = _themes.Select(t => t.Name).ToList();
        ThemeBox.SelectedIndex = Math.Max(0, IndexOf(_themes, _issue.ThemeId));
        PageThemeBox.ItemsSource = new[] { L.AsIssue }.Concat(_themes.Select(t => t.Name)).ToList();
        if (_issue.Pages.Count > 0)
        {
            var pid = _issue.Pages[Math.Clamp(_currentPage, 0, _issue.Pages.Count - 1)].ThemeId;
            PageThemeBox.SelectedIndex = pid == null ? 0 : IndexOf(_themes, pid) + 1;
        }
        _loading = wasLoading;
    }

    /// <summary>Если тема своя — кладёт её копию в выпуск. Возвращает id.</summary>
    private string UseTheme(string id)
    {
        if (ThemeCatalog.Custom(_issue, id) == null && AppServices.Redazione.LoadThemes().FirstOrDefault(t => t.Id == id) is { } lib)
            ThemeCatalog.Put(_issue, lib);
        return id;
    }

    private void ThemeEditor_Click(object sender, RoutedEventArgs e)
    {
        _themeEditorOpen = ThemeEditorButton.IsChecked == true;
        if (_themeEditorOpen)
        {
            if (ThemeEditorPanel.Children.Count == 0) BuildThemeEditor();
            // открываем тему, которая сейчас на странице или в выпуске; встроенную — не трогаем
            var current = _issue.Pages.Count > 0 ? _issue.Pages[_currentPage].ThemeId ?? _issue.ThemeId : _issue.ThemeId;
            _editTheme = ThemeCatalog.Custom(_issue, current)?.Clone()
                         ?? AppServices.Redazione.LoadThemes().FirstOrDefault(t => t.Id == current)?.Clone();
            FillEditList();
            LoadThemeIntoUi();
        }
        ThemeEditorPanel.Visibility = _themeEditorOpen ? Visibility.Visible : Visibility.Collapsed;
        UpdateBlockPanel();
    }

    private void BuildThemeEditor()
    {
        _themeTimer = DispatcherQueue.CreateTimer();
        _themeTimer.Interval = TimeSpan.FromMilliseconds(350);
        _themeTimer.IsRepeating = false;
        _themeTimer.Tick += async (_, _) => await ApplyThemeEditAsync();

        var p = ThemeEditorPanel;
        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition());
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.Children.Add(new TextBlock { Text = L.ThemeEditor, Style = (Style)Application.Current.Resources["SubtitleTextBlockStyle"] });
        var close = new Button { Content = new SymbolIcon(Symbol.Cancel), Padding = new Thickness(6) };
        Grid.SetColumn(close, 1);
        close.Click += (_, _) => { ThemeEditorButton.IsChecked = false; ThemeEditor_Click(ThemeEditorButton, new RoutedEventArgs()); };
        header.Children.Add(close);
        p.Children.Add(header);
        p.Children.Add(Hint(L.ThemeEditorHint));

        _tEditBox = new ComboBox { Header = L.MyThemes, HorizontalAlignment = HorizontalAlignment.Stretch };
        _tEditBox.SelectionChanged += (_, _) =>
        {
            if (_themeUiLoading || _tEditBox.SelectedItem is not ComboBoxItem { Tag: string id }) return;
            _editTheme = (ThemeCatalog.Custom(_issue, id) ?? AppServices.Redazione.LoadThemes().FirstOrDefault(t => t.Id == id))?.Clone();
            LoadThemeIntoUi();
        };
        p.Children.Add(_tEditBox);

        var buttons = new Grid { ColumnSpacing = 6, RowSpacing = 6 };
        buttons.ColumnDefinitions.Add(new ColumnDefinition());
        buttons.ColumnDefinitions.Add(new ColumnDefinition());
        buttons.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        buttons.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        AddButton(buttons, L.NewTheme, 0, 0, async () => await NewThemeAsync(copyCurrent: false));
        AddButton(buttons, L.Duplicate, 0, 1, async () => await NewThemeAsync(copyCurrent: true));
        AddButton(buttons, L.ApplyToIssue, 1, 0, async () => await ApplyTargetAsync(page: false));
        AddButton(buttons, L.ApplyToPage, 1, 1, async () => await ApplyTargetAsync(page: true));
        p.Children.Add(buttons);

        _tFields = new StackPanel { Spacing = 10 };
        p.Children.Add(_tFields);
        var f = _tFields;

        _tUsage = Hint("");
        f.Children.Add(_tUsage);
        _tName = new TextBox { Header = L.ThemeName };
        _tName.TextChanged += (_, _) => ThemeChanged(t => t.Name = _tName.Text);
        f.Children.Add(_tName);

        _tBase = Combo(L.ThemeBase, Themes.All.Select(t => (t.Id, t.Name)), v => ThemeChanged(t => t.BaseId = v));
        f.Children.Add(_tBase);

        f.Children.Add(Section(L.Colors));
        var colors = new Grid { ColumnSpacing = 6, RowSpacing = 6 };
        colors.ColumnDefinitions.Add(new ColumnDefinition());
        colors.ColumnDefinitions.Add(new ColumnDefinition());
        colors.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        colors.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        ColorButton(colors, "paper", L.ColorPaper, 0, 0, (t, c) => t.Paper = c);
        ColorButton(colors, "ink", L.ColorInk, 0, 1, (t, c) => t.Ink = c);
        ColorButton(colors, "accent", L.ColorAccent, 1, 0, (t, c) => t.Accent = c);
        ColorButton(colors, "highlight", L.ColorHighlight, 1, 1, (t, c) => { t.Highlight = c; });
        f.Children.Add(colors);
        _tHighlightOn = new ToggleSwitch { Header = L.KickerPlate };
        _tHighlightOn.Toggled += (_, _) => ThemeChanged(t => t.Highlight = _tHighlightOn.IsOn ? (t.Highlight.Length > 0 ? t.Highlight : "#FFD400") : "");
        f.Children.Add(_tHighlightOn);

        f.Children.Add(Section(L.FontsSection));
        var fonts = Fonts.All.Select(x => (x.Name, x.Cyrillic ? x.Name : $"{x.Name} ({L.LatinOnly})")).ToList();
        _tHead = Combo(L.FontHead, fonts, v => ThemeChanged(t => t.HeadFont = v));
        _tBody = Combo(L.FontBody, fonts, v => ThemeChanged(t => t.BodyFont = v));
        _tKicker = Combo(L.FontKicker, fonts, v => ThemeChanged(t => t.KickerFont = v));
        _tMast = Combo(L.FontMasthead, new[] { ("", L.AsMasthead) }.Concat(fonts), v => ThemeChanged(t => t.MastheadFont = v.Length == 0 ? null : v));
        f.Children.Add(_tHead); f.Children.Add(_tBody); f.Children.Add(_tKicker); f.Children.Add(_tMast);

        _tWeight = Combo(L.HeadWeight, new[] { ("400", L.WeightRegular), ("700", L.WeightBold), ("900", L.WeightBlack) },
            v => ThemeChanged(t => t.HeadWeight = int.Parse(v)));
        f.Children.Add(_tWeight);
        var toggles = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        _tItalic = new ToggleSwitch { Header = L.Italic, MinWidth = 0 };
        _tItalic.Toggled += (_, _) => ThemeChanged(t => t.HeadItalic = _tItalic.IsOn);
        _tUpper = new ToggleSwitch { Header = L.Uppercase, MinWidth = 0 };
        _tUpper.Toggled += (_, _) => ThemeChanged(t => t.HeadUppercase = _tUpper.IsOn);
        toggles.Children.Add(_tItalic); toggles.Children.Add(_tUpper);
        f.Children.Add(toggles);

        _tHeadScale = new Slider { Header = L.HeadSize, Minimum = 60, Maximum = 160, StepFrequency = 5, TickFrequency = 20 };
        _tHeadScale.ValueChanged += (_, e) => ThemeChanged(t => t.HeadScale = e.NewValue / 100);
        _tBodyScale = new Slider { Header = L.BodySize, Minimum = 80, Maximum = 130, StepFrequency = 5, TickFrequency = 10 };
        _tBodyScale.ValueChanged += (_, e) => ThemeChanged(t => t.BodyScale = e.NewValue / 100);
        f.Children.Add(_tHeadScale); f.Children.Add(_tBodyScale);

        _tRule = Combo(L.Rules, new[] { ("double", L.RuleDouble), ("solid", L.RuleSolid), ("thick", L.RuleThick), ("none", L.RuleNone) },
            v => ThemeChanged(t => t.Rule = v));
        _tAlign = Combo(L.LeadAlign, new[] { ("left", L.AlignLeft), ("center", L.AlignCenter) }, v => ThemeChanged(t => t.LeadAlign = v));
        f.Children.Add(_tRule); f.Children.Add(_tAlign);

        var del = new Button { Content = L.DeleteTheme, HorizontalAlignment = HorizontalAlignment.Stretch };
        del.Click += async (_, _) => await DeleteThemeAsync();
        f.Children.Add(del);
        p.Children.Add(new Border { Height = 1, Background = (Brush)Application.Current.Resources["CardStrokeColorDefaultBrush"], Margin = new Thickness(0, 4, 0, 0) });
    }

    private static TextBlock Hint(string text) => new()
    {
        Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap,
        Foreground = (Brush)Application.Current.Resources["TextFillColorSecondaryBrush"]
    };

    private static TextBlock Section(string text) => new()
    {
        Text = text, Style = (Style)Application.Current.Resources["BodyStrongTextBlockStyle"], Margin = new Thickness(0, 4, 0, 0)
    };

    private static void AddButton(Grid g, string text, int row, int col, Func<Task> action)
    {
        var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch };
        b.Click += async (_, _) => await action();
        Grid.SetRow(b, row); Grid.SetColumn(b, col);
        g.Children.Add(b);
    }

    private ComboBox Combo(string header, IEnumerable<(string id, string name)> items, Action<string> onChange)
    {
        var box = new ComboBox { Header = header, HorizontalAlignment = HorizontalAlignment.Stretch, MaxDropDownHeight = 420 };
        foreach (var (id, name) in items) box.Items.Add(new ComboBoxItem { Content = name, Tag = id });
        box.SelectionChanged += (_, _) => { if (box.SelectedItem is ComboBoxItem { Tag: string v }) onChange(v); };
        return box;
    }

    private static void SelectTag(ComboBox box, string? tag)
    {
        foreach (var item in box.Items.OfType<ComboBoxItem>())
            if ((string)item.Tag == (tag ?? "")) { box.SelectedItem = item; return; }
        box.SelectedIndex = 0;
    }

    private void ColorButton(Grid g, string key, string label, int row, int col, Action<CustomTheme, string> set)
    {
        var swatch = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.Gray) };
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        content.Children.Add(swatch);
        content.Children.Add(new TextBlock { Text = label });
        var picker = new ColorPicker { IsAlphaEnabled = false, IsMoreButtonVisible = true, IsColorChannelTextInputVisible = true };
        var button = new Button { Content = content, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
            Flyout = new Flyout { Content = picker } };
        picker.ColorChanged += (_, e) =>
        {
            swatch.Background = new SolidColorBrush(e.NewColor);
            ThemeChanged(t => set(t, Hex(e.NewColor)));
        };
        Grid.SetRow(button, row); Grid.SetColumn(button, col);
        g.Children.Add(button);
        _tColors[key] = (button, picker);
    }

    private static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    private static Color ParseColor(string? hex)
    {
        if (string.IsNullOrEmpty(hex) || hex.Length != 7) return Microsoft.UI.Colors.White;
        byte P(int i) => Convert.ToByte(hex.Substring(i, 2), 16);
        return Color.FromArgb(255, P(1), P(3), P(5));
    }

    private void FillEditList()
    {
        _themeUiLoading = true;
        _tEditBox.Items.Clear();
        var all = _issue.CustomThemes.Concat(AppServices.Redazione.LoadThemes()).GroupBy(t => t.Id).Select(g => g.First()).ToList();
        foreach (var t in all) _tEditBox.Items.Add(new ComboBoxItem { Content = t.Name, Tag = t.Id });
        if (_editTheme != null) SelectTag(_tEditBox, _editTheme.Id); else _tEditBox.SelectedIndex = -1;
        _themeUiLoading = false;
    }

    private void LoadThemeIntoUi()
    {
        _tFields.Visibility = _editTheme == null ? Visibility.Collapsed : Visibility.Visible;
        if (_editTheme == null) return;
        _themeUiLoading = true;
        var t = _editTheme;
        _tName.Text = t.Name;
        SelectTag(_tBase, t.BaseId);
        foreach (var (key, value) in new[] { ("paper", t.Paper), ("ink", t.Ink), ("accent", t.Accent), ("highlight", t.Highlight.Length > 0 ? t.Highlight : "#FFD400") })
        {
            var (button, picker) = _tColors[key];
            picker.Color = ParseColor(value);
            ((Border)((StackPanel)button.Content).Children[0]).Background = new SolidColorBrush(ParseColor(value));
        }
        _tHighlightOn.IsOn = t.Highlight.Length > 0;
        SelectTag(_tHead, t.HeadFont); SelectTag(_tBody, t.BodyFont); SelectTag(_tKicker, t.KickerFont); SelectTag(_tMast, t.MastheadFont);
        SelectTag(_tWeight, t.HeadWeight.ToString());
        _tItalic.IsOn = t.HeadItalic; _tUpper.IsOn = t.HeadUppercase;
        _tHeadScale.Value = t.HeadScale * 100; _tBodyScale.Value = t.BodyScale * 100;
        SelectTag(_tRule, t.Rule); SelectTag(_tAlign, t.LeadAlign);
        UpdateUsage();
        _themeUiLoading = false;
    }

    private void UpdateUsage()
    {
        if (_editTheme == null) return;
        var pages = _issue.Pages.Select((p, i) => (p, i)).Where(x => (x.p.ThemeId ?? _issue.ThemeId) == _editTheme.Id).Select(x => x.i + 1).ToList();
        _tUsage.Text = pages.Count == 0 ? L.ThemeNotUsed : $"{L.ThemeUsedOn} {string.Join(", ", pages)}";
    }

    /// <summary>Любая правка поля: обновить тему, сохранить в библиотеку и (с задержкой) перерисовать полосу.</summary>
    private void ThemeChanged(Action<CustomTheme> change)
    {
        if (_themeUiLoading || _editTheme == null) return;
        change(_editTheme);
        _themeTimer?.Stop();
        _themeTimer?.Start();
    }

    private async Task ApplyThemeEditAsync()
    {
        if (_editTheme == null) return;
        _editTheme.Normalize();
        AppServices.Redazione.UpsertTheme(_editTheme);
        if (ThemeCatalog.Custom(_issue, _editTheme.Id) != null)
        {
            ThemeCatalog.Put(_issue, _editTheme);
            await CommitStructureAsync();
        }
        else RefreshThemeLists();
        // имя могло поменяться
        if (_tEditBox.SelectedItem is ComboBoxItem item && (string)item.Tag == _editTheme.Id) item.Content = _editTheme.Name;
    }

    private async Task NewThemeAsync(bool copyCurrent)
    {
        CustomTheme t;
        if (copyCurrent && _editTheme != null)
        {
            t = _editTheme.Clone();
            t.Id = "my-" + Guid.NewGuid().ToString("N")[..6];
            t.Name = _editTheme.Name + " 2";
        }
        else
        {
            // новая тема — копия того, что сейчас на странице
            var current = _issue.Pages.Count > 0 ? _issue.Pages[_currentPage].ThemeId ?? _issue.ThemeId : _issue.ThemeId;
            t = ThemeCatalog.Custom(_issue, current)?.Clone() ?? CustomTheme.From(current);
            t.Id = "my-" + Guid.NewGuid().ToString("N")[..6];
            t.Name = L.Language == "it" ? "Il mio tema" : "Моя тема";
        }
        t.Normalize();
        AppServices.Redazione.UpsertTheme(t);
        _editTheme = t;
        FillEditList();
        LoadThemeIntoUi();
        // сразу применяем к текущей странице, чтобы было видно, что правишь
        await ApplyTargetAsync(page: true);
    }

    private async Task ApplyTargetAsync(bool page)
    {
        if (_editTheme == null || _issue.Pages.Count == 0) return;
        Snapshot();
        _editTheme.Normalize();
        ThemeCatalog.Put(_issue, _editTheme);
        if (page) _issue.Pages[_currentPage].ThemeId = _editTheme.Id;
        else
        {
            _issue.ThemeId = _editTheme.Id;
            foreach (var p in _issue.Pages) p.ThemeId = null;
        }
        ThemeCatalog.Prune(_issue);
        await CommitStructureAsync();
        UpdateUsage();
    }

    private async Task DeleteThemeAsync()
    {
        if (_editTheme == null || !await ConfirmAsync(L.ConfirmDeleteTheme)) return;
        var id = _editTheme.Id;
        AppServices.Redazione.DeleteTheme(id);
        // в этом выпуске тема продолжает жить, пока используется; иначе — вычищаем
        ThemeCatalog.Prune(_issue);
        _editTheme = null;
        FillEditList();
        LoadThemeIntoUi();
        await CommitStructureAsync();
    }
}
