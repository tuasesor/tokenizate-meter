using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Tokenizate.Ui;

/// <summary>Ícono de la bandeja: fondo oscuro con 2 dígitos de 7 segmentos, o la imagen del tramo actual.</summary>
internal static class TrayImage
{
    /// <summary>Ícono de la app, para las ventanas.</summary>
    public static WindowIcon App()
    {
        using var s = typeof(TrayImage).Assembly.GetManifestResourceStream("Tokenizate.ico")!;
        return new WindowIcon(s);
    }

    public static WindowIcon Render(double? percent, Palette? palette = null, Bitmap? image = null)
    {
        if (image is not null)
        {
            // Cuadrada de 64 px, sin deformar.
            using var big = new RenderTargetBitmap(new PixelSize(64, 64));
            using (var g = big.CreateDrawingContext())
            {
                var k = Math.Min(64.0 / image.PixelSize.Width, 64.0 / image.PixelSize.Height);
                var target = new Rect(0, 0, 64, 64).CenterRect(new Rect(0, 0, image.PixelSize.Width * k, image.PixelSize.Height * k));
                g.DrawImage(image, new Rect(image.Size), target);
            }
            return new WindowIcon(big);
        }

        const int size = 32;
        using var bmp = new RenderTargetBitmap(new PixelSize(size, size));
        using (var g = bmp.CreateDrawingContext())
        {
            var p = palette ?? Palette.Resolve(AppSettings.Dark);
            g.DrawRectangle(Palette.Brush(Color.FromRgb(11, 13, 16)), null, new Rect(0, 3, size, size - 6), 6, 6);
            if (percent is { } value)
                SevenSegment.DrawText(g, UsageLevel.TrayText(value), new Rect(2, 6, size - 4, size - 12), p.OnChip(value), 0.12, 0.10);
            else
                SevenSegment.DrawText(g, "--", new Rect(2, 7, size - 4, size - 14), Color.FromRgb(160, 170, 180), 0.12, 0.10);
        }
        return new WindowIcon(bmp);
    }
}
