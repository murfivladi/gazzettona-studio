using GazzettonaStudio.Core;

namespace GazzettonaStudio.Core.Tests;

public class SudokuTests
{
    [Theory]
    [InlineData("easy", 1)]
    [InlineData("medium", 2)]
    [InlineData("hard", 3)]
    public void Generate_HasUniqueValidSolution(string level, int seed)
    {
        var s = SudokuGenerator.Generate(level, seed);
        Assert.True(SudokuGenerator.IsValidSolution(s.Solution));
        Assert.Equal(81, s.Puzzle.Length);
        for (int i = 0; i < 81; i++)
            Assert.True(s.Puzzle[i] == '0' || s.Puzzle[i] == s.Solution[i]);
        var grid = s.Puzzle.Select(c => c - '0').ToArray();
        Assert.Equal(1, SudokuGenerator.CountSolutions(grid, 2));
        Assert.InRange(s.Puzzle.Count(c => c != '0'), 20, 45);
    }
}

public class CrosswordTests
{
    private static readonly (string, string)[] Words =
    {
        ("tonno", "Pesce del mercato"), ("Etna", "Vulcano"), ("cannolo", "Dolce siciliano"),
        ("granita", "Si mangia d'estate"), ("Taormina", "La nostra città"), ("gatto", "Miagola"),
        ("mare", "Blu e salato"), ("sole", "Splende"), ("nonna", "Cucina meglio di tutti"),
        ("teatro", "Greco, a Taormina"), ("arancino", "Fritto e ripieno"), ("limone", "Agrume giallo")
    };

    [Fact]
    public void Build_PlacesWordsConsistently()
    {
        var xw = CrosswordBuilder.Build(Words, "Sicilia");
        Assert.True(xw.Entries.Count >= 6, $"placed {xw.Entries.Count}");
        var grid = new char[xw.Rows, xw.Cols];
        foreach (var e in xw.Entries)
        {
            for (int i = 0; i < e.Answer.Length; i++)
            {
                int r = e.Row + (e.Across ? 0 : i), c = e.Col + (e.Across ? i : 0);
                Assert.InRange(r, 0, xw.Rows - 1);
                Assert.InRange(c, 0, xw.Cols - 1);
                Assert.True(grid[r, c] == '\0' || grid[r, c] == e.Answer[i], "conflicting letters");
                grid[r, c] = e.Answer[i];
            }
        }
        Assert.Equal(xw.Entries.Select(e => e.Number).Distinct().OrderBy(n => n), Enumerable.Range(1, xw.Entries.Select(e => e.Number).Distinct().Count()));
    }

    [Fact]
    public void Build_CreatesNoAccidentalWords()
    {
        var xw = CrosswordBuilder.Build(Words);
        var grid = xw.Grid();
        var expected = xw.Entries.Select(e => (e.Row, e.Col, e.Across)).ToHashSet();
        // каждая последовательность из 2+ букв в строке/столбце должна быть словом кроссворда
        for (int r = 0; r < xw.Rows; r++)
        for (int c = 0; c < xw.Cols; c++)
        {
            if (grid[r, c] == '\0') continue;
            if ((c == 0 || grid[r, c - 1] == '\0') && c + 1 < xw.Cols && grid[r, c + 1] != '\0')
                Assert.Contains((r, c, true), expected);
            if ((r == 0 || grid[r - 1, c] == '\0') && r + 1 < xw.Rows && grid[r + 1, c] != '\0')
                Assert.Contains((r, c, false), expected);
        }
    }

    [Theory]
    [InlineData("Città", "CITTA")]
    [InlineData("ёлка", "ЕЛКА")]
    [InlineData("чайник", "ЧАЙНИК")]
    [InlineData("pan di spagna", "PANDISPAGNA")]
    public void Normalize_HandlesLetters(string input, string expected) =>
        Assert.Equal(expected, CrosswordBuilder.Normalize(input));

    [Fact]
    public void Render_ShowsGridAndClues()
    {
        var issue = IssueFactory.CreateDefault(4);
        var block = issue.Pages[3].Blocks[1];
        block.Game = new GameData { Kind = GameKinds.Crossword, CrosswordIt = CrosswordBuilder.Build(Words), CrosswordRu = CrosswordBuilder.Build(new[] { ("тунец", "Рыба"), ("кот", "Мурлычет"), ("море", "Солёное") }) };
        var it = Renderer.Render(issue, Lang.It, new RenderOptions());
        Assert.Contains("class=\"xw\"", it);
        Assert.Contains("Orizzontali", it);
        var ru = Renderer.Render(issue, Lang.Ru, new RenderOptions());
        Assert.Contains("По горизонтали", ru);
        Assert.Contains("Рыба", ru);
    }
}

