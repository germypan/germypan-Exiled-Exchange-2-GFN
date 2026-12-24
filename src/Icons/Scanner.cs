using SkiaSharp;

namespace Gfn.Icons;
public record Hit(int X, int Y, int Size, double Score, Quote[] Quotes);
public record Result(int Grids, Hit[] Hits);
public static class Scanner
{
    static readonly SKSamplingOptions sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);
    public static Result Scan(SKBitmap frame, Icon[] templates, CancellationToken token = default)
    {
        if (frame.Width < 400 || frame.Height < 300 || frame.Width > 10000 || frame.Height > 6000)
            throw new InvalidDataException("Dimensioni non supportate.");
        var hits = new List<Hit>();
        int grids = 0;
        foreach (float pitch in new[] { 52.67f, 54f, 50.5f, 56f, 58.9f })
        {
            token.ThrowIfCancellationRequested();
            float k = 32 * 1080 / (pitch * frame.Height);
            var width = (int)Math.Round(frame.Width * k);
            var height = (int)Math.Round(frame.Height * k);
            if (width > 3500) continue;
            using var small = frame.Resize(new SKImageInfo(width, height), sampling) ?? throw new InvalidDataException();
            using var image = SKImage.FromBitmap(small);
            var found = Grids.Find(small).ToList();
            grids = Math.Max(grids, found.Count);
            foreach (var grid in found)
            {
                for (int j = 0; j < grid.Rows; j++)
                    for (int i = 0; i < grid.Cols; i++)
                    {
                        token.ThrowIfCancellationRequested();
                        int x = grid.X + i * 32, y = grid.Y + j * 32;
                        var match = Match(image, x, y, templates);
                        if (match is null) continue;
                        var hit = new Hit((int)Math.Round(x / k), (int)Math.Round(y / k), (int)Math.Round(32 / k), match.Value.score, match.Value.quotes);
                        int old = hits.FindIndex(h => Math.Abs(h.X - hit.X) < hit.Size / 2 && Math.Abs(h.Y - hit.Y) < hit.Size / 2);
                        if (old < 0) hits.Add(hit);
                        else if (hits[old].Score < hit.Score) hits[old] = hit;
                    }
            }
        }
        return new(grids, hits.OrderBy(g => g.Y).ThenBy(g => g.X).ToArray());
    }
    static (double score, Quote[] quotes)? Match(SKImage img, int x, int y, Icon[] icons)
    {
        using var sample = new SKBitmap(16, 16);
        using var canvas = new SKCanvas(sample);

        SKColor[] Sample(int dx, int dy)
        {
            canvas.DrawImage(img, new SKRect(x + dx, y + dy, x + dx + 32, y + dy + 32), new SKRect(0, 0, 16, 16), sampling);
            return sample.Pixels;
        }
        var pixels = Sample(0, 0);
        var candidates = icons.Select(t => (t, s: t.Score(pixels))).Where(a => a.s > .42).OrderByDescending(a => a.s).Take(12).ToArray();
        if (candidates.Length == 0) return null;
        foreach (var (dx, dy) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1), (-1, -1), (1, 1), (1, -1), (-1, 1), (-2, 0), (2, 0), (0, -2), (0, 2), (-2, -1), (-2, 1), (2, -1), (2, 1), (1, -2), (-1, -2), (1, 2), (-1, 2) })
        {
            if (x + dx < 0 || y + dy < 0 || x + dx + 32 > img.Width || y + dy + 32 > img.Height) continue;
            pixels = Sample(dx, dy);
            for (int i = 0; i < candidates.Length; i++) candidates[i].s = Math.Max(candidates[i].s, candidates[i].t.Score(pixels));
        }
        double best = candidates.Max(a => a.s);
        if (best < .84 && (best < .81 || candidates.Count(c => c.s > best - .10) > 1)) return null;
        return (best, candidates.Where(a => a.s >= best - .04).SelectMany(a => a.t.Entries).DistinctBy(q => q.Name).ToArray());
    }
}
