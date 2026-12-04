using System.Net;
using System.Text;
using GazzettonaStudio.Core;

namespace GazzettonaStudio.Core.Tests;

public class WeatherTests
{
    private const string Sample = "{\"daily\":{\"time\":[\"2026-12-24\"],\"weather_code\":[61],\"temperature_2m_max\":[16.4],\"temperature_2m_min\":[9.6]}}";

    [Fact]
    public void Parse_ReadsDailyValues()
    {
        var w = WeatherService.Parse(Sample, new DateTime(2026, 12, 24))!;
        Assert.Equal(61, w.Code);
        Assert.Equal(16.4, w.TempMax);
        Assert.Equal("pioggia, 10–16 °C", WeatherService.Short(w, Lang.It));
        w.Comment = new LocalizedText("portate l'ombrello", "берите зонт");
        Assert.Equal("дождь, 10–16 °C — «берите зонт»", WeatherService.Short(w, Lang.Ru));
    }

    [Fact]
    public void Availability_IsLimitedToForecastWindow()
    {
        var today = new DateTime(2026, 12, 4);
        Assert.True(WeatherService.IsAvailableFor(today.AddDays(10), today));
        Assert.False(WeatherService.IsAvailableFor(today.AddDays(30), today));
        Assert.False(WeatherService.IsAvailableFor(today.AddDays(-200), today));
    }

    [Fact]
    public void Url_HasCoordinatesAndDate()
    {
        var url = WeatherService.BuildUrl(new DateTime(2026, 12, 24));
        Assert.Contains("latitude=37.8516", url);
        Assert.Contains("start_date=2026-12-24", url);
    }

    [Fact]
    public void Masthead_ShowsWeather()
    {
        var issue = IssueFactory.CreateDefault(3);
        issue.Weather = WeatherService.Parse(Sample, issue.Date);
        foreach (var m in Mastheads.All)
        {
            issue.MastheadId = m.Id;
            Assert.Contains("Meteo: pioggia", Renderer.Render(issue, Lang.It, new RenderOptions()));
        }
    }

    [Fact]
    public void LightImages_UseSmallCopies()
    {
        var issue = IssueFactory.CreateDefault(3);
        issue.Pages[0].Blocks[0].ImageFile = "images/a.png";
        var html = Renderer.Render(issue, Lang.It, new RenderOptions { IssueBaseUrl = "https://i/", LightImages = true });
        Assert.Contains("https://i/_light/images/a.png.jpg", html);
    }
}

public class WizardTests
{
    private const string PlanJson = """
        Ecco il piano:
        {"theme":"Tabloid","masthead":"moderna","pages":[
          {"blocks":[{"rubric":"news","span":3,"kicker":"Cronaca","headline":"Guerra del tonno","body":"Uno.\n\nDue.","image_prompt":"two fishmongers pulling a tuna","photo":2},
                     {"rubric":"oroscopo","span":7,"headline":"Stelle","body":"…","image_prompt":"","photo":null}]},
          {"blocks":[{"rubric":"recipe","span":1,"headline":"Pasta alla Norma","body":"Ricetta"}]}
        ]}
        """;

    [Fact]
    public void ParsePlan_NormalizesValues()
    {
        var plan = WizardEngine.ParsePlan(PlanJson);
        Assert.Equal(Themes.Tabloid, plan.ThemeId);
        Assert.Equal(Mastheads.Moderna, plan.MastheadId);
        Assert.Equal(2, plan.Pages.Count);
        Assert.Equal(Rubrics.Custom, plan.Pages[0][1].Rubric); // неизвестная рубрика
        Assert.Equal(3, plan.Pages[0][1].Span);                // span ограничен 1–3
        Assert.Null(plan.Pages[0][1].ImagePrompt);
        Assert.Equal(2, plan.Pages[0][0].Photo);
    }

    [Fact]
    public void ApplyPlan_PlacesTextAndPhotos()
    {
        var issue = IssueFactory.CreateDefault(8);
        var photos = new List<string> { "images/p1.jpg", "images/p2.jpg" };
        WizardEngine.ApplyPlan(issue, WizardEngine.ParsePlan(PlanJson), Lang.It, photos);

        Assert.Equal(2, issue.Pages.Count);
        var lead = issue.Pages[0].Blocks[0];
        Assert.Equal("Guerra del tonno", lead.Headline.It);
        Assert.Equal("images/p2.jpg", lead.ImageFile);
        Assert.Equal("Хроника", lead.Kicker.Ru);                 // второй язык — из справочника рубрик
        Assert.Equal("images/p1.jpg", issue.Pages[0].Blocks[1].ImageFile); // неиспользованное фото не теряется
        Assert.Equal(Themes.Tabloid, issue.ThemeId);
    }

    [Fact]
    public void ApplyPlan_RespectsUserChoices()
    {
        var issue = IssueFactory.CreateDefault(8);
        WizardEngine.ApplyPlan(issue, WizardEngine.ParsePlan(PlanJson), Lang.It, new List<string>(), Themes.Classica, Mastheads.Tabloid);
        Assert.Equal(Themes.Classica, issue.ThemeId);
        Assert.Equal(Mastheads.Tabloid, issue.MastheadId);
    }

