// C# port of MaxOverlay-POE2 v1.2.1, maxoverlay.py: _ocr_async/run_ocr_fullscreen.
// Copyright (c) 2026 MaxDistroyer. MIT; see upstream/MAXOVERLAY-LICENSE.
// No temporary files: the original BGRA frame and the scaled image stay in memory.
using SkiaSharp;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace Gfn;

internal sealed record ScreenLine(string Text, double X, double Y, double W, double H, bool Augment=false);

internal static class MaxOverlayOcr
{
    // WinRT drops words when the first row touches the image boundary.
    // Restore screen coordinates before merging with the blue pass and pointer.
    internal static async Task<ScreenLine[]> ReadItem(SKBitmap frame,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        const int margin=24;
        int limit=(int)OcrEngine.MaxImageDimension;
        if(frame.Height+margin+8>limit || (frame.Height<=limit/2 && frame.Height+margin+8>limit/2))
            return await Read(frame,token).ConfigureAwait(false);
        using var padded=new SKBitmap(frame.Width,frame.Height+margin+8);
        using(var canvas=new SKCanvas(padded))
        {
            canvas.Clear(SKColors.Black);
            canvas.DrawBitmap(frame,0,margin);
        }
        var rows=await Read(padded,token).ConfigureAwait(false);
        return rows.Select(row=>row with {Y=Math.Max(0,row.Y-margin)}).ToArray();
    }

    // Violet text is low contrast in luminance, but bright in the blue channel.
    // Re-read the same capture without the red and green background detail.
    internal static async Task<ScreenLine[]> ReadModifiers(SKBitmap frame,CancellationToken token,bool streamed=false)
    {
        token.ThrowIfCancellationRequested();
        using var filtered = new SKBitmap(frame.Width,frame.Height);
        // Suppress compression noise on the optional cloud retry.
        float gain=streamed?2.1f:1.6f, bias=streamed?-.60f:-.37f;
        using (var canvas = new SKCanvas(filtered))
        using (var filter = SKColorFilter.CreateColorMatrix(new float[] {
            0,0,gain,0,bias, 0,0,gain,0,bias, 0,0,gain,0,bias, 0,0,0,1,0 }))
        using (var paint = new SKPaint { ColorFilter=filter })
            canvas.DrawBitmap(frame,0,0,paint);
        return await Read(filtered,token).ConfigureAwait(false);
    }

    internal static async Task<ScreenLine[]> Read(SKBitmap frame, CancellationToken token,bool separateWords=false)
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
            var words = line.Words.Select(word =>
            {
                var r = word.BoundingRect;
                return new ScreenLine(word.Text,r.X/scale,r.Y/scale,r.Width/scale,r.Height/scale);
            });
            lines.AddRange(separateWords ? words : SplitLine(words));
        }
        return TagAugments(frame,lines,separateWords);
    }

    static ScreenLine[] TagAugments(SKBitmap frame,List<ScreenLine> lines,bool separateWords)
    {
        // The game renders socket effects in pale cyan. Check the original
        // pixels, never the recoloured OCR pass. Ignore white and purple text.
        if(!separateWords && frame.ColorType==SKColorType.Bgra8888)
        {
            var bytes=frame.GetPixelSpan();
            for(int i=0;i<lines.Count;i++)
            {
                var l=lines[i];
                if(l.Text.Contains(':') || !l.Text.Any(char.IsDigit)) continue;
                int cyan=0, bright=0;
                for(int y=Math.Max(0,(int)l.Y);y<Math.Min(frame.Height,l.Y+l.H);y++)
                    for(int x=Math.Max(0,(int)l.X);x<Math.Min(frame.Width,l.X+l.W);x++)
                    {
                        int pos=y*frame.RowBytes+x*4;
                        int b=bytes[pos],g=bytes[pos+1],r=bytes[pos+2];
                        if(b<175) continue;
                        bright++;
                        if(g-r>=14 && b-g>=5 && b-g<=48 && g>=150) cyan++;
                    }
                if(cyan>=12 && cyan*3>bright) lines[i]=l with {Augment=true};
            }
        }
        return lines.ToArray();
    }

    // WinRT sometimes combines an item title and the price in the next column.
    // Keep word geometry so a wide empty gap can't move the item's centre.
    internal static IEnumerable<ScreenLine> SplitLine(IEnumerable<ScreenLine> words)
    {
        var group = new List<ScreenLine>();
        foreach (var word in words.OrderBy(w=>w.X))
        {
            if (word.W<=0 || word.H<=0 || string.IsNullOrWhiteSpace(word.Text)) continue;
            if (group.Count>0)
            {
                var prev = group[^1];
                var gap = word.X-prev.X-prev.W;
                if (gap>Math.Max(34,2.4*Math.Max(prev.H,word.H)))
                {
                    yield return Bounds(group);
                    group.Clear();
                }
            }
            group.Add(word);
        }
        if (group.Count>0) yield return Bounds(group);
    }

    static ScreenLine Bounds(List<ScreenLine> group)
    {
        var x = group[0].X;
        var y = group.Min(w=>w.Y);
        return new ScreenLine(string.Join(" ",group.Select(w=>w.Text)),x,y,
            group.Max(w=>w.X+w.W)-x,group.Max(w=>w.Y+w.H)-y);
    }
}
