using SkiaSharp;

namespace Gfn.Icons;
public record Hit(int X, int Y, int Size, double Score, Quote[] Quotes, int? Count=null);
public record Result(int Grids, Hit[] Hits);
public static class Scanner
{
    static readonly SKSamplingOptions sampling = new(SKFilterMode.Linear, SKMipmapMode.Linear);
    // Currency tabs have groups of isolated slots, with no common grid origin.
    static List<(int X,int Y,int Size)> Slots(SKBitmap frame,CancellationToken token)
    {
        int w=frame.Width,h=frame.Height;
        var pixels=frame.Pixels;
        var dark=new byte[pixels.Length];
        var widths=new Dictionary<int,int>();
        for(int y=0;y<h;y++)
        {
            token.ThrowIfCancellationRequested();
            int run=0;
            for(int x=0;x<w;x++)
            {
                int i=y*w+x;
                var c=pixels[i];
                if(c.Red<30 && c.Green<23 && c.Blue<15) { dark[i]=1; run++; }
                else
                {
                    if(run is >= 30 and <= 145) widths[run]=widths.GetValueOrDefault(run)+1;
                    run=0;
                }
            }
        }
        var found=new List<(int X,int Y,int Size)>();
        var sizes=widths.Where(k=>k.Value>=3).OrderByDescending(k=>k.Value).Take(12)
            .SelectMany(k=>Enumerable.Range(k.Key-2,9)).Distinct().ToArray();
        if(sizes.Length==0) return found;
        for(int y=2;y<h-32;y++)
        {
            token.ThrowIfCancellationRequested();
            for(int x=2;x<w-32;x++)
            {
                int i=y*w+x;
                if(dark[i+6]==0 || dark[i+6*w]==0 || dark[i+6-w]!=0 || dark[i+6*w-1]!=0) continue;
                foreach(int d in sizes)
                {
                    if(x+d>=w || y+d+1>=h || dark[i+d+6*w]==0) continue;
                    int bottom=d;
                    if(dark[i+w*d+6]==0) bottom=dark[i+w*(d-1)+6]!=0 ? d-1 : d+1;
                    if(dark[i+w*bottom+6]==0) continue;
                    int edges=0,blue=0;
                    for(int j=4;j<d-3;j+=3)
                    {
                        edges+=dark[i+j]+dark[i+j+bottom*w]+dark[i+j*w]+dark[i+j*w+d];
                        var c=pixels[i+4*w+j];
                        if(c.Blue>c.Red+4 && c.Blue>c.Green+8 && c.Blue<90) blue++;
                    }
                    if(edges<4*((d-5)/3)*.84 || blue<d/12) continue;
                    if(!found.Any(s=>Math.Abs(s.X-x)<d/2 && Math.Abs(s.Y-y)<d/2))
                        found.Add((x,y,d));
                    if(found.Count>=300) return found;
                    break;
                }
            }
        }
        // A highlighted border can hide the third slot of a tier group.
        // Extrapolate one neighbour only; it must still pass the icon matcher.
        var anchors=found.ToArray();
        foreach(var a in anchors)
        foreach(var b in anchors)
        {
            int pitch=b.X-a.X;
            if(Math.Abs(a.Y-b.Y)>2 || Math.Abs(a.Size-b.Size)>2 ||
                pitch<a.Size || pitch>a.Size*1.3) continue;
            int x=b.X+pitch;
            if(x<0 || x+b.Size>=w || found.Any(s=>Math.Abs(s.X-x)<b.Size/2 && Math.Abs(s.Y-b.Y)<b.Size/2)) continue;
            found.Add((x,b.Y,b.Size));
            if(found.Count>=300) return found;
        }
        return found;
    }

    static Quote[] Tier(SKBitmap frame,int x,int y,int size,Quote[] choices)
    {
        if(choices.Length!=3 || size<42) return choices;
        var basic=choices.FirstOrDefault(q=>choices.Any(g=>g.Name=="Greater "+q.Name)
            && choices.Any(p=>p.Name=="Perfect "+q.Name));
        if(basic==null) return choices;
        int bars=0,previous=-1,bright=0;
        bool inside=false;
        for(int dx=size*60/100;dx<size*96/100;dx++)
        {
            int white=0;
            for(int dy=size*64/100;dy<size*90/100;dy++)
            {
                var c=frame.GetPixel(x+dx,y+dy);
                if(c.Red>195 && c.Green>195 && c.Blue>195) white++;
            }
            bright+=white;
            bool line=white>=size*.13;
            if(line && !inside)
            {
                if(previous>=0 && (dx-previous<size*.055 || dx-previous>size*.13)) return choices;
                previous=dx;
                bars++;
            }
            inside=line;
        }
        if(bars==0 && bright<=2) return [basic];
        if(bars is not (2 or 3) || previous<size*.82 || previous>size*.92) return choices;
        return [choices.Single(q=>q.Name==(bars==2 ? "Greater " : "Perfect ")+basic.Name)];
    }

    public static Result Scan(SKBitmap frame, Icon[] templates, CancellationToken token = default)
    {
        if (frame.Width < 400 || frame.Height < 300 || frame.Width > 10000 || frame.Height > 6000)
            throw new InvalidDataException("Dimensioni non supportate.");
        var hits = new List<Hit>();
        var slots=Slots(frame,token);
        int grids = slots.Count>0 ? 1 : 0;
        if(grids>0 && templates.Length==0) return new(1,[]);
        if(slots.Count>0)
        {
            using var source=SKImage.FromBitmap(frame);
            using var tile=new SKBitmap(36,36);
            using var canvas=new SKCanvas(tile);
            foreach(var (x,y,d) in slots)
            {
                token.ThrowIfCancellationRequested();
                int inset=Math.Max(1,d/22);
                float pad=(d-2*inset)/16f-inset;
                canvas.DrawImage(source,new SKRect(x-pad,y-pad,x+d+pad,y+d+pad),new SKRect(0,0,36,36),sampling);
                using var patch=SKImage.FromBitmap(tile);
                var match=Match(patch,2,2,templates);
                if(match is {} m) hits.Add(new Hit(x,y,d,m.score,Tier(frame,x,y,d,m.quotes)));
            }
        }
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
            // Probe the grid before downloading the icon catalogue.
            if (templates.Length == 0 && found.Count > 0) return new(found.Count, []);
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
