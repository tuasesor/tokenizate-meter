using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Tokenizate.Ui;

/// <summary>
/// Imagen de fondo del widget con el velo del color del tema. La opacidad de las dos capas se reparte para que
/// juntas den exactamente la del fondo elegida (el texto va aparte, siempre sólido).
/// </summary>
internal sealed class Backdrop : Control
{
    private static (Bitmap Source, Color Back, Bitmap Flat)? _cache;

    private readonly Bitmap _image;
    private readonly Color _back;
    private readonly string _mode;
    private readonly double _imageAlpha, _veilAlpha;
    private readonly double _radius;

    public Backdrop(Bitmap image, Color back, string mode, int dim, int transparency, double radius)
    {
        _image = Flatten(image, back);
        _back = back;
        _mode = mode;
        _radius = radius;
        double total = (100 - transparency) / 100.0;
        _veilAlpha = total * dim / 100.0;
        _imageAlpha = total * (1 - dim / 100.0) / (1 - _veilAlpha);
    }

    // Las zonas transparentes de la imagen se rellenan con el fondo, para no perder contraste.
    private static Bitmap Flatten(Bitmap image, Color back)
    {
        if (_cache is { } c && c.Source == image && c.Back == back) return c.Flat;
        var flat = new RenderTargetBitmap(image.PixelSize);
        using (var g = flat.CreateDrawingContext())
        {
            var area = new Rect(0, 0, image.PixelSize.Width, image.PixelSize.Height);
            g.DrawRectangle(Palette.Brush(back), null, area);
            g.DrawImage(image, new Rect(image.Size), area);
        }
        _cache = (image, back, flat);
        return flat;
    }

    public override void Render(DrawingContext g)
    {
        var area = new Rect(Bounds.Size);
        if (area.Width <= 0 || area.Height <= 0) return;
        using var clip = g.PushClip(new RoundedRect(area, _radius));
        var size = new Size(_image.PixelSize.Width, _image.PixelSize.Height);
        if (_mode == AppSettings.Tile)
        {
            g.DrawRectangle(new ImageBrush(_image)
            {
                TileMode = TileMode.Tile,
                Stretch = Stretch.Fill,
                DestinationRect = new RelativeRect(new Rect(size), RelativeUnit.Absolute),
                Opacity = _imageAlpha,
            }, null, area);
        }
        else
        {
            double sx = area.Width / size.Width, sy = area.Height / size.Height;
            double k = _mode == AppSettings.Fit ? Math.Min(sx, sy) : Math.Max(sx, sy);
            var target = area.CenterRect(new Rect(size * k));
            if (_mode == AppSettings.Fit)
            {
                // Franjas que la imagen no cubre.
                var fill = Palette.Brush(Color.FromArgb((byte)(255 * _imageAlpha), _back.R, _back.G, _back.B));
                if (target.Top > 0.5)
                {
                    g.DrawRectangle(fill, null, new Rect(0, 0, area.Width, target.Top));
                    g.DrawRectangle(fill, null, new Rect(0, target.Bottom, area.Width, Math.Max(0, area.Height - target.Bottom)));
                }
                if (target.Left > 0.5)
                {
                    g.DrawRectangle(fill, null, new Rect(0, 0, target.Left, area.Height));
                    g.DrawRectangle(fill, null, new Rect(target.Right, 0, Math.Max(0, area.Width - target.Right), area.Height));
                }
            }
            using var opacity = g.PushOpacity(_imageAlpha);
            g.DrawImage(_image, new Rect(_image.Size), target);
        }
        g.DrawRectangle(Palette.Brush(Color.FromArgb((byte)Math.Round(255 * _veilAlpha), _back.R, _back.G, _back.B)), null, area);
    }
}
