using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Tokenizate;

/// <summary>Ventana de detalle que aparece sobre la bandeja al hacer clic en el ícono.</summary>
public sealed class PopupForm : Form
{
    private static readonly Color Bg = Color.FromArgb(31, 37, 48);
    private static readonly Color Bar = Color.FromArgb(24, 29, 38);
    private static readonly Color Track = Color.FromArgb(51, 59, 73);
    private static readonly Color Muted = Color.FromArgb(174, 184, 198);
    private static readonly Color Text1 = Color.FromArgb(242, 244, 248);
    private static readonly Color Accent = Color.FromArgb(156, 195, 255);
    private static readonly Color Weekly = Color.FromArgb(127, 178, 255);
    private static readonly Color Selected = Color.FromArgb(76, 141, 255);
    private static readonly Color Warn = Color.FromArgb(245, 150, 50);

    private const int SettingsHeight = 124; // sección de ajustes sobre los botones
    private const int FooterHeight = 26;    // "Developed by" bajo los botones
    private const int PaceHeight = 60;      // "Ritmo semanal" bajo la barra semanal

    private readonly Settings _settings;
    private UsageSnapshot? _snap;
    private ProjectReport? _projects;
    private string? _error;
    private bool _syncing;

    private readonly Button _refresh;
    private readonly Button _quit;
    private readonly Button _widget;
    private readonly Button _tabSession;
    private readonly Button _tabWeekly;
    private readonly CheckBox _white;
    private readonly TrackBar _trans;
    private readonly Label _transValue;
    private readonly Label _measureLabel;
    private readonly Label _transLabel;
    private readonly PictureBox _mood;
    private readonly LinkLabel _dev;
    private bool _widgetVisible = true;
    private readonly ToolTip _tip = new() { InitialDelay = 200 };
    private Mood.Level? _moodLevel;

    public event EventHandler? RefreshRequested;
    public event EventHandler? QuitRequested;
    public event EventHandler? WidgetToggleRequested;
    /// <summary>Cambió la medición, el modo blanco o la transparencia (ya guardado en settings).</summary>
    public event EventHandler? SettingsChanged;

    public PopupForm(Settings settings)
    {
        _settings = settings;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Bg;
        DoubleBuffered = true;
        Font = new Font("Segoe UI", 9.75f);
        Width = 400;
        Height = 330;

        _refresh = MakeButton("", 108);
        _quit = MakeButton("", 82);
        _widget = MakeButton("", 138);
        SetIcon(_refresh, (g, r) => LineIcons.Refresh(g, r, Muted, 1.5f));
        SetIcon(_quit, (g, r) => LineIcons.Exit(g, r, Muted, 1.5f));
        SetIcon(_widget, (g, r) => LineIcons.Eye(g, r, Muted, crossed: true, 1.5f));
        _refresh.Click += (_, _) => RefreshRequested?.Invoke(this, EventArgs.Empty);
        _quit.Click += (_, _) => QuitRequested?.Invoke(this, EventArgs.Empty);
        _widget.Click += (_, _) => WidgetToggleRequested?.Invoke(this, EventArgs.Empty);

        // Ajustes
        _measureLabel = MakeLabel("");
        _tabSession = MakeButton("", 128);
        _tabWeekly = MakeButton("", 96);
        _tabSession.Height = _tabWeekly.Height = 28;
        _tabSession.Click += (_, _) => SetMetric(Metrics.Session);
        _tabWeekly.Click += (_, _) => SetMetric(Metrics.Weekly);

        _white = new CheckBox
        {
            ForeColor = Text1,
            BackColor = Bg,
            FlatStyle = FlatStyle.Flat,
            AutoSize = true,
            Cursor = Cursors.Hand,
        };
        _white.CheckedChanged += (_, _) =>
        {
            if (_syncing) return;
            _settings.WidgetWhite = _white.Checked;
            Changed();
        };

        _transLabel = MakeLabel("");
        _trans = new TrackBar
        {
            Minimum = 0,
            Maximum = 90,
            TickFrequency = 10,
            SmallChange = 5,
            LargeChange = 10,
            TickStyle = TickStyle.None,
            AutoSize = false,
            Height = 28,
            Width = 140,
            BackColor = Bg,
        };
        _transValue = MakeLabel("");
        _trans.ValueChanged += (_, _) =>
        {
            _transValue.Text = $"{_trans.Value} %";
            if (_syncing) return;
            _settings.WidgetTransparency = _trans.Value;
            Changed();
        };

        _mood = new PictureBox { Size = new Size(44, 44), SizeMode = PictureBoxSizeMode.Zoom, BackColor = Bg, Visible = false };
        Controls.Add(_mood);

        // Pie: "Developed by: Del-Angel Tecnologías Informáticas" con enlace al sitio.
        _dev = new LinkLabel
        {
            Text = L.DevelopedBy + L.Company,
            AutoSize = true,
            BackColor = Bg,
            ForeColor = Muted,
            LinkColor = Accent,
            ActiveLinkColor = Text1,
            VisitedLinkColor = Accent,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Font = new Font("Segoe UI", 8.5f),
            LinkArea = new LinkArea(L.DevelopedBy.Length, L.Company.Length),
        };
        _dev.LinkClicked += (_, _) => L.OpenCompanySite();
        Controls.Add(_dev);
        Controls.AddRange([_refresh, _quit, _widget, _measureLabel, _tabSession, _tabWeekly, _white, _transLabel, _trans, _transValue]);
        Deactivate += (_, _) => Hide();
        SyncSettings();
    }

