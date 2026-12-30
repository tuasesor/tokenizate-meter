using Avalonia;
using Avalonia.Media;

namespace Tokenizate.Ui;

/// <summary>Dibuja números estilo reloj despertador (7 segmentos). Igual que en la versión 1.</summary>
public static class SevenSegment
{
    // Segmentos en una celda de 40×70 (a=arriba, b/c=derecha, d=abajo, e/f=izquierda, g=centro).
    private static readonly Dictionary<char, double[]> Segs = new()
    {
        ['a'] = [8, 5, 11, 2, 29, 2, 32, 5, 29, 8, 11, 8],
        ['b'] = [34, 7, 37, 10, 37, 31, 34, 34, 31, 31, 31, 10],
        ['c'] = [34, 36, 37, 39, 37, 60, 34, 63, 31, 60, 31, 39],
        ['d'] = [8, 65, 11, 62, 29, 62, 32, 65, 29, 68, 11, 68],
        ['e'] = [6, 36, 9, 39, 9, 60, 6, 63, 3, 60, 3, 39],
        ['f'] = [6, 7, 9, 10, 9, 31, 6, 34, 3, 31, 3, 10],
        ['g'] = [8, 35, 11, 32, 29, 32, 32, 35, 29, 38, 11, 38],
    };

    private static readonly Dictionary<char, string> Map = new()
    {
        ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abged", ['3'] = "abgcd", ['4'] = "fgbc",
        ['5'] = "afgcd", ['6'] = "afgedc", ['7'] = "abc", ['8'] = "abcdefg", ['9'] = "abcdfg",
        ['F'] = "aefg", ['L'] = "def", ['-'] = "g", [' '] = "",
    };

    /// <summary>Dibuja el texto (dígitos, espacios, F, L, -) dentro de bounds, con segmentos apagados tenues.</summary>
    public static void DrawText(DrawingContext g, string text, Rect bounds, Color on, double ghostAlpha = 0.10, double gapRatio = 0.12)
    {
        if (text.Length == 0) return;
        double cellH = bounds.Height;
        double cellW = cellH * 40 / 70;
        double gap = cellW * gapRatio;
        double total = text.Length * cellW + (text.Length - 1) * gap;
        double scale = total > bounds.Width ? bounds.Width / total : 1;
        cellW *= scale; cellH *= scale; gap *= scale;
        double x0 = bounds.X + (bounds.Width - (text.Length * cellW + (text.Length - 1) * gap)) / 2;
        double y0 = bounds.Y + (bounds.Height - cellH) / 2;

        var onBrush = Palette.Brush(on);
        var offBrush = Palette.Brush(Color.FromArgb((byte)(255 * ghostAlpha), on.R, on.G, on.B));
        // Inclinación de -6° como un reloj digital.
        using var _ = g.PushTransform(new Matrix(1, 0, -0.105, 1, 0.105 * (y0 + cellH / 2), 0));
        for (int i = 0; i < text.Length; i++)
        {
            var lit = Map.TryGetValue(text[i], out var s) ? s : "";
            double cx = x0 + i * (cellW + gap);
            foreach (var (key, v) in Segs)
            {
                var geo = new StreamGeometry();
                using (var c = geo.Open())
                {
                    Point P(int n) => new(cx + v[n * 2] * cellW / 40, y0 + v[n * 2 + 1] * cellH / 70);
                    c.BeginFigure(P(0), true);
                    for (int n = 1; n < v.Length / 2; n++) c.LineTo(P(n));
                    c.EndFigure(true);
                }
                g.DrawGeometry(lit.Contains(key) ? onBrush : offBrush, null, geo);
            }
        }
    }
}
