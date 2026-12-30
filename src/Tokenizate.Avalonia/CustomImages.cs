using System.Text.RegularExpressions;
using Avalonia.Media.Imaging;
using SkiaSharp;

namespace Tokenizate.Ui;

/// <summary>Error con mensaje para el usuario (clave de Strings).</summary>
public sealed class PersonalizationException(string key) : Exception(L.T(key))
{
    public string Key { get; } = key;
}

/// <summary>
/// Imágenes del usuario en custom/. Siempre se decodifican, se reducen y se vuelven a guardar como PNG propio
/// con nombre generado; el nombre y la ruta originales no se conservan.
/// </summary>
public static partial class CustomImages
{
    public const long MaxBytes = 15 * 1024 * 1024;
    public const int MaxDimension = 8000;
    public const int BackgroundSide = 2560;
    public const int LevelSide = 256;
    private const long MaxPng = 10 * 1024 * 1024; // para que un tema exportado quepa en sus límites

    [GeneratedRegex(@"^img-[0-9a-f]{32}\.png\z")]
    private static partial Regex OurName();

    public static bool IsOurName(string? name) => name is not null && OurName().IsMatch(name);

    /// <summary>Lee contando los bytes reales: nunca confía en el tamaño declarado.</summary>
    public static byte[] ReadLimited(Stream input, long max, string error = "err.image.big")
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int n;
        while ((n = input.Read(chunk, 0, chunk.Length)) > 0)
        {
            if (buffer.Length + n > max) throw new PersonalizationException(error);
            buffer.Write(chunk, 0, n);
        }
        return buffer.ToArray();
    }

    /// <summary>Valida (PNG o JPG, dimensiones antes de decodificar) y devuelve un PNG propio de lado mayor ≤ maxSide.</summary>
    public static byte[] Prepare(byte[] data, int maxSide)
    {
        if (data.Length > MaxBytes) throw new PersonalizationException("err.image.big");
        using var input = SKData.CreateCopy(data);
        using var codec = SKCodec.Create(input) ?? throw new PersonalizationException("err.image");
        if (codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg))
            throw new PersonalizationException("err.image");
        int w = codec.Info.Width, h = codec.Info.Height;
        if (w < 1 || h < 1) throw new PersonalizationException("err.image");
        if (w > MaxDimension || h > MaxDimension) throw new PersonalizationException("err.image.dim");

        var info = new SKImageInfo(w, h, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap();
        if (!bitmap.TryAllocPixels(info) || codec.GetPixels(info, bitmap.GetPixels()) != SKCodecResult.Success)
            throw new PersonalizationException("err.image"); // incompleta o dañada
        using var source = SKImage.FromBitmap(bitmap);

        for (double side = maxSide; ; side *= 0.8)
        {
            var png = Encode(source, codec.EncodedOrigin, Math.Min(1, side / Math.Max(w, h)));
            if (png.Length <= MaxPng) return png;
        }
    }

    // Reduce y endereza según la orientación que traiga la foto.
    private static byte[] Encode(SKImage source, SKEncodedOrigin origin, double scale)
    {
        int w = Math.Max(1, (int)Math.Round(source.Width * scale)), h = Math.Max(1, (int)Math.Round(source.Height * scale));
        bool turned = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        using var surface = SKSurface.Create(new SKImageInfo(turned ? h : w, turned ? w : h, SKColorType.Rgba8888, SKAlphaType.Premul))
            ?? throw new PersonalizationException("err.image");
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        canvas.SetMatrix(origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => SKMatrix.Identity,
        });
        canvas.DrawImage(source, new SKRect(0, 0, w, h), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    public static string Store(string folder, byte[] png)
    {
        Directory.CreateDirectory(folder);
        var name = $"img-{Guid.NewGuid():N}.png";
        File.WriteAllBytes(Path.Combine(folder, name), png);
        return name;
    }

    /// <summary>Borra solo los archivos indicados, dentro de la carpeta y con nuestro patrón de nombre.</summary>
    public static void Delete(string folder, IEnumerable<string> names)
    {
        foreach (var name in names.Where(IsOurName).ToList())
        {
            var path = Path.Combine(folder, name);
            try { File.Delete(path); } catch (Exception) { /* queda huérfano */ }
            Cache.Remove(path);
        }
    }

    private static readonly Dictionary<string, Bitmap?> Cache = [];

    /// <summary>La imagen lista para dibujar, o null si falta o está dañada.</summary>
    public static Bitmap? Load(string? folder, string? name)
    {
        if (folder is null || !IsOurName(name)) return null;
        var path = Path.Combine(folder, name!);
        if (Cache.TryGetValue(path, out var cached)) return cached;
        Bitmap? image = null;
        try
        {
            using var file = File.OpenRead(path);
            var data = ReadLimited(file, MaxBytes);
            using var input = SKData.CreateCopy(data);
            using var codec = SKCodec.Create(input);
            if (codec is not null && codec.Info.Width is > 0 and <= MaxDimension && codec.Info.Height is > 0 and <= MaxDimension)
                image = new Bitmap(new MemoryStream(data));
        }
        catch (Exception) { /* falta o está dañada: se ve el fondo o el emoji normal */ }
        return Cache[path] = image;
    }
}
