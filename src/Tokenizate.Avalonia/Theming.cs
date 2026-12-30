using Avalonia;
using Avalonia.Styling;

namespace Tokenizate.Ui;

/// <summary>Lleva la paleta a los controles de Fluent: variante según el fondo y acento propio (no el del sistema).</summary>
internal static class Theming
{
    public static void Apply(Application app, Palette p)
    {
        app.RequestedThemeVariant = p.IsLight ? ThemeVariant.Light : ThemeVariant.Dark;
        var accent = p.AccentText;
        app.Resources["SystemAccentColor"] = accent;
        foreach (var (name, t) in new[] { ("1", 0.12), ("2", 0.24), ("3", 0.36) })
        {
            app.Resources["SystemAccentColorDark" + name] = Palette.Mix(accent, Avalonia.Media.Colors.Black, t);
            app.Resources["SystemAccentColorLight" + name] = Palette.Mix(accent, Avalonia.Media.Colors.White, t);
        }
        var glyph = Palette.Brush(Palette.On(accent));
        foreach (var state in new[] { "", "PointerOver", "Pressed" })
            app.Resources["CheckBoxCheckGlyphForegroundChecked" + state] = glyph;
    }
}