    [Fact]
    public void ParseQuestions_ReadsOptions()
    {
        var q = WizardEngine.ParseQuestions("{\"questions\":[{\"text\":\"Тема?\",\"options\":[\"Рынок\",\"Этна\"],\"multi\":true},{\"options\":[]}]}");
        Assert.Single(q);
        Assert.True(q[0].Multi);
        Assert.Equal(new[] { "Рынок", "Этна" }, q[0].Options);
    }

    [Fact]
    public void AnswersText_NumbersPhotos()
    {
        var text = WizardEngine.AnswersText(new[]
        {
            new WizardAnswer { Question = "Q1", Text = "a", Photos = { "images/x.jpg" } },
            new WizardAnswer { Question = "Q2" },
            new WizardAnswer { Question = "Q3", Selected = { "b" }, Photos = { "images/y.jpg" } }
        });
        Assert.Contains("фото № 1", text);
        Assert.Contains("фото № 2", text);
        Assert.DoesNotContain("Q2", text);
    }
}

public class PolzaClientTests
{
    private sealed class FakeHandler : HttpMessageHandler
    {
        public readonly Queue<(HttpStatusCode, string)> Replies = new();
        public readonly List<string> Requests = new();
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add($"{request.Method} {request.RequestUri}");
            var (code, body) = Replies.Dequeue();
            return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private static (PolzaClient, FakeHandler, List<double>) Create()
    {
        var handler = new FakeHandler();
        var costs = new List<double>();
        var client = new PolzaClient("k", new HttpClient(handler), onCost: costs.Add) { PollInterval = TimeSpan.Zero };
        return (client, handler, costs);
    }

    [Fact]
    public async Task Chat_ReportsCost()
    {
        var (client, h, costs) = Create();
        h.Replies.Enqueue((HttpStatusCode.OK, "{\"choices\":[{\"message\":{\"content\":\"ciao\"}}],\"usage\":{\"cost_rub\":1.25,\"cost\":1.25}}"));
        Assert.Equal("ciao", await client.ChatAsync("m", new[] { new ChatMessage("user", "hi") }));
        Assert.Equal(new[] { 1.25 }, costs);
    }

    [Fact]
    public async Task Image_PollsPendingGeneration()
    {
        var (client, h, costs) = Create();
        var png = Convert.ToBase64String(new byte[] { 0x89, 0x50, 0x4E, 0x47 });
        h.Replies.Enqueue((HttpStatusCode.OK, "{\"id\":\"gen_1\",\"status\":\"pending\"}"));
        h.Replies.Enqueue((HttpStatusCode.OK, "{\"id\":\"gen_1\",\"status\":\"processing\"}"));
        h.Replies.Enqueue((HttpStatusCode.OK, "{\"id\":\"gen_1\",\"status\":\"completed\",\"data\":{\"url\":\"data:image/png;base64," + png + "\"},\"usage\":{\"cost\":\"4.5\"}}"));

        var bytes = await client.GenerateImageAsync("img", "a tuna");

        Assert.Equal(0x89, bytes[0]);
        Assert.Equal(new[] { 4.5 }, costs);
        Assert.EndsWith("/api/v1/media/gen_1", h.Requests[2]);
    }

    [Fact]
    public async Task Image_FailedGenerationThrows()
    {
        var (client, h, _) = Create();
        h.Replies.Enqueue((HttpStatusCode.OK, "{\"id\":\"gen_2\",\"status\":\"failed\",\"error\":{\"code\":\"BAD_GATEWAY\",\"message\":\"boom\"}}"));
        var ex = await Assert.ThrowsAsync<PolzaException>(() => client.GenerateImageAsync("img", "x"));
        Assert.Contains("boom", ex.Message);
    }

    [Fact]
    public async Task Transcribe_ReturnsText()
    {
        var (client, h, costs) = Create();
        h.Replies.Enqueue((HttpStatusCode.OK, "{\"text\":\" ciao Vlad \",\"usage\":{\"cost_rub\":0.3}}"));
        Assert.Equal("ciao Vlad", await client.TranscribeAsync(new byte[] { 1 }, "audio/wav", "openai/whisper-1"));
        Assert.Equal(new[] { 0.3 }, costs);
    }

    [Fact]
    public async Task Balance_UsesV2Endpoint()
    {
        var (client, h, _) = Create();
        h.Replies.Enqueue((HttpStatusCode.OK, "{\"amount\":\"150.00000000\",\"available\":\"120.50000000\"}"));
        Assert.Equal(120.5, await client.GetBalanceAsync());
        Assert.Equal("GET https://polza.ai/api/v2/balance", h.Requests[0]);
    }

    [Fact]
    public async Task Errors_HaveReadableMessage()
    {
        var (client, h, _) = Create();
        h.Replies.Enqueue((HttpStatusCode.PaymentRequired, "{\"error\":\"insufficient\"}"));
        var ex = await Assert.ThrowsAsync<PolzaException>(() => client.GetBalanceAsync());
        Assert.Equal(402, ex.StatusCode);
    }
}
