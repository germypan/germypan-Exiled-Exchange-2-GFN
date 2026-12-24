using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Gfn;
internal sealed class Tunnel : IDisposable
{
    private readonly Process process;
    private readonly TaskCompletionSource<string> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private static readonly Regex Domain = new(
        @"https://[a-z0-9][a-z0-9-]{0,62}\.trycloudflare\.com(?=\s|$)", RegexOptions.CultureInvariant);
    public bool Active => !process.HasExited;
    public Tunnel(string file, string loopback)
    {
        var info = new ProcessStartInfo(file)
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
        };
        foreach (var arg in new[] { "tunnel", "--no-autoupdate", "--url", loopback })
            info.ArgumentList.Add(arg);
        process = new Process { StartInfo = info, EnableRaisingEvents = true };
        process.Exited += (_, _) => ready.TrySetException(new IOException("Tunnel terminato."));
        process.ErrorDataReceived += Read;
        process.OutputDataReceived += Read;
    }
    private void Read(object sender, DataReceivedEventArgs e)
    {
        if (e.Data is not { } line) return;
        var match = Domain.Match(line);
        if (match.Success) ready.TrySetResult(match.Value);
    }
    public async Task<string> Start(CancellationToken token)
    {
        if (!process.Start()) throw new IOException("Impossibile avviare cloudflared.");
        process.BeginErrorReadLine();
        process.BeginOutputReadLine();
        return await ready.Task.WaitAsync(TimeSpan.FromSeconds(45), token);
    }
    public void Dispose()
    {
        try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
        catch (InvalidOperationException) { }
        finally { process.Dispose(); }
    }
}
