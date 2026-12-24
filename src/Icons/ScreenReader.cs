using SkiaSharp;
using System.Runtime.InteropServices;

namespace Gfn.Icons;

public record Crop(int Width, int Height, byte[] Pixels);
public static class ScreenReader
{
    // Match the horizontal frame, not the names of other items or chat on the monitor.
    // A pointer on a different display must never select that display for capture.
    public static Crop[] Primary(SKBitmap frame, int x, int y, CancellationToken token) =>
        x>=0 && y>=0 && x<frame.Width && y<frame.Height ? Capture(frame,x,y,token) :
            Find(frame,0,0,false,token);

    public static Crop[] TooltipImage(SKBitmap frame, CancellationToken token)
    {
        if ((long)frame.Width*frame.Height > 6000000) throw new InvalidDataException();
        return [Prepare(frame,new SKRectI(0,0,frame.Width,frame.Height),token)];
    }
    public static Crop[] Capture(SKBitmap frame, int x, int y, CancellationToken token)
    {
        if (x<0 || y<0 || x>=frame.Width || y>=frame.Height) return [];
        return Find(frame,x,y,true,token);
    }

    static Crop[] Find(SKBitmap frame, int x, int y, bool pointed, CancellationToken token)
    {
        int reach = Math.Clamp(frame.Height*2/3,680,1300);
        int left = pointed ? Math.Max(0,x-reach) : 0, right = pointed ? Math.Min(frame.Width,x+reach) : frame.Width;
        var marks = new List<(int left,int right,int y,int score)>();
        using var pixmap = frame.PeekPixels();
        var row = new byte[frame.Width*4];
        bool rgba = frame.ColorType == SKColorType.Rgba8888;
        if (!rgba && frame.ColorType != SKColorType.Bgra8888) throw new InvalidDataException();
        int min = Math.Clamp(frame.Height/8,120,240);
        for (int i=0;i<frame.Height;i++)
        {
            token.ThrowIfCancellationRequested();
            Marshal.Copy(pixmap.GetPixels()+i*pixmap.RowBytes,row,0,row.Length);
            int start = -1, last = -1, count = 0;
            for (int j=left;j<=right;j++)
            {
                if (j<right)
                {
                    int r=row[4*j+(rgba?0:2)], g=row[4*j+1], b=row[4*j+(rgba?2:0)];
                    if (Math.Max(r,Math.Max(g,b))>65 && (r>g*0.88 && r>b*1.16 && g>b*0.93 || b>r*1.28 && b>g*1.35))
                    {
                        if (start<0) start=j;
                        last=j; count++;
                        continue;
                    }
                    if (j-last<9) continue;
                }
                int width=last-start+1;
                if (start>=0 && width>=min && count>=width*0.72 && width<=reach && (width<right-left-5 || frame.Width<=reach))
                {
                    int delta = Math.Max(0, Math.Max(start-x,x-last));
                    if (!pointed || (delta<reach/2 && Math.Abs(i-y)<reach))
                        marks.Add((start,last+1,i,pointed ? width-2*delta-Math.Abs(y-i)/5 : width));
                }
                start=last=-1; count=0;
            }
        }
        var bands = new List<SKRectI>();
        foreach(var m in marks.OrderByDescending(m=>m.score).Take(120))
        {
            if (bands.Any(b=>Math.Abs(b.MidX-(m.left+m.right)/2)<b.Width/4 && m.y>=b.Top-100 && m.y<=b.Bottom)) continue;
            int w=m.right-m.left;
            int top=m.y;
            // Keep both name lines when the lower edge of the header is detected first.
            foreach (var other in marks)
                if (m.y-other.y>0 && m.y-other.y<=w/4 && Math.Abs(m.left-other.left)<w/5 && Math.Abs(m.right-other.right)<w/5)
                    top=Math.Min(top,other.y);
            int bottom=Math.Min(frame.Height,top+Math.Min(w*3,1700));
            int gap=0;
            for (int i=top+Math.Min(w/3,100);i<bottom;i++)
            {
                int dark=0;
                for (int j=m.left+w/8;j<m.right-w/8;j+=4)
                {
                    var color=frame.GetPixel(j,i);
                    if (Math.Max(color.Red,Math.Max(color.Green,color.Blue))<78) dark++;
                }
                gap=dark*4>w/4?0:gap+1;
                if (gap>Math.Max(12,w/20)) { bottom=i-gap+1; break; }
            }
            if (bottom-top<w/4 || (pointed && (y<top-w/2 || y>bottom+w/2))) continue;
            bands.Add(new(m.left+6,top+Math.Clamp(w/60,4,10),m.right-6,bottom));
            if (bands.Count==(pointed ? 1 : 2)) break;
        }
        if (pointed && bands.Count==0)
        {
            // Borderless tooltips and low-contrast streams: try the two sides independently.
            int top=Math.Max(0,y-reach), bottom=Math.Min(frame.Height,y+reach);
            foreach (var b in new[]{new SKRectI(left,top,x-6,bottom),new SKRectI(x+6,top,right,bottom)})
                if (b.Width>min) bands.Add(b);
        }
        return bands.Select(b=>Prepare(frame,b,token)).ToArray();
    }

    static Crop Prepare(SKBitmap frame, SKRectI region, CancellationToken token)
    {
        int scale=region.Width<420 && (long)region.Width*region.Height<=1500000 ? 2 : 1;
        using var piece = new SKBitmap();
        if (!frame.ExtractSubset(piece,region)) throw new InvalidDataException();
        using var expanded = piece.Resize(new SKImageInfo(region.Width*scale,region.Height*scale),
            new SKSamplingOptions(SKFilterMode.Linear)) ?? throw new InvalidDataException();
        var pixels = new byte[expanded.Width*expanded.Height];
        using var pixmap=expanded.PeekPixels();
        var row = new byte[expanded.Width*4];
        for(int y=0;y<expanded.Height;y++)
        {
            token.ThrowIfCancellationRequested();
            Marshal.Copy(pixmap.GetPixels()+y*pixmap.RowBytes,row,0,row.Length);
            for(int x=0;x<expanded.Width;x++)
            {
                int v=Math.Max(row[4*x],Math.Max(row[4*x+1],row[4*x+2]));
                pixels[y*expanded.Width+x]=(byte)(255-Math.Clamp((v-80)*3,0,255));
            }
        }
        return new(expanded.Width,expanded.Height,pixels);
    }
}
