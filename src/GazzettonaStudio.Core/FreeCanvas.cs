namespace GazzettonaStudio.Core;

/// <summary>Положение блока на свободном холсте, в миллиметрах от левого верхнего угла области вёрстки.</summary>
public sealed class BlockFrame
{
    public double X { get; set; }
    public double Y { get; set; }
    public double W { get; set; } = 60;
    public double H { get; set; } = 60;
    /// <summary>Поворот в градусах (−30…30).</summary>
    public double Rotate { get; set; }
    /// <summary>Порядок наложения: больше — выше.</summary>
    public int Z { get; set; }

    public BlockFrame Clone() => new() { X = X, Y = Y, W = W, H = H, Rotate = Rotate, Z = Z };
}

/// <summary>Свободный холст: блоки стоят где угодно, а не по сетке колонок.</summary>
public static class FreeCanvas
{
    /// <summary>Ширина области вёрстки A4 при полях 12 мм.</summary>
    public const double Width = 186;
    public const double MinSize = 15;

    /// <summary>Примерная высота области вёрстки (на первой полосе её съедает шапка).</summary>
    public static double Height(int pageIndex) => pageIndex == 0 ? 215 : 262;

    /// <summary>Ширина блока в колонках по его ширине в мм — от неё зависят размеры заголовка.</summary>
    public static int SpanOf(BlockFrame f) => f.W >= 130 ? 3 : f.W >= 75 ? 2 : 1;

    public static void Clamp(BlockFrame f, int pageIndex)
    {
        f.W = Math.Clamp(Math.Round(f.W, 1), MinSize, Width);
        f.H = Math.Clamp(Math.Round(f.H, 1), MinSize, Height(pageIndex) + 40);
        f.X = Math.Clamp(Math.Round(f.X, 1), -f.W + 10, Width - 10);
        f.Y = Math.Clamp(Math.Round(f.Y, 1), -f.H + 10, Height(pageIndex) + 30);
        f.Rotate = Math.Clamp(Math.Round(f.Rotate, 1), -30, 30);
    }

    /// <summary>
    /// Раскладывает блоки без рамки примерно так, как их ставила сетка в 3 колонки:
    /// нужно, когда холст включают без замера реальной вёрстки (например, агент).
    /// </summary>
    public static void EnsureFrames(Page page, int pageIndex)
    {
        const double gap = 5, col = (Width - 2 * gap) / 3;
        var heights = new double[3];
        int z = page.Blocks.Where(b => b.Frame != null).Select(b => b.Frame!.Z).DefaultIfEmpty(0).Max();
        foreach (var b in page.Blocks)
        {
            if (b.Frame != null) { heights = Raise(heights, b.Frame); continue; }
            var span = Math.Clamp(b.Span, 1, 3);
            int start = 0; double top = double.MaxValue;
            for (int c = 0; c + span <= 3; c++)
            {
                var t = heights.Skip(c).Take(span).Max();
                if (t < top) { top = t; start = c; }
            }
            var h = EstimateHeight(b, span);
            b.Frame = new BlockFrame { X = start * (col + gap), Y = top, W = span * col + (span - 1) * gap, H = h, Z = ++z };
            for (int c = start; c < start + span; c++) heights[c] = top + h + gap;
            Clamp(b.Frame, pageIndex);
        }
    }

    private static double[] Raise(double[] heights, BlockFrame f)
    {
        const double gap = 5, col = (Width - 2 * gap) / 3;
        for (int c = 0; c < 3; c++)
        {
            var left = c * (col + gap);
            if (f.X < left + col && f.X + f.W > left) heights[c] = Math.Max(heights[c], f.Y + f.H + gap);
        }
        return heights;
    }

    private static double EstimateHeight(Block b, int span)
    {
        var words = Math.Max(b.Body.It.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length,
                             b.Body.Ru.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length);
        double h = 22 + words * 0.55 / span;                  // заголовок + текст
        if (!string.IsNullOrEmpty(b.ImageFile)) h += span == 1 ? 40 : span == 2 ? 57 : 77;
        if (b.Game != null) h += 70;
        return Math.Clamp(h, 30, 200);
    }

    /// <summary>Порядок чтения блоков на холсте: сверху вниз, слева направо.</summary>
    public static void SortByPosition(Page page) =>
        page.Blocks = page.Blocks.OrderBy(b => b.Frame == null ? 0 : Math.Round(b.Frame.Y / 10))
                                 .ThenBy(b => b.Frame?.X ?? 0).ToList();

    public static void BringToFront(Page page, Block block)
    {
        block.Frame ??= new BlockFrame();
        block.Frame.Z = page.Blocks.Where(b => b != block).Select(b => b.Frame?.Z ?? 0).DefaultIfEmpty(0).Max() + 1;
    }

    public static void SendToBack(Page page, Block block)
    {
        block.Frame ??= new BlockFrame();
        block.Frame.Z = page.Blocks.Where(b => b != block).Select(b => b.Frame?.Z ?? 0).DefaultIfEmpty(0).Min() - 1;
    }
}
