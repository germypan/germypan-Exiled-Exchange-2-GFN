using Gfn.Icons;
using System.Text.RegularExpressions;

namespace Gfn;

// UI-thread cache shared by the non-activating overlays. Never change API currency IDs.
internal static class CurrencyArt
{
    static readonly Dictionary<string,Bitmap> images=Load();
    static bool enabled;
    internal static void Configure(bool useIcons) => enabled=useIcons;

    static Dictionary<string,Bitmap> Load()
    {
        var result=new Dictionary<string,Bitmap>();
        const string prefix="OrbScope.currency.";
        var assembly=typeof(CurrencyArt).Assembly;
        foreach(var resource in assembly.GetManifestResourceNames())
        {
            if(!resource.StartsWith(prefix,StringComparison.Ordinal) || !resource.EndsWith(".png",StringComparison.Ordinal)) continue;
            var unit=resource[prefix.Length..^4];
            using var stream=assembly.GetManifestResourceStream(resource);
            if(stream==null) continue;
            using var original=new Bitmap(stream);
            result[Market.Label(unit)]=new Bitmap(original);
        }
        return result;
    }

    static readonly Regex Units=new(@"(?<!\w)("+
        string.Join("|",images.Keys.Select(Regex.Escape))+@")(?!\w)");
    internal static bool Draw(Graphics g,string value,Font font,Color color,Rectangle bounds,bool center=false,bool fit=false,bool? preview=null)
    {
        if(!(preview??enabled) || !Units.Matches(value).Any(m=>images.ContainsKey(m.Value)) || bounds.Width<5) return false;
        var lines=value.Split('\n');
        int height=fit ? bounds.Height : font.Height+3;
        if(lines.Length*height>bounds.Height+2) return false;
        using var format=new StringFormat(StringFormat.GenericTypographic) { FormatFlags=StringFormatFlags.MeasureTrailingSpaces|StringFormatFlags.NoWrap };
        using var brush=new SolidBrush(color);
        float side=Math.Min(height-2,fit?bounds.Width*.34f:font.Height+2);
        float Width(string part) => images.ContainsKey(part)?side:g.MeasureString(part,font,int.MaxValue,format).Width;
        var chunks=lines.Select(line=>Units.Split(line).Where(s=>s.Length>0).ToArray()).ToArray();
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
