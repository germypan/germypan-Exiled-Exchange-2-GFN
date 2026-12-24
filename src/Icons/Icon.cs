using SkiaSharp;

namespace Gfn.Icons;
// Adapted from nokranger/poe-price-check, icon_match.py (MIT, see upstream/NOKRANGER-LICENSE).
public sealed class Icon
{
    const int Size = 16;
    readonly float[] target;
    readonly int[] mask;
    public Quote[] Entries { get; }
    public static SKColor[] Decode(byte[] encoded)
    {
        using var buffer = SKData.CreateCopy(encoded);
        using var codec = SKCodec.Create(buffer) ?? throw new InvalidDataException();
        if (codec.EncodedFormat != SKEncodedImageFormat.Webp || codec.Info.Width > 512 || codec.Info.Height > 512 ||
            codec.Info.Width < 30 || codec.Info.Height < 30 || Math.Abs(codec.Info.Width - codec.Info.Height) > 3)
            throw new InvalidDataException();
        using var bitmap = SKBitmap.Decode(codec) ?? throw new InvalidDataException();
        using var thumb = bitmap.Resize(new SKImageInfo(Size, Size), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear))
            ?? throw new InvalidDataException();
        return thumb.Pixels;
    }
    public Icon(SKColor[] pixels, Quote[] entries)
    {
        if (pixels.Length != Size * Size) throw new ArgumentException();
        Entries = entries;
        var index = new List<int>();
        var samples = new List<float>();
        for (int i = 0; i < pixels.Length; i++)
        {
            var c = pixels[i];
            int x = i % Size, y = i / Size;
            // Stack count and reserved/level markers are not part of the icon.
            if (c.Alpha < 95 || (x < 7 && y < 6) || (x >= 10 && y >= 11)) continue;
            index.Add(i);
            samples.Add(c.Red); samples.Add(c.Green); samples.Add(c.Blue);
        }
        if (index.Count < 32) throw new InvalidDataException();
        mask = index.ToArray();
        float average = samples.Average();
        var centered = samples.Select(v => v - average).ToArray();
        float norm = MathF.Sqrt(centered.Sum(v => v * v));
        if (norm < 1) throw new InvalidDataException();
        target = centered.Select(v => v / norm).ToArray();
    }
    public double Score(SKColor[] patch)
    {
        if (patch.Length != Size * Size) throw new ArgumentException();
        double total = 0, squares = 0, dot = 0;
        int j = 0;
        foreach (int i in mask)
        {
            var p = patch[i];
            total += p.Red + p.Green + p.Blue;
            squares += p.Red * p.Red + p.Green * p.Green + p.Blue * p.Blue;
            dot += p.Red * target[j++] + p.Green * target[j++] + p.Blue * target[j++];
        }
        double variance = squares - total * total / target.Length;
        return variance > 10000 ? dot / Math.Sqrt(variance) : 0;
    }
}
