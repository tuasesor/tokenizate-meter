using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace Tokenizate;

/// <summary>
/// Widget de escritorio: ventana en capas con alfa por píxel (solo el fondo es transparente,
/// el texto queda sólido y las esquinas suaves). Vive detrás de las demás ventanas, no roba
/// el foco y se puede arrastrar.
/// </summary>
public sealed class WidgetForm : Form
{
    private const int W = 360;
    private const int Pad = 20;
    private const int EdgeMargin = 40;
    private const float Radius = 16;

    private readonly Settings _settings;
    private readonly System.Windows.Forms.Timer _ageTimer = new() { Interval = 30_000 };
    private UsageSnapshot? _snap;
    private ProjectReport? _projects;
    private string? _error;

    public WidgetForm(Settings settings)
    {
        _settings = settings;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = false;
        StartPosition = FormStartPosition.Manual;
        Width = W;
        Height = ComputeHeight();
        Location = InitialLocation();

        MouseDown += OnDrag;
        _ageTimer.Tick += (_, _) => Render(); // refresca el "hace X min"
        _ageTimer.Start();
    }

    // ---------- Paleta (normal o modo blanco) ----------

    private sealed record Palette(Color Text, Color Muted, Color Accent, Color Weekly, Color Track, Color Sep,
        Color Border, Color ChipBg, Color Warn, Color Error, bool White);

    private Palette Colors()
    {
        if (_settings.WidgetWhite)
        {
            var w = Color.White;
            return new Palette(w, w, w, w, Color.FromArgb(70, 255, 255, 255), Color.FromArgb(90, 255, 255, 255),
                Color.FromArgb(70, 255, 255, 255), Color.FromArgb(150, 0, 0, 0), w, w, true);
        }
        return new Palette(Color.FromArgb(242, 244, 248), Color.FromArgb(170, 182, 198), Color.FromArgb(156, 195, 255),
            Color.FromArgb(127, 178, 255), Color.FromArgb(60, 74, 94), Color.FromArgb(50, 255, 255, 255),
            Color.FromArgb(55, 255, 255, 255), Color.FromArgb(235, 5, 7, 10), Color.FromArgb(245, 150, 50),
            Color.FromArgb(255, 170, 150), false);
    }

    // ---------- Ventana: en capas, sin foco, fuera de Alt+Tab y siempre al fondo ----------

