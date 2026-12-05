using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Tokenizate;

/// <summary>
/// Emoticón de "ánimo" según el % usado (0 = dormido, 100 = furioso).
/// Si el .exe trae las imágenes Fluent Emoji incrustadas (Emoji\*.png) se usan esas;
/// si no, se dibuja el carácter con la fuente Segoe UI Emoji en el color del semáforo.
/// </summary>
public static class Mood
{
    public sealed record Level(int Min, string Glyph, string File, string Meaning);

    // Escala elegida por el usuario.
    private static readonly Level[] Levels =
    [
        new(0, "\U0001F634", "sleeping_face", "Dormido: casi no lo has usado"),
        new(10, "\U0001F924", "drooling_face", "Muy relajado"),
        new(20, "\U0001F62A", "sleepy_face", "Tranquilo"),
        new(30, "\U0001F928", "face_with_raised_eyebrow", "Atento"),
        new(40, "\U0001F61F", "worried_face", "Preocupado"),
        new(50, "\U0001F623", "persevering_face", "Aguantando"),
        new(60, "\U0001F616", "confounded_face", "Agobiado"),
        new(70, "\U0001F62B", "tired_face", "Agotado"),
        new(80, "\U0001F621", "pouting_face", "Enojado: cerca del límite"),
        new(95, "\U0001F92C", "face_with_symbols_on_mouth", "Furioso: en el límite"),
    ];

    public static Level For(double percent)
    {
        var p = Math.Clamp(percent, 0, 100);
        return Levels.Last(l => p >= l.Min);
    }

    private static readonly Dictionary<string, Bitmap?> Embedded = [];

    /// <summary>Imagen del nivel en el tamaño pedido. El llamador la libera.</summary>
    public static Bitmap Render(Level level, int size, Color fallbackColor)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;

        if (LoadEmbedded(level.File) is { } img)
        {
            g.DrawImage(img, new Rectangle(0, 0, size, size));
            return bmp;
        }

        // Respaldo: el glifo de Segoe UI Emoji (GDI+ lo dibuja de un solo color).
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var font = new Font("Segoe UI Emoji", size * 0.62f, GraphicsUnit.Pixel);
        using var brush = new SolidBrush(fallbackColor);
        using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(level.Glyph, font, brush, new RectangleF(0, 0, size, size), fmt);
        return bmp;
    }

    private static Bitmap? LoadEmbedded(string file)
    {
        if (Embedded.TryGetValue(file, out var cached)) return cached;
        Bitmap? img = null;
        using (var s = typeof(Mood).Assembly.GetManifestResourceStream($"Tokenizate.Emoji.{file}.png"))
            if (s is not null) img = new Bitmap(s);
        Embedded[file] = img;
        return img;
    }
}
