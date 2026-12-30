using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Tokenizate.Ui;

public enum IconKind
{
    Gauge, Clock, Calendar, Chip, PinOn, PinOff, Window, Terminal, Bubble, Dots, Refresh, Eye, EyeOff, Exit, Sliders, Code,
    Gear, Expand, Compact, Theme, Drop, Layers, Globe, Up, Down, Check, Warning, Ruler, Image, Plus, Close, Export, Import, Bell, Power,
}

/// <summary>Íconos de línea (port de LineIcons de la versión 1 a geometría Avalonia).</summary>
public sealed class LineIcon : Control
{
    private readonly IconKind _icon;
    private readonly Color _color;
    private readonly double _stroke;

    public LineIcon(IconKind icon, Color color, double size = 14, double stroke = 1.5)
    {
        _icon = icon;
        _color = color;
        _stroke = stroke;
        Width = Height = size;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
    }

    public override void Render(DrawingContext g) =>
        Draw(g, _icon, new Rect(Bounds.Size).Deflate(_stroke / 2), _color, _stroke);

    /// <summary>Ícono como bitmap (para el menú de la bandeja).</summary>
    public static Bitmap ToBitmap(IconKind icon, Color color)
    {
        // El menú de la bandeja en Windows dibuja el bitmap por sus píxeles: se genera grande y el estilo de la app
        // lo lleva a 16x16 (nítido al 100, 150 y 200 %). El menú nativo de macOS y Linux respeta los 192 dpi.
        bool windows = OperatingSystem.IsWindows();
        var bmp = new RenderTargetBitmap(new PixelSize(windows ? 64 : 32, windows ? 64 : 32), new Vector(windows ? 96 : 192, windows ? 96 : 192));
        using (var g = bmp.CreateDrawingContext())
            Draw(g, icon, windows ? new Rect(4, 4, 56, 56) : new Rect(1, 1, 14, 14), color, windows ? 6 : 1.5);
        return bmp;
    }

    /// <summary>Ícono para una fila de "En qué lo usas", según la clave de la API.</summary>
    public static IconKind ForShare(string key) => key switch
    {
        "cowork" => IconKind.Window,
        "claude_code" => IconKind.Terminal,
        "chat" => IconKind.Bubble,
        _ => IconKind.Dots,
    };

