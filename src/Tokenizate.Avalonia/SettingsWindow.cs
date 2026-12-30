using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;

namespace Tokenizate.Ui;

/// <summary>Panel de ajustes en pestañas; cada cambio se aplica al momento.</summary>
internal sealed class SettingsWindow : Window
{
    // Muestras para elegir color sin escribirlo.
    private static readonly string[] Samples =
    [
        "#FFFFFF", "#F7F8FA", "#C9D1E0", "#465063", "#1B2130", "#0C121C", "#000000", "#2B1B3D",
        "#1B57B5", "#4C8DFF", "#9CC3FF", "#00B8A9", "#35C46A", "#A3E635", "#FFD400", "#F59632",
        "#F05046", "#E0457B", "#B57BFF", "#7C3AED", "#8A5A2B", "#0F3D2E", "#3A0D12", "#082F49",
    ];

    private readonly AppSettings _settings;
    private readonly Action _changed;
    private readonly Func<(UsageSnapshot? Snapshot, ProjectReport? Projects)> _data;
    /// <summary>Muestra un aviso de prueba; false si el sistema no lo aceptó.</summary>
    public Func<bool>? TestAlert { get; init; }
    private string? _alertMessage; // resultado de la prueba o del arranque
    private readonly HashSet<string> _expanded = [];
    private readonly Vector[] _offsets = new Vector[4];
    private Palette _p = Palette.Resolve(AppSettings.Dark);
    private TabControl? _tabs;
    private int _tab;
    private bool _keep;
    private string? _message; // clave del último aviso de imágenes o temas

    public SettingsWindow(AppSettings settings, Action changed, Func<(UsageSnapshot?, ProjectReport?)> data)
    {
        _settings = settings;
        _changed = changed;
        _data = data;
        Width = 470;
        Height = 640;
        MinWidth = 420;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Icon = TrayImage.Render(null);
        Rebuild();
    }

    public void ShowTab(int tab)
    {
        _tab = Math.Clamp(tab, 0, 3);
        if (_tabs is not null) _tabs.SelectedIndex = _tab;
    }

    /// <summary>Despliega una sección (capturas).</summary>
    public void Expand(string section)
    {
        _expanded.Add(section);
        Rebuild();
    }

    /// <summary>Marcado por los cambios que no deben reconstruir el panel (se perdería el arrastre o el cursor).</summary>
    public bool ConsumeKeep()
    {
        var was = _keep;
        _keep = false;
        return was;
    }

    public void Rebuild()
    {
        _p = _settings.ResolvePalette();
        Title = L.T("win.settings");
        Topmost = _settings.Pinned; // si no, quedaría detrás del widget fijado
        Background = Palette.Brush(_p.Background);
        Foreground = Palette.Brush(_p.Text);
        if (_tabs is not null)
            for (int i = 0; i < 4; i++)
                if (_tabs.Items[i] is TabItem { Content: ScrollViewer s }) _offsets[i] = s.Offset;

        _tabs = new TabControl { Padding = new Thickness(0) };
        foreach (var (index, icon, key, content) in new (int, IconKind, string, Control)[]
        {
            (0, IconKind.Sliders, "tab.general", General()),
            (1, IconKind.Image, "tab.look", Look()),
            (2, IconKind.Gauge, "tab.images", Images()),
            (3, IconKind.Layers, "tab.sections", SectionList()),
        })
        {
            var header = Label(icon, L.T(key));
            header.Spacing = 5;
            ((TextBlock)header.Children[1]).FontSize = 13;
            _tabs.Items.Add(new TabItem
            {
                Header = header,
                Padding = new Thickness(7, 0),
                Content = new ScrollViewer { Content = content, Offset = _offsets[index] },
            });
        }
        _tabs.SelectedIndex = _tab;
        _tabs.SelectionChanged += (sender, e) =>
        {
            if (ReferenceEquals(e.Source, sender) && sender is TabControl { SelectedIndex: >= 0 } t) _tab = t.SelectedIndex;
        };
        Content = _tabs;
    }

    private void Change(Action change)
    {
        _message = null;
        change();
        _changed();
    }

    // Cambio en vivo sin reconstruir el panel.
    private void Keep(Action change)
    {
        change();
        _keep = true;
        _changed();
    }