public class AnswersTests
{
    [Fact]
    public void NewIssue_GetsAnswersOfPreviousGames()
    {
        var root = Path.Combine(Path.GetTempPath(), "gz-v3-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new IssueStore(root);
            var first = store.CreateNew();
            first.Pages[3].Blocks[1].Game = new GameData { Kind = GameKinds.Sudoku, Sudoku = SudokuGenerator.Generate("easy", 7) };
            store.Save(first);

            var second = store.CreateNew();
            var answers = second.AllBlocks.Single(b => b.Game?.Kind == GameKinds.Answers);
            Assert.Equal(first.Number, answers.Game!.AnswersForIssue);
            Assert.Equal("Ответы к № 1", answers.Kicker.Ru);
            var html = Renderer.Render(second, Lang.It, new RenderOptions());
            Assert.Contains("class=\"answers\"", html);
            Assert.Contains("Sudoku", html);

            var dup = store.Duplicate(second);
            Assert.DoesNotContain(dup.AllBlocks, b => b.Game?.Kind == GameKinds.Answers);
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }
}

public class RedazioneTests
{
    [Theory]
    [InlineData("24.12", "Козерог")]
    [InlineData("05.01", "Козерог")]
    [InlineData("20.01", "Водолей")]
    [InlineData("01.08.1985", "Лев")]
    [InlineData("31.03", "Овен")]
    [InlineData("abc", null)]
    public void Zodiac_FromBirthday(string date, string? sign) =>
        Assert.Equal(sign, Zodiac.FromBirthday(date, Lang.Ru));

    [Fact]
    public void Store_RoundTripsAndBuildsPrompt()
    {
        var root = Path.Combine(Path.GetTempPath(), "gz-red-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new EditorialStore(root);
            store.SavePersonas(new List<Persona> { new() { Name = "Nonna Pina", Role = "бабушка", Description = "печёт канноли", Birthday = "02.08" } });
            var memory = new EditorialMemory();
            memory.AddNotes(new[] { "Кот Гаспаре баллотируется в мэры", "кот гаспаре баллотируется в мэры" });
            memory.SetSummary(new Issue { Number = 3, Date = new DateTime(2026, 11, 1) }, "Война за тунца.");
            store.SaveMemory(memory);

            var ctx = store.LoadContext();
            Assert.Single(ctx.Memory.Notes);
            var text = ctx.ToPromptText();
            Assert.Contains("Nonna Pina (бабушка), знак зодиака: Лев", text);
            Assert.Contains("№ 3", text);
            Assert.Contains("Nonna Pina", AiEditor.SystemPrompt(new Issue(), Lang.It, ctx));
        }
        finally
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }
    }

    [Fact]
    public async Task Horoscope_PersonalMentionsPersonas()
    {
        var model = new CaptureModel("{\"body\":\"Pina — ottima giornata\"}");
        var ctx = new EditorialContext(new List<Persona> { new() { Name = "Pina", Birthday = "02.08" } }, new EditorialMemory());
        var ai = new AiEditor(model, ctx);
        var block = Rubrics.NewBlock(Rubrics.Horoscope);
        var draft = await ai.HoroscopeAsync(new Issue(), block, Lang.It, personal: true);
        Assert.Equal("Pina — ottima giornata", draft.Body);
        Assert.Contains("Pina (Лев)", model.Last![1].Content);
    }

    [Fact]
    public async Task CrosswordWords_ParsesReply()
    {
        var model = new CaptureModel("{\"title\":\"Mare\",\"words\":[{\"answer\":\"onda\",\"clue\":\"Si infrange\"},{\"answer\":\"\",\"clue\":\"x\"}]}");
        var (title, words) = await new AiEditor(model).CrosswordWordsAsync(new Issue(), Lang.It, "mare");
        Assert.Equal("Mare", title);
        Assert.Single(words);
    }

    private sealed class CaptureModel : IChatModel
    {
        private readonly string _reply;
        public IReadOnlyList<ChatMessage>? Last;
        public CaptureModel(string reply) => _reply = reply;
        public Task<string> CompleteAsync(IReadOnlyList<ChatMessage> messages, CancellationToken ct)
        {
            Last = messages;
            return Task.FromResult(_reply);
        }
    }
}
