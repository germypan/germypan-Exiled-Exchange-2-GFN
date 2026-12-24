using System.Drawing;

namespace Gfn;

// Store a fraction of the available space, not a second monitor's coordinates.
public readonly record struct BarPosition(int X, int Y)
{
    public bool Valid => X is >=0 and <=1000 && Y is >=0 and <=1000;
    public Point Place(Rectangle area, Size size)
    {
        int dx = Math.Max(0,area.Width-size.Width), dy = Math.Max(0,area.Height-size.Height);
        return new(area.Left + (int)Math.Round(dx*X/1000d),area.Top + (int)Math.Round(dy*Y/1000d));
    }
    public static Rectangle Avoid(Rectangle panel, Rectangle area, Rectangle bar)
    {
        if (!panel.IntersectsWith(bar)) return panel;
        int freeBelow = area.Bottom - bar.Bottom - 12;
        int freeAbove = bar.Top - area.Top - 12;
        if (freeBelow >= panel.Height || (freeBelow >= freeAbove && freeBelow >= 360))
        {
            panel.Y = bar.Bottom + 6;
            panel.Height = Math.Min(panel.Height,freeBelow);
        }
        else if (freeAbove >= 360 || freeAbove >= panel.Height)
        {
            panel.Height = Math.Min(panel.Height,freeAbove);
            panel.Y = bar.Top - 6 - panel.Height;
        }
        return panel;
    }

    public static BarPosition From(Point point, Rectangle area, Size size)
    {
        static int Fraction(int v, int length) =>
            length<=0 ? 0 : (int)Math.Round(Math.Clamp(v,0,length)*1000d/length);
        return new(Fraction(point.X-area.Left,area.Width-size.Width),Fraction(point.Y-area.Top,area.Height-size.Height));
    }
}
