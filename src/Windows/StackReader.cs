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
        if(hits.Any(h=>h.Count==null)) hits=await Pass(frame,hits,token,175,180,true);
        if(hits.Any(h=>h.Count==null)) hits=await Pass(frame,hits,token,165,200,false);
        // A one-pixel variation in the border can clip a digit. Re-read only
        // unresolved counters at neighbouring offsets and reject tied readings.
        var missing=Enumerable.Range(0,hits.Length).Where(i=>hits[i].Count==null).ToArray();
        if(missing.Length>0)
        {
            var samples=missing.SelectMany(i=>new[]{0,1,2,-1}.Select(delta=>
                hits[i] with { Y=Math.Max(0,hits[i].Y+delta) })).ToArray();
            var readings=await Pass(frame,samples,token,135,150,true);
            for(int j=0;j<missing.Length;j++)
            {
                var votes=readings.Skip(j*4).Take(4).Where(r=>r.Count.HasValue)
                    .GroupBy(r=>r.Count).OrderByDescending(g=>g.Count()).ToArray();
                if(votes.Length==0 || (votes.Length>1 && votes[0].Count()==votes[1].Count())) continue;
                int index=missing[j];
                hits[index]=hits[index] with {Count=votes[0].Key};
            }
        }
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
            var widths=new int[n];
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
                // Ignore isolated white highlights after the counter. A real
                // digit needs a vertical stroke or curve, even a narrow one.
                int leftEdge=h.Size/12, last=-1,limit=Math.Min(frame.Width-h.X,h.Size*82/100);
                for(int dx=leftEdge;dx<limit;dx++)
                {
                    int ink=0,first=h.Size,end=0;
                    for(int dy=h.Size/12;dy<h.Size*32/100;dy++)
                    {
                        if(h.X+dx<0 || h.Y+dy<0 || h.Y+dy>=frame.Height) continue;
                        var c=frame.GetPixel(h.X+dx,h.Y+dy);
                        int lo=Math.Min(c.Red,Math.Min(c.Green,c.Blue));
                        if(lo>=cut && Math.Max(c.Red,Math.Max(c.Green,c.Blue))-lo<25)
                        { ink++; first=Math.Min(first,dy); end=dy; }
                    }
                    if(ink>=Math.Max(2,h.Size/18) && end-first>=h.Size/14) last=dx;
                    if(last>=0 && dx-last>Math.Max(3,h.Size/12)) break;
                }
                if(last<0 || last<leftEdge+2) continue;
                widths[i]=last-leftEdge+2;
                for (int y=0;y<Math.Min(52,size*24/100);y++) for (int x=0;x<Math.Min(146,size*74/100);x++)
                {
                    int px=h.X+(int)((x+size/12)*h.Size/(double)size),py=h.Y+(int)((y+size/12)*h.Size/(double)size);
                    if (px<0 || py<0 || px>h.X+last+1 || px>=frame.Width || py>=frame.Height) continue;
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
                if(widths[i]==0 || (text.Length>1 && widths[i]<hits[start+i].Size*(.105*text.Length+.01))) continue;
                hits[start+i]=hits[start+i] with { Count=int.Parse(text) };
            }
        }
        return hits;
    }
}
