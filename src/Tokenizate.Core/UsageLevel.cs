using System.Drawing;

namespace Tokenizate;

/// <summary>Color del semáforo, estado y texto corto según el % usado.</summary>
public static class UsageLevel
{
    /// <summary>Verde (0 %) → naranja (50 %) → rojo (100 %), de forma continua.</summary>
    public static Color ColorFor(double percent)
    {
        var p = Math.Clamp(percent, 0, 100);
        double hue = p <= 50 ? 140 - 110 * (p / 50) : 30 - 30 * ((p - 50) / 50);
        return FromHsl(hue, 0.90, 0.55);
    }

    public static string StatusFor(double percent) =>
        L.T(percent < 50 ? "status.ok" : percent < 80 ? "status.moderate" : "status.near");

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
