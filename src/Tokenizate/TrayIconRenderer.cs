using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Tokenizate;

/// <summary>Genera el ícono de la bandeja: fondo oscuro con 2 dígitos de 7 segmentos del color del semáforo.</summary>
public static class TrayIconRenderer
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    public static Icon Render(double? percent)
    {
        // Windows escala el ícono a 16/20/24/32 px según el DPI; dibujamos a 32 para que se vea nítido.
        const int size = 32;
        using var bmp = new Bitmap(size, size);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using var bg = new SolidBrush(Color.FromArgb(255, 11, 13, 16));
            using var path = RoundRect(new RectangleF(0, 3, size, size - 6), 6);
            g.FillPath(bg, path);

            if (percent is null)
            {
                SevenSegment.DrawText(g, "--", new RectangleF(2, 7, size - 4, size - 14), Color.FromArgb(160, 170, 180), 0.12f, 0.10f);
            }
            else
            {
                var color = SevenSegment.ColorFor(percent.Value);
                SevenSegment.DrawText(g, SevenSegment.TrayText(percent.Value), new RectangleF(2, 6, size - 4, size - 12), color, 0.12f, 0.10f);
            }
        }

        var hIcon = bmp.GetHicon();
        try { return (Icon)Icon.FromHandle(hIcon).Clone(); }
        finally { DestroyIcon(hIcon); }
    }

    internal static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
