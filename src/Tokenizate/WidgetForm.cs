using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Tokenizate;

/// <summary>
/// Widget de escritorio: ventana semitransparente que vive detrás de las demás ventanas,
/// como parte del fondo de pantalla. No roba el foco y se puede arrastrar.
/// </summary>
public sealed class WidgetForm : Form
{
    private const int W = 360;
    private const int Pad = 20;
    private const int EdgeMargin = 40;

    private static readonly Color Bg = Color.FromArgb(12, 18, 28);
    private static readonly Color Track = Color.FromArgb(44, 54, 70);
    private static readonly Color Muted = Color.FromArgb(160, 172, 188);
    private static readonly Color Text1 = Color.FromArgb(242, 244, 248);
    private static readonly Color Accent = Color.FromArgb(156, 195, 255);
    private static readonly Color Weekly = Color.FromArgb(127, 178, 255);
    private static readonly Color Sep = Color.FromArgb(40, 255, 255, 255);

    private readonly Settings _settings;
    private readonly System.Windows.Forms.Timer _ageTimer = new() { Interval = 30_000 };
    private UsageSnapshot? _snap;
    private string? _error;

    public WidgetForm(Settings settings)
    {
        _settings = settings;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = false;
        StartPosition = FormStartPosition.Manual;
        BackColor = Bg;
        DoubleBuffered = true;
        Opacity = 0.85;
        Font = new Font("Segoe UI", 9.5f);
        Width = W;
        Height = ComputeHeight();
        Location = InitialLocation();
        ApplyRegion();

        MouseDown += OnDrag;
        _ageTimer.Tick += (_, _) => Invalidate(); // refresca el "hace X min"
        _ageTimer.Start();
    }

    // ---------- Ventana: sin foco, fuera de Alt+Tab y siempre al fondo ----------