    // ---------- Pestañas ----------

    private static StackPanel Page() => new() { Margin = new Thickness(18, 12, 18, 18), Spacing = 6 };

    private Control General()
    {
        var panel = Page();
        Field(panel, IconKind.Gauge, L.T("set.metric"), Choice(
            [(Metrics.Session, L.T("limit.session")), (Metrics.Weekly, L.T("limit.weekly"))],
            _settings.Metric, v => _settings.Metric = v));
        Field(panel, IconKind.Expand, L.T("set.mode"), Choice(
            [(AppSettings.Basic, L.T("mode.basic")), (AppSettings.Full, L.T("mode.full"))],
            _settings.Mode, v => _settings.Mode = v));
        Field(panel, IconKind.Globe, L.T("set.language"), Choice(
            L.Available.Select(x => (x, L.NativeName(x))).ToArray(), L.Lang, v => _settings.Language = v));
        panel.Children.Add(Check(IconKind.PinOff, L.T("menu.pin.top"), _settings.Pinned, v => Change(() => _settings.Pinned = v)));
        panel.Children.Add(Check(IconKind.Power, L.T("set.autostart"), Autostart.IsEnabled(), v =>
        {
            _alertMessage = Autostart.Set(v) ? null : "err.autostart";
            Avalonia.Threading.Dispatcher.UIThread.Post(Rebuild); // el control que lo pide se reconstruye
        }));

        Heading(panel, IconKind.Bell, L.T("alerts.title"));
        panel.Children.Add(Check(IconKind.Warning, L.T("alerts.limit"), _settings.LimitAlerts, v => Change(() => _settings.LimitAlerts = v)));
        panel.Children.Add(Check(IconKind.Calendar, L.T("menu.pacealert"), _settings.PaceAlert, v => Change(() => _settings.PaceAlert = v)));
        panel.Children.Add(Buttons(Command(IconKind.Bell, L.T("alerts.test"), () =>
        {
            _alertMessage = TestAlert?.Invoke() == true ? "alerts.sent" : "err.alerts";
            Avalonia.Threading.Dispatcher.UIThread.Post(Rebuild); // el control que lo pide se reconstruye
        })));
        if (_alertMessage is { } m) panel.Children.Add(m.StartsWith("err.") ? Warn(L.T(m)) : Note(L.T(m)));
        return panel;
    }

    private Control Look()
    {
        var panel = Page();
        Field(panel, IconKind.Theme, L.T("set.theme"), Choice(
            [(AppSettings.Dark, L.T("theme.dark")), (AppSettings.Light, L.T("theme.light")), (AppSettings.Contrast, L.T("theme.contrast"))],
            _settings.Theme, v => _settings.Theme = v));
        Field(panel, IconKind.Drop, L.T("set.transparency"),
            Percent(L.T("set.transparency"), _settings.Transparency, 90, v => _settings.Transparency = v));

        Heading(panel, IconKind.Image, L.T("bg.title"));
        var has = CustomImages.Load(_settings.CustomFolder, _settings.BackgroundImage) is not null;
        panel.Children.Add(Buttons(
            Command(IconKind.Image, L.T("bg.choose"), async () => await ChooseImage(CustomImages.BackgroundSide,
                name => _settings.BackgroundImage = name)),
            Command(IconKind.Close, L.T("bg.remove"), () => Change(() => _settings.Replace(() => _settings.BackgroundImage = null)),
                _settings.BackgroundImage is not null)));
        if (!has) panel.Children.Add(Note(L.T("bg.none")));
        else
        {
            Field(panel, IconKind.Expand, L.T("bg.mode"), Choice(
                [(AppSettings.Fill, L.T("bg.fill")), (AppSettings.Fit, L.T("bg.fit")), (AppSettings.Tile, L.T("bg.tile"))],
                _settings.BackgroundMode, v => _settings.BackgroundMode = v));
            var dim = L.T(_p.IsLight ? "bg.lighten" : "bg.dim");
            Field(panel, IconKind.Theme, dim, Percent(dim, _settings.BackgroundDim, AppSettings.MaxDim, v => _settings.BackgroundDim = v));
        }

        Heading(panel, IconKind.Drop, L.T("col.title"));
        foreach (var key in Palette.Keys) panel.Children.Add(ColorRow(key));
        var ratio = Palette.Ratio(_p.Text, _p.Background);
        if (ratio < 4.5) panel.Children.Add(Warn(L.T("col.contrast", ratio)));
        panel.Children.Add(Buttons(Command(IconKind.Refresh, L.T("col.resetall"), () => Change(() => _settings.Colors.Clear()),
            _settings.Colors.Count > 0)));

        Heading(panel, IconKind.Export, L.T("theme.title"));
        panel.Children.Add(Buttons(
            Command(IconKind.Export, L.T("theme.export"), async () => await ExportTheme()),
            Command(IconKind.Import, L.T("theme.import"), async () => await ImportTheme())));
        if (_message is { } m) panel.Children.Add(m.StartsWith("err.") ? Warn(L.T(m)) : Note(L.T(m)));
        return panel;
    }