    public static void Draw(DrawingContext g, IconKind icon, Rect r, Color color, double width)
    {
        var brush = Palette.Brush(color);
        var pen = new Pen(brush, width, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        Point P(double x, double y) => new(r.X + r.Width * x, r.Y + r.Height * y);
        void Line(double x1, double y1, double x2, double y2) => g.DrawLine(pen, P(x1, y1), P(x2, y2));
        void Path(Action<StreamGeometryContext> build, IBrush? fill = null)
        {
            var geo = new StreamGeometry();
            using (var c = geo.Open()) build(c);
            g.DrawGeometry(fill, pen, geo);
        }
        void Poly(bool close, IBrush? fill, params double[] v) => Path(c =>
        {
            c.BeginFigure(P(v[0], v[1]), fill is not null);
            for (int i = 2; i < v.Length; i += 2) c.LineTo(P(v[i], v[i + 1]));
            c.EndFigure(close);
        }, fill);
        void Box(double x, double y, double w, double h, double radius) =>
            g.DrawRectangle(null, pen, new Rect(P(x, y), new Size(r.Width * w, r.Height * h)), radius, radius);
        void Circle(double x, double y, double radius, IBrush? fill = null) =>
            g.DrawEllipse(fill, pen, P(x, y), r.Width * radius, r.Height * radius);
        void Arc(double cx, double cy, double rx, double ry, double from, double sweep)
        {
            Point At(double deg) => P(cx + rx * Math.Cos(deg * Math.PI / 180), cy + ry * Math.Sin(deg * Math.PI / 180));
            Path(c =>
            {
                c.BeginFigure(At(from), false);
                c.ArcTo(At(from + sweep), new Size(r.Width * rx, r.Height * ry), 0, sweep > 180, SweepDirection.Clockwise);
                c.EndFigure(false);
            });
        }

        switch (icon)
        {
            case IconKind.Gauge:
                Arc(0.5, 0.65, 0.5, 0.5, 180, 180);
                Line(0.5, 0.65, 0.78, 0.32);
                break;
            case IconKind.Clock:
                Circle(0.5, 0.5, 0.5);
                Line(0.5, 0.5, 0.5, 0.25);
                Line(0.5, 0.5, 0.72, 0.5);
                break;
            case IconKind.Calendar:
                Box(0, 0.15, 1, 0.85, 2);
                Line(0, 0.42, 1, 0.42);
                Line(0.3, 0, 0.3, 0.28);
                Line(0.7, 0, 0.7, 0.28);
                break;
            case IconKind.Chip:
                Box(0.22, 0.22, 0.56, 0.56, 1.5);
                foreach (var f in new[] { 0.38, 0.62 })
                {
                    Line(f, 0, f, 0.22); Line(f, 0.78, f, 1);
                    Line(0, f, 0.22, f); Line(0.78, f, 1, f);
                }
                break;
            case IconKind.PinOn:
            case IconKind.PinOff:
                // Chincheta: derecha y rellena si está fijada; inclinada y hueca si no.
                var center = r.Center;
                using (g.PushTransform(icon == IconKind.PinOn ? Matrix.Identity
                    : Matrix.CreateTranslation(-center.X, -center.Y) * Matrix.CreateRotation(40 * Math.PI / 180)
                      * Matrix.CreateTranslation(center.X, center.Y)))
                {
                    Poly(true, icon == IconKind.PinOn ? brush : null, 0.32, 0.06, 0.68, 0.06, 0.62, 0.42, 0.84, 0.62, 0.16, 0.62, 0.38, 0.42);
                    Line(0.5, 0.62, 0.5, 0.98);
                }
                break;
            case IconKind.Window:
                Box(0, 0.1, 1, 0.8, 2);
                Line(0, 0.34, 1, 0.34);
                break;
            case IconKind.Terminal:
                Box(0, 0.08, 1, 0.84, 2);
                Poly(false, null, 0.22, 0.32, 0.42, 0.5, 0.22, 0.68);
                Line(0.52, 0.7, 0.78, 0.7);
                break;
            case IconKind.Bubble:
                Poly(true, null, 0.12, 0, 0.88, 0, 1, 0.12, 1, 0.63, 0.88, 0.75, 0.45, 0.75, 0.25, 1, 0.25, 0.75, 0.12, 0.75, 0, 0.63, 0, 0.12);
                break;
            case IconKind.Dots:
                foreach (var f in new[] { 0.15, 0.5, 0.85 }) g.DrawEllipse(brush, null, P(f, 0.5), width * 0.8, width * 0.8);
                break;
            case IconKind.Refresh:
                Arc(0.5, 0.5, 0.4, 0.4, 300, 150);
                Arc(0.5, 0.5, 0.4, 0.4, 120, 150);
                Poly(false, null, 0.72, 0.86, 0.5, 0.9, 0.57, 0.68);
                Poly(false, null, 0.28, 0.14, 0.5, 0.1, 0.43, 0.32);
                break;
            case IconKind.Eye:
            case IconKind.EyeOff:
                Path(c =>
                {
                    c.BeginFigure(P(0, 0.5), false);
                    c.CubicBezierTo(P(0.3, 0.1), P(0.7, 0.1), P(1, 0.5));
                    c.CubicBezierTo(P(0.7, 0.9), P(0.3, 0.9), P(0, 0.5));
                    c.EndFigure(true);
                });
                Circle(0.5, 0.5, 0.15);
                if (icon == IconKind.EyeOff) Line(0.1, 0, 0.9, 1);
                break;
            case IconKind.Exit:
                Poly(false, null, 0.55, 0, 0, 0, 0, 1, 0.55, 1);
                Line(0.35, 0.5, 1, 0.5);
                Poly(false, null, 0.75, 0.25, 1, 0.5, 0.75, 0.75);
                break;
            case IconKind.Sliders:
                foreach (var (fy, fx) in new[] { (0.2, 0.3), (0.5, 0.7), (0.8, 0.45) })
                {
                    Line(0, fy, 1, fy);
                    g.DrawEllipse(brush, null, P(fx, fy), r.Height * 0.13, r.Height * 0.13);
                }
                break;
            case IconKind.Code:
                Poly(false, null, 0.3, 0.2, 0, 0.5, 0.3, 0.8);
                Poly(false, null, 0.7, 0.2, 1, 0.5, 0.7, 0.8);
                Line(0.58, 0.1, 0.42, 0.9);
                break;
            case IconKind.Gear:
                Circle(0.5, 0.5, 0.3);
                Circle(0.5, 0.5, 0.09);
                for (int i = 0; i < 8; i++)
                {
                    double a = i * Math.PI / 4, cos = Math.Cos(a), sin = Math.Sin(a);
                    Line(0.5 + 0.33 * cos, 0.5 + 0.33 * sin, 0.5 + 0.49 * cos, 0.5 + 0.49 * sin);
                }
                break;
            case IconKind.Expand:
                Poly(false, null, 0.6, 0.08, 0.92, 0.08, 0.92, 0.4);
                Line(0.92, 0.08, 0.58, 0.42);
                Poly(false, null, 0.4, 0.92, 0.08, 0.92, 0.08, 0.6);
                Line(0.08, 0.92, 0.42, 0.58);
                break;
            case IconKind.Compact:
                Poly(false, null, 0.9, 0.42, 0.58, 0.42, 0.58, 0.1);
                Line(0.58, 0.42, 0.94, 0.06);
                Poly(false, null, 0.1, 0.58, 0.42, 0.58, 0.42, 0.9);
                Line(0.42, 0.58, 0.06, 0.94);
                break;
            case IconKind.Theme:
                Circle(0.5, 0.5, 0.48);
                Path(c =>
                {
                    c.BeginFigure(P(0.5, 0.02), true);
                    c.ArcTo(P(0.5, 0.98), new Size(r.Width * 0.48, r.Height * 0.48), 0, false, SweepDirection.Clockwise);
                    c.EndFigure(true);
                }, brush);
                break;
            case IconKind.Drop:
                Path(c =>
                {
                    c.BeginFigure(P(0.5, 0.02), false);
                    c.CubicBezierTo(P(0.7, 0.32), P(0.85, 0.45), P(0.85, 0.63));
                    c.ArcTo(P(0.15, 0.63), new Size(r.Width * 0.35, r.Height * 0.35), 0, false, SweepDirection.Clockwise);
                    c.CubicBezierTo(P(0.15, 0.45), P(0.3, 0.32), P(0.5, 0.02));
                    c.EndFigure(true);
                });
                break;
            case IconKind.Layers:
                Poly(true, null, 0.5, 0.05, 1, 0.3, 0.5, 0.55, 0, 0.3);
                Poly(false, null, 0, 0.55, 0.5, 0.8, 1, 0.55);
                Poly(false, null, 0, 0.75, 0.5, 1, 1, 0.75);
                break;
            case IconKind.Globe:
                Circle(0.5, 0.5, 0.48);
                g.DrawEllipse(null, pen, r.Center, r.Width * 0.2, r.Height * 0.48);
                Line(0.02, 0.5, 0.98, 0.5);
                break;
            case IconKind.Up:
                Poly(false, null, 0.15, 0.65, 0.5, 0.3, 0.85, 0.65);
                break;
            case IconKind.Down:
                Poly(false, null, 0.15, 0.35, 0.5, 0.7, 0.85, 0.35);
                break;
            case IconKind.Check:
                Poly(false, null, 0.1, 0.55, 0.38, 0.82, 0.92, 0.2);
                break;
            case IconKind.Warning:
                Poly(true, null, 0.5, 0.05, 1, 0.92, 0, 0.92);
                Line(0.5, 0.38, 0.5, 0.62);
                Line(0.5, 0.77, 0.5, 0.78);
                break;
            case IconKind.Image:
                Box(0, 0.1, 1, 0.8, 2);
                Circle(0.3, 0.35, 0.09);
                Poly(false, null, 0.08, 0.82, 0.42, 0.55, 0.6, 0.7, 0.74, 0.55, 0.94, 0.75);
                break;
            case IconKind.Plus:
                Line(0.5, 0.12, 0.5, 0.88);
                Line(0.12, 0.5, 0.88, 0.5);
                break;
            case IconKind.Close:
                Line(0.2, 0.2, 0.8, 0.8);
                Line(0.8, 0.2, 0.2, 0.8);
                break;
            case IconKind.Export:
            case IconKind.Import:
                Poly(false, null, 0.05, 0.62, 0.05, 0.98, 0.95, 0.98, 0.95, 0.62);
                Line(0.5, 0.02, 0.5, 0.68);
                if (icon == IconKind.Export) Poly(false, null, 0.27, 0.26, 0.5, 0.02, 0.73, 0.26);
                else Poly(false, null, 0.27, 0.44, 0.5, 0.68, 0.73, 0.44);
                break;
            case IconKind.Bell:
                Path(c =>
                {
                    c.BeginFigure(P(0.05, 0.78), false);
                    c.CubicBezierTo(P(0.28, 0.6), P(0.1, 0.06), P(0.5, 0.06));
                    c.CubicBezierTo(P(0.9, 0.06), P(0.72, 0.6), P(0.95, 0.78));
                    c.EndFigure(true);
                });
                Line(0.4, 0.98, 0.6, 0.98);
                break;
            case IconKind.Power:
                Arc(0.5, 0.55, 0.43, 0.43, -55, 290);
                Line(0.5, 0.02, 0.5, 0.48);
                break;
            case IconKind.Ruler:
                Box(0, 0.28, 1, 0.44, 1.5);
                foreach (var f in new[] { 0.25, 0.5, 0.75 }) Line(f, 0.28, f, 0.48);
                break;
        }
    }
}
