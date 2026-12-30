using Avalonia.Controls;
using Avalonia.Media;

namespace Tokenizate.Ui;

/// <summary>Una opción de menú; la misma lista alimenta la bandeja y el menú contextual del widget.</summary>
internal sealed record MenuEntry(Func<string> Header, Func<IconKind> Kind, Action? Run = null, Func<bool>? Checked = null,
    IReadOnlyList<MenuEntry>? Children = null, bool Separator = false)
{
    public static readonly MenuEntry Line = new(() => "-", () => IconKind.Dots, Separator: true);

    // La opción activa cambia su ícono por una palomita: así se ve igual en todos los sistemas.
    private IconKind CurrentIcon => Checked?.Invoke() == true ? IconKind.Check : Kind();

    /// <summary>Menú nativo de la bandeja. <paramref name="sync"/> junta lo que hay que repetir al cambiar algo.</summary>
    public static NativeMenu Native(IEnumerable<MenuEntry> entries, List<Action> sync)
    {
        var menu = new NativeMenu();
        // Gris medio: se ve en menús claros y oscuros del sistema.
        var color = Color.FromRgb(128, 136, 148);
        foreach (var e in entries)
        {
            if (e.Separator) { menu.Add(new NativeMenuItemSeparator()); continue; }
            var item = new NativeMenuItem(e.Header());
            if (e.Children is { } kids) item.Menu = Native(kids, sync);
            if (e.Run is { } run) item.Click += (_, _) => run();
            IconKind? shown = null;
            void Update()
            {
                item.Header = e.Header();
                if (shown == e.CurrentIcon) return;
                shown = e.CurrentIcon;
                item.Icon = LineIcon.ToBitmap(shown.Value, color);
            }
            Update();
            sync.Add(Update);
            menu.Add(item);
        }
        return menu;
    }

    public static List<Control> Controls(IEnumerable<MenuEntry> entries, Color color)
    {
        var list = new List<Control>();
        foreach (var e in entries)
        {
            if (e.Separator) { list.Add(new Separator()); continue; }
            var item = new MenuItem { Header = e.Header(), Icon = new LineIcon(e.CurrentIcon, color) };
            if (e.Children is { } kids) item.ItemsSource = Controls(kids, color);
            if (e.Run is { } run) item.Click += (_, _) => run();
            list.Add(item);
        }
        return list;
    }
}