    private Control ColorRow(string key)
    {
        var name = L.T("col." + key);
        var current = key switch
        {
            "Accent" => _p.Accent,
            "Background" => _p.Background,
            "Text" => _p.Text,
            "Low" => _p.Scale(0),
            "Mid" => _p.Scale(50),
            _ => _p.Scale(100),
        };
        void Set(string hex) => _settings.Colors[key] = hex.ToUpperInvariant();

        var samples = new WrapPanel { Width = 8 * 30 };
        var swatch = new Button
        {
            Width = 40,
            Height = 30,
            Background = Palette.Brush(current),
            BorderBrush = Palette.Brush(_p.Muted),
            BorderThickness = new Thickness(1),
            Flyout = new Flyout { Content = samples },
        };
        ToolTip.SetTip(swatch, name);
        Avalonia.Automation.AutomationProperties.SetName(swatch, name);
        foreach (var hex in Samples)
        {
            Palette.TryParse(hex, out var color);
            var sample = new Button { Width = 26, Height = 26, Margin = new Thickness(2), Padding = new Thickness(0), Background = Palette.Brush(color), BorderBrush = Palette.Brush(_p.Muted), BorderThickness = new Thickness(1) };
            ToolTip.SetTip(sample, hex);
            Avalonia.Automation.AutomationProperties.SetName(sample, L.T("col.use", name, hex));
            sample.Click += (_, _) =>
            {
                swatch.Flyout!.Hide();
                Change(() => Set(hex));
            };
            samples.Children.Add(sample);
        }

        var box = new TextBox { Text = Palette.Hex(current), MaxLength = 7, Width = 104, MinHeight = 30, Margin = new Thickness(6, 0) };
        Avalonia.Automation.AutomationProperties.SetName(box, name + " #RRGGBB");
        // Un valor completo se aplica al escribirlo; Enter además refresca el panel.
        box.TextChanged += (_, _) =>
        {
            var hex = box.Text ?? "";
            if (Palette.TryParse(hex, out var c) && c != current)
            {
                current = c;
                swatch.Background = Palette.Brush(c);
                Keep(() => Set(hex));
            }
        };
        box.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Rebuild(); };

