using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace Tokenizate.Ui;

internal sealed record WidgetActions(Action Apply, Action OpenSettings, Action Refresh, Func<List<MenuEntry>> Menu);

/// <summary>Contenido del widget: encabezado, cuerpo con desplazamiento y pie. Se reconstruye al cambiar algo.</summary>
internal sealed class WidgetView
{
    private const double Pad = 16;

    private readonly AppSettings _settings;
    private readonly UsageMonitor _monitor;
    private readonly WidgetActions _actions;
    private readonly ContentControl _header = new();
    private readonly ContentControl _footer = new();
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
        Root = new Border { CornerRadius = new CornerRadius(16), BorderThickness = new Thickness(1), Child = grid };
    }

    /// <summary>Altura que ocuparía todo sin desplazamiento.</summary>
    public double DesiredHeight => _header.DesiredSize.Height + _body.DesiredSize.Height + _footer.DesiredSize.Height + 2;

    private bool IsFull => _settings.Mode == AppSettings.Full;

    public void Rebuild()
    {
        _p = Palette.Resolve(_settings.Theme, _settings.Colors);
        var alpha = (byte)Math.Round(255 * (100 - _settings.Transparency) / 100.0);
        // Solo el fondo es translúcido: textos y barras quedan sólidos.
        Root.Background = Palette.Brush(Color.FromArgb(alpha, _p.Background.R, _p.Background.G, _p.Background.B));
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
        var snap = _monitor.Snapshot;
        _body.Children.Add(Hero(snap));
        if (_monitor.Error is { } error && snap is not null)
            _body.Children.Add(Wrap(error, 11.5, _p.Error, new Thickness(0, 8, 0, 0)));

        if (!IsFull)
        {
            if (snap is not null) AddUsage(snap, full: false);
        }
        else
        {
            foreach (var section in _settings.Sections.Where(x => x.Visible))
            {
                switch (section.Id)
                {
                    case Sections.Usage when snap is not null: AddUsage(snap, full: true); break;
                    case Sections.Models: AddModels(); break;
                    case Sections.Breakdown when snap is not null: AddBreakdown(snap); break;
                    case Sections.Projects: AddProjects(); break;
                }
            }
        }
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
        buttons.Children.Add(IconButton(IconKind.Gear, L.T("btn.settings"), _p.Muted, _actions.OpenSettings));
        buttons.Children.Add(IconButton(IconKind.Refresh, L.T("menu.refresh"), _p.Muted, _actions.Refresh));
        buttons.Children.Add(IconButton(_settings.Pinned ? IconKind.PinOn : IconKind.PinOff, L.T(_settings.Pinned ? "pin.on" : "pin.off"),
            _settings.Pinned ? _p.Accent : _p.Muted, () =>
            {
                _settings.Pinned = !_settings.Pinned;
                _actions.Apply();
            }));

        var title = new TextBlock { FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis };
        title.Inlines!.Add(new Avalonia.Controls.Documents.Run("Tokenízate") { FontWeight = FontWeight.SemiBold });
        title.Inlines.Add(new Avalonia.Controls.Documents.Run("-meter") { Foreground = Palette.Brush(_p.Accent) });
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
            Foreground = Palette.Brush(_p.Accent),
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
        var digits = sel is null ? Color.FromRgb(174, 184, 198) : Palette.From(UsageLevel.ColorFor(sel.Percent));

        var tag = Text(L.T("measuring", Metrics.Tag(metric)), 10, _p.Accent);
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
            mood = Mood.View(level, 44, digits);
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

    private void AddUsage(UsageSnapshot s, bool full)
    {
        var metric = _settings.Metric;
        if (s.FiveHour is { } f)
            AddLimit(f, L.LimitName(f), Palette.From(UsageLevel.ColorFor(f.Percent)), IconKind.Clock, metric == Metrics.Session);
        if (s.SevenDay is { } d)
        {
            var pace = Pace.For(d, DateTimeOffset.Now);
            AddLimit(d, full ? L.LimitName(d) : L.T("limit.week"), _p.Weekly, IconKind.Calendar, metric == Metrics.Weekly, pace?.Allowed);
            if (pace is not null) AddPace(pace, full);
        }
        foreach (var m in s.PerModel) AddLimit(m, L.LimitName(m), _p.Weekly, IconKind.Chip, false);
    }

    private void AddLimit(UsageLimit l, string name, Color fill, IconKind icon, bool measured, double? marker = null)
    {
        if (IsCritical(l.Severity)) fill = _p.BarCritical;
        else if (l.Severity == "warning") fill = _p.BarWarning;

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22,*,Auto"), Margin = new Thickness(0, 14, 0, 0) };
        var nameText = Text(name, 12.5, _p.Text);
        var glyph = new LineIcon(icon, _p.Muted) { HorizontalAlignment = HorizontalAlignment.Left };
        var pct = Text($"{(int)Math.Round(l.Percent)} %", 12.5, _p.Text);
        pct.Margin = new Thickness(8, 0, 0, 0);
        var nameRow = new DockPanel();
        if (measured)
        {
            // Marca discreta del límite que se está midiendo.
            var dot = new Avalonia.Controls.Shapes.Ellipse { Width = 5, Height = 5, Fill = Palette.Brush(_p.Accent), Margin = new Thickness(6, 0, 0, 0) };
            DockPanel.SetDock(dot, Dock.Right);
            nameRow.Children.Add(dot);
        }
        nameRow.HorizontalAlignment = HorizontalAlignment.Left;
        nameRow.Children.Add(nameText);
        Grid.SetColumn(nameRow, 1);
        Grid.SetColumn(pct, 2);
        row.Children.AddRange([glyph, nameRow, pct]);
        _body.Children.Add(row);
        _body.Children.Add(new UsageBar(l.Percent, _p.Readable(fill, 3), _p.Track, 7, marker, _p.Text) { Margin = new Thickness(0, 1, 0, 0) });
        if (l.ResetsAt is { } r) _body.Children.Add(Wrap(L.Resets(r), 11, _p.Muted));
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
        var dot = new Avalonia.Controls.Shapes.Ellipse
        {
            Width = 7, Height = 7, Fill = Palette.Brush(color),
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(3, 4, 10, 0),
        };
        DockPanel.SetDock(dot, Dock.Left);
        _body.Children.Add(new DockPanel { Margin = new Thickness(0, 4, 0, 0), Children = { dot, text } });
    }

    private void AddHeading(string text)
    {
        _body.Children.Add(new Border { Height = 1, Background = Palette.Brush(_p.Separator), Margin = new Thickness(0, 12, 0, 8) });
        var t = Wrap(text, 11.5, _p.Accent, new Thickness(0, 0, 0, 3));
        t.FontWeight = FontWeight.SemiBold;
        _body.Children.Add(t);
    }

    /// <summary>Renglón compacto: ícono en la primera columna y lo demás en las siguientes.</summary>
    private void AddRow(string columns, IconKind icon, params Control[] cells)
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("22," + columns), MinHeight = 22 };
        row.Children.Add(new LineIcon(icon, _p.Muted) { HorizontalAlignment = HorizontalAlignment.Left });
        for (int i = 0; i < cells.Length; i++)
        {
            Grid.SetColumn(cells[i], i + 1);
            cells[i].VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(cells[i]);
        }
        _body.Children.Add(row);
    }

    private TextBlock Right(string text, Color color)
    {
        var t = Text(text, 12, color);
        t.TextAlignment = TextAlignment.Right;
        return t;
    }

    private void AddModels()
    {
        if (_monitor.Projects?.Models is not { Count: > 0 } models) return;
        AddHeading(L.T("models"));
        foreach (var m in models)
        {
            var name = Text(m.Name.Length == 0 ? L.T("share.other") : m.Name, 12, _p.Text);
            ToolTip.SetTip(name, name.Text);
            var bar = new UsageBar(m.Percent, _p.Accent, _p.Track, 5) { Margin = new Thickness(8, 0, 0, 0) };
            var pct = m.Percent < 1 ? "< 1 %" : $"{(int)Math.Round(m.Percent)} %";
            AddRow("84,*,44,50", IconKind.Chip, name, bar, Right(pct, _p.Text), Right(ProjectUsage.Format(m.Tokens), _p.Muted));
        }
        _body.Children.Add(Wrap(L.T("models.note"), 11, _p.Muted, new Thickness(0, 3, 0, 0)));
    }

    private void AddBreakdown(UsageSnapshot s)
    {
        if (s.Breakdown.Count == 0) return;
        AddHeading(L.T("breakdown"));
        foreach (var share in s.Breakdown)
        {
            var bar = new UsageBar(share.Percent, _p.Accent, _p.Track, 5) { Margin = new Thickness(8, 0, 0, 0) };
            AddRow("92,*,44", LineIcon.ForShare(share.Key), Text(L.ShareName(share), 12, _p.Text), bar,
                Right($"{(int)Math.Round(share.Percent)} %", _p.Muted));
        }
    }

    private void AddProjects()
    {
        if (_monitor.Projects is not { } pr) return;
        AddHeading(L.T("projects"));
        var top = pr.Rows.Where(x => x.Today > 0).Take(5).ToList();
        if (top.Count == 0) _body.Children.Add(Wrap(L.T("projects.none"), 11.5, _p.Muted, new Thickness(22, 0, 0, 0)));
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
            AddRow("*,Auto", IconKind.Terminal, cell, Right(ProjectUsage.Format(p.Today), _p.Muted));
        }
        if (pr.RemoteProblem is { } problem)
        {
            var warn = Wrap(L.T("remote.offline", problem), 11, _p.Muted);
            var icon = new LineIcon(IconKind.Warning, _p.Muted, 12) { Margin = new Thickness(0, 0, 10, 0) };
            DockPanel.SetDock(icon, Dock.Left);
            _body.Children.Add(new DockPanel { Margin = new Thickness(1, 2, 0, 0), Children = { icon, warn } });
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
