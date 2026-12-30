using SkiaSharp;
using Windows.AI.MachineLearning;
using Windows.Storage.Streams;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;

namespace Gfn;

internal sealed class NeuralOcr
{
    static readonly Lazy<NeuralOcr> Reader=new(()=>new NeuralOcr());
    readonly LearningModelSession session;
    readonly string input,output,alphabet;

    NeuralOcr()
    {
        using var resource=typeof(NeuralOcr).Assembly.GetManifestResourceStream("OrbScope.rec.onnx")!;
        using var stream=new InMemoryRandomAccessStream();
        using(var writer=stream.AsStreamForWrite()) { resource.CopyTo(writer); writer.Flush();
            stream.Seek(0);
            using var model=LearningModel.LoadFromStream(RandomAccessStreamReference.CreateFromStream(stream));
            input=model.InputFeatures[0].Name;
            output=model.OutputFeatures[0].Name;
            alphabet=model.Metadata["character"].Replace("\n","").TrimEnd()+"  ";
            session=new LearningModelSession(model,new LearningModelDevice(LearningModelDeviceKind.Cpu));
        }
    }

    string Read(SKBitmap frame, SKRectI rect)
    {
        int w=(int)Math.Ceiling(rect.Width*6d/rect.Height)*8;
        if(w is < 8 or > 2048) return "";
        using var crop=new SKBitmap();
        if(!frame.ExtractSubset(crop,rect)) return "";
        using var image=crop.Resize(new SKImageInfo(w,48),new SKSamplingOptions(SKFilterMode.Linear));
        var pixels=image.Pixels;
        var data=new float[pixels.Length*3];
        for(int i=0;i<pixels.Length;i++)
        {
            var c=pixels[i];
            data[i]=c.Blue/127.5f-1;
            data[i+pixels.Length]=c.Green/127.5f-1;
            data[i+2*pixels.Length]=c.Red/127.5f-1;
        }
        using var tensor=TensorFloat.CreateFromArray(new long[]{1,3,48,w},data);
        var binding=new LearningModelBinding(session);
        binding.Bind(input,tensor);
        using var result=(TensorFloat)session.Evaluate(binding,"").Outputs[output];
        var scores=result.GetAsVectorView().ToArray();
        // CTC: collapse consecutive repeats, skipping blank index zero.
        int stride=alphabet.Length+1, previous=-1;
        if(result.Shape.Last()!=stride) return "";
        var text=new System.Text.StringBuilder();
        double confidence=0;
        for(int i=0;i<scores.Length;i+=stride)
        {
            int best=0;
            for(int j=1;j<stride;j++) if(scores[i+j]>scores[i+best]) best=j;
            if(best!=previous && best!=0)
            {
                text.Append(alphabet[best-1]);
                confidence+=scores[i+best];
            }
            previous=best;
        }
        return confidence>=.85*text.Length ? text.ToString().Trim() : "";
    }

    internal static bool Repair(SKBitmap frame,ScreenLine[] rows,CancellationToken token)
    {
        bool changed=false;
        int budget=3;
        for(int i=0;i<rows.Length && budget>0;i++)
        {
            token.ThrowIfCancellationRequested();
            var line=rows[i];
            if(line.H is < 7 or > 60 || line.W<20) continue;
            bool title=Regex.IsMatch(line.Text,@"^[A-Za-z'-]{3,}$") &&
                rows.Any(b=>b.Y>line.Y+line.H*.7 && b.Y<line.Y+line.H*3 &&
                    b.W>line.W && Math.Abs(b.X+b.W/2-line.X-line.W/2)<line.H*6);
            bool noisy=Regex.IsMatch(line.Text,@"\d(?:0/o|°/o|0/0|°/0)\s",RegexOptions.IgnoreCase);
            if(!title && !noisy) continue;
            int top=Math.Max(0,(int)line.Y-2), bottom=Math.Min(frame.Height,(int)Math.Ceiling(line.Y+line.H)+2);
            int left=Math.Max(0,(int)line.X),right=Math.Min(frame.Width,(int)Math.Ceiling(line.X+line.W));
            if(title)
            {
                // Extend across gold letters missed at the edge of a rare tooltip.
                int count=0,first=-1,last=-1;
                for(int x=Math.Max(0,left-(int)(line.H*12));x<Math.Min(frame.Width,right+line.H*12);x++)
                {
                    bool gold=false;
                    for(int y=top;y<bottom;y++)
                    {
                        var c=frame.GetPixel(x,y);
                        if(c.Red>140 && c.Green>120 && c.Green-c.Blue>45 && Math.Abs(c.Red-c.Green)<55)
                        { gold=true; break; }
                    }
                    if(!gold) continue;
                    if(x-last>line.H*1.25)
                    {
                        if(last>=left) break;
                        first=-1;
                    }
                    if(first<0) first=x;
                    if(x>=left && x<right) count++;
                    last=x;
                }
                if(count<line.W*.35 || last-first<line.W+line.H) continue;
                left=first; right=last+1;
            }
            var rect=new SKRectI(Math.Max(0,left-6),top,Math.Min(frame.Width,right+6),bottom);
            budget--;
            var reader=Reader.Value;
            string value;
            lock(reader) { token.ThrowIfCancellationRequested(); value=reader.Read(frame,rect); }
            if(title)
            {
                if(!Regex.IsMatch(value,@"^[A-Za-z'-]+ [A-Za-z'-]+$") ||
                    !value.Split(' ').Contains(line.Text,StringComparer.OrdinalIgnoreCase)) continue;
            }
            else if(!Regex.Replace(line.Text,"0/o|°/o|0/0|°/0","%",RegexOptions.IgnoreCase)
                .Equals(value,StringComparison.OrdinalIgnoreCase)) continue;
            rows[i]=line with {Text=value,X=left,W=right-left};
            changed=true;
        }
        return changed;
    }
}
