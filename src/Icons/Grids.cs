using SkiaSharp;

namespace Gfn.Icons;
public record Grid(int X, int Y, int Cols, int Rows, float Pitch);
public static class Grids
{
    // Edge votes on a normalized 32px grid, adapted from Nokranger icon_match.py.
    const int Cell = 32;
    public static IEnumerable<Grid> Find(SKBitmap img)
    {
        var w = img.Width; var h = img.Height;
        var pixels = img.Pixels;
        var vertical = new int[w * h];
        var horizontal = new int[w * h];
        for (int y = 2; y < h - 2; y++)
            for (int x = 2; x < w - 2; x++)
            {
                int i = y * w + x;
                int center = 2 * pixels[i].Green;
                if (center - pixels[i - 2].Green - pixels[i + 2].Green > 14)
                    vertical[i - 1] = vertical[i] = vertical[i + 1] = 1;
                if (center - pixels[i - w * 2].Green - pixels[i + w * 2].Green > 14)
                    horizontal[i - w] = horizontal[i] = horizontal[i + w] = 1;
            }
        var xv = new int[Cell]; var yv = new int[Cell];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (x + Cell < w && vertical[i] > 0 && vertical[i + Cell] > 0) xv[x % Cell]++;
                if (y + Cell < h && horizontal[i] > 0 && horizontal[i + Cell * w] > 0) yv[y % Cell]++;
                if (y > 0) vertical[i] += vertical[i - w];
                if (x > 0) horizontal[i] += horizontal[i - 1];
            }
        bool V(int x, int y) => vertical[(y + Cell) * w + x] - vertical[y * w + x] >= 14;
        bool H(int x, int y) => horizontal[y * w + x + Cell] - horizontal[y * w + x] >= 14;
        var grids = new List<Grid>();
        foreach (var px in Phases(xv))
            foreach (var py in Phases(yv))
            {
                var cells = new HashSet<(int x, int y)>();
                for (int y = py; y + Cell < h; y += Cell)
                    for (int x = px; x + Cell < w; x += Cell)
                    {
                        if (V(x, y) && V(x + Cell, y) && H(x, y) && H(x, y + Cell) && !V(x + 16, y) && !H(x, y + 16))
                            cells.Add((x, y));
                    }
                while (cells.Count > 0)
                {
                    var q = new Queue<(int x, int y)>();
                    var start = cells.First();
                    cells.Remove(start); q.Enqueue(start);
                    int left = start.x, right = left, top = start.y, bottom = top, count = 0;
                    while (q.TryDequeue(out var a))
                    {
                        left = Math.Min(left, a.x); right = Math.Max(right, a.x);
                        top = Math.Min(top, a.y); bottom = Math.Max(bottom, a.y); count++;
                        foreach (var n in new[] { (a.x - Cell, a.y), (a.x + Cell, a.y), (a.x, a.y - Cell), (a.x, a.y + Cell) })
                            if (cells.Remove(n)) q.Enqueue(n);
                    }
                    int cols = (right - left) / Cell + 1, rows = (bottom - top) / Cell + 1;
                    if (count < 6 || cols < 2 || rows < 2 || cols > 12 || rows > 24) continue;
                    // Extend across filled cells with less visible grid lines.
                    bool HasItem(int x, int y)
                    {
                        int colored = 0;
                        foreach (int off in new[] { 3, 4, 27, 28 })
                            foreach (int other in new[] { 3, 4, 27, 28 })
                            {
                                var c = pixels[(y + off) * w + x + other];
                                if (c.Green < 20 && (c.Blue > c.Red + 15 || c.Red > c.Blue + 15)) colored++;
                            }
                        return colored >= 3;
                    }
                    bool Edge(int x, int y) => HasItem(x, y) || (V(x, y) ? 1 : 0) + (V(x + Cell, y) ? 1 : 0) + (H(x, y) ? 1 : 0) + (H(x, y + Cell) ? 1 : 0) >= 2;
                    while (cols < 12 && left >= Cell && Enumerable.Range(0, rows).Count(j => Edge(left - Cell, top + j * Cell)) * 2 >= rows)
                    { left -= Cell; cols++; }
                    while (cols < 12 && left + (cols + 1) * Cell < w && Enumerable.Range(0, rows).Count(j => Edge(left + cols * Cell, top + j * Cell)) * 2 >= rows) cols++;
                    while (rows < 24 && top >= Cell && Enumerable.Range(0, cols).Count(i => Edge(left + i * Cell, top - Cell)) * 2 >= cols)
                    { top -= Cell; rows++; }
                    while (rows < 24 && top + (rows + 1) * Cell < h && Enumerable.Range(0, cols).Count(i => Edge(left + i * Cell, top + rows * Cell)) * 2 >= cols) rows++;
                    grids.Add(new(left, top, cols, rows, Cell));
                }
            }
        var chosen = new List<Grid>();
        foreach (var g in grids.OrderByDescending(g => g.Cols * g.Rows))
        {
            if (chosen.Any(o => o.X < g.X + g.Cols * Cell && g.X < o.X + o.Cols * Cell &&
                            o.Y < g.Y + g.Rows * Cell && g.Y < o.Y + o.Rows * Cell)) continue;
            chosen.Add(g);
        }
        return chosen;
    }
    static IEnumerable<int> Phases(int[] votes)
    {
        var picked = new List<int>();
        foreach (int i in Enumerable.Range(0, Cell).OrderByDescending(i => votes[i]))
        {
            if (picked.Any(p => Math.Min(Math.Abs(i - p), Cell - Math.Abs(i - p)) <= 2)) continue;
            if (votes[i] < 20 || picked.Count >= 6) break;
            picked.Add(i);
        }
        return picked;
    }
}
