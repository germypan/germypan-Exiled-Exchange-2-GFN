using SkiaSharp;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;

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
    public OcrWindow(Action<string> lookup)
    {
        this.lookup = lookup;
        Text = "OrbScope · OCR locale · nome e quantità";
        Font = new Font("Segoe UI", 10);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(610, 450);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        BackColor = Color.FromArgb(22, 32, 39);
        ForeColor = Color.FromArgb(232, 241, 238);
        void Place(Control c, int x, int y, int w, int h)
        {
            c.SetBounds(x, y, w, h);
            if (c is Button b) { b.FlatStyle = FlatStyle.Flat; b.BackColor = Color.FromArgb(42, 63, 73); }
            Controls.Add(c);
        }
        Place(file, 16, 16, 170, 38);
        Place(capture, 196, 16, 176, 38);
        Place(state, 16, 65, 576, 69);
        Place(raw, 16, 143, 578, 200);
        Place(name, 16, 361, 388, 30);
        Place(search, 417, 355, 177, 38);
        Place(new Label { Text = "Controlla il nome. Nessun testo OCR viene inviato a EE2." }, 16, 405, 572, 40);
        state.Text = "Usa un ritaglio del tooltip in inglese o posiziona il mouse sull’oggetto durante il conto alla rovescia.";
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
            var engine = OcrEngine.TryCreateFromLanguage(new Language("en-US"));
            if (engine == null)
            {
                state.Text = "OCR inglese non disponibile. Installa il riconoscimento ottico per English (US) nelle impostazioni di Windows.";
                return;
            }
            if (delayed)
            {
                WindowState = FormWindowState.Minimized;
                await Task.Delay(3000, token);
            }
            var cursor = Cursor.Position;
            var monitor = Screen.FromPoint(cursor).Bounds;
            var crop = Rectangle.Intersect(monitor, new Rectangle(cursor.X - 650, cursor.Y - 460, 1300, 920));
            using var frame = await Task.Run(() => path == null ? IconWindow.Screenshot(crop) : IconWindow.ReadFile(path), token);
            token.ThrowIfCancellationRequested();
            if (frame.Width > OcrEngine.MaxImageDimension || frame.Height > OcrEngine.MaxImageDimension)
            {
                state.Text = "Immagine troppo grande. Ritaglia il tooltip e riprova.";
                return;
            }
            using var pixels = frame.Copy(SKColorType.Bgra8888) ?? throw new InvalidDataException();
            using var bitmap = SoftwareBitmap.CreateCopyFromBuffer(pixels.Bytes.AsBuffer(), BitmapPixelFormat.Bgra8,
                pixels.Width, pixels.Height, BitmapAlphaMode.Ignore);
            var result = await engine.RecognizeAsync(bitmap);
            if (token.IsCancellationRequested) return;
            var lines = result.Lines.Select(x => x.Text).ToArray();
            raw.Text = string.Join("\r\n", lines);
            var candidate = Tooltip.Read(lines);
            name.Text = candidate.Name;
            state.Text = lines.Length == 0 ? "Testo non rilevato. Prova con un ritaglio più nitido." :
                $"Quantità letta: {candidate.Count?.ToString() ?? "—"}. Verifica il nome prima di cercare. Il prezzo è per unità.";
        }
        catch (Exception) when (!token.IsCancellationRequested) { state.Text = "Lettura non riuscita. Controlla immagine e pacchetto OCR inglese."; }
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
        life.Cancel(); life.Dispose();
        base.OnFormClosed(e);
    }
}