        var reset = IconButton(IconKind.Refresh, L.T("col.reset", name), () => Change(() => _settings.Colors.Remove(key)),
            _settings.Colors.ContainsKey(key));
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto") };
        var label = Label(IconKind.Drop, name);
        Grid.SetColumn(swatch, 1);
        Grid.SetColumn(box, 2);
        Grid.SetColumn(reset, 3);
        row.Children.AddRange([label, swatch, box, reset]);
        return row;
    }

    private Control Images()
    {
        var panel = Page();
        panel.Children.Add(Note(L.T("lv.note")));
        var levels = Levels.Effective(_settings.LevelImages);
        var updates = new List<Action>();
        for (int i = 0; i < levels.Count; i++) panel.Children.Add(LevelRow(i, updates));
        panel.Children.Add(Buttons(
            Command(IconKind.Plus, L.T("lv.add"), () => Change(() => Levels.Add(Editable())), levels.Count < Levels.Max),
            Command(IconKind.Refresh, L.T("lv.reset"), () => Change(() => _settings.Replace(() => _settings.LevelImages = [])),
                _settings.LevelImages.Count > 0)));
        panel.Children.Add(Check(IconKind.Image, L.T("lv.tray"), _settings.TrayImages, v => Change(() => _settings.TrayImages = v)));
        if (_message is { } m && m.StartsWith("err.")) panel.Children.Insert(1, Warn(L.T(m)));
        return panel;
    }

    // Antes de editar, los tramos por defecto pasan a ser del usuario.
    private List<LevelImage> Editable()
    {
        if (_settings.LevelImages.Count == 0) _settings.LevelImages = Levels.Default();
        return _settings.LevelImages;
    }

    private Control LevelRow(int index, List<Action> updates)
    {
        var level = Levels.Effective(_settings.LevelImages)[index];
        var from = new TextBox { Text = level.From.ToString(), Width = 52, MinHeight = 30, MaxLength = 3, IsEnabled = index > 0 };
        var to = new TextBlock { Width = 62, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0), FontSize = 12 };
        var preview = new ContentControl { Width = 36, Height = 32, HorizontalContentAlignment = HorizontalAlignment.Center };
        void Update()
        {
            var all = Levels.Effective(_settings.LevelImages);
            if (index >= all.Count) return;
            var l = all[index];
            to.Text = L.T("lv.to", index + 1 < all.Count ? all[index + 1].From : 100);
            var mood = MoodScale.For(l.From);
            var own = CustomImages.Load(_settings.CustomFolder, l.Image);
            preview.Content = own is null ? Mood.View(mood, 30, _p.Text) : new Image { Source = own, Width = 30, Height = 30 };
            ToolTip.SetTip(preview, mood.Meaning);
        }
        updates.Add(Update);
        Update();
        Avalonia.Automation.AutomationProperties.SetName(from, $"{L.T("lv.from")} {level.From} %");
        void Commit()
        {
            var all = Levels.Effective(_settings.LevelImages);
            if (index == 0 || index >= all.Count) return;
            if (!int.TryParse(from.Text, out var v) || v == all[index].From) { from.Text = all[index].From.ToString(); return; }
            Keep(() => from.Text = Levels.SetFrom(Editable(), index, v).ToString());
            foreach (var u in updates) u();
        }
        from.LostFocus += (_, _) => Commit();
        from.KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Enter) Commit(); };

        var choose = IconButton(IconKind.Image, L.T("lv.choose"), async () =>
        {
            var target = Editable()[index];
            await ChooseImage(CustomImages.LevelSide, name => target.Image = name);
        });
        var clear = IconButton(IconKind.Close, L.T("lv.clear"), () => Change(() => _settings.Replace(() => Editable()[index].Image = "")),
            level.Image.Length > 0);
        var remove = IconButton(IconKind.Exit, L.T("lv.remove"), () => Change(() => _settings.Replace(() => Levels.Remove(Editable(), index))),
            index > 0);
        remove.Content = new TextBlock { Text = "−", FontSize = 18, HorizontalAlignment = HorizontalAlignment.Center };

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(new LineIcon(IconKind.Ruler, _p.Muted) { Margin = new Thickness(0, 0, 6, 0) });
        row.Children.Add(new TextBlock { Text = L.T("lv.from"), Width = 42, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        row.Children.AddRange([from, to, preview, choose, clear, remove]);
        return row;
    }

    private Control SectionList()
    {
        var panel = Page();
        panel.Children.Add(Note(L.T("set.sections.note2")));
        var (snap, projects) = _data();
        for (int i = 0; i < _settings.Sections.Count; i++)
        {
            var index = i;
            var section = _settings.Sections[i];
            var icon = section.Id switch
            {
                Sections.Usage => IconKind.Clock,
                Sections.Models => IconKind.Chip,
                Sections.Breakdown => IconKind.Window,
                _ => IconKind.Terminal,
            };
            var name = L.T("sec." + section.Id);
            bool open = _expanded.Contains(section.Id);

            var eye = Eye(name, section.Visible, v => section.Visible = v);
            var caption = Label(icon, name);
            caption.Children.Add(new TextBlock { Text = open ? "▾" : "▸", Foreground = Palette.Brush(_p.Muted), VerticalAlignment = VerticalAlignment.Center });
            var title = new Button
            {
                Content = caption,
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                MinHeight = 30,
                Padding = new Thickness(6, 0),
            };
            ToolTip.SetTip(title, L.T("items.expand", name));
            title.Click += (_, _) =>
            {
                if (!_expanded.Remove(section.Id)) _expanded.Add(section.Id);
                Rebuild();
            };
            Button Move(IconKind arrow, string tip, int to) => IconButton(arrow, $"{tip}: {name}", () => Change(() =>
                (_settings.Sections[index], _settings.Sections[to]) = (_settings.Sections[to], _settings.Sections[index])),
                to >= 0 && to < _settings.Sections.Count);

            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
            var arrows = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 2,
                Children = { Move(IconKind.Up, L.T("set.up"), index - 1), Move(IconKind.Down, L.T("set.down"), index + 1) },
            };
            DockPanel.SetDock(eye, Dock.Left);
            DockPanel.SetDock(arrows, Dock.Right);
            row.Children.AddRange([eye, arrows, title]);
            panel.Children.Add(row);

            if (!open) continue;
            var items = Items.Known(section.Id, snap, projects, _settings.Hidden);
            if (items.Count == 0) panel.Children.Add(Indent(Note(L.T("items.none"))));
            foreach (var item in items)
            {
                var toggle = Eye(item.Label, !_settings.Hidden.Contains(item.Key), v =>
                {
                    if (v) _settings.Hidden.Remove(item.Key); else _settings.Hidden.Add(item.Key);
                });
                var text = new TextBlock { Text = item.Label, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 0, 0, 0) };
                DockPanel.SetDock(toggle, Dock.Left);
                panel.Children.Add(Indent(new DockPanel { Children = { toggle, text } }));
            }
        }
        panel.Children.Add(Buttons(Command(IconKind.Eye, L.T("items.showall"), () => Change(() =>
        {
            _settings.Hidden.Clear();
            foreach (var s in _settings.Sections) s.Visible = true;
        }), _settings.Hidden.Count > 0 || _settings.Sections.Any(s => !s.Visible))));
        return panel;
    }

    private static Control Indent(Control c)
    {
        c.Margin = new Thickness(34, 0, 0, 0);
        return c;
    }

    // ---------- Archivos ----------

    private static FilePickerFileType ImageFiles => new(L.T("files.images"))
    {
        Patterns = ["*.png", "*.jpg", "*.jpeg"],
        MimeTypes = ["image/png", "image/jpeg"],
        AppleUniformTypeIdentifiers = ["public.png", "public.jpeg"],
    };

    private static FilePickerFileType ThemeFiles => new(L.T("files.theme"))
    {
        Patterns = ["*." + ThemeFile.Extension],
        AppleUniformTypeIdentifiers = ["public.data"],
    };

    private async Task ChooseImage(int side, Action<string> assign)
    {
        _message = null;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [ImageFiles] });
            if (files.Count == 0 || _settings.CustomFolder is not { } folder) return;
            await using var stream = await files[0].OpenReadAsync();
            // Mismos límites que al importar un tema.
            var png = await Task.Run(() => CustomImages.Prepare(CustomImages.ReadLimited(stream, CustomImages.MaxBytes), side));
            var name = CustomImages.Store(folder, png);
            _settings.Replace(() => assign(name));
        }
        catch (PersonalizationException ex) { _message = ex.Key; }
        catch (Exception) { _message = "err.image"; }
        _changed();
    }

    private async Task ExportTheme()
    {
        _message = null;
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                SuggestedFileName = "tokenizate",
                DefaultExtension = ThemeFile.Extension,
                FileTypeChoices = [ThemeFiles],
            });
            if (file is null) return;
            var data = ThemeFile.Export(_settings);
            await using var stream = await file.OpenWriteAsync();
            await stream.WriteAsync(data);
            _message = "theme.exported";
        }
        catch (PersonalizationException ex) { _message = ex.Key; }
        catch (Exception) { _message = "err.export"; }
        Rebuild();
    }

    private async Task ImportTheme()
    {
        _message = null;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { FileTypeFilter = [ThemeFiles] });
            if (files.Count == 0) return;
            await using var stream = await files[0].OpenReadAsync();
            ThemeFile.Import(stream, _settings);
            _message = "theme.imported";
        }
        catch (PersonalizationException ex) { _message = ex.Key; }
        catch (Exception) { _message = "err.theme"; }
        _changed();
    }

    // ---------- Piezas ----------

    private StackPanel Label(IconKind icon, string text) => new()
    {
        Orientation = Orientation.Horizontal,
        Spacing = 8,
        VerticalAlignment = VerticalAlignment.Center,
        Children = { new LineIcon(icon, _p.Muted), new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center } },
    };

    private void Heading(Panel panel, IconKind icon, string text)
    {
        panel.Children.Add(new Border { Height = 1, Background = Palette.Brush(_p.Separator), Margin = new Thickness(0, 8, 0, 4) });
        var label = Label(icon, text);
        ((TextBlock)label.Children[1]).FontWeight = FontWeight.SemiBold;
        panel.Children.Add(label);
    }

    private TextBlock Note(string text) => new()
    {
        Text = text,
        FontSize = 12,
        Foreground = Palette.Brush(_p.Muted),
        TextWrapping = TextWrapping.Wrap,
    };

    private Control Warn(string text)
    {
        var icon = new LineIcon(IconKind.Warning, _p.Readable(_p.Warning)) { Margin = new Thickness(0, 0, 8, 0) };
        DockPanel.SetDock(icon, Dock.Left);
        var t = Note(text);
        t.Foreground = Palette.Brush(_p.Readable(_p.Warning));
        return new DockPanel { Children = { icon, t } };
    }

    private static WrapPanel Buttons(params Control[] buttons)
    {
        var row = new WrapPanel();
        foreach (var b in buttons)
        {
            b.Margin = new Thickness(0, 2, 8, 2);
            row.Children.Add(b);
        }
        return row;
    }

    private Button Command(IconKind icon, string text, Action click, bool enabled = true)
    {
        var b = new Button { Content = Label(icon, text), IsEnabled = enabled, MinHeight = 30 };
        b.Click += (_, _) => click();
        return b;
    }

    private Button IconButton(IconKind icon, string tip, Action click, bool enabled = true)
    {
        var b = new Button
        {
            Content = new LineIcon(icon, _p.Text),
            Width = 32,
            Height = 30,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            IsEnabled = enabled,
            Opacity = enabled ? 1 : 0.4, // el ícono tiene color propio: así se nota que está inactivo
        };
        ToolTip.SetTip(b, tip);
        Avalonia.Automation.AutomationProperties.SetName(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    /// <summary>Ojo abierto (se ve) o tachado (oculto).</summary>
    private Button Eye(string name, bool visible, Action<bool> set)
    {
        var tip = L.T(visible ? "item.hide" : "item.show", name);
        var b = IconButton(visible ? IconKind.Eye : IconKind.EyeOff, tip, () => Change(() => set(!visible)));
        b.Content = new LineIcon(visible ? IconKind.Eye : IconKind.EyeOff, visible ? _p.AccentText : _p.Muted, 16);
        b.Background = Brushes.Transparent;
        return b;
    }

    private CheckBox Check(IconKind icon, string text, bool value, Action<bool> set)
    {
        var box = new CheckBox { Content = Label(icon, text), IsChecked = value, Margin = new Thickness(0, 4, 0, 0) };
        box.IsCheckedChanged += (_, _) => set(box.IsChecked == true);
        return box;
    }

    private Control Percent(string name, int current, int max, Action<int> set)
    {
        var value = new TextBlock { Text = $"{current} %", Width = 40, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var slider = new Slider { Minimum = 0, Maximum = max, Value = current, SmallChange = 5, LargeChange = 10, TickFrequency = 1, IsSnapToTickEnabled = true };
        Avalonia.Automation.AutomationProperties.SetName(slider, name);
        slider.ValueChanged += (_, e) =>
        {
            var v = (int)Math.Round(e.NewValue);
            if (v == current) return;
            current = v;
            value.Text = $"{v} %";
            Keep(() => set(v));
        };
        DockPanel.SetDock(value, Dock.Right);
        return new DockPanel { Children = { value, slider } };
    }

    private void Field(Panel panel, IconKind icon, string text, Control control)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("150,*") };
        var label = Label(icon, text);
        ((TextBlock)label.Children[1]).TextWrapping = TextWrapping.Wrap;
        ((TextBlock)label.Children[1]).MaxWidth = 122;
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
            Change(() => set(options[box.SelectedIndex].Value));
        };
        return box;
    }
}
