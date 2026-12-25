using Gfn.Icons;
using SkiaSharp;

namespace Gfn;

internal static class StackReader
{
    // Keep counters separated even if Windows merges neighbouring cells into one line.
    const int Width=232, Height=76, Columns=6, Batch=Columns*16;
    internal static async Task<Hit[]> Read(SKBitmap frame, Hit[] input, CancellationToken token)
    {
        var hits=await Pass(frame,input,token,165,160,false);
        if(hits.Any(h=>h.Count==null)) hits=await Pass(frame,hits,token,165,200,false);
        if(hits.Any(h=>h.Count==null)) hits=await Pass(frame,hits,token,135,150,true);
        return hits;
    }

    static async Task<Hit[]> Pass(SKBitmap frame, Hit[] input, CancellationToken token,int cut,int size,bool prefix)
    {
        if (input.Length==0) return input;
        var hits=input.ToArray();
        for (int start=0; start<hits.Length; start+=Batch)
        {
            token.ThrowIfCancellationRequested();
            int n=Math.Min(Batch,hits.Length-start);
            using var sheet=new SKBitmap(Width*Columns,Height*((n+Columns-1)/Columns));
            sheet.Erase(SKColors.White);
            using var canvas=new SKCanvas(sheet);
            using var font=new SKFont(SKTypeface.Default,size*.25f);
            using var paint=new SKPaint{Color=SKColors.Black,IsAntialias=true};
            for (int i=0;i<n;i++)
            {
                var h=hits[start+i];
                int x0=i%Columns*Width+(prefix?62:16),y0=i/Columns*Height+10;
                // Windows OCR often drops isolated digits. For the last pass add a
                // known prefix to the scratch sheet and require it in the result.
                if (prefix) canvas.DrawText("88",x0+2,y0+size*.22f,SKTextAlign.Right,font,paint);
                // Top left white counter only. Ignore the lower-right Roman tier.
                for (int y=0;y<Math.Min(52,size*24/100);y++) for (int x=0;x<Math.Min(146,size*74/100);x++)
                {
                    int px=h.X+(int)((x+size/12)*h.Size/(double)size),py=h.Y+(int)((y+size/12)*h.Size/(double)size);
                    if (px<0 || py<0 || px>=frame.Width || py>=frame.Height) continue;
                    var c=frame.GetPixel(px,py);
                    if (Math.Min(c.Red,Math.Min(c.Green,c.Blue))>=cut && Math.Max(c.Red,Math.Max(c.Green,c.Blue))-Math.Min(c.Red,Math.Min(c.Green,c.Blue))<25)
                        sheet.SetPixel(x0+x,y0+y,SKColors.Black);
                }
            }
            ScreenLine[] words;
            try { words=await MaxOverlayOcr.Read(sheet,token,true); }
            catch(Exception) when (!token.IsCancellationRequested) { continue; }
            for(int i=0;i<n;i++)
            {
                int left=i%Columns*Width,top=i/Columns*Height;
                var cell=words.Where(w=>w.X>=left && w.X+w.W<=left+Width && w.Y>=top && w.Y+w.H<=top+Height).ToArray();
                if (cell.Length!=1 || cell[0].X-left>52 || cell[0].H<13) continue;
                if(hits[start+i].Count!=null) continue;
                var text=cell[0].Text.Trim();
                if(prefix)
                {
                    if(!text.StartsWith("88",StringComparison.Ordinal)) continue;
                    text=text[2..];
                }
                if (text.Length is <1 or >5 || text[0]=='0' || !text.All(char.IsAsciiDigit)) continue;
                hits[start+i]=hits[start+i] with { Count=int.Parse(text) };
            }
        }
        return hits;
    }
}
