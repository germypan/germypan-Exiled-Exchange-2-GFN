using System.Drawing.Drawing2D;

namespace Gfn;

internal static class Skin
{
    internal static Color Ink, Panel, Edge, Gold, Muted, Accent, Button, Highlight;
    internal static readonly Color Text = Color.FromArgb(239,231,214);
    static Skin() => Select("Obsidian");
    static Color Hex(string hex) => ColorTranslator.FromHtml("#" + hex);

    internal static void Select(string theme)
    {
        (Ink, Panel, Edge, Gold, Muted, Accent, Button, Highlight) = theme switch
        {
            "Ember" => (Hex("190F10"),Hex("281718"),Hex("875044"),Hex("FFBE85"),Hex("CDB5A7"),Hex("E38A61"),Hex("3B2421"),Hex("693428")),
            "Slate" => (Hex("10151C"),Hex("1B232D"),Hex("52657A"),Hex("C5DDF4"),Hex("B7C3D0"),Hex("8EB7D9"),Hex("273445"),Hex("354F65")),
            _ => (Hex("121213"),Hex("1D1B19"),Hex("725538"),Hex("EFCD8A"),Hex("C4B9A6"),Hex("D99254"),Hex("2B2621"),Hex("513722"))
        };
    }

    internal static void Apply(Control root)
    {
        root.ForeColor = Text;
        root.BackColor = Ink;
        foreach (Control c in root.Controls)
        {
            c.ForeColor = Text;
            c.BackColor = Ink;
            switch (c)
            {
                case Button b:
                    b.FlatStyle = FlatStyle.Flat;
                    b.UseVisualStyleBackColor = false;
                    b.FlatAppearance.BorderColor = Edge;
                    b.FlatAppearance.MouseOverBackColor = Highlight;
                    b.FlatAppearance.MouseDownBackColor = Panel;
                    b.BackColor = b.Tag is true ? Highlight : Button;
                    b.ForeColor = b.Tag is true ? Gold : Text;
                    b.Cursor = Cursors.Hand;
                    break;
                case ComboBox box:
                    box.FlatStyle = FlatStyle.Flat;
                    box.BackColor = Panel;
                    break;
                case TextBoxBase input:
                    input.BackColor = Panel;
                    input.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case ListControl or ListView or NumericUpDown:
                    c.BackColor = Panel;
                    break;
                case CheckBox check:
                    check.FlatStyle = FlatStyle.Flat;
                    check.FlatAppearance.BorderColor = Edge;
                    check.FlatAppearance.CheckedBackColor = Highlight;
                    check.ForeColor = Gold;
                    break;
                case Label l:
                    l.ForeColor = l.Tag switch { "gold" => Gold, "accent" => Accent, "muted" => Muted, _ => Text };
                    l.UseMnemonic = false;
                    break;
                default:
                    if (c.HasChildren) Apply(c);
                    break;
            }
        }
        root.Invalidate(true);
    }

    internal static void Rule(Graphics g, int x, int y, int width)
    {
        using var pen = new Pen(Edge);
        g.DrawLine(pen,x,y,x+width,y);
    }

    internal static void Banner(Graphics g, Rectangle rect, string title, string? caption = null)
    {
        if (rect.Width < 1 || rect.Height < 1) return;
        using var fill = new LinearGradientBrush(rect, Button, Ink, LinearGradientMode.Horizontal);
        g.FillRectangle(fill,rect);
        int h = rect.Height;
        Emblem(g,rect.Left+h/2,rect.Top+h/2,h);
        using var font = new Font("Georgia",h * .33f,FontStyle.Regular,GraphicsUnit.Pixel);
        var text = new Rectangle(rect.Left+h,rect.Top,rect.Width-h,caption == null ? h : h*2/3);
        TextRenderer.DrawText(g,title,font,text,Gold,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        if (caption != null)
        {
            using var sub = new Font("Segoe UI", h * .18f,FontStyle.Regular,GraphicsUnit.Pixel);
            TextRenderer.DrawText(g,caption,sub,new Rectangle(text.X,text.Bottom-2,text.Width,h/3),Muted,TextFormatFlags.NoPrefix);
        }
        Rule(g,rect.Left,rect.Bottom-1,rect.Width);
    }

    internal static void Emblem(Graphics g, int x, int y, int h)
    {
        using var border = new Pen(Edge);
        using var gold = new Pen(Gold,1.4f);
        using var metal = new SolidBrush(Gold);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float r = h * 0.32f;
        g.DrawEllipse(border,x-r,y-r,2*r,2*r);
        g.DrawEllipse(gold,x-r*.79f,y-r*.79f,1.58f*r,1.58f*r);
        g.DrawPolygon(gold,new PointF[] {new(x,y-r),new(x+r*.49f,y),new(x,y+r),new(x-r*.49f,y)});
        g.FillEllipse(metal,x-r*.14f,y-r*.14f,r*.28f,r*.28f);
    }
}
