using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Gfn;

// The helper only runs the bundled program. Clipboard data is separate JSON, never JS or command-line arguments.
sealed class Engine : IDisposable
{
    const string Bootstrap = """
        const input = require('node:fs').readFileSync(0,'utf8');
        const at = input.indexOf('\n');
        const request = JSON.parse(input.slice(0,at));
        const send = process.stdout.write.bind(process.stdout);
        console.log = console.warn = console.error = () => {};
        require('node:vm').runInThisContext(input.slice(at+1));
        globalThis.orbQuery(request).then(result => send(JSON.stringify(result),()=>process.exit(0)))
            .catch(()=>process.exit(1));
        """;
    readonly object sync = new();
    DirectoryInfo? folder;
    bool closed;
    static Stream Resource(string name) => typeof(Engine).Assembly.GetManifestResourceStream("OrbScope." + name)
        ?? throw new InvalidDataException("Motore non incluso.");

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
                throw new InvalidDataException("Runtime non valido.");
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

    internal Task<Query> Parse(Item item, string league, int[]? enabled, CancellationToken token) =>
        Task.Run(async () =>
        {
            if (item.Language != "en") throw new TradeError("Per i filtri imposta PoE2 in inglese e ricopia l’oggetto.");
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(12));
            var ct = timeout.Token;
            using var proc = Start();
            using var stop = ct.Register(()=>{ try { if (!proc.HasExited) proc.Kill(); } catch (Exception) {} });
            var result = proc.StandardOutput.ReadToEndAsync(ct);
            var errors = proc.StandardError.ReadToEndAsync(ct);
            await proc.StandardInput.WriteLineAsync(JsonSerializer.Serialize(new {text=item.Text,league,enabled}).AsMemory(),ct);
            using (var code = Resource("engine.js")) await code.CopyToAsync(proc.StandardInput.BaseStream,ct);
            proc.StandardInput.Close();
            await proc.WaitForExitAsync(ct);
            await errors;
            if (proc.ExitCode != 0) throw new TradeError("Analisi non riuscita. Verifica il testo e riprova.");
            return JsonSerializer.Deserialize<Query>(await result, new JsonSerializerOptions(JsonSerializerDefaults.Web))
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
