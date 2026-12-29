using SkiaSharp;
using Gfn.Icons;
using System.Text.Json;

public static class ScreenTests
{
    public static SKBitmap Sample()
    {
        // Synthetic tooltip: no game assets or screenshot files in the release.
        var bitmap = new SKBitmap(1280,720);
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(new SKColor(108,105,110));
        using var paint = new SKPaint { Color = SKColors.Black, IsAntialias = true };
        canvas.DrawRect(190, 160, 560, 340, paint);
        paint.Color = new SKColor(188,152,59);
        canvas.DrawRect(190,160,560,5,paint);
        canvas.DrawRect(190,255,560,4,paint);
        using var typeface = SKTypeface.FromFamilyName(OperatingSystem.IsWindows() ? "Arial" : "DejaVu Sans");
        using var font = new SKFont(typeface,30);
        var lines = new[]{"DOOM LOOP","RUBY RING","RING","ITEM LEVEL: 78","+98 TO MAXIMUM LIFE","+37% TO COLD RESISTANCE"};
        for(int i=0;i<lines.Length;i++)
        {
            paint.Color = i<2 ? new SKColor(255,230,110) : new SKColor(178,165,255);
            canvas.DrawText(lines[i],470,201+i*45,SKTextAlign.Center,font,paint);
        }
        return bitmap;
    }

    public static void Run(Action<bool,string> check, string? output)
    {
        // Wide Ritual tooltip flush against the left edge, pointer below the panel.
        using (var ritual = new SKBitmap(1812,1043))
        using (var canvas = new SKCanvas(ritual))
        using (var brush = new SKPaint { Color=SKColors.Black })
        {
            canvas.Clear(new SKColor(110,110,110));
            canvas.DrawRect(0,361,799,361,brush);
            brush.Color=new SKColor(170,125,75);
            canvas.DrawRect(0,361,799,5,brush);
            canvas.DrawRect(0,414,799,4,brush);
            var crop=ScreenReader.Capture(ritual,310,747,default);
            check(crop.Length==1 && crop[0].Width==787 && crop[0].Height>330,"Ritual: wide tooltip near screen edge");
        }
        using var bitmap = Sample();
        var crops = ScreenReader.Capture(bitmap,802,340,default);
        check(crops.Length==1 && crops[0].Width is >500 and <570 && crops[0].Height is >300 and <380, "tooltip: crop by cursor");
        check(crops[0].Pixels.Any(p=>p==0) && crops[0].Pixels.Any(p=>p==255), "tooltip: text and background");
        check(ScreenReader.Capture(bitmap,-1,0,default).Length==0, "tooltip: invalid pointer");
        foreach (var (x,y) in new[]{(-20,340),(1280,340),(80,-1),(80,720)})
        {
            var primary = ScreenReader.Primary(bitmap,x,y,default);
            check(primary.Length==1 && primary[0].Pixels.SequenceEqual(crops[0].Pixels), "tooltip: primary only, pointer outside");
        }
        check(ScreenReader.Primary(bitmap,802,340,default)[0].Pixels.SequenceEqual(crops[0].Pixels), "tooltip: primary pointer");
        check(!ScreenReader.IsBlank(bitmap), "OCR: visible screen");
        using var blank = new SKBitmap(1280,720);
        blank.Erase(SKColors.Black);
        check(ScreenReader.IsBlank(blank), "OCR: black capture");
        using var muted = new SKCanvas(bitmap);
        using var shade = new SKPaint { Color = new SKColor(50,45,38) };
        muted.DrawRect(190,160,560,5,shade);
        muted.DrawRect(190,255,560,4,shade);
        var panel = ScreenReader.Primary(bitmap,802,340,default);
        check(panel.Length==1 && panel[0].Width is >520 and <590 && panel[0].Height is >300 and <380, "OCR: faint frame");
        using var stacked = new SKBitmap(1280,920);
        using var cards = new SKCanvas(stacked);
        cards.Clear(SKColors.Black);
        using var gold = new SKPaint { Color = new SKColor(188,152,59) };
        foreach (var y in new[]{160,545})
        {
            cards.DrawRect(190,y,560,5,gold);
            cards.DrawRect(190,y+68,560,4,gold);
        }
        cards.DrawRect(399,300,120,23,gold);
        var upper = ScreenReader.Primary(stacked,450,222,default);
        var lower = ScreenReader.Primary(stacked,450,597,default);
        check(upper.Length==1 && lower.Length==1 && upper[0].Height<800 && lower[0].Height<800 &&
            !upper[0].Pixels.SequenceEqual(lower[0].Pixels), "OCR: stacked frames selected by pointer");
        if (output != null) File.WriteAllText(output,JsonSerializer.Serialize(crops,new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }
}