    private Button MakeButton(string text, int width)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            ForeColor = Text1,
            BackColor = Bg,
            Height = 34,
            Width = width,
            Cursor = Cursors.Hand,
        };
        b.FlatAppearance.BorderColor = Color.FromArgb(70, 78, 92);
        return b;
    }

    private Label MakeLabel(string text) => new()
    {
        Text = text,
        ForeColor = Muted,
        BackColor = Bg,
        AutoSize = true,
        Font = new Font("Segoe UI", 9f),
    };

    private void SetMetric(string metric)
    {
        if (_settings.Metric == metric) return;
        _settings.Metric = metric;
        Changed();
    }

    private void Changed()
    {
        _settings.Save();
        SyncSettings();
        SettingsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Refleja en los controles lo que hay en settings (también si cambió desde el menú).</summary>
    public void SyncSettings()
    {
        _syncing = true;
        try
        {
            StyleTab(_tabSession, _settings.Metric == Metrics.Session);
            StyleTab(_tabWeekly, _settings.Metric == Metrics.Weekly);
            _white.Checked = _settings.WidgetWhite;
            _trans.Value = Math.Clamp(_settings.WidgetTransparency, _trans.Minimum, _trans.Maximum);
            _transValue.Text = $"{_trans.Value} %";
            ApplyLanguage();
        }
        finally { _syncing = false; }
        UpdateMood();
        Invalidate();
    }

    /// <summary>Textos de los controles en el idioma activo.</summary>
    private void ApplyLanguage()
    {
        _refresh.Text = L.T("btn.refresh");
        _quit.Text = L.T("btn.quit");
        _widget.Text = L.T(_widgetVisible ? "btn.hide" : "btn.show");
        _measureLabel.Text = L.T("measure");
        _tabSession.Text = L.T("limit.session");
        _tabWeekly.Text = L.T("limit.weekly");
        _white.Text = L.T("white");
        _transLabel.Text = L.T("transparency");
        _tip.SetToolTip(_dev, L.T("link.tip"));
        PlaceWindow();
    }

    private static void StyleTab(Button b, bool on)
    {
        b.BackColor = on ? Selected : Bg;
        b.ForeColor = on ? Color.FromArgb(11, 18, 32) : Text1;
        b.FlatAppearance.BorderColor = on ? Selected : Color.FromArgb(70, 78, 92);
    }

    public void SetData(UsageSnapshot? snap, string? error)
    {
        _snap = snap ?? _snap;
        _error = error;
        int body = _snap is null ? 40
            : 2 * 48 + _snap.PerModel.Count * 48
              + (_snap.Breakdown.Count > 0 ? 30 + _snap.Breakdown.Count * 26 : 0)
              + (Pace.For(_snap.SevenDay, DateTimeOffset.Now) is null ? 0 : PaceHeight);
        UpdateMood();
        Height = 166 + body + ProjectsHeight() + ModelsHeight() + (_error is null ? 0 : 40) + SettingsHeight + 60 + FooterHeight;
        PlaceWindow();
        Invalidate();
    }

    private void PlaceWindow()
    {
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width - 12, Math.Max(wa.Top, wa.Bottom - Height - 12)); // si no cabe, que se vea desde arriba
        _quit.Location = new Point(Width - 20 - _quit.Width, ButtonsTop);
        _refresh.Location = new Point(_quit.Left - 8 - _refresh.Width, ButtonsTop);
        _widget.Location = new Point(_refresh.Left - 8 - _widget.Width, ButtonsTop);
        _dev.Location = new Point(20, Height - FooterHeight + 2);

        int top = ButtonsTop - SettingsHeight + 8;
        _measureLabel.Location = new Point(40, top + 6);
        _tabSession.Location = new Point(Math.Max(96, _measureLabel.Right + 8), top);
        _tabWeekly.Location = new Point(_tabSession.Right + 6, top);
        _white.Location = new Point(20, top + 40);
        _transLabel.Location = new Point(40, top + 78);
        _trans.Location = new Point(200, top + 72);
        _transValue.Location = new Point(_trans.Right + 6, top + 78);
        _mood.Location = new Point(Width - 20 - _mood.Width, 50);
    }

    private int ButtonsTop => Height - 48 - FooterHeight;

    public void SetProjects(ProjectReport report)
    {
        _projects = report;
        SetData(null, _error);
    }

    internal static List<ProjectRow> TopProjects(ProjectReport r) => r.Rows.Where(x => x.Today > 0).Take(5).ToList();

    private int ProjectsHeight()
    {
        if (_projects is not { } pr) return 0;
        return 30 + Math.Max(1, TopProjects(pr).Count) * 24 + (pr.RemoteProblem is null ? 0 : 20);
    }

    private int ModelsHeight() => _projects?.Models is { Count: > 0 } m ? 30 + m.Count * 26 + 20 : 0;

    /// <summary>Emoticón de ánimo según el % del límite que se está midiendo.</summary>
    private void UpdateMood()
    {
        var sel = _snap is null ? null : Metrics.Selected(_snap, _settings.Metric);
        if (sel is null) { _mood.Visible = false; return; }
        var level = Mood.For(sel.Percent);
        if (level != _moodLevel)
        {
            var old = _mood.Image;
            _mood.Image = Mood.Render(level, 88, SevenSegment.ColorFor(sel.Percent));
            old?.Dispose();
            _moodLevel = level;
        }
        _tip.SetToolTip(_mood, L.T("mood", level.Meaning, Math.Round(sel.Percent), Metrics.OfWhat(_settings.Metric)));
        _mood.Visible = true;
    }

    public void SetWidgetVisible(bool visible)
    {
        _widgetVisible = visible;
        _widget.Text = L.T(visible ? "btn.hide" : "btn.show");
        SetIcon(_widget, (g, r) => LineIcons.Eye(g, r, Muted, crossed: visible, 1.5f));
    }

    private static void SetIcon(Button b, Action<Graphics, RectangleF> draw)
    {
        var old = b.Image;
        b.Image = LineIcons.ToBitmap(draw);
        b.ImageAlign = ContentAlignment.MiddleLeft;
        b.TextImageRelation = TextImageRelation.ImageBeforeText;
        b.Padding = new Padding(6, 0, 4, 0);
        old?.Dispose();
    }

    public void ShowNearTray()
    {
        PlaceWindow();
        Show();
        Activate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using var bold = new Font("Segoe UI Semibold", 10.5f);
        using var small = new Font("Segoe UI", 8.5f);
        using var smallBold = new Font("Segoe UI Semibold", 8.5f);
        using var tag = new Font("Segoe UI Semibold", 7.5f);
        using var big = new Font("Segoe UI Semibold", 11.5f);

        // Barra de marca
        using (var b = new SolidBrush(Bar)) g.FillRectangle(b, 0, 0, Width, 40);
        LineIcons.Gauge(g, new RectangleF(18, 11, 16, 16), Accent);
        TextRenderer.DrawText(g, "Tokenízate", bold, new Point(40, 10), Text1);
        var w = TextRenderer.MeasureText("Tokenízate", bold).Width;
        TextRenderer.DrawText(g, "-meter", Font, new Point(40 + w - 6, 11), Accent);
        var upd = _snap is null ? "Claude" : L.T("updated", L.Time(_snap.FetchedAt));
        TextRenderer.DrawText(g, upd, small, new Rectangle(0, 12, Width - 18, 20), Muted, TextFormatFlags.Right);
        if (_snap is not null)
        {
            var uw = TextRenderer.MeasureText(g, upd, small).Width;
            LineIcons.Refresh(g, new RectangleF(Width - 18 - uw - 14, 14, 12, 12), Muted, 1.4f);
        }

        // Íconos de la sección de ajustes
        int st = ButtonsTop - SettingsHeight + 8;
        LineIcons.Gauge(g, new RectangleF(20, st + 7, 14, 13), Muted, 1.6f);
        LineIcons.Sliders(g, new RectangleF(20, st + 79, 14, 13), Muted, 1.5f);

        int y = 52;
        var s = _snap;
        var metric = _settings.Metric;
        var sel = s is null ? null : Metrics.Selected(s, metric);
        var other = s is null ? null : Metrics.Other(s, metric);
        double pct = sel?.Percent ?? 0;
        var color = sel is null ? Muted : SevenSegment.ColorFor(pct);

        // Pantallita de reloj con el límite elegido + rótulo debajo
        var chip = new RectangleF(20, y, 104, 46);
        using (var path = TrayIconRenderer.RoundRect(chip, 8))
        using (var b = new SolidBrush(Color.FromArgb(11, 13, 16))) g.FillPath(b, path);
        var text = sel is null ? "--" : ((int)Math.Round(pct)).ToString().PadLeft(3, ' ');
        SevenSegment.DrawText(g, text, new RectangleF(chip.X + 8, chip.Y + 8, chip.Width - 30, chip.Height - 16), color);
        TextRenderer.DrawText(g, "%", big, new Point((int)chip.Right - 24, (int)chip.Y + 12), color);
        TextRenderer.DrawText(g, L.T("measuring", Metrics.Tag(metric)), tag, new Rectangle((int)chip.X, (int)chip.Bottom + 3, (int)chip.Width, 14),
            Accent, TextFormatFlags.HorizontalCenter);

        TextRenderer.DrawText(g, s is null ? L.T("nodata") : Status(s), big, new Point(136, y + 2), Text1);
        var sub = sel is null ? L.T("waiting") : Subtitle(sel, metric);
        TextRenderer.DrawText(g, sub, small, new Point(137, y + 24), Muted);
        if (other is not null && other.Percent >= 80)
            TextRenderer.DrawText(g, $"⚠ {L.LimitName(other)} {(int)Math.Round(other.Percent)} %", smallBold, new Point(137, y + 42), Warn);
        y += 82;

        if (_error is not null)
        {
            TextRenderer.DrawText(g, _error, small, new Rectangle(20, y, Width - 40, 36), Color.FromArgb(255, 170, 150), TextFormatFlags.WordBreak);
            y += 40;
        }

        if (s is not null)
        {
            if (s.FiveHour is { } f) { DrawLimit(g, f, SeverityColor(f.Severity) ?? SevenSegment.ColorFor(f.Percent), y, metric == Metrics.Session, LineIcons.Clock); y += 48; }
            if (s.SevenDay is { } d)
            {
                var pace = Pace.For(d, DateTimeOffset.Now);
                DrawLimit(g, d, SeverityColor(d.Severity) ?? Weekly, y, metric == Metrics.Weekly, LineIcons.Calendar, pace?.Allowed);
                y += 48;
                if (pace is not null) { DrawPace(g, pace, y, small, smallBold); y += PaceHeight; }
            }
            foreach (var m in s.PerModel) { DrawLimit(g, m, SeverityColor(m.Severity) ?? Weekly, y, false, LineIcons.Chip); y += 48; }

            if (s.Breakdown.Count > 0)
            {
                y += 6;
                TextRenderer.DrawText(g, L.T("breakdown"), small, new Point(20, y), Accent);
                y += 24;
                foreach (var row in s.Breakdown) { DrawShare(g, row, y); y += 26; }
            }
        }

        if (_projects is { } pr)
        {
            y += 6;
            TextRenderer.DrawText(g, L.T("projects"), small, new Point(20, y), Accent);
            y += 24;
            var top = TopProjects(pr);
            if (top.Count == 0)
            {
                TextRenderer.DrawText(g, L.T("projects.none"), small, new Point(40, y), Muted);
                y += 24;
            }
            foreach (var row in top)
            {
                using var f9 = new Font("Segoe UI", 9f);
                LineIcons.Terminal(g, new RectangleF(20, y + 3, 14, 12), Muted, 1.5f);
                TextRenderer.DrawText(g, row.Name, f9, new Point(40, y), Text1);
                var nw = TextRenderer.MeasureText(g, row.Name, f9).Width;
                TextRenderer.DrawText(g, row.Machine, small, new Point(40 + nw, y + 1), Muted);
                TextRenderer.DrawText(g, ProjectUsage.Format(row.Today), f9, new Rectangle(0, y, Width - 20, 18), Muted, TextFormatFlags.Right);
                y += 24;
            }
            if (pr.RemoteProblem is { } prob)
            {
                TextRenderer.DrawText(g, "⚠ " + L.T("remote.offline", prob), small, new Point(40, y), Muted);
                y += 20;
            }
        }

        if (_projects?.Models is { Count: > 0 } models)
        {
            y += 6;
            TextRenderer.DrawText(g, L.T("models"), small, new Point(20, y), Accent);
            y += 24;
            foreach (var row in models) { DrawModel(g, row, y); y += 26; }
            using var note = new Font("Segoe UI", 8f);
            TextRenderer.DrawText(g, L.T("models.note"), note, new Point(20, y), Muted);
            y += 20;
        }

        // Separador de la sección de ajustes
        using (var sep = new Pen(Color.FromArgb(55, 255, 255, 255)))
            g.DrawLine(sep, 20, ButtonsTop - SettingsHeight - 2, Width - 20, ButtonsTop - SettingsHeight - 2);

        using var border = new Pen(Color.FromArgb(60, 255, 255, 255));
        g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    /// <summary>Ritmo semanal: estado, tope permitido hasta hoy y lo que queda para hoy.</summary>
    private void DrawPace(Graphics g, PaceInfo p, int y, Font small, Font smallBold)
    {
        var col = Pace.ColorFor(p.State);
        using (var b = new SolidBrush(col)) g.FillEllipse(b, 40, y + 5, 7, 7);
        TextRenderer.DrawText(g, L.T("pace.title", Pace.ShortName(p.State), p.Day), smallBold, new Point(52, y), col);
        TextRenderer.DrawText(g, L.T("pace.detail", p.Allowed, p.Used), small, new Point(52, y + 18), Muted);
        TextRenderer.DrawText(g, L.T("pace.detail2", p.Remaining, p.DailyAverage, Pace.DailyQuota), small, new Point(52, y + 36), Muted);
    }

    private void DrawLimit(Graphics g, UsageLimit l, Color fill, int y, bool measured, Action<Graphics, RectangleF, Color, float> icon,
        double? marker = null)
    {
        using var f = new Font("Segoe UI", 9.5f);
        icon(g, new RectangleF(20, y + 3, 14, 14), Muted, 1.6f);
        var name = L.LimitName(l);
        TextRenderer.DrawText(g, name, f, new Point(40, y), Text1);
        if (measured)
        {
            var nw = TextRenderer.MeasureText(g, name, f).Width;
            using var b = new SolidBrush(Accent);
            g.FillEllipse(b, 40 + nw + 2, y + 7, 5, 5);
        }
        var right = $"{(int)Math.Round(l.Percent)} %" + (l.ResetsAt is { } r ? " · " + L.T("resets.short", L.ShortReset(r)) : "");
        TextRenderer.DrawText(g, right, f, new Rectangle(0, y, Width - 20, 20), Muted, TextFormatFlags.Right);
        var track = new RectangleF(20, y + 24, Width - 40, 6);
        using (var p = TrayIconRenderer.RoundRect(track, 3)) using (var b = new SolidBrush(Track)) g.FillPath(b, p);
        var filled = track with { Width = Math.Max(6, track.Width * (float)(l.Percent / 100)) };
        using (var p = TrayIconRenderer.RoundRect(filled, 3)) using (var b = new SolidBrush(fill)) g.FillPath(b, p);
        if (marker is { } m) DrawMarker(g, track, m, Text1);
    }

    /// <summary>Rayita vertical sobre la barra en la posición del tope permitido hasta hoy.</summary>
    internal static void DrawMarker(Graphics g, RectangleF track, double percent, Color color)
    {
        float x = track.X + track.Width * (float)(Math.Clamp(percent, 0, 100) / 100);
        using var pen = new Pen(color, 2f);
        g.DrawLine(pen, x, track.Y - 4, x, track.Bottom + 4);
    }

    /// <summary>Barrita compacta: nombre a la izquierda, % a la derecha y barra en medio.</summary>
    private void DrawShare(Graphics g, UsageShare row, int y)
    {
        using var f = new Font("Segoe UI", 9f);
        LineIcons.ForShare(row.Key)(g, new RectangleF(20, y + 3, 14, 12), Muted, 1.5f);
        TextRenderer.DrawText(g, L.ShareName(row), f, new Point(40, y), Text1);
        TextRenderer.DrawText(g, $"{(int)Math.Round(row.Percent)} %", f, new Rectangle(0, y, Width - 20, 18), Muted, TextFormatFlags.Right);
        DrawShareBar(g, new RectangleF(130, y + 7, Width - 130 - 64, 5), row.Percent);
    }

    /// <summary>Fila de "Por modelo": nombre, barrita, % del total y tokens.</summary>
    private void DrawModel(Graphics g, ModelRow row, int y)
    {
        using var f = new Font("Segoe UI", 9f);
        LineIcons.Chip(g, new RectangleF(20, y + 2, 14, 14), Muted, 1.5f);
        TextRenderer.DrawText(g, row.Name.Length == 0 ? L.T("share.other") : row.Name, f, new Rectangle(40, y, 96, 18), Text1,
            TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        DrawShareBar(g, new RectangleF(140, y + 7, Width - 140 - 128, 5), row.Percent);
        var pct = row.Percent < 1 ? "< 1 %" : $"{(int)Math.Round(row.Percent)} %";
        TextRenderer.DrawText(g, pct, f, new Rectangle(Width - 124, y, 48, 18), Text1, TextFormatFlags.Right);
        TextRenderer.DrawText(g, ProjectUsage.Format(row.Tokens), f, new Rectangle(Width - 80, y, 60, 18), Muted, TextFormatFlags.Right);
    }

    private static void DrawShareBar(Graphics g, RectangleF track, double percent)
    {
        using (var p = TrayIconRenderer.RoundRect(track, 2.5f)) using (var b = new SolidBrush(Track)) g.FillPath(b, p);
        if (percent <= 0) return;
        var filled = track with { Width = Math.Max(5, track.Width * (float)(percent / 100)) };
        using (var p = TrayIconRenderer.RoundRect(filled, 2.5f)) using (var b = new SolidBrush(Accent)) g.FillPath(b, p);
    }

    /// <summary>"Límite alcanzado" al 100 %; "Cerca del límite" de 80 a 99 % (o si la API ya avisa); si no, según el %.</summary>
    private static string Status(UsageSnapshot s)
    {
        var limits = new[] { s.FiveHour, s.SevenDay }.Concat(s.PerModel).OfType<UsageLimit>().ToList();
        if (limits.Any(l => l.Percent >= 100)) return L.T("status.full");
        if (limits.Any(l => IsCritical(l.Severity) || l.Severity == "warning")) return L.T("status.near");
        return SevenSegment.StatusFor(s.Worst);
    }

    /// <summary>Subtítulo: lo que queda, o cuándo se reinicia si ya se agotó.</summary>
    private static string Subtitle(UsageLimit sel, string metric)
    {
        if (sel.Percent < 100) return L.T("left", 100 - (int)Math.Round(sel.Percent), Metrics.OfWhat(metric));
        return sel.ResetsAt is { } r ? L.Resets(r) : L.T("reached");
    }

    internal static bool IsCritical(string? sev) => sev is "critical" or "error" or "exceeded" or "limited";

    internal static Color? SeverityColor(string? sev) =>
        IsCritical(sev) ? Color.FromArgb(240, 80, 70)
        : sev == "warning" ? Color.FromArgb(245, 150, 50)
        : null;
}
