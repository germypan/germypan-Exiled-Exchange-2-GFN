using System.Drawing.Drawing2D;

namespace Gfn;

internal sealed class FloatingBar : Form
{
    readonly Action open;
    readonly Action scan;
    readonly Action<BarPosition> moved;
    Rectangle area;
    Point? press;
    Point origin;
    bool dragging;
    string league = "", status = "", shortcut = "";
    Color dot;
    string theme = "", currencyLabel = "";
    bool currencyIcons;
    internal FloatingBar(Action open, Action<BarPosition> moved, Action? scan=null)
    {
        this.open = open;
        this.scan = scan ?? (()=>{});
        this.moved = moved;
        Text = "OrbScope";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = BridgeWindow.OverlayPinned;
        DoubleBuffered = true;
        ResizeRedraw = true;
        AutoScaleMode = AutoScaleMode.None;
        Font = new Font("Segoe UI", 9);
        Cursor = Cursors.Hand;
    }

    protected override bool ShowWithoutActivation => true;
    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
            return p;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0021) { m.Result = (IntPtr)3; return; } // MA_NOACTIVATE
        base.WndProc(ref m);
    }

    internal void UpdateBar(Preferences p, string selectedLeague, string state, Color indicator, Rectangle work, bool local=false, string? activeUnit=null)
    {
        var items = local ? Preferences.LocalLabel(p.LocalItemKey,false) : p.Hotkey;
        var currency = local ? Preferences.LocalLabel(p.LocalCurrencyKey,true) : p.CurrencyHotkey;
        var key = !p.Shortcut ? "Hotkey off" : local ? $"{items} / {(p.LocalItemKey==0 && p.LocalCurrencyKey==0 ? "S" : currency)}" : $"{items} / {p.CurrencyKey}";
        var unit = Icons.Market.Label(activeUnit ?? Icons.Market.Units[p.Unit]);
        if (theme != p.Theme || selectedLeague != league || status != state || dot != indicator || shortcut != key ||
            unit != currencyLabel || currencyIcons != p.CurrencyIcons)
        {
            currencyLabel=unit;
            currencyIcons=p.CurrencyIcons;
            theme = p.Theme; league = selectedLeague; status = state; dot = indicator; shortcut = key;
            var bindings = p.Shortcut ? $"Items: {items} · Currency: {currency}" : shortcut;
            AccessibleName = $"OrbScope · {league} · {status} · {bindings} · F6 · {unit}";
            Invalidate();
        }
        area=work;
        var scale = Math.Min(DeviceDpi / 96d * p.BarScale / 100d,
            Math.Min(work.Width / 560d, work.Height / 38d));
        var size = new Size((int)Math.Round(560 * scale), (int)Math.Round(38 * scale));
        if (press == null)
        {
            var location = p.BarLocation?.Place(work,size) ??
                new Point(work.Left+(work.Width-size.Width)/2,work.Top+Math.Min(10*DeviceDpi/96,work.Height-size.Height));
            var bounds=new Rectangle(location,size);
            if (Bounds!=bounds) Bounds=bounds;
        }
        double opacity=(p.BarOpacity ?? p.Opacity)/100d;
        if (Opacity!=opacity) Opacity=opacity;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        int h=ClientSize.Height, w=ClientSize.Width;
        if (w<1 || h<1) return;
        int S(int n)=> n*h/38;
        using var fill=new LinearGradientBrush(ClientRectangle,Skin.Button,Skin.Ink,LinearGradientMode.Horizontal);
        using var edge=new Pen(Skin.Edge);
        using var indicator=new SolidBrush(dot);
        g.FillRectangle(fill,ClientRectangle);
        g.DrawRectangle(edge,0,0,w-1,h-1);
        Skin.Emblem(g,h/2,h/2,h);
        using var brand = new Font("Georgia", h*.36f,FontStyle.Regular,GraphicsUnit.Pixel);
        using var small = new Font("Segoe UI",h*.34f,FontStyle.Regular,GraphicsUnit.Pixel);
        var flags=TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        void Write(string text, Font font, Color color, int left, int right)
        {
            if (right>left && !(text.StartsWith("F6 · ") && CurrencyArt.Draw(g,text,font,color,new Rectangle(left,0,right-left,h),true))) TextRenderer.DrawText(g,text,font,new Rectangle(left,0,right-left,h),color,flags);
        }
        int a=S(115), b=w-S(342), c=w-S(188), d=w-S(116);
        Write("OrbScope",brand,Skin.Gold,h,a-S(5));
        foreach (var x in new[]{a,b,c,d}) g.DrawLine(edge,x,S(9),x,h-S(9));
        Write(league,small,Skin.Text,a+S(11),b-S(8));
        g.FillEllipse(indicator,b+S(12),h/2-S(4),S(8),S(8));
        Write(status,small,Skin.Text,b+S(27),c-S(6));
        Write("F6 · "+currencyLabel,small,Skin.Gold,c+S(9),d-S(4));
        Write(shortcut,small,Skin.Gold,d+S(11),w-S(7));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button!=MouseButtons.Left) return;
        press = PointToScreen(e.Location);
        origin = Location;
        dragging = false;
        Capture = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (press is not { } start || e.Button!=MouseButtons.Left) return;
        var now = PointToScreen(e.Location);
        int dx=now.X-start.X, dy=now.Y-start.Y;
        if (!dragging && Math.Abs(dx)<SystemInformation.DragSize.Width/2 && Math.Abs(dy)<SystemInformation.DragSize.Height/2) return;
        dragging=true;
        Location = BarPosition.From(new Point(origin.X+dx,origin.Y+dy),area,Size).Place(area,Size);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button==MouseButtons.Right && ClientRectangle.Contains(e.Location))
        {
            scan();
            return;
        }
        if (e.Button!=MouseButtons.Left || press==null) return;
        press=null;
        Capture=false;
        if (dragging) moved(BarPosition.From(Location,area,Size));
        else if (ClientRectangle.Contains(e.Location)) open();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture) press=null;
    }
}
