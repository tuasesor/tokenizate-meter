using System.Globalization;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace Tokenizate.Ui;

/// <summary>Colores de la interfaz. Único lugar donde se resuelven: tema + colores del usuario.</summary>
public sealed record Palette(Color Background, Color Text, Color Muted, Color Accent, Color Weekly, Color Track, Color Separator,
    Color Border, Color ChipBackground, Color Warning, Color Error, Color BarWarning, Color BarCritical)
{
    /// <summary>Colores que el usuario puede cambiar.</summary>
    public static readonly string[] Keys = ["Accent", "Background", "Text", "Low", "Mid", "High"];

    private static Color C(uint argb) => Color.FromUInt32(argb);

    private static readonly Palette DarkTheme = new(C(0xFF0C121C), C(0xFFF2F4F8), C(0xFFAEB8C6), C(0xFF9CC3FF), C(0xFF7FB2FF),
        C(0xFF3C4A5E), C(0x32FFFFFF), C(0x46FFFFFF), C(0xFF05070A), C(0xFFF59632), C(0xFFFFAA96), C(0xFFF59632), C(0xFFF05046));

    private static readonly Palette LightTheme = new(C(0xFFF7F8FA), C(0xFF121826), C(0xFF465063), C(0xFF1B57B5), C(0xFF2563C9),
        C(0xFFD3D9E3), C(0x30000000), C(0x55000000), C(0xFF0B0D10), C(0xFF8A4600), C(0xFFA3211A), C(0xFFF59632), C(0xFFF05046));

    private static readonly Palette ContrastTheme = new(C(0xFF000000), C(0xFFFFFFFF), C(0xFFFFFFFF), C(0xFFFFD400), C(0xFF66CCFF),
        C(0xFF555555), C(0xFFFFFFFF), C(0xFFFFFFFF), C(0xFF000000), C(0xFFFFB000), C(0xFFFF9C9C), C(0xFFFFB000), C(0xFFFF6B60));

    // Escala propia de % (null = la continua verde → naranja → rojo).
    private (Color Low, Color Mid, Color High)? _scale;

    public bool IsLight => Ratio(Background, Colors.Black) > Ratio(Background, Colors.White);

    /// <summary>El acento usado como texto o control: ajustado si no contrasta con el fondo.</summary>
    public Color AccentText => Readable(Accent);

    /// <summary>Negro o blanco, el que se lea sobre el color dado.</summary>
    public static Color On(Color c) => Ratio(c, Colors.Black) >= Ratio(c, Colors.White) ? Colors.Black : Colors.White;

    /// <summary>Paleta del tema con lo que el usuario haya cambiado en <paramref name="custom"/> (claves de <see cref="Keys"/>).</summary>
    public static Palette Resolve(string theme, IReadOnlyDictionary<string, string>? custom = null)
    {
        var p = theme == AppSettings.Light ? LightTheme : theme == AppSettings.Contrast ? ContrastTheme : DarkTheme;
        Color? Get(string key) =>
            custom is not null && custom.TryGetValue(key, out var hex) && TryParse(hex, out var c) ? c : null;

        var (bg, text) = (Get("Background"), Get("Text"));
        if (bg is not null || text is not null)
        {
            p = p with { Background = bg ?? p.Background, Text = text ?? p.Text };
            // Secundario, pistas y separadores salen del texto y el fondo elegidos.
            p = p with
            {
                Muted = p.Readable(Mix(p.Text, p.Background, 0.28)),
                Track = Mix(p.Background, p.Text, 0.22),
                Separator = Color.FromArgb(0x38, p.Text.R, p.Text.G, p.Text.B),
                Border = Color.FromArgb(0x50, p.Text.R, p.Text.G, p.Text.B),
                Warning = p.Readable(p.Warning),
                Error = p.Readable(p.Error),
            };
        }
        if (Get("Accent") is { } accent) p = p with { Accent = accent, Weekly = accent };

        var (low, mid, high) = (Get("Low"), Get("Mid"), Get("High"));
        if (low is not null || mid is not null || high is not null)
            p = p with { _scale = (low ?? Level(0), mid ?? Level(50), high ?? Level(100)) };
        return p;

        static Color Level(double percent) => From(UsageLevel.ColorFor(percent));
    }

    /// <summary>Color de la escala para un %: la propia interpola bajo (0), medio (50) y alto (100).</summary>
    public Color Scale(double percent)
    {
        if (_scale is not { } s) return From(UsageLevel.ColorFor(percent));
        var p = Math.Clamp(percent, 0, 100);
        return p <= 50 ? Mix(s.Low, s.Mid, p / 50) : Mix(s.Mid, s.High, (p - 50) / 50);
    }

    /// <summary>El color de la escala aclarado si no se ve sobre la pantallita oscura (dígitos y bandeja).</summary>
    public Color OnChip(double percent)
    {
        var c = Scale(percent);
        var result = c;
        for (int i = 1; i <= 10 && Ratio(result, ChipBackground) < 3; i++) result = Mix(c, Colors.White, i / 10.0);
        return result;
    }

    public static Color Mix(Color a, Color b, double t)
    {
        byte M(byte from, byte to) => (byte)Math.Round(from + (to - from) * t);
        return Color.FromRgb(M(a.R, b.R), M(a.G, b.G), M(a.B, b.B));
    }

    public static bool TryParse(string? hex, out Color color)
    {
        color = default;
        if (hex is not { Length: 7 } || hex[0] != '#' || !hex.Skip(1).All(char.IsAsciiHexDigit)) return false;
        color = C(0xFF000000 | uint.Parse(hex.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
        return true;
    }

    public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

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
    /// Ajusta un color (semáforo, ritmo, acento) hacia negro o blanco hasta que contraste con el fondo:
    /// 4.5 para texto, 3 para barras.
    /// </summary>
    public Color Readable(Color c, double ratio = 4.5)
    {
        var target = On(Background);
        var result = c;
        for (int i = 1; i <= 20 && Ratio(result, Background) < ratio; i++) result = Mix(c, target, i / 20.0);
        return result;
    }
}
