using Gfn.Icons;
using SkiaSharp;
using System.Text.RegularExpressions;

namespace Gfn;

// UI-thread cache shared by the non-activating overlays. Never change API currency IDs.
internal static class CurrencyArt
{
    static readonly Dictionary<string,Bitmap> images=new();
    static bool enabled, loading;
    internal static async Task Configure(bool useIcons,string league,CancellationToken token)
    {
        enabled=useIcons;
        if(!enabled || loading || images.Count==Market.Units.Length || string.IsNullOrEmpty(league)) return;
        loading=true;
        try
        {
            using var source=new Source();
            var data=await source.CurrencyOnly(league,token);
            foreach(var unit in Market.Units)
            {
                var label=Market.Label(unit);
                if(images.ContainsKey(label)) continue;
                var entry=data.Entries.FirstOrDefault(q=>Market.Label(q.Name)==label);
                if(entry==null) continue;
                try
                {
                    var bytes=await source.IconBytes(entry.Icon,token);
                    using var decoded=SKBitmap.Decode(bytes);
                    if(decoded==null || decoded.Width>512 || decoded.Height>512) continue;
                    using var png=decoded.Encode(SKEncodedImageFormat.Png,100);
                    using var stream=png.AsStream();
                    using var original=new Bitmap(stream);
                    images[label]=new Bitmap(original);
                }
                catch(Exception) when(!token.IsCancellationRequested) { }
            }
        }
        catch(Exception) { /* Price labels are always available offline. */ }
        finally { loading=false; }
    }

    static readonly Regex Units=new(@"(?<![\w])(Div|Ex|C)(?![\w])");
    internal static bool Draw(Graphics g,string value,Font font,Color color,Rectangle bounds,bool center=false,bool fit=false)
    {
        if(!enabled || images.Count==0 || !Units.IsMatch(value) || bounds.Width<5) return false;
        var lines=value.Split('\n');
        int height=fit ? bounds.Height : font.Height+3;
        if(lines.Length*height>bounds.Height+2) return false;
        using var format=new StringFormat(StringFormat.GenericTypographic) { FormatFlags=StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoWrap };
        using var brush=new SolidBrush(color);
        float side=Math.Min(height-2,fit?bounds.Width*.34f:font.Height+2);
        float Width(string part) => images.ContainsKey(part)?side:g.MeasureString(part,font,int.MaxValue,format).Width;
        var chunks=lines.Select(line=>Units.Split(line).Where(s=>s.Length>0).ToArray()).ToArray();
        if(!fit && chunks.Any(parts=>parts.Sum(Width)>bounds.Width)) return false;
        float y=bounds.Y+(bounds.Height-lines.Length*height)/2f;
        foreach(var parts in chunks)
        {
            float textWidth=parts.Where(p=>!images.ContainsKey(p)).Sum(Width);
            float icons=parts.Count(p=>images.ContainsKey(p))*side;
            float scale=Math.Clamp((bounds.Width-icons-2)/Math.Max(textWidth,1),.01f,1f);
            float x=bounds.X+(center?(bounds.Width-icons-textWidth*scale)/2:0);
            using var scaled=new Font(font.FontFamily,font.Size*scale,font.Style,font.Unit);
            foreach(var part in parts)
            {
                if(images.TryGetValue(part,out var icon))
                {
                    g.DrawImage(icon,x,y+(height-side)/2,side,side);
                    x+=side;
                }
                else
                {
                    g.DrawString(part,scaled,brush,x,y+(height-scaled.GetHeight(g))/2,format);
                    x+=Width(part)*scale;
                }
            }
            y+=height;
        }
        return true;
    }
}

sealed class PriceLabel : Label
{
    protected override void OnPaint(PaintEventArgs e)
    {
        if(!CurrencyArt.Draw(e.Graphics,Text,Font,ForeColor,ClientRectangle,TextAlign==ContentAlignment.MiddleCenter))
            base.OnPaint(e);
    }
}
