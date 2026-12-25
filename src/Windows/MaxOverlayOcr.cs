// C# port of MaxOverlay-POE2 v1.2.1, maxoverlay.py: _ocr_async/run_ocr_fullscreen.
// Copyright (c) 2026 MaxDistroyer. MIT; see upstream/MAXOVERLAY-LICENSE.
// No temporary files: the original BGRA frame and the scaled image stay in memory.
using SkiaSharp;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Gfn;

internal sealed record ScreenLine(string Text, double X, double Y, double W, double H);

internal static class MaxOverlayOcr
{
    internal static async Task<ScreenLine[]> Read(SKBitmap frame, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // PoE2 is in English even if the user's Windows profile is Italian.
        var language = OcrEngine.AvailableRecognizerLanguages
            .FirstOrDefault(l => l.LanguageTag.StartsWith("en", StringComparison.OrdinalIgnoreCase));
        // MaxOverlay also works with a non-English Windows profile. The item
        // vocabulary stays English; use the profile only if English is unavailable.
        var native = (language == null ? null : OcrEngine.TryCreateFromLanguage(language))
            ?? OcrEngine.TryCreateFromUserProfileLanguages();
        if (native == null) return [];
        int limit = (int)OcrEngine.MaxImageDimension;
        if (frame.Width>limit || frame.Height>limit) return [];
        int scale = Math.Max(frame.Width,frame.Height) <= limit/2 ? 2 : 1;
        var info = new SKImageInfo(frame.Width*scale,frame.Height*scale,SKColorType.Bgra8888,SKAlphaType.Opaque);
        using var scaled = frame.Resize(info,new SKSamplingOptions(SKCubicResampler.Mitchell));
        if (scaled == null) return [];
        using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(scaled.Bytes.AsBuffer(),
            BitmapPixelFormat.Bgra8,info.Width,info.Height,BitmapAlphaMode.Ignore);
        var result = await native.RecognizeAsync(bitmap).AsTask(token);
        var lines = new List<ScreenLine>();
        foreach (var line in result.Lines)
        {
            if (line.Words.Count==0 || string.IsNullOrWhiteSpace(line.Text)) continue;
            var rects = line.Words.Select(word=>word.BoundingRect).ToArray();
            var x = rects.Min(r=>r.X);
            var y = rects.Min(r=>r.Y);
            var w = rects.Max(r=>r.X+r.Width)-x;
            var h = rects.Max(r=>r.Y+r.Height)-y;
            if (w>0 && h>0) lines.Add(new(line.Text,x/scale,y/scale,w/scale,h/scale));
        }
        return lines.ToArray();
    }
}
