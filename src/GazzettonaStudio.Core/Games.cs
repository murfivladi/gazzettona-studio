using System.Globalization;
using System.Text;

namespace GazzettonaStudio.Core;

public static class GameKinds
{
    public const string Crossword = "crossword";
    public const string Sudoku = "sudoku";
    /// <summary>Ответы к играм прошлого выпуска.</summary>
    public const string Answers = "answers";
}

public sealed class CrosswordEntry
{
    public string Answer { get; set; } = "";
    public string Clue { get; set; } = "";
    public int Row { get; set; }
    public int Col { get; set; }
    public bool Across { get; set; }
    public int Number { get; set; }
}

public sealed class CrosswordData
{
    public string Title { get; set; } = "";
    public int Rows { get; set; }
    public int Cols { get; set; }
    public List<CrosswordEntry> Entries { get; set; } = new();

    /// <summary>Буквы решения по клеткам; '\0' — чёрная клетка.</summary>
    public char[,] Grid()
    {
        var g = new char[Rows, Cols];
        foreach (var e in Entries)
            for (int i = 0; i < e.Answer.Length; i++)
                g[e.Row + (e.Across ? 0 : i), e.Col + (e.Across ? i : 0)] = e.Answer[i];
        return g;
    }
}

public sealed class SudokuData
{
    /// <summary>81 символ, '0' — пустая клетка.</summary>
    public string Puzzle { get; set; } = "";
    public string Solution { get; set; } = "";
    public string Level { get; set; } = "medium";
}

public sealed class GameData
{
    public string Kind { get; set; } = GameKinds.Sudoku;
    public CrosswordData? CrosswordIt { get; set; }
    public CrosswordData? CrosswordRu { get; set; }
    public SudokuData? Sudoku { get; set; }
    /// <summary>Для ответов: номер выпуска, к которому они относятся.</summary>
    public int? AnswersForIssue { get; set; }
    public List<GameData>? Answers { get; set; }

    public CrosswordData? Crossword(string lang) => lang == Lang.Ru ? CrosswordRu ?? CrosswordIt : CrosswordIt ?? CrosswordRu;
}

/// <summary>Генератор судоку с единственным решением.</summary>
public static class SudokuGenerator
{
    public static SudokuData Generate(string level = "medium", int? seed = null)
    {
        var rnd = seed.HasValue ? new Random(seed.Value) : new Random();
        var grid = new int[81];
        Fill(grid, 0, rnd);
        var solution = (int[])grid.Clone();

        int givens = level switch { "easy" => 38, "hard" => 26, _ => 31 };
        var order = Enumerable.Range(0, 81).OrderBy(_ => rnd.Next()).ToList();
        int filled = 81;
        foreach (var cell in order)
        {
            if (filled <= givens) break;
            var keep = grid[cell];
            grid[cell] = 0;
            if (CountSolutions((int[])grid.Clone(), 2) != 1) grid[cell] = keep;
            else filled--;
        }
        return new SudokuData
        {
            Puzzle = string.Concat(grid.Select(d => (char)('0' + d))),
            Solution = string.Concat(solution.Select(d => (char)('0' + d))),
            Level = level
        };
    }

    public static bool IsValidSolution(string s)
    {
        if (s.Length != 81 || s.Any(c => c < '1' || c > '9')) return false;
        for (int i = 0; i < 9; i++)
        {
            var row = new HashSet<char>(); var col = new HashSet<char>(); var box = new HashSet<char>();
            for (int j = 0; j < 9; j++)
            {
                row.Add(s[i * 9 + j]);
                col.Add(s[j * 9 + i]);
                box.Add(s[(i / 3 * 3 + j / 3) * 9 + i % 3 * 3 + j % 3]);
            }
            if (row.Count != 9 || col.Count != 9 || box.Count != 9) return false;
        }
        return true;
    }

    private static bool Fill(int[] g, int pos, Random rnd)
    {
        if (pos == 81) return true;
        if (g[pos] != 0) return Fill(g, pos + 1, rnd);
        foreach (var d in Enumerable.Range(1, 9).OrderBy(_ => rnd.Next()))
        {
            if (!CanPlace(g, pos, d)) continue;
            g[pos] = d;
            if (Fill(g, pos + 1, rnd)) return true;
        }
        g[pos] = 0;
        return false;
    }

    public static int CountSolutions(int[] g, int limit)
    {
        int pos = Array.IndexOf(g, 0);
        if (pos < 0) return 1;
        int count = 0;
        for (int d = 1; d <= 9 && count < limit; d++)
        {
            if (!CanPlace(g, pos, d)) continue;
            g[pos] = d;
            count += CountSolutions(g, limit - count);
            g[pos] = 0;
        }
        return count;
    }

