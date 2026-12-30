using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Tokenizate.Ui;

/// <summary>Panel de ajustes: ventana normal; cada cambio se aplica al momento.</summary>
internal sealed class SettingsWindow : Window
{
    private readonly AppSettings _settings;
    private readonly Action _changed;
    private Palette _p = Palette.Resolve(AppSettings.Dark);

    public SettingsWindow(AppSettings settings, Action changed)
    {
        _settings = settings;
        _changed = changed;
        Width = 400;
        MinWidth = 340;
        MaxHeight = 720;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = TrayImage.Render(null);
        Rebuild();
    }

    public void Rebuild()
    {
        _p = Palette.Resolve(_settings.Theme, _settings.Colors);
        Title = L.T("win.settings");
        Topmost = _settings.Pinned; // si no, quedaría detrás del widget fijado
        Background = Palette.Brush(_p.Background);
        Foreground = Palette.Brush(_p.Text);
        var offset = (Content as ScrollViewer)?.Offset ?? default;
        Content = new ScrollViewer { Content = Build(), Offset = offset };
    }

    private Control Build()
    {
        var panel = new StackPanel { Margin = new Thickness(20), Spacing = 6 };

        Field(panel, IconKind.Gauge, L.T("set.metric"), Choice(
            [(Metrics.Session, L.T("limit.session")), (Metrics.Weekly, L.T("limit.weekly"))],
            _settings.Metric, v => _settings.Metric = v));
        Field(panel, IconKind.Expand, L.T("set.mode"), Choice(
            [(AppSettings.Basic, L.T("mode.basic")), (AppSettings.Full, L.T("mode.full"))],
            _settings.Mode, v => _settings.Mode = v));
        Field(panel, IconKind.Theme, L.T("set.theme"), Choice(
            [(AppSettings.Dark, L.T("theme.dark")), (AppSettings.Light, L.T("theme.light")), (AppSettings.Contrast, L.T("theme.contrast"))],
            _settings.Theme, v => _settings.Theme = v));

        var value = new TextBlock { Text = $"{_settings.Transparency} %", Width = 40, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var slider = new Slider { Minimum = 0, Maximum = 90, Value = _settings.Transparency, SmallChange = 5, LargeChange = 10, TickFrequency = 1, IsSnapToTickEnabled = true };
        Avalonia.Automation.AutomationProperties.SetName(slider, L.T("set.transparency"));
        slider.ValueChanged += (_, e) =>
        {
            var v = (int)Math.Round(e.NewValue);
            if (v == _settings.Transparency) return;
            _settings.Transparency = v;
            value.Text = $"{v} %";
            // Sin reconstruir este panel (se perdería el arrastre): el cambio solo afecta al widget.
            _sliding = true;
            _changed();
        };
        DockPanel.SetDock(value, Dock.Right);
        Field(panel, IconKind.Drop, L.T("set.transparency"), new DockPanel { Children = { value, slider } });

        Field(panel, IconKind.Globe, L.T("set.language"), Choice(
            L.Available.Select(x => (x, L.NativeName(x))).ToArray(), L.Lang, v => _settings.Language = v));

        var pin = new CheckBox { Content = Label(IconKind.PinOff, L.T("menu.pin.top")), IsChecked = _settings.Pinned, Margin = new Thickness(0, 4, 0, 0) };
        pin.IsCheckedChanged += (_, _) => { _settings.Pinned = pin.IsChecked == true; _changed(); };
        panel.Children.Add(pin);

        var head = Label(IconKind.Layers, L.T("set.sections"));
        head.Margin = new Thickness(0, 10, 0, 0);
        panel.Children.Add(head);
        panel.Children.Add(new TextBlock { Text = L.T("set.sections.note"), FontSize = 12, Foreground = Palette.Brush(_p.Muted), TextWrapping = TextWrapping.Wrap });
        for (int i = 0; i < _settings.Sections.Count; i++) panel.Children.Add(SectionRow(i));
        return panel;
    }

    private bool _sliding;

    /// <summary>El arrastre de la transparencia no reconstruye este panel.</summary>
    public bool ConsumeSliding()
    {
        var was = _sliding;
        _sliding = false;
        return was;
    }

    private Control SectionRow(int index)
    {
        var section = _settings.Sections[index];
        var (icon, key) = section.Id switch
        {
            Sections.Usage => (IconKind.Clock, "sec.sessions"),
            Sections.Models => (IconKind.Chip, "sec.models"),
            Sections.Breakdown => (IconKind.Window, "sec.breakdown"),
            _ => (IconKind.Terminal, "sec.projects"),
        };
        var show = new CheckBox { Content = Label(icon, L.T(key)), IsChecked = section.Visible };
        show.IsCheckedChanged += (_, _) => { section.Visible = show.IsChecked == true; _changed(); };

        Button Move(IconKind arrow, string tip, int to)
        {
            var b = new Button
            {
                Content = new LineIcon(arrow, _p.Text),
                Width = 32,
                Height = 30,
                Padding = new Thickness(0),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                IsEnabled = to >= 0 && to < _settings.Sections.Count,
                Margin = new Thickness(4, 0, 0, 0),
            };
            ToolTip.SetTip(b, tip);
            Avalonia.Automation.AutomationProperties.SetName(b, $"{tip}: {L.T(key)}");
            b.Click += (_, _) =>
            {
                (_settings.Sections[index], _settings.Sections[to]) = (_settings.Sections[to], _settings.Sections[index]);
                _changed();
            };
            return b;
        }
        var arrows = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { Move(IconKind.Up, L.T("set.up"), index - 1), Move(IconKind.Down, L.T("set.down"), index + 1) },
        };
        DockPanel.SetDock(arrows, Dock.Right);
        return new DockPanel { Children = { arrows, show } };
    }

    private StackPanel Label(IconKind icon, string text) => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        Children = { new LineIcon(icon, _p.Muted), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } },
    };

    private void Field(Panel panel, IconKind icon, string text, Control control)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*") };
        var label = Label(icon, text);
        ((TextBlock)label.Children[1]).TextWrapping = TextWrapping.Wrap;
        ((TextBlock)label.Children[1]).MaxWidth = 122;
        label.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        grid.Children.AddRange([label, control]);
        Avalonia.Automation.AutomationProperties.SetName(control, text);
        panel.Children.Add(grid);
    }

    private ComboBox Choice(IReadOnlyList<(string Value, string Text)> options, string current, Action<string> set)
    {
        var box = new ComboBox
        {
            ItemsSource = options.Select(o => o.Text).ToList(),
            SelectedIndex = Math.Max(0, options.ToList().FindIndex(o => o.Value == current)),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        box.SelectionChanged += (_, _) =>
        {
            if (box.SelectedIndex < 0 || options[box.SelectedIndex].Value == current) return;
            set(options[box.SelectedIndex].Value);
            _changed();
        };
        return box;
    }
}
