using Gfn.Icons;

namespace Gfn;
sealed class OcrWindow : Form
{
    readonly Button file = new() { Text = "Apri immagine" };
    readonly Button capture = new() { Text = "Cattura tra 3 s" };
    readonly Button search = new() { Text = "Conferma nome", Enabled = false };
    readonly TextBox name = new() { MaxLength = 120, PlaceholderText = "Nome esatto in inglese" };
    readonly TextBox raw = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
    readonly Label state = new();
    readonly CancellationTokenSource life = new();
    readonly Action<string> lookup;
    readonly Engine engine = new();
    readonly Func<Rectangle,CancellationToken,Task<SkiaSharp.SKBitmap>> captureScreen;
    internal OcrWindow(Action<string> lookup, Func<Rectangle,CancellationToken,Task<SkiaSharp.SKBitmap>> captureScreen)
    {
        this.lookup = lookup;
        this.captureScreen = captureScreen;
        Text = "OrbScope · OCR locale · nome e quantità";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(610, 450);
        StartPosition = FormStartPosition.CenterParent;
        Load+=(_,_)=>LocalData.Remember(this,"OcrWindow");
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        void Place(Control c, int x, int y, int w, int h)
        {
            c.SetBounds(x, y, w, h);
            Controls.Add(c);
        }
        Place(file, 16, 16, 170, 38);
        Place(capture, 196, 16, 176, 38);
        Place(state, 16, 65, 576, 69);
        Place(raw, 16, 143, 578, 200);
        Place(name, 16, 361, 388, 30);
        Place(search, 417, 355, 177, 38);
        Place(new Label { Text = "Controlla il nome. L’immagine rimane sul PC." }, 16, 405, 572, 40);
        state.Text = "Usa un ritaglio in inglese o posiziona il mouse sull’oggetto sul monitor principale durante il conto alla rovescia.";
        search.Tag = true;
        Skin.Apply(this);
        file.Click += async (_, _) =>
        {
            using var picker = new OpenFileDialog { Filter = "Immagini|*.png;*.jpg;*.jpeg;*.webp" };
            if (picker.ShowDialog(this) == DialogResult.OK) await Read(picker.FileName);
        };
        capture.Click += async (_, _) => await Read(null);
        name.TextChanged += (_, _) => search.Enabled = !string.IsNullOrWhiteSpace(name.Text);
        search.Click += (_, _) => { this.lookup(name.Text.Trim()); Close(); };
    }

    async Task Read(string? path)
    {
        var token = life.Token;
        file.Enabled = capture.Enabled = false;
        raw.Clear(); name.Clear();
        bool delayed = path == null;
        try
        {
            state.Text = "Lettura locale in corso…";
            if (delayed)
            {
                WindowState = FormWindowState.Minimized;
                await Task.Delay(3000, token);
            }
            var bounds = IconWindow.PrimaryBounds;
            var cursor = Cursor.Position;
            using var frame = path == null ? await captureScreen(bounds,token) : await Task.Run(()=>IconWindow.ReadFile(path),token);
            string[] lines = [];
            string? recognizedName = null;
            if (delayed)
            {
                var query = await engine.ReadPrimary(frame,cursor.X-bounds.X,cursor.Y-bounds.Y,"",token);
                if (query.ScreenText != null && Item.Parse(query.ScreenText) is { } item)
                {
                    recognizedName = item.Name;
                    lines = item.Text.Split('\n').Skip(2).Where(x=>x.Length>0 && x!="--------").ToArray();
                }
            }
            if (lines.Length==0)
            {
                var crops = await Task.Run(() => delayed ?
                    ScreenReader.Primary(frame,cursor.X-bounds.X,cursor.Y-bounds.Y,token) : ScreenReader.TooltipImage(frame,token),token);
                lines = await engine.ReadText(crops,token);
            }
            if (token.IsCancellationRequested) return;
            raw.Text = string.Join("\r\n", lines);
            var candidate = Tooltip.Read(lines);
            name.Text = recognizedName ?? candidate.Name;
            state.Text = lines.Length == 0 ? "Testo non rilevato. Prova con un ritaglio più nitido." :
                $"Quantità letta: {candidate.Count?.ToString() ?? "—"}. Verifica il nome prima di cercare. Il prezzo è per unità.";
        }
        catch (Exception) when (!token.IsCancellationRequested) { state.Text = "Lettura non riuscita. Controlla il ritaglio o riprova in finestra senza bordi."; }
        catch (OperationCanceledException) { }
        finally
        {
            if (!token.IsCancellationRequested)
            {
                if (delayed) WindowState = FormWindowState.Normal;
                file.Enabled = capture.Enabled = true;
            }
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        life.Cancel(); life.Dispose(); engine.Dispose();
        base.OnFormClosed(e);
    }
}