    private static bool CanPlace(int[] g, int pos, int d)
    {
        int r = pos / 9, c = pos % 9, br = r / 3 * 3, bc = c / 3 * 3;
        for (int i = 0; i < 9; i++)
        {
            if (g[r * 9 + i] == d || g[i * 9 + c] == d) return false;
            if (g[(br + i / 3) * 9 + bc + i % 3] == d) return false;
        }
        return true;
    }
}

/// <summary>Раскладывает слова в сетку кроссворда (без случайных лишних слов) и нумерует их.</summary>
public static class CrosswordBuilder
{
    private const int Board = 31;

    public static string Normalize(string word)
    {
        var s = word.Trim().ToUpper(CultureInfo.InvariantCulture).Replace('Ё', 'Е').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in s)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
            {
                // кириллическая Й собирается из И + бреве — её оставляем
                if (ch == '̆' && sb.Length > 0 && sb[^1] == 'И') { sb[^1] = 'Й'; }
                continue;
            }
            if (char.IsLetter(ch)) sb.Append(ch);
        }
        return sb.ToString();
    }

    public static CrosswordData Build(IEnumerable<(string Answer, string Clue)> words, string title = "", int maxWords = 16)
    {
        var list = words
            .Select(w => (Answer: Normalize(w.Answer), w.Clue))
            .Where(w => w.Answer.Length >= 2 && w.Answer.Length <= Board - 2)
            .GroupBy(w => w.Answer).Select(g => g.First())
            .OrderByDescending(w => w.Answer.Length)
            .ToList();

        var board = new char[Board, Board];
        var placed = new List<CrosswordEntry>();
        if (list.Count == 0) return new CrosswordData { Title = title };

        var first = list[0];
        var start = new CrosswordEntry { Answer = first.Answer, Clue = first.Clue, Across = true, Row = Board / 2, Col = (Board - first.Answer.Length) / 2 };
        Put(board, start);
        placed.Add(start);

        var pending = list.Skip(1).ToList();
        bool progress = true;
        while (progress && placed.Count < maxWords)
        {
            progress = false;
            foreach (var w in pending.ToList())
            {
                var best = BestPlacement(board, w.Answer);
                if (best == null) continue;
                best.Clue = w.Clue;
                Put(board, best);
                placed.Add(best);
                pending.Remove(w);
                progress = true;
                if (placed.Count >= maxWords) break;
            }
        }
        return Crop(placed, title);
    }

    private static CrosswordEntry? BestPlacement(char[,] board, string word)
    {
        CrosswordEntry? best = null;
        int bestScore = int.MinValue;
        for (int r = 0; r < Board; r++)
        for (int c = 0; c < Board; c++)
        {
            if (board[r, c] == '\0') continue;
            for (int i = 0; i < word.Length; i++)
            {
                if (word[i] != board[r, c]) continue;
                foreach (var across in new[] { true, false })
                {
                    var e = new CrosswordEntry { Answer = word, Across = across, Row = across ? r : r - i, Col = across ? c - i : c };
                    var crossings = Fits(board, e);
                    if (crossings <= 0) continue;
                    // больше пересечений и ближе к центру — плотнее и красивее сетка
                    var centre = Math.Abs(e.Row - Board / 2) + Math.Abs(e.Col - Board / 2);
                    var score = crossings * 100 - centre;
                    if (score > bestScore) { bestScore = score; best = e; }
                }
            }
        }
        return best;
    }

    /// <summary>Число пересечений, если слово можно поставить; -1 — нельзя.</summary>
    private static int Fits(char[,] b, CrosswordEntry e)
    {
        int dr = e.Across ? 0 : 1, dc = e.Across ? 1 : 0;
        int endR = e.Row + dr * (e.Answer.Length - 1), endC = e.Col + dc * (e.Answer.Length - 1);
        if (e.Row < 1 || e.Col < 1 || endR > Board - 2 || endC > Board - 2) return -1;
        if (b[e.Row - dr, e.Col - dc] != '\0' || b[endR + dr, endC + dc] != '\0') return -1;

        int crossings = 0;
        for (int i = 0; i < e.Answer.Length; i++)
        {
            int r = e.Row + dr * i, c = e.Col + dc * i;
            var cell = b[r, c];
            if (cell == e.Answer[i]) { crossings++; continue; }
            if (cell != '\0') return -1;
            // соседние клетки поперёк направления должны быть пустыми, иначе появятся лишние слова
            if (b[r + dc, c + dr] != '\0' || b[r - dc, c - dr] != '\0') return -1;
        }
        return crossings == e.Answer.Length ? -1 : crossings;
    }

    private static void Put(char[,] b, CrosswordEntry e)
    {
        for (int i = 0; i < e.Answer.Length; i++)
            b[e.Row + (e.Across ? 0 : i), e.Col + (e.Across ? i : 0)] = e.Answer[i];
    }

    private static CrosswordData Crop(List<CrosswordEntry> entries, string title)
    {
        int minR = entries.Min(e => e.Row), minC = entries.Min(e => e.Col);
        int maxR = entries.Max(e => e.Row + (e.Across ? 0 : e.Answer.Length - 1));
        int maxC = entries.Max(e => e.Col + (e.Across ? e.Answer.Length - 1 : 0));
        foreach (var e in entries) { e.Row -= minR; e.Col -= minC; }

        // нумерация как в газетах: слева направо, сверху вниз; у общей стартовой клетки один номер
        int n = 0;
        foreach (var group in entries.GroupBy(e => (e.Row, e.Col)).OrderBy(g => g.Key.Row).ThenBy(g => g.Key.Col))
        {
            n++;
            foreach (var e in group) e.Number = n;
        }
        return new CrosswordData
        {
            Title = title,
            Rows = maxR - minR + 1,
            Cols = maxC - minC + 1,
            Entries = entries.OrderBy(e => e.Number).ThenBy(e => e.Across ? 0 : 1).ToList()
        };
    }
}

