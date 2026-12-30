using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Tokenizate.Ui;

/// <summary>Pantallita de reloj: fondo oscuro y el % en 7 segmentos.</summary>
internal sealed class SegmentChip : Control
{
    private readonly string _digits;
    private readonly Color _color;

    private SegmentChip(double? percent, Color color)
    {
        _digits = percent is { } p ? ((int)Math.Round(p)).ToString().PadLeft(3, ' ') : "--";
        _color = color;
        Width = 74;
        Height = 44;
    }

    public override void Render(DrawingContext g) =>
        SevenSegment.DrawText(g, _digits, new Rect(6, 8, Width - 12, Height - 16), _color);

    /// <summary>Con el "%" al lado, dentro del mismo recuadro.</summary>
    public static Control WithPercent(double? percent, Color color, Color back, Color border)
    {
        var row = new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal };
        row.Children.Add(new SegmentChip(percent, color));
        row.Children.Add(new TextBlock
        {
            Text = "%",
            FontSize = 15,
            FontWeight = FontWeight.SemiBold,
            Foreground = Palette.Brush(color),
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0),
        });
        return new Border
        {
            Background = Palette.Brush(back),
            BorderBrush = Palette.Brush(border),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Child = row,
        };
    }
}

/// <summary>Barra redondeada que se estira con el ancho, con marca opcional del ritmo.</summary>
internal sealed class UsageBar : Control
{
    private readonly double _percent;
    private readonly double? _marker;
    private readonly Color _fill, _track, _markerColor;
    private readonly double _thickness;

    public UsageBar(double percent, Color fill, Color track, double thickness, double? marker = null, Color markerColor = default)
    {
        (_percent, _fill, _track, _thickness, _marker, _markerColor) = (percent, fill, track, thickness, marker, markerColor);
        Height = thickness + 8;
        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center;
    }

    public override void Render(DrawingContext g)
    {
        var track = new Rect(0, (Bounds.Height - _thickness) / 2, Bounds.Width, _thickness);
        double r = _thickness / 2;
        g.DrawRectangle(Palette.Brush(_track), null, track, r, r);
        if (_percent > 0)
        {
            var w = Math.Min(track.Width, Math.Max(_thickness, track.Width * _percent / 100));
            g.DrawRectangle(Palette.Brush(_fill), null, track.WithWidth(w), r, r);
        }
        if (_marker is { } m)
        {
            double x = Math.Clamp(track.Width * Math.Clamp(m, 0, 100) / 100, 1, track.Width - 1);
            g.DrawLine(new Pen(Palette.Brush(_markerColor), 2), new Point(x, track.Y - 4), new Point(x, track.Bottom + 4));
        }
    }
}

/// <summary>Marca de la esquina para redimensionar.</summary>
internal sealed class GripMark : Control
{
    private readonly Color _color;
    public GripMark(Color color) => _color = color;

    public override void Render(DrawingContext g)
    {
        g.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size)); // toda la zona recibe el mouse
        var pen = new Pen(Palette.Brush(_color), 1.2, lineCap: PenLineCap.Round);
        double w = Bounds.Width - 4, h = Bounds.Height - 4;
        foreach (var d in new[] { 3.0, 7.0 }) g.DrawLine(pen, new Point(w - d, h), new Point(w, h - d));
    }
}

/// <summary>Emoticón de ánimo (Fluent Emoji incrustado; si faltara, el carácter).</summary>
internal static class Mood
{
    private static readonly Dictionary<string, Bitmap?> Cache = [];

    public static Control View(MoodLevel level, double size, Color fallback)
    {
        if (!Cache.TryGetValue(level.File, out var img))
        {
            using var s = typeof(Mood).Assembly.GetManifestResourceStream($"Tokenizate.Emoji.{level.File}.png");
            Cache[level.File] = img = s is null ? null : new Bitmap(s);
        }
        if (img is null)
            return new TextBlock { Text = level.Glyph, FontSize = size * 0.7, Foreground = Palette.Brush(fallback) };
        var view = new Image { Source = img, Width = size, Height = size };
        RenderOptions.SetBitmapInterpolationMode(view, BitmapInterpolationMode.HighQuality);
        return view;
    }
}
