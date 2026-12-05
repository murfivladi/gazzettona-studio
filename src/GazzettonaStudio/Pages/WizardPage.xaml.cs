using GazzettonaStudio.Core;
using GazzettonaStudio.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using Windows.Storage.Pickers;
using Page = Microsoft.UI.Xaml.Controls.Page;

namespace GazzettonaStudio.Pages;

/// <summary>Мастер нового выпуска: идея → вопросы ИИ → план → тексты, перевод и картинки.</summary>
public sealed partial class WizardPage : Page
{
    private Issue _issue = null!;
    private WizardContext _ctx = null!;
    private Task<WeatherInfo?>? _weatherTask;
    private List<WizardQuestion> _questions = new();
    private List<WizardAnswer> _answers = new();
    private int _index;
    private bool _busy;
    private bool _saved;
    private bool _limitWarned;
    private List<QuickNote> _pendingNotes = new();

    private IssueStore Store => AppServices.Store;

    public WizardPage()
    {
        InitializeComponent();
        VoiceInput.Attach(IdeaMic, IdeaBox, () => AddCost, ShowError);
        VoiceInput.Attach(AnswerMic, AnswerBox, () => AddCost, ShowError);
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        App.MainWindow?.SetPaneVisible(false);

        var all = Store.LoadAll();
        _issue = IssueFactory.CreateDefault(Store.NextNumber());
        _ctx = new WizardContext
        {
            Number = _issue.Number,
            Date = _issue.Date,
            City = _issue.City,
            QuestionLanguage = L.Language == "it" ? Lang.It : Lang.Ru,
            RecentHeadlines = all.Take(3)
                .SelectMany(i => i.AllBlocks.Take(2).Select(b => b.Headline.Get(AppServices.Settings.EditorLanguage)))
                .Where(h => !string.IsNullOrWhiteSpace(h)).ToList()
        };
        _pendingNotes = AppServices.Redazione.PendingNotes();
        _ctx.Notes = _pendingNotes.Select(n => n.Text).ToList();
        if (_pendingNotes.Count > 0 && string.IsNullOrWhiteSpace(IdeaBox.Text))
            IdeaBox.PlaceholderText = string.Format(L.NotesWillBeUsed, _pendingNotes.Count);
        TitleText.Text = $"{L.NewIssue} · {L.IssueN} {_issue.Number}";
        UpdateCost();
        // погода нужна и для вопросов, и для шапки — запрашиваем сразу
        _weatherTask = AppServices.FetchWeatherAsync(_issue.Date, AddCost);
        Show(IntroPanel);
        if (!AppServices.HasApiKey) ShowError(L.NoKey);
    }

    // ───────────────────────── Шаги ─────────────────────────

    private void Show(FrameworkElement panel)
    {
        IntroPanel.Visibility = panel == IntroPanel ? Visibility.Visible : Visibility.Collapsed;
        QuestionPanel.Visibility = panel == QuestionPanel ? Visibility.Visible : Visibility.Collapsed;
        BuildPanel.Visibility = panel == BuildPanel ? Visibility.Visible : Visibility.Collapsed;
        ProgressPanel.Visibility = panel == IntroPanel ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SetLoading(string? text)
    {
        LoadingPanel.Visibility = text == null ? Visibility.Collapsed : Visibility.Visible;
        LoadingText.Text = text ?? "";
        _busy = text != null;
    }

    private async void Start_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var engine = AppServices.CreateWizard(AddCost);
        if (engine == null) { ShowError(L.NoKey); return; }

        _ctx.Idea = IdeaBox.Text;
        SetLoading(L.PreparingQuestions);
        IntroPanel.Visibility = Visibility.Collapsed;
        try
        {
            _ctx.Weather = await AwaitWeatherAsync();
            _issue.Weather = _ctx.Weather;
            _questions = (await engine.QuestionsAsync(_ctx)).ToList();
            _answers = _questions.Select(q => new WizardAnswer { Question = q.Text }).ToList();
            SetLoading(null);
            if (_questions.Count == 0) ShowBuild();
            else ShowQuestion(0);
        }
        catch (Exception ex)
        {
            SetLoading(null);
            Show(IntroPanel);
            ShowError(ex.Message);
        }
    }

    private async Task<WeatherInfo?> AwaitWeatherAsync()
    {
        if (_weatherTask == null) return null;
        var done = await Task.WhenAny(_weatherTask, Task.Delay(TimeSpan.FromSeconds(20)));
        return done == _weatherTask ? await _weatherTask : null;
    }

