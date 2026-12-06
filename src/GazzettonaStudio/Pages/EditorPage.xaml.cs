using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using GazzettonaStudio.Core;
using GazzettonaStudio.Services;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.Web.WebView2.Core;
using Windows.Storage.Pickers;


using GzPage = GazzettonaStudio.Core.Page;
using Page = Microsoft.UI.Xaml.Controls.Page;

namespace GazzettonaStudio.Pages;

public sealed partial class EditorPage : Page, IAgentHost
{
    private const string IssueHost = "issue.gazzettona";
    private const string AppHost = "app.gazzettona";
    private const string IssueBaseUrl = "https://" + IssueHost + "/";
    private const string AppBaseUrl = "https://" + AppHost + "/";

    private sealed record Warning(string Block, int Page, string Kind);

    private Issue _issue = null!;
    private string _lang = Lang.It;
    private string? _selectedBlockId;
    private int _currentPage;
    private bool _loading;
    private bool _busy;
    private List<Warning> _warnings = new();
    private TaskCompletionSource<bool>? _readyTcs;
    private DispatcherQueueTimer? _saveTimer;
    private DateTime _lastSnapshot = DateTime.MinValue;
    private bool _limitWarned;
    private IssueAgent? _agent;
    private CancellationTokenSource? _agentCts;

    private IssueStore Store => AppServices.Store;
    private WebView2? _web;
    private WebView2 Web => _web ?? throw new InvalidOperationException(L.WebViewTimeout);
    private bool WebReady => _web?.CoreWebView2 != null;
    private CoreWebView2 Core => Web.CoreWebView2;

    public EditorPage()
    {
        InitializeComponent();
        VoiceInput.Attach(TopicMic, TopicBox, () => AddCost, ShowError);
        VoiceInput.Attach(ChatMic, ChatBox, () => AddCost, ShowError);
    }

    // ───────────────────────── Загрузка ─────────────────────────

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        var issue = e.Parameter is string id ? Store.Load(id) : null;
        if (issue == null)
        {
            App.MainWindow?.ShowArchive();
            return;
        }
        _issue = issue;
        _lang = AppServices.Settings.EditorLanguage == Lang.Ru ? Lang.Ru : Lang.It;
        if (App.MainWindow != null) App.MainWindow.Closed += MainWindow_Closed;

        _saveTimer = DispatcherQueue.CreateTimer();
        _saveTimer.Interval = TimeSpan.FromMilliseconds(800);
        _saveTimer.IsRepeating = false;
        _saveTimer.Tick += (_, _) => SaveNow();

