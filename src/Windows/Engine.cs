using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Gfn;

// The helper only runs the bundled program. Clipboard data is separate JSON, never JS or command-line arguments.
sealed class Engine : IDisposable
{
    internal sealed record TradeView(string Url,string[] Listed);
    internal Task<TradeView> BuildTradeView(string league,Query query,Listings? found,CancellationToken token) =>
        Execute<TradeView>(new {tradeView=true,league,body=query.Body,id=found?.Id,
            indexed=found?.Offers.Select(o=>o.Indexed).ToArray()??[]},token);
    const string Bootstrap = """
        const input = require('node:fs').readFileSync(0,'utf8');
        const at = input.indexOf('\n');
        const payload = JSON.parse(input.slice(0,at));
        const request = payload.request ?? payload;
        globalThis.orbCatalog = payload.extra;
        const send = process.stdout.write.bind(process.stdout);
        console.log = console.warn = console.error = () => {};
        require('node:vm').runInThisContext(input.slice(at+1));
        globalThis.orbQuery(request).then(result => send(JSON.stringify(result),()=>process.exit(0)))
            .catch(()=>process.exit(1));
        """;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly object sync = new();
    DirectoryInfo? folder;
    bool closed;
    static Stream Resource(string name) => typeof(Engine).Assembly.GetManifestResourceStream("OrbScope." + name)
        ?? throw new InvalidDataException("Missing parser.");

    Process Start()
    {
        lock (sync)
        {
            ObjectDisposedException.ThrowIf(closed, this);
            if (folder == null)
            {
                folder = Directory.CreateTempSubdirectory("OrbScope-");
                using var input = Resource("node.exe");
                using var file = new FileStream(Path.Combine(folder.FullName,"node.exe"),FileMode.CreateNew,FileAccess.Write,FileShare.None);
                input.CopyTo(file);
            }
            var binary = Path.Combine(folder.FullName, "node.exe");
            using var check = File.OpenRead(binary);
            if (Convert.ToHexString(SHA256.HashData(check)) != "48D1892809AC34D21AED7B21B3FBF6D6A4273B34A6637215E02F2D8FCEFCB38E")
                throw new InvalidDataException("Invalid runtime.");
            var info = new ProcessStartInfo(binary)
            {
                WorkingDirectory=folder.FullName, UseShellExecute=false, CreateNoWindow=true,
                RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true,
                StandardInputEncoding=new UTF8Encoding(false), StandardOutputEncoding=Encoding.UTF8
            };
            foreach (var key in info.Environment.Keys.Where(k=>k.StartsWith("NODE_",StringComparison.OrdinalIgnoreCase)).ToArray())
                info.Environment.Remove(key);
            info.ArgumentList.Add("--no-addons");
            info.ArgumentList.Add("--eval");
            info.ArgumentList.Add(Bootstrap);
            return Process.Start(info) ?? throw new IOException();
        }
    }

    internal SearchOptions Defaults { get; set; } = new();
    internal Task<Query> Parse(Item item, string league, FilterEdit[]? edits, CancellationToken token, SearchOptions? options = null) =>
        item.Language == "en" ? Execute<Query>(new { text=item.Text,fromScreenItem=item.FromScreen,league,edits,options=options??Defaults,grouped=true }, token) :
        throw new TradeError("Set the game language to English.");
    internal Task<Query> ReadScreen(Icons.Crop[] crops, string league, CancellationToken token, ScanTarget target=ScanTarget.Any) =>
        Execute<Query>(new { crops,league,options=Defaults,grouped=true,target=target.ToString() }, token);
    internal Task<Query> ReadPositions(ScreenLine[] positioned, string league, CancellationToken token, int x=-1, int y=-1, ScanTarget target=ScanTarget.Any, ScreenLine[]? enhanced=null, ScreenLine[]? inspection=null) =>
        Execute<Query>(new { positioned,enhanced,inspection,league,options=Defaults,grouped=true,pointer=new {x,y},target=target.ToString() }, token);

