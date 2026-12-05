using System.Drawing.Drawing2D;

namespace Tokenizate;

/// <summary>Íconos de línea dibujados con GDI+ (medidor, reloj, calendario, código).</summary>
public static class LineIcons
{
    private static Pen MakePen(Color c, float w) => new(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };

    /// <summary>Medidor: semicírculo con aguja (el mismo del popup).</summary>
    public static void Gauge(Graphics g, RectangleF r, Color c, float width = 2f)
    {
        using var pen = MakePen(c, width);
        g.DrawArc(pen, r.X, r.Y + r.Height * 0.15f, r.Width, r.Height, 180, 180);
        g.DrawLine(pen, r.X + r.Width / 2, r.Y + r.Height * 0.65f, r.X + r.Width * 0.78f, r.Y + r.Height * 0.32f);
    }

    public static void Clock(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        g.DrawEllipse(pen, r);
        float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
        g.DrawLine(pen, cx, cy, cx, r.Y + r.Height * 0.25f);
        g.DrawLine(pen, cx, cy, r.X + r.Width * 0.72f, cy);
    }

    public static void Calendar(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        var body = new RectangleF(r.X, r.Y + r.Height * 0.15f, r.Width, r.Height * 0.85f);
        using (var p = TrayIconRenderer.RoundRect(body, 2)) g.DrawPath(pen, p);
        g.DrawLine(pen, body.X, body.Y + body.Height * 0.32f, body.Right, body.Y + body.Height * 0.32f);
        g.DrawLine(pen, r.X + r.Width * 0.3f, r.Y, r.X + r.Width * 0.3f, r.Y + r.Height * 0.28f);
        g.DrawLine(pen, r.X + r.Width * 0.7f, r.Y, r.X + r.Width * 0.7f, r.Y + r.Height * 0.28f);
    }

    /// <summary>Símbolo &lt;/&gt;.</summary>
    public static void Code(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        float my = r.Y + r.Height / 2;
        g.DrawLines(pen, [new PointF(r.X + r.Width * 0.3f, r.Y + r.Height * 0.2f), new PointF(r.X, my), new PointF(r.X + r.Width * 0.3f, r.Bottom - r.Height * 0.2f)]);
        g.DrawLines(pen, [new PointF(r.Right - r.Width * 0.3f, r.Y + r.Height * 0.2f), new PointF(r.Right, my), new PointF(r.Right - r.Width * 0.3f, r.Bottom - r.Height * 0.2f)]);
        g.DrawLine(pen, r.X + r.Width * 0.58f, r.Y + r.Height * 0.1f, r.X + r.Width * 0.42f, r.Bottom - r.Height * 0.1f);
    }
}