        InitControls();
        try
        {
            await InitWebAsync();
            await RenderAsync();
            Snapshot();
            if (AppServices.PendingMessage is { } pending)
            {
                AppServices.PendingMessage = null;
                ShowError(pending);
            }
            if (_issue.Weather == null && WeatherService.IsAvailableFor(_issue.Date, DateTime.Today))
                await LoadWeatherAsync(silent: true);
        }
        catch (Exception ex)
        {
            AppServices.Log("Editor load failed: " + ex);
            WebLoading.Visibility = Visibility.Collapsed;
            ShowError($"{ex.Message}\n{L.SeeLog} {AppServices.LogPath}");
        }
    }

    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        if (App.MainWindow != null) App.MainWindow.Closed -= MainWindow_Closed;
        if (_issue != null) SaveNow();
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args) => SaveNow();

    private void InitControls()
    {
        _loading = true;
        TitleText.Text = $"{L.IssueN} {_issue.Number}";
        StatusText.Text = L.Saved;

        MastheadBox.ItemsSource = Mastheads.All.Select(m => m.Name).ToList();
        MastheadBox.SelectedIndex = Math.Max(0, IndexOf(Mastheads.All, _issue.MastheadId));
        RefreshThemeLists();
        ToolTipService.SetToolTip(ThemeEditorButton, L.ThemeEditor);
        SpanBox.ItemsSource = new[] { $"1 {L.Columns}", $"2 {L.Columns}", $"3 {L.Columns}" };

        ToolTipService.SetToolTip(MastheadBox, L.Masthead);
        ToolTipService.SetToolTip(ThemeBox, L.Theme);

        RubricMenu.Items.Clear();
        foreach (var r in Rubrics.All)
        {
            var item = new MenuFlyoutItem { Text = L.Language == "it" ? r.NameIt : r.NameRu, Tag = r.Id };
            item.Click += AddRubric_Click;
            RubricMenu.Items.Add(item);
        }

        UpdateLangButtons();
        UpdateCost();
        UpdateWeatherText();
        RefreshPages();
        UpdateBlockPanel();
        UpdateWarnings();
        _loading = false;
    }

    private static int IndexOf(IReadOnlyList<ThemeInfo> list, string id)
    {
        for (int i = 0; i < list.Count; i++) if (list[i].Id == id) return i;
        return -1;
    }

    private async Task InitWebAsync()
    {
        string version;
        try { version = CoreWebView2Environment.GetAvailableBrowserVersionString(); }
        catch (Exception ex)
        {
            AppServices.Log("WebView2 runtime not found: " + ex);
            throw new InvalidOperationException(L.WebViewMissing, ex);
        }
        AppServices.Log("WebView2 runtime " + version);

        // попытка 1 — обычный режим; попытка 2 — без ускорения видеокартой, в отдельной папке
        if (!await TryCreateWebViewAsync(safeMode: false) && !await TryCreateWebViewAsync(safeMode: true))
            throw new TimeoutException(L.WebViewTimeout);

        var folder = Store.FolderOf(_issue);
        Directory.CreateDirectory(folder);
        Core.SetVirtualHostNameToFolderMapping(IssueHost, folder, CoreWebView2HostResourceAccessKind.Allow);
        Core.SetVirtualHostNameToFolderMapping(AppHost, Path.Combine(AppContext.BaseDirectory, "Web"), CoreWebView2HostResourceAccessKind.Allow);
        Core.Settings.IsStatusBarEnabled = false;
        Core.Settings.IsZoomControlEnabled = true;
        Core.WebMessageReceived += Core_WebMessageReceived;
        Core.ProcessFailed += (_, a) => DispatcherQueue.TryEnqueue(() =>
        {
            AppServices.Log("WebView2 process failed: " + a.ProcessFailedKind);
            ShowError(L.WebViewCrashed);
        });
        Core.NavigationCompleted += (_, a) =>
        {
            if (!a.IsSuccess) AppServices.Log("Navigation failed: " + a.WebErrorStatus);
        };
    }

    /// <summary>Создаёт новый WebView2 в WebHost; false — не поднялся за отведённое время.</summary>
    private async Task<bool> TryCreateWebViewAsync(bool safeMode)
    {
        WebLoadingText.Text = safeMode ? L.WebViewSafeMode : L.WebViewStarting;
        if (_web != null)
        {
            WebHost.Children.Remove(_web);
            try { _web.Close(); } catch (Exception) { }
            _web = null;
        }

        var web = new WebView2 { Visibility = Visibility.Visible };
        WebHost.Children.Add(web);
        if (!web.IsLoaded)
        {
            var loaded = new TaskCompletionSource();
            web.Loaded += (_, _) => loaded.TrySetResult();
            await Task.WhenAny(loaded.Task, Task.Delay(TimeSpan.FromSeconds(5)));
        }

        try
        {
            var folder = AppServices.WebViewFolder(safeMode ? "-safe" : "");
            Directory.CreateDirectory(folder);
            var options = new CoreWebView2EnvironmentOptions();
            if (safeMode) options.AdditionalBrowserArguments = "--disable-gpu --disable-gpu-compositing";
            var env = await CoreWebView2Environment.CreateWithOptionsAsync(null, folder, options);
            env.BrowserProcessExited += (_, a) => AppServices.Log($"WebView2 browser exited: {a.BrowserProcessExitKind}");
            AppServices.Log($"WebView2 env ready ({(safeMode ? "safe" : "normal")}), control {web.ActualWidth:0}x{web.ActualHeight:0}, loaded={web.IsLoaded}");

            var init = web.EnsureCoreWebView2Async(env).AsTask();
            if (await Task.WhenAny(init, Task.Delay(TimeSpan.FromSeconds(25))) != init)
            {
                AppServices.Log($"WebView2 init timeout ({(safeMode ? "safe" : "normal")})");
                WebHost.Children.Remove(web);
                return false;
            }
            await init;
        }
        catch (Exception ex)
        {
            AppServices.Log($"WebView2 init failed ({(safeMode ? "safe" : "normal")}): {ex}");
            WebHost.Children.Remove(web);
            if (safeMode) throw;
            return false;
        }

        _web = web;
        WebLoading.Visibility = Visibility.Collapsed;
        AppServices.Log($"WebView2 ready ({(safeMode ? "safe" : "normal")}), control {web.ActualWidth:0}x{web.ActualHeight:0}");
        return true;
    }

    // ───────────────────────── Вёрстка в WebView2 ─────────────────────────

    /// <summary>Пересобирает HTML выпуска и ждёт, пока страница загрузит шрифты.</summary>
    private async Task RenderAsync(bool editable = true, string? lang = null, bool light = false, bool bw = false)
    {
        if (!WebReady) return;
        double scrollY = 0;
        if (editable)
        {
            try { double.TryParse(await Core.ExecuteScriptAsync("window.scrollY"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out scrollY); }
            catch (Exception) { scrollY = 0; }
        }

        var html = Renderer.Render(_issue, lang ?? _lang, new RenderOptions
        {
            Editable = editable,
            IssueBaseUrl = IssueBaseUrl,
            AppBaseUrl = AppBaseUrl,
            LightImages = light,
            BlackWhite = bw
        });
        var file = Path.Combine(Store.FolderOf(_issue), "_render.html");
        await File.WriteAllTextAsync(file, html, new UTF8Encoding(false));

        _readyTcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        Core.Navigate($"{IssueBaseUrl}_render.html?v={DateTime.Now.Ticks}");
        if (await Task.WhenAny(_readyTcs.Task, Task.Delay(TimeSpan.FromSeconds(15))) != _readyTcs.Task)
        {
            AppServices.Log($"Page did not report ready: {file}");
            ShowError($"{L.PageNotReady}\n{L.SeeLog} {AppServices.LogPath}");
        }

        if (editable)
        {
            if (scrollY > 0) Post(new JsonObject { ["type"] = "scrollTo", ["y"] = scrollY });
            if (_selectedBlockId != null) Post(new JsonObject { ["type"] = "select", ["block"] = _selectedBlockId });
        }
    }

    private void Post(JsonObject msg)
    {
        if (!WebReady) return;
        try { Core.PostWebMessageAsJson(msg.ToJsonString()); }
        catch (Exception) { /* страница ещё грузится — сообщение не критично */ }
    }

    private void Core_WebMessageReceived(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        JsonNode? msg;
        try { msg = JsonNode.Parse(args.TryGetWebMessageAsString()); }
        catch (Exception) { return; }
        if (msg == null) return;

        switch (Str(msg["type"]))
        {
            case "ready":
                var diag = $"Page ready: pages={msg["pages"]}, viewport={msg["w"]}x{msg["h"]}, {Str(msg["vis"])}, control={Web.ActualWidth:0}x{Web.ActualHeight:0}, visible={Web.Visibility}";
                AppServices.Log(diag);
                _readyTcs?.TrySetResult(true);
                break;

            case "select":
                _selectedBlockId = Str(msg["block"]);
                var page = _selectedBlockId == null ? null : _issue.PageOf(_selectedBlockId);
                if (page != null) SetCurrentPage(_issue.Pages.IndexOf(page), scroll: false);
                UpdateBlockPanel();
                break;

            case "edit":
                ApplyEdit(Str(msg["scope"]), Str(msg["block"]), Str(msg["field"]), Str(msg["value"]) ?? "");
                break;

            case "frame":
                ApplyFrame(msg);
                break;

            case "warnings":
                _warnings = (msg["items"] as JsonArray ?? new JsonArray())
                    .Select(i => new Warning(Str(i?["block"]) ?? "", (int?)i?["page"]?.GetValue<double>() ?? 0, Str(i?["kind"]) ?? ""))
                    .Where(w => w.Block.Length > 0)
                    .ToList();
                UpdateWarnings();
                break;
        }
    }

    private void ApplyFrame(JsonNode msg)
    {
        var block = Str(msg["block"]) is string id ? _issue.FindBlock(id) : null;
        var page = block == null ? null : _issue.PageOf(block.Id);
        if (block == null || page == null) return;
        double D(string k) => msg[k] is JsonValue v && v.TryGetValue<double>(out var d) ? d : 0;
        var f = block.Frame ??= new BlockFrame();
        f.X = D("x"); f.Y = D("y"); f.W = D("w"); f.H = D("h");
        FreeCanvas.Clamp(f, _issue.Pages.IndexOf(page));
        ScheduleSave();
    }

    private static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private void ApplyEdit(string? scope, string? blockId, string? field, string value)
    {
        if (field == null) return;
        if (scope == "issue")
        {
            if (field == "motto") _issue.Motto.Set(_lang, value);
            else if (field == "price") _issue.Price.Set(_lang, value);
        }
        else
        {
            var block = blockId == null ? null : _issue.FindBlock(blockId);
            if (block == null || field is not ("kicker" or "headline" or "body")) return;
            block.Field(field).Set(_lang, value);
            if (field == "kicker") RefreshPages();
        }
        ScheduleSave();
    }

    // ───────────────────────── Сохранение ─────────────────────────

    private void ScheduleSave()
    {
        StatusText.Text = L.Saving;
        _saveTimer?.Stop();
        _saveTimer?.Start();
    }

    private void SaveNow()
    {
        _saveTimer?.Stop();
        try
        {
            Store.Save(_issue);
            StatusText.Text = L.Saved;
            if (DateTime.Now - _lastSnapshot > TimeSpan.FromMinutes(3)) Snapshot();
        }
        catch (IOException ex)
        {
            ShowError(ex.Message);
        }
    }

    private void Snapshot()
    {
        try { Store.Snapshot(_issue); _lastSnapshot = DateTime.Now; }
        catch (IOException) { /* история версий не должна мешать работе */ }
    }

    /// <summary>Изменение структуры: сохранить, обновить списки и перерисовать полосу.</summary>
    private async Task CommitStructureAsync()
    {
        RefreshThemeLists();
        SaveNow();
        RefreshPages();
        UpdateBlockPanel();
        await RenderAsync();
    }

    // ───────────────────────── Страницы и рубрики ─────────────────────────

    private void RefreshPages()
    {
        var wasLoading = _loading;
        _loading = true;
        var items = new List<string>();
        for (int i = 0; i < _issue.Pages.Count; i++)
        {
            var kickers = _issue.Pages[i].Blocks.Select(b => b.Kicker.Get(_lang)).Where(k => !string.IsNullOrWhiteSpace(k)).Distinct().Take(2);
            var label = string.Join(", ", kickers);
            items.Add($"{i + 1} · {(label.Length == 0 ? "—" : label)}");
        }
        PagesList.ItemsSource = items;
        _currentPage = Math.Clamp(_currentPage, 0, Math.Max(0, _issue.Pages.Count - 1));
        if (items.Count > 0) PagesList.SelectedIndex = _currentPage;
        UpdatePageTheme();
        _loading = wasLoading;
    }

    private void SetCurrentPage(int index, bool scroll)
    {
        if (index < 0 || index >= _issue.Pages.Count) return;
        _currentPage = index;
        var wasLoading = _loading;
        _loading = true;
        PagesList.SelectedIndex = index;
        UpdatePageTheme();
        _loading = wasLoading;
        if (scroll) Post(new JsonObject { ["type"] = "scrollToPage", ["index"] = index });
    }

    private void UpdatePageTheme()
    {
        if (_issue.Pages.Count == 0) return;
        FreeSwitch.IsOn = _issue.Pages[_currentPage].Free;
        var themeId = _issue.Pages[_currentPage].ThemeId;
        PageThemeBox.SelectedIndex = themeId == null ? 0 : IndexOf(_themes, themeId) + 1;
    }

    private void PagesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || PagesList.SelectedIndex < 0) return;
        SetCurrentPage(PagesList.SelectedIndex, scroll: true);
    }

    private async void PageThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || PageThemeBox.SelectedIndex < 0 || _issue.Pages.Count == 0) return;
        _issue.Pages[_currentPage].ThemeId = PageThemeBox.SelectedIndex == 0 ? null : UseTheme(_themes[PageThemeBox.SelectedIndex - 1].Id);
        ThemeCatalog.Prune(_issue);
        await CommitStructureAsync();
    }

    private async void FreeSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || _issue.Pages.Count == 0) return;
        var page = _issue.Pages[_currentPage];
        if (page.Free == FreeSwitch.IsOn) return;
        Snapshot();
        if (FreeSwitch.IsOn)
        {
            // берём реальные места блоков из текущей вёрстки, чтобы страница не «прыгнула»
            try
            {
                var raw = WebReady ? await Core.ExecuteScriptAsync($"JSON.stringify(window.gz.frames({_currentPage}))") : null;
                var json = raw == null ? null : JsonNode.Parse(raw)?.GetValue<string>();
                if (json != null && JsonNode.Parse(json) is JsonArray arr)
                {
                    int z = 0;
                    foreach (var item in arr)
                    {
                        var b = Str(item?["block"]) is string id ? page.Blocks.FirstOrDefault(x => x.Id == id) : null;
                        if (b == null) continue;
                        double D(string k) => item?[k] is JsonValue v && v.TryGetValue<double>(out var d) ? d : 0;
                        b.Frame = new BlockFrame { X = D("x"), Y = D("y"), W = D("w"), H = D("h"), Z = ++z };
                        FreeCanvas.Clamp(b.Frame, _currentPage);
                    }
                }
            }
            catch (Exception ex) { AppServices.Log($"frames: {ex.Message}"); }
            page.Free = true;
            FreeCanvas.EnsureFrames(page, _currentPage);
        }
        else
        {
            FreeCanvas.SortByPosition(page);
            page.Free = false;
        }
        await CommitStructureAsync();
    }

    private async void BringFront_Click(object sender, RoutedEventArgs e) => await ChangeZAsync(front: true);
    private async void SendBack_Click(object sender, RoutedEventArgs e) => await ChangeZAsync(front: false);

    private async Task ChangeZAsync(bool front)
    {
        var block = SelectedBlock;
        var page = block == null ? null : _issue.PageOf(block.Id);
        if (block == null || page == null) return;
        if (front) FreeCanvas.BringToFront(page, block); else FreeCanvas.SendToBack(page, block);
        await CommitStructureAsync();
    }

    private void RotateSlider_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        var block = SelectedBlock;
        if (_loading || block?.Frame == null) return;
        block.Frame.Rotate = e.NewValue;
        // поворачиваем сразу в полосе, без перерисовки
        var js = $"(function(){{var b=document.querySelector('.block[data-block=\"{block.Id}\"]');if(b)b.style.transform='rotate({e.NewValue.ToString(System.Globalization.CultureInfo.InvariantCulture)}deg)';}})()";
        if (WebReady) _ = Core.ExecuteScriptAsync(js);
        ScheduleSave();
    }

    private void RotateSlider_Commit(object sender, PointerRoutedEventArgs e) => ScheduleSave();
    private void RotateSlider_KeyUp(object sender, KeyRoutedEventArgs e) => ScheduleSave();

    private async void AddPage_Click(object sender, RoutedEventArgs e)
    {
        _issue.Pages.Insert(Math.Min(_currentPage + 1, _issue.Pages.Count), new GzPage());
        _currentPage = Math.Min(_currentPage + 1, _issue.Pages.Count - 1);
        await CommitStructureAsync();
        Post(new JsonObject { ["type"] = "scrollToPage", ["index"] = _currentPage });
    }

    private async void AddRubric_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is not string rubricId) return;
        if (_issue.Pages.Count == 0) _issue.Pages.Add(new GzPage());
        var block = Rubrics.NewBlock(rubricId);
        _issue.Pages[_currentPage].Blocks.Add(block);
        _selectedBlockId = block.Id;
        await CommitStructureAsync();
        Post(new JsonObject { ["type"] = "select", ["block"] = block.Id, ["scroll"] = true });
    }

    private async void DeletePage_Click(object sender, RoutedEventArgs e)
    {
        if (_issue.Pages.Count <= 1) return;
        if (!await ConfirmAsync(L.ConfirmDeletePage)) return;
        Snapshot();
        var page = _issue.Pages[_currentPage];
        if (_selectedBlockId != null && page.Blocks.Any(b => b.Id == _selectedBlockId)) _selectedBlockId = null;
        _issue.Pages.RemoveAt(_currentPage);
        _currentPage = Math.Max(0, _currentPage - 1);
        await CommitStructureAsync();
    }

    // ───────────────────────── Блок ─────────────────────────

    private Block? SelectedBlock => _selectedBlockId == null ? null : _issue.FindBlock(_selectedBlockId);

    private void UpdateBlockPanel()
    {
        var block = SelectedBlock;
        BlockPanel.Visibility = block == null ? Visibility.Collapsed : Visibility.Visible;
        NoBlockText.Visibility = block == null ? Visibility.Visible : Visibility.Collapsed;
        TranslateButton.Content = $"{L.TranslateTo} {(_lang == Lang.It ? "RU" : "IT")}";
        if (_themeEditorOpen)
        {
            BlockTitle.Visibility = BlockPanel.Visibility = NoBlockText.Visibility = Visibility.Collapsed;
            return;
        }
        BlockTitle.Visibility = Visibility.Visible;
        if (block == null)
        {
            BlockTitle.Text = L.Block;
            return;
        }
        var rubric = Rubrics.Get(block.Rubric);
        BlockTitle.Text = L.Language == "it" ? rubric.NameIt : rubric.NameRu;
        var wasLoading = _loading;
        _loading = true;
        SpanBox.SelectedIndex = Math.Clamp(block.Span, 1, 3) - 1;
        var free = _issue.PageOf(block.Id)?.Free == true;
        SpanBox.Visibility = free ? Visibility.Collapsed : Visibility.Visible;
        FreePanel.Visibility = free ? Visibility.Visible : Visibility.Collapsed;
        RotateSlider.Value = block.Frame?.Rotate ?? 0;
        _loading = wasLoading;
        RemovePhotoButton.Visibility = string.IsNullOrEmpty(block.ImageFile) ? Visibility.Collapsed : Visibility.Visible;
        WeatherFillButton.Visibility = block.Rubric == Rubrics.Weather ? Visibility.Visible : Visibility.Collapsed;
        GamesPanel.Visibility = block.Rubric == Rubrics.Games && block.Game?.Kind != GameKinds.Answers ? Visibility.Visible : Visibility.Collapsed;
        RemoveGameButton.Visibility = block.Game != null ? Visibility.Visible : Visibility.Collapsed;
        HoroscopePanel.Visibility = block.Rubric == Rubrics.Horoscope ? Visibility.Visible : Visibility.Collapsed;
        _loading = true;
        ImagePromptBox.Text = block.ImagePrompt ?? "";
        _loading = wasLoading;
    }

    private async void MoveUp_Click(object sender, RoutedEventArgs e) => await MoveWithinPageAsync(-1);
    private async void MoveDown_Click(object sender, RoutedEventArgs e) => await MoveWithinPageAsync(1);
    private async void PrevPage_Click(object sender, RoutedEventArgs e) => await MoveToPageAsync(-1);
    private async void NextPage_Click(object sender, RoutedEventArgs e) => await MoveToPageAsync(1);

    private async Task MoveWithinPageAsync(int delta)
    {
        var block = SelectedBlock;
        var page = block == null ? null : _issue.PageOf(block.Id);
        if (block == null || page == null) return;
        var i = page.Blocks.IndexOf(block);
        var j = i + delta;
        if (j < 0 || j >= page.Blocks.Count) return;
        page.Blocks.RemoveAt(i);
        page.Blocks.Insert(j, block);
        await CommitStructureAsync();
    }

    private async Task MoveToPageAsync(int delta)
    {
        var block = SelectedBlock;
        var page = block == null ? null : _issue.PageOf(block.Id);
        if (block == null || page == null) return;
        var target = _issue.Pages.IndexOf(page) + delta;
        if (target < 0) return;
        if (target >= _issue.Pages.Count) _issue.Pages.Add(new GzPage());
        page.Blocks.Remove(block);
        if (delta > 0) _issue.Pages[target].Blocks.Insert(0, block);
        else _issue.Pages[target].Blocks.Add(block);
        _currentPage = target;
        await CommitStructureAsync();
        Post(new JsonObject { ["type"] = "select", ["block"] = block.Id, ["scroll"] = true });
    }

    private async void SpanBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var block = SelectedBlock;
        if (_loading || block == null || SpanBox.SelectedIndex < 0) return;
        block.Span = SpanBox.SelectedIndex + 1;
        await CommitStructureAsync();
    }

    private async void Photo_Click(object sender, RoutedEventArgs e)
    {
        var block = SelectedBlock;
        if (block == null) return;
        var picker = new FileOpenPicker();
        foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" }) picker.FileTypeFilter.Add(ext);
        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(App.MainWindow));
        var file = await picker.PickSingleFileAsync();
        if (file == null) return;
        block.ImageFile = Store.ImportImage(_issue, file.Path);
        await CommitStructureAsync();
    }

    private async void RemovePhoto_Click(object sender, RoutedEventArgs e)
    {
        var block = SelectedBlock;
        if (block == null) return;
        block.ImageFile = null; // сам файл остаётся в папке images
        await CommitStructureAsync();
    }

    private async void DeleteBlock_Click(object sender, RoutedEventArgs e)
    {
        var block = SelectedBlock;
        var page = block == null ? null : _issue.PageOf(block.Id);
        if (block == null || page == null) return;
        if (!await ConfirmAsync(L.ConfirmDeleteBlock)) return;
        Snapshot();
        page.Blocks.Remove(block);
        _selectedBlockId = null;
        await CommitStructureAsync();
    }

    // ───────────────────────── Язык, тема, шапка ─────────────────────────

    private void UpdateLangButtons()
    {
        LangItButton.IsChecked = _lang == Lang.It;
        LangRuButton.IsChecked = _lang == Lang.Ru;
    }

    private async void LangIt_Click(object sender, RoutedEventArgs e) => await SwitchLangAsync(Lang.It);
    private async void LangRu_Click(object sender, RoutedEventArgs e) => await SwitchLangAsync(Lang.Ru);

    private async Task SwitchLangAsync(string lang)
    {
        UpdateLangButtonsTo(lang);
        if (_lang == lang) return;
        SaveNow();
        _lang = lang;
        AppServices.Settings.EditorLanguage = lang;
        AppServices.SaveSettings();
        UpdateWeatherText();
        RefreshPages();
        UpdateBlockPanel();
        await RenderAsync();
    }

    private void UpdateLangButtonsTo(string lang)
    {
        LangItButton.IsChecked = lang == Lang.It;
        LangRuButton.IsChecked = lang == Lang.Ru;
    }

    private async void ThemeBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ThemeBox.SelectedIndex < 0) return;
        _issue.ThemeId = UseTheme(_themes[ThemeBox.SelectedIndex].Id);
        ThemeCatalog.Prune(_issue);
        await CommitStructureAsync();
    }

    private async void MastheadBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || MastheadBox.SelectedIndex < 0) return;
        _issue.MastheadId = Mastheads.All[MastheadBox.SelectedIndex].Id;
        await CommitStructureAsync();
    }

    // ───────────────────────── Замечания ─────────────────────────

    private void UpdateWarnings()
    {
        WarningsText.Text = _warnings.Count == 0 ? L.NoWarnings : $"{L.Warnings}: {_warnings.Count}";
        WarningsList.Children.Clear();
        if (_warnings.Count == 0)
        {
            WarningsList.Children.Add(new TextBlock { Text = L.NoWarnings });
            return;
        }
        foreach (var w in _warnings)
        {
            var block = _issue.FindBlock(w.Block);
            var name = block == null ? "" : FirstNonEmpty(block.Headline.Get(_lang), block.Kicker.Get(_lang));
            var link = new HyperlinkButton
            {
                Content = $"{(_lang == Lang.Ru ? "Стр." : "Pag.")} {w.Page + 1} · {name} — {(w.Kind == "overflow" ? L.Overflow : L.EmptyBlock)}",
                Tag = w.Block
            };
            link.Click += (s, _) =>
            {
                _selectedBlockId = (string)((FrameworkElement)s).Tag;
                UpdateBlockPanel();
                Post(new JsonObject { ["type"] = "select", ["block"] = _selectedBlockId, ["scroll"] = true });
                WarningsFlyout.Hide();
            };
            WarningsList.Children.Add(link);
        }
    }

    private static string FirstNonEmpty(params string[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? "…";

    // ───────────────────────── ИИ ─────────────────────────

    private async Task RunAiAsync(string userLine, Func<AiEditor, Block, Task<BlockDraft>> op, bool intoOtherLanguage = false)
    {
        var block = SelectedBlock;
        if (block == null || _busy) return;
        var ai = AppServices.CreateAi(AddCost);
        if (ai == null)
        {
            ShowError(L.NoKey);
            return;
        }
        AddChat($"{L.You}: {userLine}", isUser: true);
        SetBusy(true, L.Working);
        try
        {
            var draft = await op(ai, block);
            Snapshot();
            var target = intoOtherLanguage ? Lang.Other(_lang) : _lang;
            AiEditor.Apply(block, target, draft);
            AddChat($"{L.Ai}: {FirstNonEmpty(draft.Headline ?? "", draft.Kicker ?? "", L.Done)}", isUser: false);
            if (intoOtherLanguage)
            {
                _lang = target;
                UpdateLangButtonsTo(target);
            }
            await CommitStructureAsync();
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async void Write_Click(object sender, RoutedEventArgs e)
    {
        var topic = TopicBox.Text.Trim();
        if (topic.Length == 0) { TopicBox.Focus(FocusState.Programmatic); return; }
        await RunAiAsync($"{L.Write}: {topic}", (ai, b) => ai.WriteAsync(_issue, b, _lang, topic));
    }

    private async void Shorten_Click(object sender, RoutedEventArgs e) =>
        await RunAiAsync(L.Shorten, (ai, b) => ai.ShortenAsync(_issue, b, _lang));

    private async void Headline_Click(object sender, RoutedEventArgs e) =>
        await RunAiAsync(L.NewHeadline, (ai, b) => ai.HeadlineAsync(_issue, b, _lang));

    private async void Translate_Click(object sender, RoutedEventArgs e) =>
        await RunAiAsync($"{L.TranslateTo} {(_lang == Lang.It ? "RU" : "IT")}", (ai, b) => ai.TranslateAsync(b, _lang), intoOtherLanguage: true);

    private async void Send_Click(object sender, RoutedEventArgs e) => await SendChatAsync();

    private async void ChatBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key != Windows.System.VirtualKey.Enter) return;
        e.Handled = true;
        await SendChatAsync();
    }

    /// <summary>Агент: модель сама вызывает инструменты редактора, пока не решит задачу.</summary>
    private async Task SendChatAsync()
    {
        var text = ChatBox.Text.Trim();
        if (text.Length == 0 || _busy) return;
        var polza = AppServices.CreatePolza(AddCost);
        if (polza == null) { ShowError(L.NoKey); return; }

        ChatBox.Text = "";
        _agent ??= new IssueAgent(new PolzaToolModel(polza, AppServices.Settings.TextModel), this, _issue,
            AppServices.Redazione.LoadContext());
        _agent.Issue = _issue;
        AddChat($"{L.You}: {text}", isUser: true);
        SaveNow();
        Snapshot(); // откатить работу агента можно через «Историю»

        _agentCts = new CancellationTokenSource();
        SetBusy(true, L.AgentWorking);
        SendButton.IsEnabled = false;
        StopButton.Visibility = Visibility.Visible;
        try
        {
            var answer = await _agent.RunAsync(text, _lang, _selectedBlockId,
                step => AddChat($"   ⚙ {ToolLabel(step.Tool)}{(step.Result.StartsWith("Ошибка") ? " — " + step.Result : "")}", isUser: false, muted: true),
                _agentCts.Token);
            AddChat($"{L.Agent}: {answer}", isUser: false);
        }
        catch (OperationCanceledException)
        {
            AddChat(L.AgentStopped, isUser: false, muted: true);
        }
        catch (Exception ex)
        {
            AppServices.Log("Agent failed: " + ex);
            ShowError(ex is PolzaException { StatusCode: 400 } ? $"{ex.Message}\n{L.AgentModelHint}" : ex.Message);
        }
        finally
        {
            if (_agent.Changed)
            {
                if (_selectedBlockId != null && _issue.FindBlock(_selectedBlockId) == null) _selectedBlockId = null;
                _currentPage = Math.Min(_currentPage, Math.Max(0, _issue.Pages.Count - 1));
                _loading = true;
                MastheadBox.SelectedIndex = Math.Max(0, IndexOf(Mastheads.All, _issue.MastheadId));
                RefreshThemeLists();
                _loading = false;
                await CommitStructureAsync();
            }
            StopButton.Visibility = Visibility.Collapsed;
            SendButton.IsEnabled = true;
            SetBusy(false);
            _agentCts.Dispose();
            _agentCts = null;
        }
    }

    private void Stop_Click(object sender, RoutedEventArgs e) => _agentCts?.Cancel();

    private void ClearChat_Click(object sender, RoutedEventArgs e)
    {
        _agent?.ResetConversation();
        ChatList.Items.Clear();
    }

    private static string ToolLabel(string tool) => tool switch
    {
        "get_issue" => L.Language == "it" ? "legge il numero" : "читает выпуск",
        "get_block" => L.Language == "it" ? "legge un articolo" : "читает материал",
        "set_block_text" => L.Language == "it" ? "scrive il testo" : "пишет текст",
        "add_block" => L.Language == "it" ? "aggiunge un blocco" : "добавляет блок",
        "delete_block" => L.Language == "it" ? "elimina un blocco" : "удаляет блок",
        "move_block" => L.Language == "it" ? "sposta un blocco" : "переносит блок",
        "set_block_span" => L.Language == "it" ? "cambia larghezza" : "меняет ширину",
        "add_page" => L.Language == "it" ? "aggiunge una pagina" : "добавляет страницу",
        "delete_page" => L.Language == "it" ? "elimina una pagina" : "удаляет страницу",
        "set_theme" => L.Language == "it" ? "cambia tema" : "меняет тему",
        "set_masthead" => L.Language == "it" ? "cambia testata" : "меняет шапку",
        "set_issue_text" => L.Language == "it" ? "cambia la testata" : "правит шапку",
        "generate_image" => L.Language == "it" ? "disegna un'immagine" : "рисует картинку",
        "remove_image" => L.Language == "it" ? "toglie l'immagine" : "убирает картинку",
        "make_crossword" => L.Language == "it" ? "compone il cruciverba" : "составляет кроссворд",
        "make_sudoku" => L.Language == "it" ? "genera il sudoku" : "делает судоку",
        "remove_game" => L.Language == "it" ? "toglie il gioco" : "убирает игру",
        "get_layout_warnings" => L.Language == "it" ? "controlla l'impaginazione" : "проверяет вёрстку",
        "get_personas" => L.Language == "it" ? "guarda i personaggi" : "смотрит персонажей",
        "add_memory_note" => L.Language == "it" ? "annota nella memoria" : "записывает в память",
        "export_issue" => L.Language == "it" ? "esporta" : "экспортирует",
        _ => tool
    };

    // ───────────── IAgentHost: то, что агент делает руками редактора ─────────────

    async Task<string> IAgentHost.GenerateImageAsync(Block block, string prompt, CancellationToken ct)
    {
        var polza = AppServices.CreatePolza(AddCost) ?? throw new InvalidOperationException(L.NoKey);
        var bytes = await polza.GenerateImageAsync(AppServices.Settings.ImageModel, AiEditor.FullImagePrompt(block, prompt), ct);
        block.ImageFile = AppServices.SaveImageBytes(_issue, bytes);
        return "ok, картинка вставлена";
    }

    async Task<string> IAgentHost.MakeCrosswordAsync(Block block, string theme, CancellationToken ct)
    {
        var ai = AppServices.CreateAi(AddCost) ?? throw new InvalidOperationException(L.NoKey);
        var game = await GameMaker.CrosswordAsync(ai, _issue, theme, ct);
        GameMaker.Apply(block, game);
        return $"ok, слов: it {game.CrosswordIt?.Entries.Count}, ru {game.CrosswordRu?.Entries.Count}";
    }

    async Task<string> IAgentHost.ExportAsync(CancellationToken ct)
    {
        var dir = await ExportCoreAsync();
        return dir == null ? "Ошибка экспорта" : $"ok, файлы в {dir}";
    }

    IReadOnlyList<string> IAgentHost.LayoutWarnings()
    {
        // перед проверкой полоса должна показывать текущее состояние
        return _warnings.Select(w =>
        {
            var b = _issue.FindBlock(w.Block);
            return $"стр. {w.Page + 1}, блок {w.Block} ({b?.Headline.Get(_lang)}): {(w.Kind == "overflow" ? "текст не влезает" : "пустой блок")}";
        }).ToList();
    }

    IReadOnlyList<CustomTheme> IAgentHost.ThemeLibrary() => AppServices.Redazione.LoadThemes();
    void IAgentHost.SaveThemeToLibrary(CustomTheme theme) => AppServices.Redazione.UpsertTheme(theme);

    void IAgentHost.AddMemoryNote(string note)
    {
        var red = AppServices.Redazione;
        var memory = red.LoadMemory();
        memory.AddNotes(new[] { note });
        red.SaveMemory(memory);
    }

    IReadOnlyList<Persona> IAgentHost.Personas() => AppServices.Redazione.LoadPersonas();

    private void AddChat(string text, bool isUser, bool muted = false)
    {
        var tb = new TextBlock
        {
            Text = text,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, muted ? 2 : 6),
            FontWeight = isUser ? FontWeights.SemiBold : FontWeights.Normal,
            FontSize = muted ? 12 : 14,
            Opacity = muted ? 0.7 : 1.0,
            IsTextSelectionEnabled = true
        };
        ChatList.Items.Add(tb);
    }

    private async void TranslateAll_Click(object sender, RoutedEventArgs e)
    {
        if (_busy) return;
        var ai = AppServices.CreateAi(AddCost);
        if (ai == null) { ShowError(L.NoKey); return; }
        if (!await ConfirmAsync(L.ConfirmTranslateAll)) return;

        var from = _lang;
        var blocks = _issue.AllBlocks.Where(b => !b.IsEmpty(from) || !string.IsNullOrWhiteSpace(b.Kicker.Get(from))).ToList();
        Snapshot();
        SetBusy(true, L.Working);
        try
        {
            for (int i = 0; i < blocks.Count; i++)
            {
                StatusText.Text = $"{L.Working} {i + 1}/{blocks.Count}";
                var draft = await ai.TranslateAsync(blocks[i], from);
                AiEditor.Apply(blocks[i], Lang.Other(from), draft);
                SaveNow();
            }
            _lang = Lang.Other(from);
            UpdateLangButtonsTo(_lang);
            AppServices.Settings.EditorLanguage = _lang;
            AppServices.SaveSettings();
            await CommitStructureAsync();
            ShowInfo(L.Done);
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
        finally
        {
            SetBusy(false);
            StatusText.Text = L.Saved;
        }
    }

    // ───────────────────────── Печать и экспорт ─────────────────────────

    private void Print_Click(object sender, RoutedEventArgs e)
    {
        if (!WebReady) return;
        try { Core.ShowPrintUI(CoreWebView2PrintDialogKind.System); }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (_busy || !WebReady) return;
        SetBusy(true, L.Exporting);
        try
        {
            var dir = await ExportCoreAsync();
            if (dir != null)
            {
                ShowInfo(L.ExportDoneV2);
                Process.Start(new ProcessStartInfo("explorer.exe", $"\"{dir}\"") { UseShellExecute = true });
            }
        }
        finally { SetBusy(false); }
    }

    /// <summary>Экспорт без проверки занятости: используется и кнопкой, и агентом. Возвращает папку или null.</summary>
    private async Task<string?> ExportCoreAsync()
    {
        if (!WebReady) return null;
        SaveNow();
        var dir = Store.ExportFolder(_issue);
        try
        {
            Directory.CreateDirectory(dir);
            foreach (var lang in new[] { Lang.It, Lang.Ru })
            {
                var tag = lang.ToUpperInvariant();
                var baseName = $"Gazzettona_N{_issue.Number}_{tag}";
                await RenderAsync(editable: false, lang: lang);
                await Task.Delay(400);

                var pdf = Path.Combine(dir, baseName + ".pdf");
                var ok = await Core.PrintToPdfAsync(pdf, CreatePrintSettings());
                if (!ok) throw new IOException($"PDF: {pdf}");

                // лёгкий PDF для экрана и мессенджеров: те же полосы, но картинки уменьшены
                await ImageTools.MakeLightCopiesAsync(Store.FolderOf(_issue),
                    _issue.AllBlocks.Where(b => !string.IsNullOrEmpty(b.ImageFile)).Select(b => b.ImageFile!));
                await RenderAsync(editable: false, lang: lang, light: true);
                await Task.Delay(300);
                var screenPdf = Path.Combine(dir, baseName + "_screen.pdf");
                if (!await Core.PrintToPdfAsync(screenPdf, CreatePrintSettings())) throw new IOException($"PDF: {screenPdf}");

                // чёрно-белый PDF для домашнего принтера
                await RenderAsync(editable: false, lang: lang, bw: true);
                await Task.Delay(300);
                var bwPdf = Path.Combine(dir, baseName + "_bw.pdf");
                if (!await Core.PrintToPdfAsync(bwPdf, CreatePrintSettings())) throw new IOException($"PDF: {bwPdf}");
                await RenderAsync(editable: false, lang: lang);
                await Task.Delay(300);

                var pages = _issue.Pages.Count;
                for (int i = 0; i < pages; i++)
                    await CapturePageAsync(i, 2.0, Path.Combine(dir, $"{baseName}_p{i + 1}.png"));
                await CapturePageAsync(0, 1.0, Path.Combine(dir, $"{baseName}_cover.png"));
                if (lang == _lang) await CapturePageAsync(0, 0.4, Store.CoverPath(_issue));
            }
            _ = UpdateMemoryQuietlyAsync();
            return dir;
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
            return null;
        }
        finally
        {
            await RenderAsync();
        }
    }

    /// <summary>После экспорта выпуск считается готовым — пересказываем его в память редакции.</summary>
    private async Task UpdateMemoryQuietlyAsync()
    {
        try { await AppServices.UpdateMemoryAsync(_issue, AddCost); }
        catch (Exception ex) { AppServices.Log("Memory update after export failed: " + ex.Message); }
    }

    private CoreWebView2PrintSettings CreatePrintSettings()
    {
        var s = Core.Environment.CreatePrintSettings();
        s.Orientation = CoreWebView2PrintOrientation.Portrait;
        s.PageWidth = 8.27;   // A4, дюймы
        s.PageHeight = 11.69;
        s.MarginTop = 0;
        s.MarginBottom = 0;
        s.MarginLeft = 0;
        s.MarginRight = 0;
        s.ScaleFactor = 1.0;
        s.ShouldPrintBackgrounds = true;
        s.ShouldPrintHeaderAndFooter = false;
        return s;
    }

    /// <summary>Снимок одной страницы через DevTools: только сама полоса, в заданном масштабе.</summary>
    private async Task CapturePageAsync(int index, double scale, string path)
    {
        if (!WebReady) return;
        var raw = await Core.ExecuteScriptAsync($"JSON.stringify(window.gz.pageRect({index}))");
        var rectJson = JsonSerializer.Deserialize<string>(raw);
        if (string.IsNullOrEmpty(rectJson) || rectJson == "null") return;
        var r = JsonNode.Parse(rectJson)!;
        var args = new JsonObject
        {
            ["format"] = "png",
            ["captureBeyondViewport"] = true,
            ["fromSurface"] = true,
            ["clip"] = new JsonObject
            {
                ["x"] = r["x"]!.GetValue<double>(),
                ["y"] = r["y"]!.GetValue<double>(),
                ["width"] = r["width"]!.GetValue<double>(),
                ["height"] = r["height"]!.GetValue<double>(),
                ["scale"] = scale
            }
        };
        var result = await Core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", args.ToJsonString());
        var data = JsonNode.Parse(result)?["data"]?.GetValue<string>();
        if (data == null) return;
        await File.WriteAllBytesAsync(path, Convert.FromBase64String(data));
    }

    // ───────────────────────── История версий ─────────────────────────

    private sealed record SnapshotItem(string Path, string Label)
    {
        public override string ToString() => Label;
    }

    private void HistoryFlyout_Opening(object sender, object e)
    {
        SaveNow();
        var items = new List<SnapshotItem>();
        foreach (var path in Store.Snapshots(_issue))
        {
            var time = IssueStore.SnapshotTime(path);
            if (time == null) continue;
            var label = time.Value.Date == DateTime.Today ? $"{L.Today} {time:HH:mm:ss}" : $"{time:dd.MM.yyyy HH:mm:ss}";
            items.Add(new SnapshotItem(path, label));
        }
        HistoryList.ItemsSource = items.Count == 0 ? new List<SnapshotItem> { new("", L.NoHistory) } : items;
    }

    private async void HistoryList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not SnapshotItem item || item.Path.Length == 0) return;
        HistoryFlyout.Hide();
        if (!await ConfirmAsync(string.Format(L.ConfirmRestore, item.Label))) return;
        var restored = IssueStore.LoadSnapshot(item.Path);
        if (restored == null || restored.Id != _issue.Id)
        {
            ShowError(L.SnapshotBroken);
            return;
        }
        // текущее состояние тоже кладём в историю — откат можно отменить
        Snapshot();
        restored.SpentRub = Math.Max(restored.SpentRub, _issue.SpentRub); // расходы не откатываем
        _issue = restored;
        _selectedBlockId = null;
        _currentPage = 0;
        SaveNow();
        _loading = true;
        MastheadBox.SelectedIndex = Math.Max(0, IndexOf(Mastheads.All, _issue.MastheadId));
        RefreshThemeLists();
        _loading = false;
        UpdateWeatherText();
        UpdateCost();
        await CommitStructureAsync();
        ShowInfo(string.Format(L.Restored, item.Label));
    }

    // ───────────────────────── Игры и гороскоп ─────────────────────────

    private async void Crossword_Click(object sender, RoutedEventArgs e)
    {
        var block = SelectedBlock;
        if (block == null || _busy) return;
        var ai = AppServices.CreateAi(AddCost);
        if (ai == null) { ShowError(L.NoKey); return; }
        AddChat($"{L.You}: {L.Crossword}", isUser: true);
        SetBusy(true, L.Working);
        try
        {
            var game = await GameMaker.CrosswordAsync(ai, _issue, TopicBox.Text.Trim());
            Snapshot();
            GameMaker.Apply(block, game);
            AddChat($"{L.Ai}: {L.Crossword} ✓ ({game.CrosswordIt?.Entries.Count} / {game.CrosswordRu?.Entries.Count})", isUser: false);
            await CommitStructureAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
        finally { SetBusy(false); }
    }

    private async void Sudoku_Click(object sender, RoutedEventArgs e)
    {
        var block = SelectedBlock;
        if (block == null || _busy) return;
        Snapshot();
        GameMaker.Apply(block, await Task.Run(() => GameMaker.Sudoku()));
        await CommitStructureAsync();
    }

    private async void RemoveGame_Click(object sender, RoutedEventArgs e)
    {
        var block = SelectedBlock;
        if (block == null) return;
        Snapshot();
        block.Game = null;
        await CommitStructureAsync();
    }

    private async void HoroscopeSigns_Click(object sender, RoutedEventArgs e) =>
        await RunAiAsync(L.HoroscopeSigns, (ai, b) => ai.HoroscopeAsync(_issue, b, _lang, personal: false));

    private async void HoroscopeFamily_Click(object sender, RoutedEventArgs e)
    {
        if (AppServices.Redazione.LoadPersonas().All(p => string.IsNullOrWhiteSpace(p.Name)))
        {
            ShowError(L.NoPersonasForHoroscope);
            return;
        }
        await RunAiAsync(L.HoroscopeFamily, (ai, b) => ai.HoroscopeAsync(_issue, b, _lang, personal: true));
    }

    // ───────────────────────── Картинки ИИ ─────────────────────────

    private void ImagePromptBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        var block = SelectedBlock;
        if (_loading || block == null) return;
        block.ImagePrompt = string.IsNullOrWhiteSpace(ImagePromptBox.Text) ? null : ImagePromptBox.Text;
        ScheduleSave();
    }

    private async void SuggestPrompt_Click(object sender, RoutedEventArgs e)
    {
        var block = SelectedBlock;
        if (block == null || _busy) return;
        var ai = AppServices.CreateAi(AddCost);
        if (ai == null) { ShowError(L.NoKey); return; }
        SetBusy(true, L.Working);
        try
        {
            var prompt = await ai.ImagePromptAsync(_issue, block, _lang);
            block.ImagePrompt = prompt;
            _loading = true;
            ImagePromptBox.Text = prompt;
            _loading = false;
            SaveNow();
        }
        catch (Exception ex) { ShowError(ex.Message); }
        finally { SetBusy(false); }
    }

    private async void GenerateImage_Click(object sender, RoutedEventArgs e)
    {
        var block = SelectedBlock;
        if (block == null || _busy) return;
        var polza = AppServices.CreatePolza(AddCost);
        var ai = AppServices.CreateAi(AddCost);
        if (polza == null || ai == null) { ShowError(L.NoKey); return; }
        SetBusy(true, L.GeneratingImage);
        try
        {
            if (string.IsNullOrWhiteSpace(block.ImagePrompt))
            {
                block.ImagePrompt = await ai.ImagePromptAsync(_issue, block, _lang);
                _loading = true;
                ImagePromptBox.Text = block.ImagePrompt;
                _loading = false;
            }
            var bytes = await polza.GenerateImageAsync(AppServices.Settings.ImageModel, AiEditor.FullImagePrompt(block, block.ImagePrompt!));
            Snapshot();
            block.ImageFile = AppServices.SaveImageBytes(_issue, bytes);
            AddChat($"{L.Ai}: {L.AiImage} ✓", isUser: false);
            await CommitStructureAsync();
        }
        catch (Exception ex) { ShowError(ex.Message); }
        finally { SetBusy(false); }
    }

    // ───────────────────────── Погода ─────────────────────────

    private void UpdateWeatherText()
    {
        WeatherText.Text = _issue.Weather == null ? L.RefreshWeather : WeatherService.Short(_issue.Weather, _lang, withComment: false);
        ToolTipService.SetToolTip(WeatherButton, _issue.Weather == null ? L.RefreshWeather : WeatherService.Short(_issue.Weather, _lang));
    }

    private async void Weather_Click(object sender, RoutedEventArgs e) => await LoadWeatherAsync(silent: false);

    private async Task LoadWeatherAsync(bool silent)
    {
        if (_busy) return;
        if (!WeatherService.IsAvailableFor(_issue.Date, DateTime.Today))
        {
            if (!silent) ShowError(L.WeatherUnavailable);
            return;
        }
        SetBusy(true, L.RefreshWeather + "…");
        try
        {
            var weather = await AppServices.FetchWeatherAsync(_issue.Date, AddCost);
            if (weather == null)
            {
                if (!silent) ShowError(L.WeatherUnavailable);
                return;
            }
            _issue.Weather = weather;
            UpdateWeatherText();
            await CommitStructureAsync();
        }
        finally { SetBusy(false); }
    }

    private async void WeatherFill_Click(object sender, RoutedEventArgs e)
    {
        if (_issue.Weather == null) await LoadWeatherAsync(silent: false);
        var weather = _issue.Weather;
        if (weather == null) return;
        var topic = WeatherService.ForPrompt(weather) + " Сделай шуточный прогноз для читателей газеты с советом, как провести день.";
        await RunAiAsync(L.WeatherFromForecast, (ai, b) => ai.WriteAsync(_issue, b, _lang, topic));
    }

    // ───────────────────────── Расходы ─────────────────────────

    /// <summary>Стоимость приходит из фонового потока Polza — переносим в поток интерфейса.</summary>
    private void AddCost(double rub)
    {
        DispatcherQueue.TryEnqueue(() =>
        {
            _issue.SpentRub += rub;
            UpdateCost();
            ScheduleSave();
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

    // ───────────────────────── Назад ─────────────────────────

    private async void Back_Click(object sender, RoutedEventArgs e)
    {
        SaveNow();
        if (!_busy)
        {
            try
            {
                SetBusy(true);
                await RenderAsync(editable: false);
                await CapturePageAsync(0, 0.4, Store.CoverPath(_issue));
            }
            catch (Exception) { /* обложка для архива не обязательна */ }
            finally { SetBusy(false); }
        }
        App.MainWindow?.ShowArchive();
    }

    // ───────────────────────── Служебное ─────────────────────────

    private void SetBusy(bool busy, string? status = null)
    {
        _busy = busy;
        BusyRing.IsActive = busy;
        AiPanel.IsHitTestVisible = !busy;
        AiPanel.Opacity = busy ? 0.5 : 1.0;
        if (status != null) StatusText.Text = status;
        else if (!busy) StatusText.Text = L.Saved;
    }

    private void ShowError(string message)
    {
        Info.Severity = InfoBarSeverity.Error;
        Info.Title = L.Error;
        Info.Message = message;
        Info.IsOpen = true;
    }

    private void ShowInfo(string message)
    {
        Info.Severity = InfoBarSeverity.Success;
        Info.Title = L.Done;
        Info.Message = message;
        Info.IsOpen = true;
    }

    private async Task<bool> ConfirmAsync(string text)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Content = text,
            PrimaryButtonText = L.Yes,
            CloseButtonText = L.Cancel,
            DefaultButton = ContentDialogButton.Close
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }
}