    internal static string? ReadRemnant(ScreenLine[] rows,int x,int y)
    {
        static bool Title(string s) => System.Text.RegularExpressions.Regex.IsMatch(s.Trim(),
            @"^(?:(?:verisium|expedition|runic)\s+)?remnant[s]?$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        var headers=rows.Where(r=>Title(r.Text)).OrderBy(r=>Math.Abs(r.X+r.W/2-x)+Math.Abs(r.Y-y)).ToArray();
        foreach(var header in headers)
        {
            double h=Math.Max(header.H,12), center=header.X+header.W/2;
            if(Math.Abs(center-x)>h*26 || Math.Abs(header.Y-y)>h*32) continue;
            var lines=new List<string>();
            double bottom=header.Y+header.H;
            foreach(var r in rows.Where(r=>r.Y>=header.Y+header.H*.6 && Math.Abs(r.X+r.W/2-center)<h*13).OrderBy(r=>r.Y))
            {
                if(r.Y-bottom>h*2.7 || Title(r.Text)) break;
                if(r.Text.Trim().Length<3) continue;
                lines.Add(r.Text.Trim());
                bottom=Math.Max(bottom,r.Y+r.H);
            }
            if(lines.Any(l=>System.Text.RegularExpressions.Regex.IsMatch(l,
                @"monsters?|excavated|runic|chests?|immune|artifacts?|logbooks?",System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
                return "Expedition · Remnant\n"+string.Join("\n",lines);
        }
        return null;
    }

    internal async Task<Query> ReadPrimary(SkiaSharp.SKBitmap frame, int x, int y, string league, CancellationToken token, ScanTarget target=ScanTarget.Any, SkiaSharp.SKBitmap? early=null,bool verify=false,bool streamed=false)
    {
        try
        {
            var rows = await Task.Run(()=>target==ScanTarget.Currency ? MaxOverlayOcr.Read(frame,token) : MaxOverlayOcr.ReadItem(frame,token),token).ConfigureAwait(false);
            if (rows.Length>0)
            {
                ScreenLine[]? enhanced=null;
                bool repaired=false;
                if(target!=ScanTarget.Currency)
                {
                    try { repaired=await Task.Run(()=>NeuralOcr.Repair(frame,rows,token),token).ConfigureAwait(false); }
                    catch(Exception) when (!token.IsCancellationRequested) { /* WinML unavailable */ }
                    try { enhanced=await Task.Run(()=>MaxOverlayOcr.ReadModifiers(frame,token),token).ConfigureAwait(false); }
                    catch (Exception) when (!token.IsCancellationRequested) { /* retain original OCR */ }
                }
                ScreenLine[]? inspection=null;
                if(early!=null && target!=ScanTarget.Currency)
                {
                    try { inspection=await Task.Run(()=>MaxOverlayOcr.ReadItem(early,token),token).ConfigureAwait(false); }
                    catch (Exception) when (!token.IsCancellationRequested) { /* use primary only */ }
                }
                if(target==ScanTarget.Items && (ReadRemnant(rows,x,y) ?? ReadRemnant(enhanced??[],x,y)
                    ?? ReadRemnant(inspection??[],x,y)) is { } remnant)
                    return new Query(default,[],null,0,Remnant:remnant);
                var native = await ReadPositions(rows,league,token,x,y,target,enhanced,inspection).ConfigureAwait(false);
                if(target==ScanTarget.Items && native.ScreenText==null && native.Currencies==null && native.Remnant==null &&
                    inspection is {Length: > 0} && !native.WrongTarget && !native.Ambiguous)
                {
                    // Chat links can close on modifier release. Parse the intact earlier frame independently.
                    var hovered=await ReadPositions(inspection,league,token,x,y,target).ConfigureAwait(false);
                    if(hovered.ScreenText!=null && !hovered.Ambiguous && !hovered.WrongTarget)
                        return hovered with { Ocr="Windows OCR (hover)" };
                }
                if(enhanced is {Length: > 0} && native.ScreenText==null && !native.Ambiguous && !native.WrongTarget && native.Currencies==null)
                    native=await ReadPositions(rows,league,token,x,y,target,inspection:inspection).ConfigureAwait(false);
                if (native.Currencies is {Length: > 0} || native.Ambiguous || native.WrongTarget) return native;
                if (native.ScreenText != null && Item.Parse(native.ScreenText) != null)
                {
                    if(verify && native.Unread is {Length:>0} unread)
                    {
                        try
                        {
                            var reviewed=await Task.Run(()=>NeuralOcr.Review(frame,rows,unread,token),token);
                            if(reviewed!=null)
                            {
                                var candidate=await ReadPositions(reviewed,league,token,x,y,target,enhanced,inspection);
                                if(ScanReview.Better(native,candidate)) { native=candidate; repaired=true; }
                            }
                        }
                        catch(Exception) when(!token.IsCancellationRequested) { /* preserve original */ }
                    }
                    if(verify && streamed && ScanReview.NeedsCheck(native))
                    {
                        try
                        {
                            var contrast=await MaxOverlayOcr.ReadModifiers(frame,token,true);
                            var cloud=await ReadPositions(rows,league,token,x,y,target,contrast,inspection);
                            if(ScanReview.Better(native,cloud)) native=cloud;
                        }
                        catch(Exception) when(!token.IsCancellationRequested) { /* preserve original */ }
                    }
                    if(verify && ScanReview.NeedsCheck(native))
                    {
                        try
                        {
                            var parts=await Task.Run(()=>Icons.ScreenReader.Primary(frame,x,y,token),token);
                            var alt=await ReadScreen(parts,league,token,target).ConfigureAwait(false);
                            if(ScanReview.Better(native,alt)) return alt with {Ocr="Tesseract",TributeCost=ScanReview.Tribute(rows,alt.ScreenText!)};
                        }
                        catch(Exception) when(!token.IsCancellationRequested) { /* keep validated parse */ }
                    }
                    return native with { TributeCost=ScanReview.Tribute(rows,native.ScreenText!), Ocr = repaired ? "Windows + PP-OCRv4" : "Windows OCR" };
                }
            }
        }
        catch (Exception) when (!token.IsCancellationRequested)
        {
            // WinRT is optional; the same captured bitmap works offline with Tesseract.
        }
        token.ThrowIfCancellationRequested();
        var crops = await Task.Run(()=>Icons.ScreenReader.Primary(frame,x,y,token),token).ConfigureAwait(false);
        var fallback = await ReadScreen(crops,league,token,target).ConfigureAwait(false);
        return fallback with { Ocr = "Tesseract" };
    }

    internal Task<string[]> ReadText(Icons.Crop[] crops, CancellationToken token) =>
        Execute<string[]>(new { crops, raw=true }, token);
    Task<T> Execute<T>(object request, CancellationToken token) where T : class =>
        Task.Run(async () =>
        {

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            var ct = timeout.Token;
            using var proc = Start();
            using var stop = ct.Register(()=>{ try { if (!proc.HasExited) proc.Kill(); } catch (Exception) {} });
            var result = proc.StandardOutput.ReadToEndAsync(ct);
            var errors = proc.StandardError.ReadToEndAsync(ct);
            await proc.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new {request,extra=CatalogRefresh.Extra},Json).AsMemory(),ct);
            using (var code = Resource("engine.js")) await code.CopyToAsync(proc.StandardInput.BaseStream,ct);
            proc.StandardInput.Close();
            await proc.WaitForExitAsync(ct);
            await errors;
            if (proc.ExitCode != 0) throw new TradeError("Could not read the item. Try again.");
            return JsonSerializer.Deserialize<T>(await result, Json)
                ?? throw new InvalidDataException();
        },token);

    public void Dispose()
    {
        lock (sync)
        {
            closed = true;
            if (folder == null) return;
            try { File.Delete(Path.Combine(folder.FullName, "node.exe")); folder.Delete(); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
    }
}
