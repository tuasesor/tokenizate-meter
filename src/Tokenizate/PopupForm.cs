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

    private UsageSnapshot? _snap;
    private string? _error;
    private readonly Button _refresh;
    private readonly Button _quit;
    private readonly Button _widget;

    public event EventHandler? RefreshRequested;
    public event EventHandler? QuitRequested;
    public event EventHandler? WidgetToggleRequested;

    public PopupForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Bg;
        DoubleBuffered = true;
        Font = new Font("Segoe UI", 9.75f);
        Width = 400;
        Height = 330;

        _refresh = MakeButton("Actualizar", primary: false);
        _quit = MakeButton("Salir", primary: false);
        _widget = MakeButton("Ocultar widget", primary: false);
        _refresh.Width = 90;
        _quit.Width = 64;
        _widget.Width = 120;
        _widget.Click += (_, _) => WidgetToggleRequested?.Invoke(this, EventArgs.Empty);
        Controls.Add(_widget);
        _refresh.Click += (_, _) => RefreshRequested?.Invoke(this, EventArgs.Empty);
        _quit.Click += (_, _) => QuitRequested?.Invoke(this, EventArgs.Empty);
        Controls.Add(_refresh);
        Controls.Add(_quit);
        Deactivate += (_, _) => Hide();
    }

    private Button MakeButton(string text, bool primary)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            ForeColor = primary ? Color.FromArgb(11, 18, 32) : Text1,
            BackColor = primary ? Color.FromArgb(76, 141, 255) : Bg,
            Height = 34,
            Width = 96,
            Cursor = Cursors.Hand,
        };
        b.FlatAppearance.BorderColor = Color.FromArgb(70, 78, 92);
        return b;
    }

    public void SetData(UsageSnapshot? snap, string? error)
    {
        _snap = snap ?? _snap;
        _error = error;
        int body = _snap is null ? 40
            : 2 * 48 + _snap.PerModel.Count * 48
              + (_snap.Breakdown.Count > 0 ? 30 + _snap.Breakdown.Count * 26 : 0);
        Height = 150 + body + (_error is null ? 0 : 40) + 60;
        PlaceWindow();
        Invalidate();
    }

    private void PlaceWindow()
    {
        var wa = Screen.PrimaryScreen!.WorkingArea;
        Location = new Point(wa.Right - Width - 12, wa.Bottom - Height - 12);
        _refresh.Location = new Point(Width - 20 - _quit.Width - 8 - _refresh.Width, Height - 48);
        _quit.Location = new Point(Width - 20 - _quit.Width, Height - 48);
        _widget.Location = new Point(_refresh.Left - 8 - _widget.Width, Height - 48);
    }

    public void SetWidgetVisible(bool visible) => _widget.Text = visible ? "Ocultar widget" : "Mostrar widget";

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
        using var big = new Font("Segoe UI Semibold", 11.5f);

        // Barra de marca
        using (var b = new SolidBrush(Bar)) g.FillRectangle(b, 0, 0, Width, 40);
        DrawGauge(g, new RectangleF(18, 12, 16, 16), Accent);
        TextRenderer.DrawText(g, "Tokenízate", bold, new Point(40, 10), Text1);
        var w = TextRenderer.MeasureText("Tokenízate", bold).Width;
        TextRenderer.DrawText(g, "-meter", Font, new Point(40 + w - 6, 11), Accent);
        TextRenderer.DrawText(g, _snap is null ? "Claude" : $"Actualizado {_snap.FetchedAt:t}", small, new Rectangle(0, 12, Width - 18, 20), Muted, TextFormatFlags.Right);

        int y = 52;
        var s = _snap;
        double pct = s?.FiveHour?.Percent ?? 0;
        var color = s is null ? Muted : SevenSegment.ColorFor(pct);

        // Pantallita de reloj con el % de la sesión
        var chip = new RectangleF(20, y, 104, 46);
        using (var path = TrayIconRenderer.RoundRect(chip, 8))
        using (var b = new SolidBrush(Color.FromArgb(11, 13, 16))) g.FillPath(b, path);
        var text = s is null ? "--" : ((int)Math.Round(pct)).ToString().PadLeft(3, ' ');
        SevenSegment.DrawText(g, text, new RectangleF(chip.X + 8, chip.Y + 8, chip.Width - 30, chip.Height - 16), color);
        TextRenderer.DrawText(g, "%", big, new Point((int)chip.Right - 24, (int)chip.Y + 12), color);

        TextRenderer.DrawText(g, s is null ? "Sin datos" : Status(s), big, new Point(136, y + 4), Text1);
        var sub = s?.FiveHour is null ? "Esperando la primera lectura…" : $"Te queda {100 - (int)Math.Round(pct)} % de la sesión actual";
        TextRenderer.DrawText(g, sub, small, new Point(137, y + 26), Muted);
        y += 66;

        if (_error is not null)
        {
            TextRenderer.DrawText(g, _error, small, new Rectangle(20, y, Width - 40, 36), Color.FromArgb(255, 170, 150), TextFormatFlags.WordBreak);
            y += 40;
        }

        if (s is not null)
        {
            if (s.FiveHour is { } f) { DrawLimit(g, f, SeverityColor(f.Severity) ?? color, y); y += 48; }
            if (s.SevenDay is { } d) { DrawLimit(g, d, SeverityColor(d.Severity) ?? Weekly, y); y += 48; }
            foreach (var m in s.PerModel) { DrawLimit(g, m, SeverityColor(m.Severity) ?? Weekly, y); y += 48; }

            if (s.Breakdown.Count > 0)
            {
                y += 6;
                TextRenderer.DrawText(g, "En qué lo usas · esta semana", small, new Point(20, y), Accent);
                y += 24;
                foreach (var row in s.Breakdown) { DrawShare(g, row, y); y += 26; }
            }
        }

        using var border = new Pen(Color.FromArgb(60, 255, 255, 255));
        g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
    }

    private void DrawLimit(Graphics g, UsageLimit l, Color fill, int y)
    {
        using var f = new Font("Segoe UI", 9.5f);
        TextRenderer.DrawText(g, l.Name, f, new Point(20, y), Text1);
        var right = $"{(int)Math.Round(l.Percent)} %" + (l.ResetsAt is { } r ? $" · reinicia {FormatReset(r)}" : "");
        TextRenderer.DrawText(g, right, f, new Rectangle(0, y, Width - 20, 20), Muted, TextFormatFlags.Right);
        var track = new RectangleF(20, y + 24, Width - 40, 6);
        using (var p = TrayIconRenderer.RoundRect(track, 3)) using (var b = new SolidBrush(Track)) g.FillPath(b, p);
        var filled = track with { Width = Math.Max(6, track.Width * (float)(l.Percent / 100)) };
        using (var p = TrayIconRenderer.RoundRect(filled, 3)) using (var b = new SolidBrush(fill)) g.FillPath(b, p);
    }

    /// <summary>Barrita compacta: nombre a la izquierda, % a la derecha y barra en medio.</summary>
    private void DrawShare(Graphics g, UsageShare row, int y)
    {
        using var f = new Font("Segoe UI", 9f);
        TextRenderer.DrawText(g, row.Name, f, new Point(20, y), Text1);
        TextRenderer.DrawText(g, $"{(int)Math.Round(row.Percent)} %", f, new Rectangle(0, y, Width - 20, 18), Muted, TextFormatFlags.Right);
        var track = new RectangleF(130, y + 7, Width - 130 - 64, 5);
        using (var p = TrayIconRenderer.RoundRect(track, 2.5f)) using (var b = new SolidBrush(Track)) g.FillPath(b, p);
        if (row.Percent <= 0) return;
        var filled = track with { Width = Math.Max(5, track.Width * (float)(row.Percent / 100)) };
        using (var p = TrayIconRenderer.RoundRect(filled, 2.5f)) using (var b = new SolidBrush(Accent)) g.FillPath(b, p);
    }

    /// <summary>Si la API trae severidad, manda sobre el cálculo por porcentaje.</summary>
    private static string Status(UsageSnapshot s)
    {
        var sev = new[] { s.FiveHour?.Severity, s.SevenDay?.Severity }.Concat(s.PerModel.Select(m => m.Severity));
        if (sev.Any(IsCritical)) return "Límite alcanzado o casi";
        if (sev.Any(x => x == "warning")) return "Cerca del límite";
        return SevenSegment.StatusFor(s.Worst);
    }

    internal static bool IsCritical(string? sev) => sev is "critical" or "error" or "exceeded" or "limited";

    internal static Color? SeverityColor(string? sev) =>
        IsCritical(sev) ? Color.FromArgb(240, 80, 70)
        : sev == "warning" ? Color.FromArgb(245, 150, 50)
        : null;

    private static string FormatReset(DateTimeOffset r) =>
        r.Date == DateTimeOffset.Now.Date ? r.ToString("h:mm tt") : r.ToString("ddd h:mm tt");

    private static void DrawGauge(Graphics g, RectangleF r, Color c)
    {
        using var pen = new Pen(c, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawArc(pen, r.X, r.Y + 2, r.Width, r.Height, 180, 180);
        g.DrawLine(pen, r.X + r.Width / 2, r.Y + r.Height / 2 + 2, r.X + r.Width * 0.78f, r.Y + r.Height * 0.2f + 2);
    }
}