    private const int WS_EX_TOOLWINDOW = 0x80;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WM_WINDOWPOSCHANGING = 0x46;
    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 2;
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
    private static readonly IntPtr HWND_BOTTOM = new(1);

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_WINDOWPOSCHANGING)
        {
            // Cada vez que Windows quiera cambiar el orden, lo mandamos al fondo.
            var pos = Marshal.PtrToStructure<WINDOWPOS>(m.LParam);
            if ((pos.flags & SWP_NOZORDER) == 0)
            {
                pos.hwndInsertAfter = HWND_BOTTOM;
                Marshal.StructureToPtr(pos, m.LParam, false);
            }
        }
        base.WndProc(ref m);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        SendToBottom();
    }

    protected override void OnActivated(EventArgs e)
    {
        base.OnActivated(e);
        SendToBottom();
    }

    private void SendToBottom() =>
        SetWindowPos(Handle, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    private void OnDrag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        ReleaseCapture();
        SendMessage(Handle, WM_NCLBUTTONDOWN, HTCAPTION, IntPtr.Zero); // regresa al soltar el mouse
        _settings.WidgetX = Left;
        _settings.WidgetY = Top;
        _settings.Save();
        SendToBottom();
    }

    private Point InitialLocation()
    {
        if (_settings.WidgetX is int x && _settings.WidgetY is int y)
        {
            var r = new Rectangle(x, y, Width, 60);
            if (Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(r))) return new Point(x, y);
        }
        var wa = Screen.PrimaryScreen!.WorkingArea;
        return new Point(wa.Right - W - EdgeMargin, wa.Top + EdgeMargin);
    }

    private void ApplyRegion()
    {
        using var path = TrayIconRenderer.RoundRect(new RectangleF(0, 0, Width, Height), 16);
        var old = Region;
        Region = new Region(path);
        old?.Dispose();
    }

    // ---------- Datos ----------

    public void SetData(UsageSnapshot? snap, string? error)
    {
        _snap = snap ?? _snap;
        _error = error;
        var h = ComputeHeight();
        if (h != Height) { Height = h; ApplyRegion(); }
        Invalidate();
    }

    private int ComputeHeight()
    {
        int h = 76; // encabezado
        if (_snap is null) h += 44;
        else
        {
            if (_snap.FiveHour is not null) h += 60;
            if (_snap.SevenDay is not null) h += 60;
            h += _snap.PerModel.Count * 60;
            if (_snap.Breakdown.Count > 0) h += 18 + 26 + _snap.Breakdown.Count * 24;
        }
        if (_error is not null && _snap is not null) h += 34;
        h += 18 + 34; // separador + pie
        return h;
    }

    // ---------- Dibujo ----------

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using var title = new Font("Segoe UI Semibold", 12.5f);
        using var titleThin = new Font("Segoe UI", 12.5f);
        using var small = new Font("Segoe UI", 8.5f);
        using var smallBold = new Font("Segoe UI Semibold", 8.5f);
        using var label = new Font("Segoe UI", 9.5f);

        var s = _snap;
        double pct = s?.FiveHour?.Percent ?? 0;
        var semaforo = s is null ? Muted : SevenSegment.ColorFor(pct);

        // Encabezado
        LineIcons.Gauge(g, new RectangleF(Pad, 20, 20, 18), Accent, 2.2f);
        TextRenderer.DrawText(g, "Tokenízate", title, new Point(Pad + 26, 14), Text1, TextFormatFlags.NoPadding);
        var tw = TextRenderer.MeasureText(g, "Tokenízate", title, Size.Empty, TextFormatFlags.NoPadding).Width;
        TextRenderer.DrawText(g, "-meter", titleThin, new Point(Pad + 26 + tw, 14), Accent, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, "Uso de Claude · " + Age(s), small, new Point(Pad + 27, 42), Muted, TextFormatFlags.NoPadding);

        // Mini pantalla de reloj con el % de la sesión
        var chip = new RectangleF(W - Pad - 100, 14, 100, 44);
        using (var p = TrayIconRenderer.RoundRect(chip, 8)) using (var b = new SolidBrush(Color.FromArgb(5, 7, 10))) g.FillPath(b, p);
        var digits = s?.FiveHour is null ? "--" : ((int)Math.Round(pct)).ToString().PadLeft(3, ' ');
        SevenSegment.DrawText(g, digits, new RectangleF(chip.X + 6, chip.Y + 8, chip.Width - 30, chip.Height - 16), semaforo, 0.10f);
        using (var pf = new Font("Segoe UI Semibold", 12f))
            TextRenderer.DrawText(g, "%", pf, new Point((int)chip.Right - 24, (int)chip.Y + 11), semaforo, TextFormatFlags.NoPadding);

        int y = 76;
        if (s is null)
        {
            TextRenderer.DrawText(g, _error ?? "Esperando la primera lectura…", small, new Rectangle(Pad, y + 4, W - 2 * Pad, 36),
                _error is null ? Muted : Color.FromArgb(255, 170, 150), TextFormatFlags.WordBreak);
            y += 44;
        }
        else
        {
            if (s.FiveHour is { } f)
            {
                DrawLimit(g, f, PopupForm.SeverityColor(f.Severity) ?? semaforo, y, LineIcons.Clock, label, small);
                y += 60;
            }
            if (s.SevenDay is { } d)
            {
                DrawLimit(g, d with { Name = "Semana" }, PopupForm.SeverityColor(d.Severity) ?? Weekly, y, LineIcons.Calendar, label, small);
                y += 60;
            }
            foreach (var m in s.PerModel)
            {
                DrawLimit(g, m, PopupForm.SeverityColor(m.Severity) ?? Weekly, y, LineIcons.Calendar, label, small);
                y += 60;
            }
            if (_error is not null)
            {
                TextRenderer.DrawText(g, _error, small, new Rectangle(Pad, y, W - 2 * Pad, 30), Color.FromArgb(255, 170, 150), TextFormatFlags.WordBreak);
                y += 34;
            }
            if (s.Breakdown.Count > 0)
            {
                DrawSeparator(g, ref y);
                TextRenderer.DrawText(g, "En qué lo usas · esta semana", small, new Point(Pad, y), Accent, TextFormatFlags.NoPadding);
                y += 26;
                foreach (var row in s.Breakdown) { DrawShare(g, row, y, label); y += 24; }
            }
        }

        // Pie
        DrawSeparator(g, ref y);
        LineIcons.Code(g, new RectangleF(Pad, y + 2, 16, 12), Muted, 1.5f);
        const string dev = "Develop by: ";
        TextRenderer.DrawText(g, dev, small, new Point(Pad + 24, y), Muted, TextFormatFlags.NoPadding);
        var dw = TextRenderer.MeasureText(g, dev, small, Size.Empty, TextFormatFlags.NoPadding).Width;
        TextRenderer.DrawText(g, "Del-Angel Tecnologías Informáticas", smallBold, new Point(Pad + 24 + dw, y), Text1, TextFormatFlags.NoPadding);

        using var border = new Pen(Color.FromArgb(50, 255, 255, 255));
        using var outline = TrayIconRenderer.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 16);
        g.DrawPath(border, outline);
    }

    private void DrawLimit(Graphics g, UsageLimit l, Color fill, int y, Action<Graphics, RectangleF, Color, float> icon, Font label, Font small)
    {
        icon(g, new RectangleF(Pad, y + 2, 14, 14), Muted, 1.6f);
        TextRenderer.DrawText(g, l.Name, label, new Point(Pad + 22, y), Text1, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, $"{(int)Math.Round(l.Percent)} %", label, new Rectangle(0, y, W - Pad, 20), Text1,
            TextFormatFlags.Right | TextFormatFlags.NoPadding);
        var track = new RectangleF(Pad, y + 24, W - 2 * Pad, 7);
        using (var p = TrayIconRenderer.RoundRect(track, 3.5f)) using (var b = new SolidBrush(Track)) g.FillPath(b, p);
        var filled = track with { Width = Math.Max(7, track.Width * (float)(l.Percent / 100)) };
        using (var p = TrayIconRenderer.RoundRect(filled, 3.5f)) using (var b = new SolidBrush(fill)) g.FillPath(b, p);
        if (l.ResetsAt is { } r)
            TextRenderer.DrawText(g, "Se reinicia " + FormatReset(r), small, new Point(Pad, y + 36), Muted, TextFormatFlags.NoPadding);
    }

    private void DrawShare(Graphics g, UsageShare row, int y, Font f)
    {
        TextRenderer.DrawText(g, row.Name, f, new Point(Pad, y), Text1, TextFormatFlags.NoPadding);
        TextRenderer.DrawText(g, $"{(int)Math.Round(row.Percent)} %", f, new Rectangle(0, y, W - Pad, 18), Muted,
            TextFormatFlags.Right | TextFormatFlags.NoPadding);
        var track = new RectangleF(Pad + 110, y + 7, W - 2 * Pad - 110 - 48, 5);
        using (var p = TrayIconRenderer.RoundRect(track, 2.5f)) using (var b = new SolidBrush(Track)) g.FillPath(b, p);
        if (row.Percent <= 0) return;
        var filled = track with { Width = Math.Max(5, track.Width * (float)(row.Percent / 100)) };
        using (var p = TrayIconRenderer.RoundRect(filled, 2.5f)) using (var b = new SolidBrush(Accent)) g.FillPath(b, p);
    }

    private static void DrawSeparator(Graphics g, ref int y)
    {
        y += 4;
        using var pen = new Pen(Sep);
        g.DrawLine(pen, Pad, y, W - Pad, y);
        y += 14;
    }

    private static string Age(UsageSnapshot? s)
    {
        if (s is null) return "sin datos";
        var min = (int)(DateTimeOffset.Now - s.FetchedAt).TotalMinutes;
        return min <= 0 ? "ahora" : min == 1 ? "hace 1 min" : $"hace {min} min";
    }

    private static string FormatReset(DateTimeOffset r) =>
        r.Date == DateTimeOffset.Now.Date ? $"a las {r:h:mm tt}" : $"el {r:ddd} a las {r:h:mm tt}";

    protected override void Dispose(bool disposing)
    {
        if (disposing) _ageTimer.Dispose();
        base.Dispose(disposing);
    }
}
