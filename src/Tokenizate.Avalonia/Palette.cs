using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Tokenizate.Ui;

/// <summary>Colores de la interfaz. Único lugar donde se resuelven: tema + sobrescrituras del usuario.</summary>
public sealed record Palette(Color Background, Color Text, Color Muted, Color Accent, Color Weekly, Color Track, Color Separator,
    Color Border, Color ChipBackground, Color Warning, Color Error, Color BarWarning, Color BarCritical)
{
    private static Color C(uint argb) => Color.FromUInt32(argb);

    private static readonly Palette DarkTheme = new(C(0xFF0C121C), C(0xFFF2F4F8), C(0xFFAEB8C6), C(0xFF9CC3FF), C(0xFF7FB2FF),
        C(0xFF3C4A5E), C(0x32FFFFFF), C(0x46FFFFFF), C(0xFF05070A), C(0xFFF59632), C(0xFFFFAA96), C(0xFFF59632), C(0xFFF05046));

    private static readonly Palette LightTheme = new(C(0xFFF7F8FA), C(0xFF121826), C(0xFF465063), C(0xFF1B57B5), C(0xFF2563C9),
        C(0xFFD3D9E3), C(0x30000000), C(0x55000000), C(0xFF0B0D10), C(0xFF8A4600), C(0xFFA3211A), C(0xFFF59632), C(0xFFF05046));

    private static readonly Palette ContrastTheme = new(C(0xFF000000), C(0xFFFFFFFF), C(0xFFFFFFFF), C(0xFFFFD400), C(0xFF66CCFF),
        C(0xFF555555), C(0xFFFFFFFF), C(0xFFFFFFFF), C(0xFF000000), C(0xFFFFB000), C(0xFFFF9C9C), C(0xFFFFB000), C(0xFFFF6B60));

    public bool IsLight => Luminance(Background) > 0.5;

    /// <summary>Paleta del tema con lo que el usuario haya cambiado en <paramref name="overrides"/> (clave = nombre del color).</summary>
    public static Palette Resolve(string theme, IReadOnlyDictionary<string, string>? overrides = null)
    {
        var p = theme == AppSettings.Light ? LightTheme : theme == AppSettings.Contrast ? ContrastTheme : DarkTheme;
        Color Pick(string key, Color def) =>
            overrides is not null && overrides.TryGetValue(key, out var hex) && TryParse(hex, out var c) ? c : def;
        return new Palette(Pick(nameof(Background), p.Background), Pick(nameof(Text), p.Text), Pick(nameof(Muted), p.Muted),
            Pick(nameof(Accent), p.Accent), Pick(nameof(Weekly), p.Weekly), Pick(nameof(Track), p.Track),
            Pick(nameof(Separator), p.Separator), Pick(nameof(Border), p.Border), Pick(nameof(ChipBackground), p.ChipBackground),
            Pick(nameof(Warning), p.Warning), Pick(nameof(Error), p.Error), Pick(nameof(BarWarning), p.BarWarning),
            Pick(nameof(BarCritical), p.BarCritical));
    }

    private static bool TryParse(string? hex, out Color color)
    {
        color = default;
        if (hex is not { Length: 7 } || hex[0] != '#'
            || !uint.TryParse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb)) return false;
        color = C(0xFF000000 | rgb);
        return true;
    }

    public static Color From(System.Drawing.Color c) => Color.FromArgb(c.A, c.R, c.G, c.B);

    public static IBrush Brush(Color c) => new ImmutableSolidColorBrush(c);

    private static double Luminance(Color c)
    {
        static double Ch(byte v)
        {
            var x = v / 255.0;
            return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Ch(c.R) + 0.7152 * Ch(c.G) + 0.0722 * Ch(c.B);
    }

    public static double Ratio(Color a, Color b)
    {
        double x = Luminance(a), y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    /// <summary>
    /// Ajusta un color (semáforo, ritmo) hacia negro o blanco hasta que contraste con el fondo:
    /// 4.5 para texto, 3 para barras.
    /// </summary>
    public Color Readable(Color c, double ratio = 4.5)
    {
        var target = IsLight ? Colors.Black : Colors.White;
        var result = c;
        for (int i = 1; i <= 20 && Ratio(result, Background) < ratio; i++)
        {
            double t = i / 20.0;
            byte Mix(byte from, byte to) => (byte)Math.Round(from + (to - from) * t);
            result = Color.FromRgb(Mix(c.R, target.R), Mix(c.G, target.G), Mix(c.B, target.B));
        }
        return result;
    }
}
