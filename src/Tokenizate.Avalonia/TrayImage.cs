using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Tokenizate.Ui;

/// <summary>Ícono de la bandeja: fondo oscuro con 2 dígitos de 7 segmentos del color del semáforo.</summary>
internal static class TrayImage
{
    public static WindowIcon Render(double? percent)
    {
        const int size = 32;
        using var bmp = new RenderTargetBitmap(new PixelSize(size, size));
        using (var g = bmp.CreateDrawingContext())
        {
            g.DrawRectangle(Palette.Brush(Color.FromRgb(11, 13, 16)), null, new Rect(0, 3, size, size - 6), 6, 6);
            if (percent is { } p)
                SevenSegment.DrawText(g, UsageLevel.TrayText(p), new Rect(2, 6, size - 4, size - 12),
                    Palette.From(UsageLevel.ColorFor(p)), 0.12, 0.10);
            else
                SevenSegment.DrawText(g, "--", new Rect(2, 7, size - 4, size - 14), Color.FromRgb(160, 170, 180), 0.12, 0.10);
        }
        return new WindowIcon(bmp);
    }
}