    private const int WS_EX_LAYERED = 0x80000;
    private const int WS_EX_TOOLWINDOW = 0x80;
    private const int WS_EX_NOACTIVATE = 0x08000000;
    private const int WM_WINDOWPOSCHANGING = 0x46;
    private const int WM_NCLBUTTONDOWN = 0xA1;
    private const int HTCAPTION = 2;
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
    private static readonly IntPtr HWND_BOTTOM = new(1);

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int CX, CY; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
        IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hDC);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr hObject);

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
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

    // La ventana en capas se dibuja con UpdateLayeredWindow, no con WM_PAINT.
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void OnPaint(PaintEventArgs e) { }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Render();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Render();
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
            var r = new Rectangle(x, y, W, 60);
            if (Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(r))) return new Point(x, y);
        }
        var wa = Screen.PrimaryScreen!.WorkingArea;
        return new Point(wa.Right - W - EdgeMargin, wa.Top + EdgeMargin);
    }

    // ---------- Datos ----------

    public void SetData(UsageSnapshot? snap, string? error)
    {
        _snap = snap ?? _snap;
        _error = error;
        Render();
    }

    public void SetProjects(ProjectReport report)
    {
        _projects = report;
        Render();
    }

    /// <summary>Vuelve a dibujar con los ajustes actuales (medición, modo blanco, transparencia).</summary>
    public void ApplySettings() => Render();

    private int ComputeHeight()
    {
        int h = 84; // encabezado
        if (_snap is null) h += 44;
        else
        {
            if (_snap.FiveHour is not null) h += 60;
            if (_snap.SevenDay is not null) h += 60;
            h += _snap.PerModel.Count * 60;
            if (_snap.Breakdown.Count > 0) h += 18 + 26 + _snap.Breakdown.Count * 24;
        }
        if (_error is not null && _snap is not null) h += 34;
        if (_projects is { } pr)
            h += 18 + 26 + Math.Max(1, PopupForm.TopProjects(pr).Count) * 24 + (pr.RemoteProblem is null ? 0 : 20);
        h += 18 + 30; // separador + pie
        return h;
    }

    // ---------- Dibujo ----------

    /// <summary>Dibuja el widget en un bitmap (para --preview).</summary>
    internal Bitmap RenderToBitmap()
    {
        int h = ComputeHeight();
        var bmp = new Bitmap(W, h, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Transparent);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        Draw(g, h);
        return bmp;
    }

    private void Render()
    {
        if (!IsHandleCreated) return;
        int h = ComputeHeight();
        if (Height != h) Height = h;

        using var bmp = new Bitmap(W, h, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit; // ClearType no respeta el canal alfa
            Draw(g, h);
        }
        Push(bmp);
    }

    private void Push(Bitmap bmp)
    {
        var screenDc = GetDC(IntPtr.Zero);
        var memDc = CreateCompatibleDC(screenDc);
        var hBmp = bmp.GetHbitmap(Color.FromArgb(0)); // DIB con alfa premultiplicado
        var oldBmp = SelectObject(memDc, hBmp);
        try
        {
            var size = new SIZE { CX = bmp.Width, CY = bmp.Height };
            var src = new POINT();
            var dst = new POINT { X = Left, Y = Top };
            var blend = new BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = 255, AlphaFormat = 1 };
            UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, 2 /* ULW_ALPHA */);
        }
        finally
        {
            SelectObject(memDc, oldBmp);
            DeleteObject(hBmp);
            DeleteDC(memDc);
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private void Draw(Graphics g, int height)
    {
        var c = Colors();
        var metric = _settings.Metric;
        int bgAlpha = (int)Math.Round(255 * (100 - Math.Clamp(_settings.WidgetTransparency, 0, 90)) / 100.0);

        // Fondo redondeado con la transparencia elegida; el resto queda sólido.
        using (var path = TrayIconRenderer.RoundRect(new RectangleF(0.5f, 0.5f, W - 1, height - 1), Radius))
        {
            using (var b = new SolidBrush(Color.FromArgb(bgAlpha, 12, 18, 28))) g.FillPath(b, path);
            using var border = new Pen(c.Border);
            g.DrawPath(border, path);
        }

        using var title = new Font("Segoe UI Semibold", 12.5f);
        using var titleThin = new Font("Segoe UI", 12.5f);
        using var small = new Font("Segoe UI", 8.5f);
        using var smallBold = new Font("Segoe UI Semibold", 8.5f);
        using var tag = new Font("Segoe UI Semibold", 7.5f);
        using var label = new Font("Segoe UI", 9.5f);

        var s = _snap;
        var sel = s is null ? null : Metrics.Selected(s, metric);
        var other = s is null ? null : Metrics.Other(s, metric);
        var digitColor = c.White ? Color.White : sel is null ? c.Muted : SevenSegment.ColorFor(sel.Percent);

        // Encabezado
        LineIcons.Gauge(g, new RectangleF(Pad, 20, 20, 18), c.Accent, 2.2f);
        float tx = Pad + 26;
        Txt(g, "Tokenízate", title, c.Text, tx, 13);
        tx += Measure(g, "Tokenízate", title);
        Txt(g, "-meter", titleThin, c.Accent, tx, 13);
        Txt(g, "Uso de Claude · " + Age(s), small, c.Muted, Pad + 27, 41);
        if (other is not null && other.Percent >= 80)
            Txt(g, $"⚠ {other.Name} {(int)Math.Round(other.Percent)} %", smallBold, c.Warn, Pad + 27, 58);

        // Mini pantalla de reloj con el límite elegido + rótulo
        var chip = new RectangleF(W - Pad - 100, 14, 100, 44);
        using (var p = TrayIconRenderer.RoundRect(chip, 8)) using (var b = new SolidBrush(c.ChipBg)) g.FillPath(b, p);
        var digits = sel is null ? "--" : ((int)Math.Round(sel.Percent)).ToString().PadLeft(3, ' ');
        SevenSegment.DrawText(g, digits, new RectangleF(chip.X + 6, chip.Y + 8, chip.Width - 30, chip.Height - 16), digitColor, 0.10f);
        using (var pf = new Font("Segoe UI Semibold", 12f)) Txt(g, "%", pf, digitColor, chip.Right - 23, chip.Y + 12);
        TextRight(g, Metrics.Tag(metric), tag, c.Muted, chip.Right, chip.Bottom + 3);

        int y = 84;
        if (s is null)
        {
            TextBox(g, _error ?? "Esperando la primera lectura…", small, _error is null ? c.Muted : c.Error, new RectangleF(Pad, y + 4, W - 2 * Pad, 36));
            y += 44;
        }
        else
        {
            if (s.FiveHour is { } f)
            {
                var fill = c.White ? Color.White : PopupForm.SeverityColor(f.Severity) ?? SevenSegment.ColorFor(f.Percent);
                DrawLimit(g, c, f, fill, y, LineIcons.Clock, label, small, metric == Metrics.Session);
                y += 60;
            }
            if (s.SevenDay is { } d)
            {
                var fill = c.White ? Color.White : PopupForm.SeverityColor(d.Severity) ?? c.Weekly;
                DrawLimit(g, c, d with { Name = "Semana" }, fill, y, LineIcons.Calendar, label, small, metric == Metrics.Weekly);
                y += 60;
            }
            foreach (var m in s.PerModel)
            {
                var fill = c.White ? Color.White : PopupForm.SeverityColor(m.Severity) ?? c.Weekly;
                DrawLimit(g, c, m, fill, y, LineIcons.Chip, label, small, false);
                y += 60;
            }
            if (_error is not null)
            {
                TextBox(g, _error, small, c.Error, new RectangleF(Pad, y, W - 2 * Pad, 30));
                y += 34;
            }
            if (s.Breakdown.Count > 0)
            {
                Separator(g, c, ref y);
                Txt(g, "En qué lo usas · esta semana", small, c.Accent, Pad, y);
                y += 26;
                foreach (var row in s.Breakdown) { DrawShare(g, c, row, y, label); y += 24; }
            }
        }

        if (_projects is { } pr)
        {
            Separator(g, c, ref y);
            Txt(g, "Por proyecto · hoy", small, c.Accent, Pad, y);
            y += 26;
            var top = PopupForm.TopProjects(pr);
            if (top.Count == 0) { Txt(g, "Sin uso de Claude Code hoy", small, c.Muted, Pad + 22, y); y += 24; }
            foreach (var row in top)
            {
                LineIcons.Terminal(g, new RectangleF(Pad, y + 2, 14, 12), c.Muted, 1.5f);
                Txt(g, row.Name, label, c.Text, Pad + 22, y - 1);
                Txt(g, "  " + row.Machine, small, c.Muted, Pad + 22 + Measure(g, row.Name, label), y + 1);
                TextRight(g, ProjectUsage.Format(row.Today), label, c.Muted, W - Pad, y - 1);
                y += 24;
            }
            if (pr.RemoteProblem is { } prob) { Txt(g, "⚠ " + prob, small, c.Muted, Pad + 22, y); y += 20; }
        }

        // Pie
        Separator(g, c, ref y);
        LineIcons.Code(g, new RectangleF(Pad, y + 3, 16, 11), c.Muted, 1.5f);
        const string dev = "Develop by: ";
        Txt(g, dev, small, c.Muted, Pad + 24, y);
        Txt(g, "Del-Angel Tecnologías Informáticas", smallBold, c.Text, Pad + 24 + Measure(g, dev, small), y);
    }

    private static void DrawLimit(Graphics g, Palette c, UsageLimit l, Color fill, int y,
        Action<Graphics, RectangleF, Color, float> icon, Font label, Font small, bool measured)
    {
        icon(g, new RectangleF(Pad, y + 2, 14, 14), c.Muted, 1.6f);
        Txt(g, l.Name, label, c.Text, Pad + 22, y - 1);
        if (measured)
        {
            // Marca discreta del límite que se está midiendo.
            using var b = new SolidBrush(c.Accent);
            g.FillEllipse(b, Pad + 22 + g.MeasureString(l.Name, label, PointF.Empty, StringFormat.GenericTypographic).Width + 6, y + 6, 5, 5);
        }
        TextRight(g, $"{(int)Math.Round(l.Percent)} %", label, c.Text, W - Pad, y - 1);
        var track = new RectangleF(Pad, y + 24, W - 2 * Pad, 7);
        using (var p = TrayIconRenderer.RoundRect(track, 3.5f)) using (var b = new SolidBrush(c.Track)) g.FillPath(b, p);
        var filled = track with { Width = Math.Max(7, track.Width * (float)(l.Percent / 100)) };
        using (var p = TrayIconRenderer.RoundRect(filled, 3.5f)) using (var b = new SolidBrush(fill)) g.FillPath(b, p);
        if (l.ResetsAt is { } r)
            Txt(g, "Se reinicia " + FormatReset(r), small, c.Muted, Pad, y + 36);
    }

    private static void DrawShare(Graphics g, Palette c, UsageShare row, int y, Font f)
    {
        LineIcons.ForShare(row.Key)(g, new RectangleF(Pad, y + 2, 14, 12), c.Muted, 1.5f);
        Txt(g, row.Name, f, c.Text, Pad + 22, y - 1);
        TextRight(g, $"{(int)Math.Round(row.Percent)} %", f, c.Muted, W - Pad, y - 1);
        var track = new RectangleF(Pad + 110, y + 7, W - 2 * Pad - 110 - 48, 5);
        using (var p = TrayIconRenderer.RoundRect(track, 2.5f)) using (var b = new SolidBrush(c.Track)) g.FillPath(b, p);
        if (row.Percent <= 0) return;
        var filled = track with { Width = Math.Max(5, track.Width * (float)(row.Percent / 100)) };
        using (var p = TrayIconRenderer.RoundRect(filled, 2.5f)) using (var b = new SolidBrush(c.Accent)) g.FillPath(b, p);
    }

    private static void Separator(Graphics g, Palette c, ref int y)
    {
        y += 4;
        using var pen = new Pen(c.Sep);
        g.DrawLine(pen, Pad, y, W - Pad, y);
        y += 14;
    }

    // ---------- Texto con GDI+ (respeta el alfa de la ventana en capas) ----------

    private static void Txt(Graphics g, string s, Font f, Color col, float x, float y)
    {
        using var b = new SolidBrush(col);
        g.DrawString(s, f, b, x, y, StringFormat.GenericTypographic);
    }

    private static void TextRight(Graphics g, string s, Font f, Color col, float right, float y) =>
        Txt(g, s, f, col, right - Measure(g, s, f), y);

    private static void TextBox(Graphics g, string s, Font f, Color col, RectangleF r)
    {
        using var b = new SolidBrush(col);
        g.DrawString(s, f, b, r);
    }

    private static float Measure(Graphics g, string s, Font f)
    {
        // GenericTypographic no cuenta los espacios finales: se miden aparte.
        using var fmt = (StringFormat)StringFormat.GenericTypographic.Clone();
        fmt.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;
        return g.MeasureString(s, f, PointF.Empty, fmt).Width;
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
