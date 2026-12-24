using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Gfn;
public sealed class Relay : IAsyncDisposable
{
    private readonly WebApplication app;
    public string Address { get; private set; } = "";
    public string Path { get; } = "/" + Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
    public Inbox Items { get; } = new();
    public const int Limit = 65536;
    private Relay()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = AppContext.BaseDirectory,
            EnvironmentName = "Production"
        });
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(o =>
        {
            o.Listen(IPAddress.Loopback, 0);
            o.AddServerHeader = false;
            o.Limits.MaxRequestBodySize = Limit;
            o.Limits.MaxConcurrentConnections = 12;
            o.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(15);
            o.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(8);
        });
        app = builder.Build();
        app.Run(Handle);
    }

    public static async Task<Relay> Start()
    {
        var relay = new Relay();
        try
        {
            await relay.app.StartAsync();
            relay.Address = relay.app.Urls.Single();
            return relay;
        }
        catch { await relay.DisposeAsync(); throw; }
    }

    private async Task Handle(HttpContext ctx)
    {
        var res = ctx.Response;
        var req = ctx.Request;
        res.Headers.CacheControl = "no-store";
        res.Headers["Referrer-Policy"] = "no-referrer";
        res.Headers["X-Content-Type-Options"] = "nosniff";
        res.Headers["Content-Security-Policy"] = "default-src 'none'; script-src 'self'; style-src 'self'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";
        var route = req.Path.Value;
        if (route == Path && HttpMethods.IsHead(req.Method))
        {
            res.StatusCode = 204;
            return;
        }
        if (route != Path && route != Path + "/app.js" && route != Path + "/style.css")
        {
            res.StatusCode = 404; return;
        }
        if (HttpMethods.IsGet(req.Method))
        {
            var (type, body) = route == Path ? ("text/html", Page.Html) :
                route == Path + "/app.js" ? ("text/javascript", Page.Script) : ("text/css", Page.Style);
            res.ContentType = type + "; charset=utf-8";
            await res.WriteAsync(body.Replace("SESSION_PATH", Path));
            return;
        }
        if (route != Path || !HttpMethods.IsPost(req.Method) || req.Headers["X-GFN-Item"] != "1" ||
            !string.Equals(req.ContentType?.Replace(" ", ""), "text/plain;charset=UTF-8", StringComparison.OrdinalIgnoreCase) || req.Headers["Sec-Fetch-Site"] == "cross-site")
        {
            res.StatusCode = 403; return;
        }
        if (req.ContentLength is <= 0 or > Limit)
        {
            res.Headers.Connection = "close"; res.StatusCode = 413; return;
        }
        var bodyBytes = new byte[(int)(req.ContentLength ?? Limit + 1)];
        int read = await req.Body.ReadAtLeastAsync(bodyBytes, bodyBytes.Length, throwOnEndOfStream: false, cancellationToken: ctx.RequestAborted);
        if (read > Limit)
        {
            res.StatusCode = 413;
            return;
        }
        Item? item;
        try { item = Item.Parse(new UTF8Encoding(false, true).GetString(bodyBytes, 0, read)); }
        catch (DecoderFallbackException) { item = null; }
        if (item == null) { res.StatusCode = 422; return; }
        Items.Add(item);
        res.StatusCode = 204;
    }
    public async ValueTask DisposeAsync()
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        try { await app.StopAsync(limit.Token); }
        finally { Items.Clear(); await app.DisposeAsync(); }
    }
}
