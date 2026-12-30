using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Tokenizate.Ui;

internal sealed record WidgetActions(Action Apply, Action<int?> OpenSettings, Action Refresh, Func<List<MenuEntry>> Menu);

/// <summary>Contenido del widget: encabezado, cuerpo con desplazamiento y pie. Se reconstruye al cambiar algo.</summary>
internal sealed class WidgetView
{
    private const double Pad = 16;

    private readonly AppSettings _settings;
    private readonly UsageMonitor _monitor;
    private readonly WidgetActions _actions;
    private readonly ContentControl _header = new();
    private readonly ContentControl _footer = new();
    private readonly ContentControl _backdrop = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Stretch,
        VerticalContentAlignment = VerticalAlignment.Stretch,
    };
    private StackPanel _target; // dónde se agregan los renglones (cuerpo o sección)
    private readonly StackPanel _body = new() { Margin = new Thickness(Pad, 0, Pad, 4) };
    private readonly ScrollViewer _scroll;
    private Palette _p = Palette.Resolve(AppSettings.Dark);
    private TextBlock? _age;

    public Border Root { get; }
    public Control Grip => _grip;

    private readonly Panel _grip = new()
    {
        Width = 16, Height = 16,
        HorizontalAlignment = HorizontalAlignment.Right,
        VerticalAlignment = VerticalAlignment.Bottom,
        Background = Brushes.Transparent,
    };

    public WidgetView(AppSettings settings, UsageMonitor monitor, WidgetActions actions)
    {
        _settings = settings;
        _monitor = monitor;
        _actions = actions;
        _target = _body;
        _scroll = new ScrollViewer
        {
            Content = _body,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        var grid = new Grid { RowDefinitions = new RowDefinitions("Auto,*,Auto") };
        Grid.SetRow(_scroll, 1);
        Grid.SetRow(_footer, 2);
        grid.Children.AddRange([_header, _scroll, _footer]);
        Root = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Child = new Panel { Children = { _backdrop, grid } } };
    }

    /// <summary>Altura que ocuparía todo sin desplazamiento.</summary>
    public double DesiredHeight => _header.DesiredSize.Height + _body.DesiredSize.Height + _footer.DesiredSize.Height + 2;

    private bool IsFull => _settings.Mode == AppSettings.Full;

    public void Rebuild()
    {
        _p = _settings.ResolvePalette();
        var alpha = (byte)Math.Round(255 * (100 - _settings.Transparency) / 100.0);
        // Solo el fondo es translúcido: textos y barras quedan sólidos.
        var image = CustomImages.Load(_settings.CustomFolder, _settings.BackgroundImage);
        _backdrop.Content = image is null ? null
            : new Backdrop(image, _p.Background, _settings.BackgroundMode, _settings.BackgroundDim, _settings.Transparency, 15);
        Root.Background = image is null ? Palette.Brush(Color.FromArgb(alpha, _p.Background.R, _p.Background.G, _p.Background.B))
            : Brushes.Transparent;
        Root.BorderBrush = Palette.Brush(_p.Border);
        Avalonia.Controls.Documents.TextElement.SetForeground(Root, Palette.Brush(_p.Text));
        Root.ContextMenu = new ContextMenu();
        Root.ContextMenu.Opening += (s, _) => ((ContextMenu)s!).ItemsSource = MenuEntry.Controls(_actions.Menu(), _p.Muted);
        _grip.Children.Clear();
        _grip.Children.Add(new GripMark(_p.Muted));

        _header.Content = Header();
        _footer.Content = Footer();

        var offset = _scroll.Offset;
        _body.Children.Clear();
        _target = _body;
        var snap = _monitor.Snapshot;
        _body.Children.Add(Hero(snap));
        if (_monitor.Error is { } error && snap is not null)
            _body.Children.Add(Wrap(error, 11.5, _p.Error, new Thickness(0, 8, 0, 0)));

        int shown = _body.Children.Count;
        if (!IsFull)
        {
            if (snap is not null) AddUsage(snap, full: false);
        }
        else
        {
            foreach (var section in _settings.Sections.Where(x => x.Visible)) AddSection(section, snap);
        }
        // Nunca un widget a medias sin explicación: si el usuario ocultó todo, se dice y se ofrece cómo volver.
        if (snap is not null && _body.Children.Count == shown
            && (_settings.Hidden.Count > 0 || _settings.Sections.Any(x => !x.Visible))) AddAllHidden();
        _scroll.Offset = offset;
    }

    // ---------- Encabezado y pie ----------

    private Control Header()
    {
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        buttons.Children.Add(IconButton(IsFull ? IconKind.Compact : IconKind.Expand, L.T(IsFull ? "btn.mode.basic" : "btn.mode.full"), _p.Muted, () =>
        {
            _settings.Mode = IsFull ? AppSettings.Basic : AppSettings.Full;
            _actions.Apply();
        }));
        buttons.Children.Add(IconButton(IconKind.Gear, L.T("btn.settings"), _p.Muted, () => _actions.OpenSettings(null)));
        buttons.Children.Add(IconButton(IconKind.Refresh, L.T("menu.refresh"), _p.Muted, _actions.Refresh));
        buttons.Children.Add(IconButton(_settings.Pinned ? IconKind.PinOn : IconKind.PinOff, L.T(_settings.Pinned ? "pin.on" : "pin.off"),
            _settings.Pinned ? _p.AccentText : _p.Muted, () =>
            {
                _settings.Pinned = !_settings.Pinned;
                _actions.Apply();
            }));

        var title = new TextBlock { FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis };
        title.Inlines!.Add(new Avalonia.Controls.Documents.Run("Tokenízate") { FontWeight = FontWeight.SemiBold });
        title.Inlines.Add(new Avalonia.Controls.Documents.Run("-meter") { Foreground = Palette.Brush(_p.AccentText) });
        _age = Wrap("", 11, _p.Muted); // en angosto baja a otro renglón
        UpdateAge();
        var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { title, _age } };

        var row = new DockPanel { Margin = new Thickness(Pad, 12, 8, 10) };
        var gauge = new LineIcon(IconKind.Gauge, _p.Accent, 18, 2) { Margin = new Thickness(0, 0, 6, 0) };
        DockPanel.SetDock(gauge, Dock.Left);
        DockPanel.SetDock(buttons, Dock.Right);
        row.Children.AddRange([gauge, buttons, names]);
        return row;
    }

    /// <summary>"Uso de Claude · hace X min".</summary>
    public void UpdateAge()
    {
        if (_age is null) return;
        var s = _monitor.Snapshot;
        var min = s is null ? 0 : (int)(DateTimeOffset.Now - s.FetchedAt).TotalMinutes;
        var age = s is null ? L.T("age.nodata") : min <= 0 ? L.T("age.now") : min == 1 ? L.T("age.1") : L.T("age.n", min);
        // Si no cabe, se parte antes de "hace X min", no en medio.
        _age.Text = L.T("widget.sub", age.Replace(' ', '\u00A0'));
        ToolTip.SetTip(_age, s is null ? null : L.T("updated", L.Time(s.FetchedAt)));
    }

    private Button IconButton(IconKind icon, string tip, Color color, Action click)
    {
        var b = new Button
        {
            Content = new LineIcon(icon, color),
            Width = 24,
            Height = 26,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
            Background = Brushes.Transparent,
            Cursor = new Cursor(StandardCursorType.Hand),
        };
        ToolTip.SetTip(b, tip);
        Avalonia.Automation.AutomationProperties.SetName(b, tip);
        b.Click += (_, _) => click();
        return b;
    }

    private Control Footer()
    {
        var link = new Button
        {
            Content = new TextBlock { Text = L.Company, FontSize = 11, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis },
            Padding = new Thickness(0),
            MinHeight = 0,
            Background = Brushes.Transparent,
            Foreground = Palette.Brush(_p.AccentText),
            Cursor = new Cursor(StandardCursorType.Hand),
            VerticalAlignment = VerticalAlignment.Center,
        };
        ToolTip.SetTip(link, L.T("link.tip"));
        link.Click += (_, _) => L.OpenCompanySite();
        var dev = Text(L.DevelopedBy, 11, _p.Muted);
        dev.VerticalAlignment = VerticalAlignment.Center;
        // Si no cabe en un renglón, el nombre baja al siguiente.
        var line = new WrapPanel
        {
            Children =
            {
                new LineIcon(IconKind.Code, _p.Muted, 13) { Margin = new Thickness(0, 0, 6, 0) },
                dev,
                link,
            },
        };
        return new Border
        {
            BorderBrush = Palette.Brush(_p.Separator),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Margin = new Thickness(Pad, 0),
            Padding = new Thickness(0, 7, 6, 9),
            Child = line,
        };
    }

    // ---------- Reloj, estado y ánimo ----------

    private Control Hero(UsageSnapshot? s)
    {
        var metric = _settings.Metric;
        var sel = s is null ? null : Metrics.Selected(s, metric);
        var other = s is null ? null : Metrics.Other(s, metric);
        // La pantallita siempre es oscura, también en el tema claro.
        var digits = sel is null ? Color.FromRgb(174, 184, 198) : _p.OnChip(sel.Percent);

        var tag = Text(L.T("measuring", Metrics.Tag(metric)), 10, _p.AccentText);
        tag.FontWeight = FontWeight.SemiBold;
        tag.HorizontalAlignment = HorizontalAlignment.Center;
        var chip = new StackPanel
        {
            Spacing = 4,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { SegmentChip.WithPercent(sel?.Percent, digits, _p.ChipBackground, _p.Border), tag },
        };

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        var status = Wrap(s is null ? L.T("nodata") : Status(s), 14, _p.Text);
        status.FontWeight = FontWeight.SemiBold;
        info.Children.Add(status);
        if (s is null) info.Children.Add(Wrap(_monitor.Error ?? L.T("waiting"), 11.5, _monitor.Error is null ? _p.Muted : _p.Error));
        else if (IsFull && sel is not null) info.Children.Add(Wrap(Subtitle(sel, metric), 11.5, _p.Muted));
        if (other is not null && other.Percent >= 80)
        {
            var warn = Wrap($"{L.LimitName(other)} {(int)Math.Round(other.Percent)} %", 11.5, _p.Warning);
            warn.FontWeight = FontWeight.SemiBold;
            var row = new DockPanel();
            var icon = new LineIcon(IconKind.Warning, _p.Warning, 12) { Margin = new Thickness(0, 0, 5, 0) };
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.AddRange([icon, warn]);
            info.Children.Add(row);
        }

        Control? mood = null;
        if (IsFull && sel is not null)
        {
            var level = MoodScale.For(sel.Percent);
            var own = CustomImages.Load(_settings.CustomFolder, Levels.For(_settings.LevelImages, sel.Percent).Image);
            mood = own is null ? Mood.View(level, 44, digits) : new Image { Source = own, Width = 44, Height = 44 };
            mood.VerticalAlignment = VerticalAlignment.Center;
            ToolTip.SetTip(mood, L.T("mood", level.Meaning, Math.Round(sel.Percent), Metrics.OfWhat(metric)));
        }

        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        grid.Children.Add(chip);
        grid.Children.Add(info);
        if (mood is not null) { Grid.SetColumn(mood, 2); grid.Children.Add(mood); }

        // Angosto: el texto pasa abajo de la pantallita para no quedar apretado.
        void Arrange(double width)
        {
            bool narrow = IsFull && width < 320;
            Grid.SetRow(info, narrow ? 1 : 0);
            Grid.SetColumn(info, narrow ? 0 : 1);
            Grid.SetColumnSpan(info, narrow ? 3 : 1);
            info.Margin = narrow ? new Thickness(0, 8, 0, 0) : new Thickness(12, 0, 8, 0);
        }
        Arrange(double.MaxValue);
        grid.SizeChanged += (_, e) => Arrange(e.NewSize.Width);
        return grid;
    }

    /// <summary>"Límite alcanzado" al 100 %; "Cerca del límite" de 80 a 99 % (o si la API ya avisa); si no, según el %.</summary>
    private static string Status(UsageSnapshot s)
    {
        var limits = new[] { s.FiveHour, s.SevenDay }.Concat(s.PerModel).OfType<UsageLimit>().ToList();
        if (limits.Any(l => l.Percent >= 100)) return L.T("status.full");
        if (limits.Any(l => IsCritical(l.Severity) || l.Severity == "warning")) return L.T("status.near");
        return UsageLevel.StatusFor(s.Worst);
    }

    /// <summary>Lo que queda, o cuándo se reinicia si ya se agotó.</summary>
    private static string Subtitle(UsageLimit sel, string metric)
    {
        if (sel.Percent < 100) return L.T("left", 100 - (int)Math.Round(sel.Percent), Metrics.OfWhat(metric));
        return sel.ResetsAt is { } r ? L.Resets(r) : L.T("reached");
    }

    private static bool IsCritical(string? sev) => sev is "critical" or "error" or "exceeded" or "limited";

    // ---------- Secciones ----------

    private void AddSection(SectionPref section, UsageSnapshot? snap)
    {
        var box = new StackPanel { Background = Brushes.Transparent };
        _target = box;
        switch (section.Id)
        {
            case Sections.Usage when snap is not null: AddUsage(snap, full: true); break;
            case Sections.Models: AddModels(); break;
            case Sections.Breakdown when snap is not null: AddBreakdown(snap); break;
            case Sections.Projects: AddProjects(); break;
        }
        _target = _body;
        if (box.Children.Count == 0) return;

        var name = L.T("sec." + section.Id);
        var eye = EyeButton(L.T("item.hide", name), () =>
        {
            section.Visible = false;
            _actions.Apply();
        });
        eye.HorizontalAlignment = HorizontalAlignment.Right;
        eye.VerticalAlignment = VerticalAlignment.Top;
        // Con título va junto a él; la de uso no tiene, así que va en el hueco sobre su primer renglón.
        eye.Margin = new Thickness(0, section.Id == Sections.Usage ? -4 : 17, 0, 0);
        var panel = new Panel { Children = { box, eye } };
        RevealOnHover(panel, eye, null);
        _body.Children.Add(panel);
    }

    private void AddAllHidden()
    {
        var button = new Button
        {
            Content = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                Children = { new LineIcon(IconKind.Eye, _p.AccentText), Text(L.T("items.open"), 12, _p.AccentText) },
            },
            Padding = new Thickness(8, 4),
            Background = Brushes.Transparent,
            BorderBrush = Palette.Brush(_p.Border),
            BorderThickness = new Thickness(1),
        };
        button.Click += (_, _) => _actions.OpenSettings(3);
        _body.Children.Add(Wrap(L.T("items.allhidden"), 12, _p.Muted, new Thickness(0, 14, 0, 6)));
        _body.Children.Add(button);
    }

    private bool Shows(string key) => !_settings.Hidden.Contains(key);

    private void Hide(string key)
    {
        _settings.Hidden.Add(key);
        _actions.Apply();
    }

    private Button EyeButton(string tip, Action click)
    {
        var b = IconButton(IconKind.EyeOff, tip, _p.Muted, click);
        b.Content = new LineIcon(IconKind.EyeOff, _p.Muted, 13);
        b.Width = 18;
        b.Height = 18;
        b.MinHeight = 0;
        b.Opacity = 0; // aparece al pasar el mouse o al llegar con el teclado
        return b;
    }

    private static void RevealOnHover(Control area, Button eye, Control? covered)
    {
        void Show()
        {
            bool on = area.IsPointerOver || eye.IsFocused;
            eye.Opacity = on ? 1 : 0;
            if (covered is not null) covered.Opacity = on ? 0 : 1;
        }
        area.PointerEntered += (_, _) => Show();
        area.PointerExited += (_, _) => Show();
        eye.GotFocus += (_, _) => Show();
        eye.LostFocus += (_, _) => Show();
    }

    /// <summary>
    /// Celda del ícono de un renglón: al pasar el mouse se vuelve el ojo para ocultarlo, y el menú contextual
    /// del renglón ofrece lo mismo.
    /// </summary>
    private Panel Glyph(Control area, Control glyph, string key, string label)
    {
        var tip = L.T("item.hide", label);
        var eye = EyeButton(tip, () => Hide(key));
        eye.HorizontalAlignment = HorizontalAlignment.Left;
        eye.Margin = new Thickness(-2, 0, 0, 0);
        glyph.HorizontalAlignment = HorizontalAlignment.Left;
        RevealOnHover(area, eye, glyph);

        var menu = new ContextMenu();
        menu.Opening += (_, _) =>
        {
            var items = MenuEntry.Controls([new MenuEntry(() => tip, () => IconKind.EyeOff, () => Hide(key)), MenuEntry.Line,
                .. _actions.Menu()], _p.Muted);
            menu.ItemsSource = items;
        };
        area.ContextMenu = menu;
        return new Panel { Children = { glyph, eye }, VerticalAlignment = VerticalAlignment.Center };
    }

    private void AddUsage(UsageSnapshot s, bool full)
    {
        var metric = _settings.Metric;
        if (s.FiveHour is { } f && Shows(Items.Session))
            AddLimit(Items.Session, f, L.LimitName(f), _p.Scale(f.Percent), IconKind.Clock, metric == Metrics.Session);
        if (s.SevenDay is { } d)
        {
            var pace = Pace.For(d, DateTimeOffset.Now);
            if (Shows(Items.Weekly))
                AddLimit(Items.Weekly, d, full ? L.LimitName(d) : L.T("limit.week"), _p.Weekly, IconKind.Calendar,
                    metric == Metrics.Weekly, pace?.Allowed);
            if (pace is not null && Shows(Items.Pace)) AddPace(pace, full);
        }
        foreach (var m in s.PerModel.Where(m => Shows(Items.Limit(m.Name))))
            AddLimit(Items.Limit(m.Name), m, L.LimitName(m), _p.Weekly, IconKind.Chip, false);
    }

    private void AddLimit(string key, UsageLimit l, string name, Color fill, IconKind icon, bool measured, double? marker = null)
    {
        if (IsCritical(l.Severity)) fill = _p.BarCritical;
        else if (l.Severity == "warning") fill = _p.BarWarning;

        var block = new StackPanel { Background = Brushes.Transparent, Margin = new Thickness(0, 14, 0, 0) };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*,Auto") };
        var glyph = Glyph(block, new LineIcon(icon, _p.Muted), key, L.LimitName(l));
        var pct = Text($"{(int)Math.Round(l.Percent)} %", 12.5, _p.Text);
        pct.Margin = new Thickness(8, 0, 0, 0);
        var nameRow = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left };
        if (measured)
        {
            // Marca discreta del límite que se está midiendo.
            var dot = new Avalonia.Controls.Shapes.Ellipse { Width = 5, Height = 5, Fill = Palette.Brush(_p.AccentText), Margin = new Thickness(6, 0, 0, 0) };
            DockPanel.SetDock(dot, Dock.Right);
            nameRow.Children.Add(dot);
        }
        nameRow.Children.Add(Text(name, 12.5, _p.Text));
        Grid.SetColumn(nameRow, 1);
        Grid.SetColumn(pct, 2);
        row.Children.AddRange([glyph, nameRow, pct]);
        block.Children.Add(row);
        block.Children.Add(new UsageBar(l.Percent, _p.Readable(fill, 3), _p.Track, 7, marker, _p.Text) { Margin = new Thickness(0, 1, 0, 0) });
        if (l.ResetsAt is { } r) block.Children.Add(Wrap(L.Resets(r), 11, _p.Muted));
        _target.Children.Add(block);
    }

    private void AddPace(PaceInfo p, bool full)
    {
        var color = _p.Readable(Palette.From(Pace.ColorFor(p.State)));
        var text = new StackPanel { Spacing = 1 };
        var head = Wrap(full ? L.T("pace.title", Pace.ShortName(p.State), p.Day)
            : L.T("pace.short", Pace.ShortName(p.State), p.Used, p.Allowed), 11.5, color);
        head.FontWeight = FontWeight.SemiBold;
        text.Children.Add(head);
        if (full)
        {
            text.Children.Add(Wrap(L.T("pace.detail", p.Allowed, p.Used), 11, _p.Muted));
            text.Children.Add(Wrap(L.T("pace.detail2", p.Remaining, p.DailyAverage, Pace.DailyQuota), 11, _p.Muted));
        }
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*"), Margin = new Thickness(0, 4, 0, 0), Background = Brushes.Transparent };
        var dot = new Avalonia.Controls.Shapes.Ellipse { Width = 7, Height = 7, Fill = Palette.Brush(color), Margin = new Thickness(3, 0, 0, 0) };
        var glyph = Glyph(row, dot, Items.Pace, L.T("item.pace"));
        glyph.VerticalAlignment = VerticalAlignment.Top;
        glyph.Height = 16;
        Grid.SetColumn(text, 1);
        row.Children.AddRange([glyph, text]);
        _target.Children.Add(row);
    }

    private void AddHeading(string text)
    {
        _target.Children.Add(new Border { Height = 1, Background = Palette.Brush(_p.Separator), Margin = new Thickness(0, 12, 0, 8) });
        var t = Wrap(text, 11.5, _p.AccentText, new Thickness(0, 0, 22, 3)); // deja sitio al ojo
        t.FontWeight = FontWeight.SemiBold;
        _target.Children.Add(t);
    }

    /// <summary>Renglón compacto: ícono (u ojo) en la primera columna y lo demás en las siguientes.</summary>
    private void AddRow(string columns, IconKind icon, string key, string label, params Control[] cells)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22," + columns), MinHeight = 22, Background = Brushes.Transparent };
        row.Children.Add(Glyph(row, new LineIcon(icon, _p.Muted), key, label));
        for (int i = 0; i < cells.Length; i++)
        {
            Grid.SetColumn(cells[i], i + 1);
            cells[i].VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(cells[i]);
        }
        _target.Children.Add(row);
    }

    private TextBlock Right(string text, Color color)
    {
        var t = Text(text, 12, color);
        t.TextAlignment = TextAlignment.Right;
        return t;
    }

    private void AddModels()
    {
        var models = Items.Models(_monitor.Projects, _settings.Hidden).ToList();
        if (models.Count == 0) return;
        AddHeading(L.T("models"));
        foreach (var m in models)
        {
            var label = m.Name.Length == 0 ? L.T("share.other") : m.Name;
            var name = Text(label, 12, _p.Text);
            ToolTip.SetTip(name, label);
            var bar = new UsageBar(m.Percent, _p.Readable(_p.Accent, 3), _p.Track, 5) { Margin = new Thickness(8, 0, 0, 0) };
            var pct = m.Percent < 1 ? "< 1 %" : $"{(int)Math.Round(m.Percent)} %";
            AddRow("84,*,44,50", IconKind.Chip, Items.Model(m.Name), label, name, bar, Right(pct, _p.Text),
                Right(ProjectUsage.Format(m.Tokens), _p.Muted));
        }
        _target.Children.Add(Wrap(L.T("models.note"), 11, _p.Muted, new Thickness(0, 3, 0, 0)));
    }

    private void AddBreakdown(UsageSnapshot s)
    {
        var shares = Items.Shares(s, _settings.Hidden).ToList();
        if (shares.Count == 0) return;
        AddHeading(L.T("breakdown"));
        foreach (var share in shares)
        {
            var bar = new UsageBar(share.Percent, _p.Readable(_p.Accent, 3), _p.Track, 5) { Margin = new Thickness(8, 0, 0, 0) };
            AddRow("92,*,44", LineIcon.ForShare(share.Key), Items.Share(share), L.ShareName(share), Text(L.ShareName(share), 12, _p.Text),
                bar, Right($"{(int)Math.Round(share.Percent)} %", _p.Muted));
        }
    }

    private void AddProjects()
    {
        if (_monitor.Projects is not { } pr) return;
        var top = Items.Projects(pr, _settings.Hidden).ToList();
        bool allHidden = top.Count == 0 && pr.Rows.Any(x => x.Today > 0);
        if (allHidden && pr.RemoteProblem is null) return;
        AddHeading(L.T("projects"));
        if (top.Count == 0 && !allHidden) _target.Children.Add(Wrap(L.T("projects.none"), 11.5, _p.Muted, new Thickness(22, 0, 0, 0)));
        foreach (var p in top)
        {
            // El equipo siempre se ve completo; el nombre del proyecto se recorta si no cabe.
            var machine = Text(p.Machine, 11, _p.Muted);
            machine.Margin = new Thickness(6, 0, 0, 0);
            machine.VerticalAlignment = VerticalAlignment.Center;
            var name = Text(p.Name, 12, _p.Text);
            ToolTip.SetTip(name, p.Name);
            var cell = new DockPanel { HorizontalAlignment = HorizontalAlignment.Left };
            DockPanel.SetDock(machine, Dock.Right);
            cell.Children.AddRange([machine, name]);
            AddRow("*,Auto", IconKind.Terminal, Items.Project(p), p.Name, cell, Right(ProjectUsage.Format(p.Today), _p.Muted));
        }
        if (pr.RemoteProblem is { } problem)
        {
            var warn = Wrap(L.T("remote.offline", problem), 11, _p.Muted);
            var icon = new LineIcon(IconKind.Warning, _p.Muted, 12) { Margin = new Thickness(0, 0, 10, 0) };
            DockPanel.SetDock(icon, Dock.Left);
            _target.Children.Add(new DockPanel { Margin = new Thickness(1, 2, 0, 0), Children = { icon, warn } });
        }
    }

    // ---------- Texto ----------

    private static TextBlock Text(string text, double size, Color color) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = Palette.Brush(color),
        TextTrimming = TextTrimming.CharacterEllipsis,
    };

    private static TextBlock Wrap(string text, double size, Color color, Thickness margin = default) => new()
    {
        Text = text,
        FontSize = size,
        Foreground = Palette.Brush(color),
        TextWrapping = TextWrapping.Wrap,
        Margin = margin,
    };
}