public static class GameAnswers
{
    /// <summary>Добавляет в новый выпуск блок «Ответы» к играм предыдущего выпуска (если там были игры).</summary>
    public static void AppendFromPrevious(Issue issue, Issue? previous)
    {
        if (previous == null || issue.Pages.Count == 0) return;
        var games = previous.AllBlocks
            .Where(b => b.Game != null && b.Game.Kind is GameKinds.Crossword or GameKinds.Sudoku)
            .Select(b => b.Game!)
            .ToList();
        if (games.Count == 0) return;
        if (issue.AllBlocks.Any(b => b.Game?.Kind == GameKinds.Answers && b.Game.AnswersForIssue == previous.Number)) return;

        var block = Rubrics.NewBlock(Rubrics.Games);
        block.Kicker = new LocalizedText($"Soluzioni del N. {previous.Number}", $"Ответы к № {previous.Number}");
        block.Span = games.Any(g => g.Kind == GameKinds.Crossword) ? 2 : 1;
        block.Game = new GameData { Kind = GameKinds.Answers, AnswersForIssue = previous.Number, Answers = games };
        issue.Pages[^1].Blocks.Add(block);
    }
}

public static class GameMaker
{
    /// <summary>Кроссворд в двух языках: ИИ придумывает слова, код раскладывает сетку.</summary>
    public static async Task<GameData> CrosswordAsync(AiEditor ai, Issue issue, string theme, CancellationToken ct = default)
    {
        var game = new GameData { Kind = GameKinds.Crossword };
        foreach (var lang in new[] { Lang.It, Lang.Ru })
        {
            var (title, words) = await ai.CrosswordWordsAsync(issue, lang, theme, ct).ConfigureAwait(false);
            var xw = CrosswordBuilder.Build(words, title);
            if (xw.Entries.Count < 5)
                throw new PolzaException(lang == Lang.Ru
                    ? "ИИ прислал слишком мало подходящих слов для кроссворда, попробуйте ещё раз"
                    : "Troppe poche parole adatte per il cruciverba, riprova");
            if (lang == Lang.Ru) game.CrosswordRu = xw; else game.CrosswordIt = xw;
        }
        return game;
    }

    public static GameData Sudoku(string level = "medium") =>
        new() { Kind = GameKinds.Sudoku, Sudoku = SudokuGenerator.Generate(level) };

    /// <summary>Ставит игру в блок: заголовок по умолчанию и ширину под сетку.</summary>
    public static void Apply(Block block, GameData game)
    {
        block.Game = game;
        if (game.Kind == GameKinds.Crossword)
        {
            block.Span = Math.Max(block.Span, 2);
            if (string.IsNullOrWhiteSpace(block.Headline.It)) block.Headline.It = game.CrosswordIt?.Title is { Length: > 0 } t ? t : "Il cruciverba";
            if (string.IsNullOrWhiteSpace(block.Headline.Ru)) block.Headline.Ru = game.CrosswordRu?.Title is { Length: > 0 } r ? r : "Кроссворд";
        }
        else if (game.Kind == GameKinds.Sudoku)
        {
            if (string.IsNullOrWhiteSpace(block.Headline.It)) block.Headline.It = "Sudoku";
            if (string.IsNullOrWhiteSpace(block.Headline.Ru)) block.Headline.Ru = "Судоку";
        }
        // текст под игрой не нужен — её саму видно
        block.Body = new LocalizedText();
    }
}
