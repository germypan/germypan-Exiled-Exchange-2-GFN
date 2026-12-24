using Gfn;
using System.Net;
using System.Text;
using System.Text.Json;

if (args.Length == 3 && args[0] == "--scan") { IconTests.ScanFile(args[1], args[2]); return; }
int count = 0;
void Check(bool valid, string name)
{
    if (!valid) throw new Exception(name);
    Console.WriteLine($"OK {++count}: {name}");
}
PreferencesTests.Run(Check);
FilterTests.Run(Check);
const string sample = "Item Class: Currency\nRarity: Currency\nExalted Orb\n--------\nStack Size: 1/20\n";
foreach (var value in new[] { sample, sample.ReplaceLineEndings("\r\n"), "\uFEFF" + sample, sample.TrimEnd() })
    Check(Item.Parse(value)?.Text == sample, "normalizzazione");
foreach (var value in new[] { "", "password", sample[..20], sample.Replace("Rarity:", "Other:"),
    sample.Replace("--------", "---"), sample + "\0", "nota\n" + sample, sample + new string('a', Item.Limit),
    sample.Replace("Exalted Orb", ""), sample[..sample.IndexOf("Stack", StringComparison.Ordinal)] })
    Check(Item.Parse(value) == null, "rifiuto input");
var clock = new Clock();
var box = new Inbox(clock);
var item = Item.Parse(sample)!;
box.Add(item);
box.Add(item with { });
box.RemoveIfCurrent(item);
Check(box.Peek() != null, "non elimina un nuovo oggetto identico");
clock.Tick += TimeSpan.FromMinutes(2).Ticks;
Check(box.Peek() == null, "scadenza");
await using var server = await Relay.Start();
using var http = new HttpClient { BaseAddress = new Uri(server.Address), Timeout = TimeSpan.FromSeconds(6) };
Check(http.BaseAddress.IsLoopback, "loopback");
Check((await http.GetAsync("/")).StatusCode == HttpStatusCode.NotFound, "nessun elenco pubblico");
using (var probe = new HttpRequestMessage(HttpMethod.Head, server.Path))
    Check((await http.SendAsync(probe)).StatusCode == HttpStatusCode.NoContent && server.Items.Revision == 0, "verifica di connessione senza oggetti");
var page = await http.GetAsync(server.Path);
var html = await page.Content.ReadAsStringAsync();
Check(html.Contains("<title>OrbScope · Ricevi da Steam</title>") && html.Contains("Invia un oggetto a OrbScope"), "identità pagina Steam");
Check(page.IsSuccessStatusCode && page.Headers.CacheControl!.NoStore, "pagina non memorizzabile");
Check((await http.GetStringAsync(server.Path + "/app.js")).Contains("event.clipboardData"), "script di incolla");
Check((await http.GetAsync(server.Path + "/style.css")).IsSuccessStatusCode, "stili");
async Task<HttpStatusCode> Post(byte[] data, string? path = null, bool header = true, bool cross = false)
{
    using var req = new HttpRequestMessage(HttpMethod.Post, path ?? server.Path) { Content = new ByteArrayContent(data) };
    if (data.Length > Relay.Limit) req.Headers.ConnectionClose = true;
    req.Content.Headers.TryAddWithoutValidation("Content-Type", "text/plain;charset=UTF-8");
    if (header) req.Headers.Add("X-GFN-Item", "1");
    if (cross) req.Headers.Add("Sec-Fetch-Site", "cross-site");
    using var response = await http.SendAsync(req);
    return response.StatusCode;
}
var bytes = Encoding.UTF8.GetBytes(sample);
Check(await Post(bytes, "/wrong") == HttpStatusCode.NotFound, "token errato");
Check(await Post(bytes, header: false) == HttpStatusCode.Forbidden, "header assente");
Check(await Post(bytes, cross: true) == HttpStatusCode.Forbidden, "origine esterna");
Check(await Post([0xff]) == HttpStatusCode.UnprocessableEntity, "UTF-8 errato");
Check(await Post(new byte[Relay.Limit + 1]) == HttpStatusCode.RequestEntityTooLarge, "limite");
Check(server.Items.Revision == 0, "nessuna acquisizione indesiderata");
using (var request = new HttpRequestMessage(HttpMethod.Post, server.Path) { Content = new StringContent(sample, Encoding.UTF8, "text/plain") })
{
    request.Headers.TransferEncodingChunked = true;
    request.Headers.Add("X-GFN-Item", "1");
    using var response = await http.SendAsync(request);
    Check(response.StatusCode == HttpStatusCode.NoContent, "invio senza Content-Length");
}
Check(await Post(bytes) == HttpStatusCode.NoContent && server.Items.Peek()?.Text == sample, "ricezione");
Check(await Post(bytes) == HttpStatusCode.NoContent && server.Items.Revision == 3, "duplicato intenzionale");
Check(!(await http.GetStringAsync(server.Path)).Contains("Exalted Orb"), "nessun contenuto restituito via GET");
if (args.Length == 2)
{
    var entries = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(args[0]))!;
    var output = new Dictionary<string, string>();
    foreach (var (name, value) in entries)
    {
        Check(await Post(Encoding.UTF8.GetBytes(value.ReplaceLineEndings("\r\n"))) == HttpStatusCode.NoContent, name);
        output[name] = server.Items.Peek()!.Text;
        Check(output[name].TrimEnd('\n') == value.ReplaceLineEndings("\n").TrimEnd('\n'), "integrità " + name);
    }
    File.WriteAllText(args[1], JsonSerializer.Serialize(output));
}
IconTests.Run(Check);
BridgeTests.Run(Check);
AutomaticTests.Run(Check);
ScreenTests.Run(Check,Environment.GetEnvironmentVariable("ORB_TEST_CROP"));
await TradeTests.Run(Check);
Console.WriteLine($"{count} verifiche superate");
sealed class Clock : TimeProvider
{
    public long Tick;
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    public override long GetTimestamp() => Tick;
}