    private void EmptyIssue_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var issue = Store.CreateNew();
        App.MainWindow?.OpenEditor(issue.Id);
    }

    private void ShowQuestion(int index)
    {
        _index = index;
        var q = _questions[index];
        var a = _answers[index];
        Show(QuestionPanel);
        StepText.Text = string.Format(L.QuestionOf, index + 1, _questions.Count);
        Progress.Value = 100.0 * index / Math.Max(1, _questions.Count);
        QuestionText.Text = q.Text;

        OptionsList.SelectionMode = q.Multi ? ListViewSelectionMode.Multiple : ListViewSelectionMode.Single;
        OptionsList.ItemsSource = q.Options.ToList();
        OptionsList.Visibility = q.Options.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (q.Multi)
        {
            foreach (var s in a.Selected) OptionsList.SelectedItems.Add(s);
        }
        else
        {
            OptionsList.SelectedItem = a.Selected.FirstOrDefault();
        }
        AnswerBox.Text = a.Text;
        UpdatePhotosText();
    }

    private void SaveCurrent()
    {
        if (_index < 0 || _index >= _answers.Count) return;
        var a = _answers[_index];
        a.Selected = OptionsList.SelectedItems.OfType<string>().ToList();
        a.Text = AnswerBox.Text;
    }

    private void UpdatePhotosText()
    {
        var photos = _answers.Count > _index ? _answers[_index].Photos : new List<string>();
        PhotosText.Text = photos.Count == 0 ? "" : L.PhotosAttached + string.Join(", ", photos.Select(p => Path.GetFileName(p)));
    }

    private void Next_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrent();
        if (_index + 1 < _questions.Count) ShowQuestion(_index + 1);
        else ShowBuild();
    }

    private void QuestionBack_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrent();
        if (_index > 0) ShowQuestion(_index - 1);
        else Show(IntroPanel);
    }

    private void Enough_Click(object sender, RoutedEventArgs e)
    {
        SaveCurrent();
        ShowBuild();
    }

    private async void AttachPhoto_Click(object sender, RoutedEventArgs e)
    {
        if (_answers.Count == 0) return;
        var picker = new FileOpenPicker();
        foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".webp" }) picker.FileTypeFilter.Add(ext);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
        var files = await picker.PickMultipleFilesAsync();
        foreach (var f in files)
            _answers[_index].Photos.Add(Store.ImportImage(_issue, f.Path));
        UpdatePhotosText();
    }

    private void ShowBuild()
    {
        Show(BuildPanel);
        StepText.Text = L.BuildTitle;
        Progress.Value = 100;
        BuildMastheadBox.ItemsSource = new[] { L.AiDecides }.Concat(Mastheads.All.Select(m => m.Name)).ToList();
        BuildMastheadBox.SelectedIndex = 0;
        BuildThemeBox.ItemsSource = new[] { L.AiDecides }.Concat(Themes.All.Select(t => t.Name)).ToList();
        BuildThemeBox.SelectedIndex = 0;
        BuildLangBox.SelectedIndex = AppServices.Settings.EditorLanguage == Lang.Ru ? 1 : 0;
        ImagesCheck.IsChecked = AppServices.Settings.WizardImages;
    }

    private void BuildBack_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        if (_questions.Count > 0) ShowQuestion(_questions.Count - 1);
        else Show(IntroPanel);
    }

    // ───────────────────────── Сборка выпуска ─────────────────────────

    private async void Build_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var engine = AppServices.CreateWizard(AddCost);
        var ai = AppServices.CreateAi(AddCost);
        var polza = AppServices.CreatePolza(AddCost);
        if (engine == null || ai == null || polza == null) { ShowError(L.NoKey); return; }

        var lang = BuildLangBox.SelectedIndex == 1 ? Lang.Ru : Lang.It;
        string? theme = BuildThemeBox.SelectedIndex > 0 ? Themes.All[BuildThemeBox.SelectedIndex - 1].Id : null;
        string? masthead = BuildMastheadBox.SelectedIndex > 0 ? Mastheads.All[BuildMastheadBox.SelectedIndex - 1].Id : null;
        var withImages = ImagesCheck.IsChecked == true;
        var translate = TranslateCheck.IsChecked == true;
        AppServices.Settings.WizardImages = withImages;
        AppServices.Settings.EditorLanguage = lang;
        AppServices.SaveSettings();

        BuildButton.IsEnabled = false;
        var problems = new List<string>();
        try
        {
            SetLoading(L.StepPlan);
            _issue.Weather ??= await AwaitWeatherAsync();
            _ctx.Weather = _issue.Weather;
            var plan = await engine.PlanAsync(_ctx, _answers, lang);
            var photos = _answers.SelectMany(a => a.Photos).ToList();
            WizardEngine.ApplyPlan(_issue, plan, lang, photos, theme, masthead);
            GameAnswers.AppendFromPrevious(_issue, Store.Previous(_issue.Number));
            Store.Save(_issue);
            _saved = true;
            if (_pendingNotes.Count > 0) AppServices.Redazione.MarkNotesUsed(_pendingNotes.Select(n => n.Id), _issue.Number);

            // в рубрике «Игры»: первый блок — кроссворд, второй — судоку
            var gameBlocks = _issue.AllBlocks.Where(b => b.Rubric == Rubrics.Games && b.Game == null).ToList();
            if (gameBlocks.Count > 0)
            {
                SetLoading($"{L.Crossword}…");
                try { GameMaker.Apply(gameBlocks[0], await GameMaker.CrosswordAsync(ai, _issue, _ctx.Idea)); }
                catch (Exception ex) { problems.Add(ex.Message); }
                if (gameBlocks.Count > 1) GameMaker.Apply(gameBlocks[1], await Task.Run(() => GameMaker.Sudoku()));
                Store.Save(_issue);
            }

            if (translate)
            {
                var blocks = _issue.AllBlocks.Where(b => !b.IsEmpty(lang)).ToList();
                for (int i = 0; i < blocks.Count; i++)
                {
                    SetLoading($"{L.StepTranslate} {i + 1}/{blocks.Count}…");
                    try
                    {
                        AiEditor.Apply(blocks[i], Lang.Other(lang), await ai.TranslateAsync(blocks[i], lang));
                    }
                    catch (Exception ex) { problems.Add(ex.Message); break; }
                    Store.Save(_issue);
                }
            }

            if (withImages)
            {
                var blocks = _issue.AllBlocks.Where(b => b.ImageFile == null && !string.IsNullOrWhiteSpace(b.ImagePrompt)).ToList();
                for (int i = 0; i < blocks.Count; i++)
                {
                    SetLoading($"{L.StepImages} {i + 1}/{blocks.Count}… {L.GeneratingImage}");
                    try
                    {
                        var bytes = await polza.GenerateImageAsync(AppServices.Settings.ImageModel,
                            AiEditor.FullImagePrompt(blocks[i], blocks[i].ImagePrompt!));
                        blocks[i].ImageFile = AppServices.SaveImageBytes(_issue, bytes);
                        Store.Save(_issue);
                    }
                    catch (Exception ex) { problems.Add(ex.Message); break; }
                }
            }

            Store.Save(_issue);
            AppServices.PendingMessage = problems.Count == 0 ? null : string.Join("\n", problems.Distinct());
            SetLoading(null);
            App.MainWindow?.OpenEditor(_issue.Id);
        }
        catch (Exception ex)
        {
            SetLoading(null);
            ShowError(ex.Message);
            BuildButton.IsEnabled = true;
        }
    }

    // ───────────────────────── Расходы ─────────────────────────

    /// <summary>Polza сообщает стоимость из фонового потока — переносим в поток интерфейса.</summary>
    private void AddCost(double rub)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _issue.SpentRub += rub;
            UpdateCost();
            if (_saved) Store.Save(_issue);
        });
    }

    private void UpdateCost()
    {
        var limit = AppServices.Settings.IssueLimitRub;
        CostText.Text = $"{L.Spent}: {_issue.SpentRub:0.00} ₽" + (limit > 0 ? $" / {L.Limit} {limit:0} ₽" : "");
        if (limit > 0 && _issue.SpentRub > limit && !_limitWarned)
        {
            _limitWarned = true;
            Info.Severity = InfoBarSeverity.Warning;
            Info.Title = L.Spent;
            Info.Message = L.LimitExceeded;
            Info.IsOpen = true;
        }
    }

    private void ShowError(string message)
    {
        Info.Severity = InfoBarSeverity.Error;
        Info.Title = L.Error;
        Info.Message = message;
        Info.IsOpen = true;
    }

    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        // мастер бросили до сборки: убираем скопированные фото, чтобы не копились пустые папки
        if (!_saved)
        {
            var folder = Store.FolderOf(_issue);
            if (Directory.Exists(folder) && !File.Exists(Path.Combine(folder, IssueStore.IssueFileName)))
            {
                try { Directory.Delete(folder, recursive: true); } catch (IOException) { }
            }
        }
        App.MainWindow?.ShowArchive();
    }
}
