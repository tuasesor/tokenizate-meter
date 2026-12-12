using System.Drawing.Drawing2D;

namespace Tokenizate;

/// <summary>Dibuja números estilo reloj despertador (7 segmentos) y calcula el color del semáforo.</summary>
public static class SevenSegment
{
    // Segmentos en una celda de 40×70 (a=arriba, b/c=derecha, d=abajo, e/f=izquierda, g=centro).
    private static readonly Dictionary<char, PointF[]> Segs = new()
    {
        ['a'] = P(8, 5, 11, 2, 29, 2, 32, 5, 29, 8, 11, 8),
        ['b'] = P(34, 7, 37, 10, 37, 31, 34, 34, 31, 31, 31, 10),
        ['c'] = P(34, 36, 37, 39, 37, 60, 34, 63, 31, 60, 31, 39),
        ['d'] = P(8, 65, 11, 62, 29, 62, 32, 65, 29, 68, 11, 68),
        ['e'] = P(6, 36, 9, 39, 9, 60, 6, 63, 3, 60, 3, 39),
        ['f'] = P(6, 7, 9, 10, 9, 31, 6, 34, 3, 31, 3, 10),
        ['g'] = P(8, 35, 11, 32, 29, 32, 32, 35, 29, 38, 11, 38),
    };

    private static readonly Dictionary<char, string> Map = new()
    {
        ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abged", ['3'] = "abgcd", ['4'] = "fgbc",
        ['5'] = "afgcd", ['6'] = "afgedc", ['7'] = "abc", ['8'] = "abcdefg", ['9'] = "abcdfg",
        ['F'] = "aefg", ['L'] = "def", ['-'] = "g", [' '] = "",
    };

    private static PointF[] P(params float[] v)
    {
        var pts = new PointF[v.Length / 2];
        for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(v[i * 2], v[i * 2 + 1]);
        return pts;
    }

    /// <summary>Verde (0 %) → naranja (50 %) → rojo (100 %), de forma continua.</summary>
    public static Color ColorFor(double percent)
    {
        var p = Math.Clamp(percent, 0, 100);
        double hue = p <= 50 ? 140 - 110 * (p / 50) : 30 - 30 * ((p - 50) / 50);
        return FromHsl(hue, 0.90, 0.55);
    }

    public static string StatusFor(double percent) =>
        L.T(percent < 50 ? "status.ok" : percent < 80 ? "status.moderate" : "status.near");

    /// <summary>Dibuja el texto (dígitos, espacios, F, L, -) dentro de bounds, con segmentos apagados tenues.</summary>
    public static void DrawText(Graphics g, string text, RectangleF bounds, Color on, float ghostAlpha = 0.10f, float gapRatio = 0.12f, bool skew = true)
    {
        if (text.Length == 0) return;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float cellH = bounds.Height;
        float cellW = cellH * 40f / 70f;
        float gap = cellW * gapRatio;
        float total = text.Length * cellW + (text.Length - 1) * gap;
        float scale = total > bounds.Width ? bounds.Width / total : 1f;
        cellW *= scale; cellH *= scale; gap *= scale;
        float x0 = bounds.X + (bounds.Width - (text.Length * cellW + (text.Length - 1) * gap)) / 2f;
        float y0 = bounds.Y + (bounds.Height - cellH) / 2f;

        using var onBrush = new SolidBrush(on);
        using var offBrush = new SolidBrush(Color.FromArgb((int)(255 * ghostAlpha), on));
        var state = g.Save();
        if (skew)
        {
            // Inclinación de -6° como un reloj digital.
            using var m = new Matrix(1, 0, -0.105f, 1, 0.105f * (y0 + cellH / 2f), 0);
            g.MultiplyTransform(m);
        }
        for (int i = 0; i < text.Length; i++)
        {
            var lit = Map.TryGetValue(text[i], out var s) ? s : "";
            float cx = x0 + i * (cellW + gap);
            foreach (var (key, pts) in Segs)
            {
                var scaled = pts.Select(p => new PointF(cx + p.X * cellW / 40f, y0 + p.Y * cellH / 70f)).ToArray();
                g.FillPolygon(lit.Contains(key) ? onBrush : offBrush, scaled);
            }
        }
        g.Restore(state);
    }

    /// <summary>Texto para el ícono de la bandeja: 2 dígitos (0–99) o "FL" al llegar a 100.</summary>
    public static string TrayText(double percent)
    {
        var v = (int)Math.Round(Math.Clamp(percent, 0, 100));
        return v >= 100 ? "FL" : v.ToString().PadLeft(2, ' ');
    }

    private static Color FromHsl(double h, double s, double l)
    {
        double c = (1 - Math.Abs(2 * l - 1)) * s;
        double x = c * (1 - Math.Abs(h / 60 % 2 - 1));
        double m = l - c / 2;
        (double r, double g, double b) = h switch
        {
            < 60 => (c, x, 0d),
            < 120 => (x, c, 0d),
            < 180 => (0d, c, x),
            < 240 => (0d, x, c),
            < 300 => (x, 0d, c),
            _ => (c, 0d, x),
        };
        return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
    }
}
