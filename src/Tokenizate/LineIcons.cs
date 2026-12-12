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

    /// <summary>Chip de procesador (límites por modelo).</summary>
    public static void Chip(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        var body = RectangleF.Inflate(r, -r.Width * 0.22f, -r.Height * 0.22f);
        using (var p = TrayIconRenderer.RoundRect(body, 1.5f)) g.DrawPath(pen, p);
        foreach (var f in new[] { 0.38f, 0.62f })
        {
            float x = r.X + r.Width * f, y = r.Y + r.Height * f;
            g.DrawLine(pen, x, r.Y, x, body.Y);
            g.DrawLine(pen, x, body.Bottom, x, r.Bottom);
            g.DrawLine(pen, r.X, y, body.X, y);
            g.DrawLine(pen, body.Right, y, r.Right, y);
        }
    }

    /// <summary>Chincheta: derecha y rellena si está fijada; inclinada y hueca si no.</summary>
    public static void Pin(Graphics g, RectangleF r, Color c, bool pinned, float width = 1.5f)
    {
        var state = g.Save();
        if (!pinned)
        {
            float cx = r.X + r.Width / 2, cy = r.Y + r.Height / 2;
            g.TranslateTransform(cx, cy);
            g.RotateTransform(40);
            g.TranslateTransform(-cx, -cy);
        }
        PointF P(float x, float y) => new(r.X + r.Width * x, r.Y + r.Height * y);
        using var pen = MakePen(c, width);
        using var path = new GraphicsPath();
        path.AddPolygon([P(0.32f, 0.06f), P(0.68f, 0.06f), P(0.62f, 0.42f), P(0.84f, 0.62f), P(0.16f, 0.62f), P(0.38f, 0.42f)]);
        if (pinned) using (var b = new SolidBrush(c)) g.FillPath(b, path);
        g.DrawPath(pen, path);
        g.DrawLine(pen, P(0.5f, 0.62f), P(0.5f, 0.98f));
        g.Restore(state);
    }

    /// <summary>Ventana de escritorio (Cowork).</summary>
    public static void Window(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        var body = new RectangleF(r.X, r.Y + r.Height * 0.1f, r.Width, r.Height * 0.8f);
        using (var p = TrayIconRenderer.RoundRect(body, 2)) g.DrawPath(pen, p);
        g.DrawLine(pen, body.X, body.Y + body.Height * 0.3f, body.Right, body.Y + body.Height * 0.3f);
    }

    /// <summary>Terminal &gt;_ (Claude Code).</summary>
    public static void Terminal(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        using (var p = TrayIconRenderer.RoundRect(r, 2)) g.DrawPath(pen, p);
        g.DrawLines(pen, [new PointF(r.X + r.Width * 0.22f, r.Y + r.Height * 0.32f), new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.5f),
            new PointF(r.X + r.Width * 0.22f, r.Y + r.Height * 0.68f)]);
        g.DrawLine(pen, r.X + r.Width * 0.52f, r.Y + r.Height * 0.7f, r.X + r.Width * 0.78f, r.Y + r.Height * 0.7f);
    }

    /// <summary>Burbuja de diálogo (Chats).</summary>
    public static void Bubble(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        using var p = new GraphicsPath();
        var b = new RectangleF(r.X, r.Y, r.Width, r.Height * 0.75f);
        float rad = 3;
        p.AddArc(b.X, b.Y, rad * 2, rad * 2, 180, 90);
        p.AddArc(b.Right - rad * 2, b.Y, rad * 2, rad * 2, 270, 90);
        p.AddArc(b.Right - rad * 2, b.Bottom - rad * 2, rad * 2, rad * 2, 0, 90);
        p.AddLine(b.X + b.Width * 0.45f, b.Bottom, b.X + b.Width * 0.25f, r.Bottom);
        p.AddLine(b.X + b.Width * 0.25f, r.Bottom, b.X + b.Width * 0.25f, b.Bottom);
        p.AddArc(b.X, b.Bottom - rad * 2, rad * 2, rad * 2, 90, 90);
        p.CloseFigure();
        g.DrawPath(pen, p);
    }

    /// <summary>Tres puntos (Otros).</summary>
    public static void Dots(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var b = new SolidBrush(c);
        float d = Math.Max(2.4f, width * 1.6f), y = r.Y + r.Height / 2 - d / 2;
        foreach (var f in new[] { 0.15f, 0.5f, 0.85f }) g.FillEllipse(b, r.X + r.Width * f - d / 2, y, d, d);
    }

    /// <summary>Flechas circulares de actualizar.</summary>
    public static void Refresh(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        var e = RectangleF.Inflate(r, -r.Width * 0.1f, -r.Height * 0.1f);
        g.DrawArc(pen, e, 300, 150);
        g.DrawArc(pen, e, 120, 150);
        float cx = e.X + e.Width / 2, cy = e.Y + e.Height / 2, rr = e.Width / 2;
        PointF At(double deg) => new(cx + rr * (float)Math.Cos(deg * Math.PI / 180), cy + rr * (float)Math.Sin(deg * Math.PI / 180));
        var a = At(90); var b2 = At(270);
        float h = r.Width * 0.22f;
        g.DrawLines(pen, [new PointF(a.X + h, a.Y - h * 0.2f), a, new PointF(a.X + h * 0.3f, a.Y - h)]);
        g.DrawLines(pen, [new PointF(b2.X - h, b2.Y + h * 0.2f), b2, new PointF(b2.X - h * 0.3f, b2.Y + h)]);
    }

    /// <summary>Ojo (mostrar) o ojo tachado (ocultar).</summary>
    public static void Eye(Graphics g, RectangleF r, Color c, bool crossed, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        float my = r.Y + r.Height / 2;
        using (var p = new GraphicsPath())
        {
            p.AddBezier(r.X, my, r.X + r.Width * 0.3f, r.Y + r.Height * 0.1f, r.Right - r.Width * 0.3f, r.Y + r.Height * 0.1f, r.Right, my);
            p.AddBezier(r.Right, my, r.Right - r.Width * 0.3f, r.Bottom - r.Height * 0.1f, r.X + r.Width * 0.3f, r.Bottom - r.Height * 0.1f, r.X, my);
            g.DrawPath(pen, p);
        }
        float d = r.Width * 0.3f;
        g.DrawEllipse(pen, r.X + r.Width / 2 - d / 2, my - d / 2, d, d);
        if (crossed) g.DrawLine(pen, r.X + r.Width * 0.1f, r.Y, r.Right - r.Width * 0.1f, r.Bottom);
    }

    /// <summary>Puerta con flecha de salida.</summary>
    public static void Exit(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        g.DrawLines(pen, [new PointF(r.X + r.Width * 0.55f, r.Y), new PointF(r.X, r.Y), new PointF(r.X, r.Bottom), new PointF(r.X + r.Width * 0.55f, r.Bottom)]);
        float my = r.Y + r.Height / 2;
        g.DrawLine(pen, r.X + r.Width * 0.35f, my, r.Right, my);
        g.DrawLines(pen, [new PointF(r.Right - r.Width * 0.25f, my - r.Height * 0.25f), new PointF(r.Right, my), new PointF(r.Right - r.Width * 0.25f, my + r.Height * 0.25f)]);
    }

    /// <summary>Deslizadores de ajustes.</summary>
    public static void Sliders(Graphics g, RectangleF r, Color c, float width = 1.6f)
    {
        using var pen = MakePen(c, width);
        using var bg = new SolidBrush(c);
        foreach (var (fy, fx) in new[] { (0.2f, 0.3f), (0.5f, 0.7f), (0.8f, 0.45f) })
        {
            float y = r.Y + r.Height * fy;
            g.DrawLine(pen, r.X, y, r.Right, y);
            float kx = r.X + r.Width * fx, k = r.Height * 0.26f;
            g.FillEllipse(bg, kx - k / 2, y - k / 2, k, k);
        }
    }

    /// <summary>Ícono para una fila de "En qué lo usas", según la clave de la API.</summary>
    public static Action<Graphics, RectangleF, Color, float> ForShare(string key) => key switch
    {
        "cowork" => Window,
        "claude_code" => Terminal,
        "chat" => Bubble,
        _ => Dots,
    };

    /// <summary>Dibuja un ícono en un bitmap pequeño (para los botones).</summary>
    public static Bitmap ToBitmap(Action<Graphics, RectangleF> draw, int size = 16)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);
        draw(g, new RectangleF(1.5f, 1.5f, size - 3, size - 3));
        return bmp;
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
