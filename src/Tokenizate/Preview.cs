using System.Drawing.Imaging;

namespace Tokenizate;

/// <summary>Genera capturas del popup y del widget (normal y modo blanco) a partir de la última lectura guardada.</summary>
internal static class Preview
{
    /// <param name="demo">Datos de ejemplo (para el README), en lugar de los reales.</param>
    public static void Save(string dir, bool demo = false)
    {
        Directory.CreateDirectory(dir);
        UsageSnapshot? snap;
        ProjectReport projects;
        if (demo)
        {
            L.Lang = L.Es; // capturas del README en español (más popup-en.png)
            var now = DateTimeOffset.Now;
            snap = new UsageSnapshot(
                new UsageLimit(UsageClient.SessionName, 42, now.AddHours(2.5), "normal"),
                new UsageLimit(UsageClient.WeeklyName, 81, now.AddDays(2), "warning"),
                [],
                [new("claude_code", "Claude Code", 61), new("chat", "Chats", 27), new("cowork", "Cowork", 12), new("other", "Other", 0)],
                now.AddMinutes(-1));
            projects = new ProjectReport(
                [new("mi-app-web", "Ubuntu", 1_240_000, 5_800_000), new("api-clientes", "Windows", 486_000, 2_100_000), new("scripts", "Windows", 52_000, 300_000)],
                null, now, ModelUsage.Rows(new Dictionary<string, long>
                {
                    ["claude-opus-5-5"] = 5_100_000, ["claude-sonnet-5-5"] = 2_300_000, ["claude-haiku-5-5"] = 640_000,
                    ["claude-opus-5"] = 120_000, ["claude-sonnet-5"] = 40_000,
                }));
        }
        else
        {
            snap = UsageClient.LoadCached();
            var cfg = Settings.Load();
            projects = ProjectUsage.CollectAsync(cfg.RemoteHost, cfg.RemoteName,
                ModelUsage.WeekStart(snap?.SevenDay, DateTimeOffset.Now)).GetAwaiter().GetResult();
        }

        SavePopup(snap, projects, Path.Combine(dir, "popup.png"));

        if (demo)
        {
            SaveTray(Path.Combine(dir, "bandeja.png"));

            // Límite agotado: sesión al 100 %.
            var now = DateTimeOffset.Now;
            var full = snap! with
            {
                FiveHour = new UsageLimit(UsageClient.SessionName, 100, now.AddMinutes(95), "critical"),
                SevenDay = new UsageLimit(UsageClient.WeeklyName, 88, now.AddDays(2), "warning"),
            };
            SavePopup(full, projects, Path.Combine(dir, "popup-limite.png"));

            // La misma vista en inglés.
            L.Lang = L.En;
            SavePopup(snap, projects, Path.Combine(dir, "popup-en.png"));
            SaveWidget(snap, projects, white: false, Path.Combine(dir, "widget-en.png"));
            L.Lang = L.Es;
        }

        SaveWidget(snap, projects, white: false, Path.Combine(dir, "widget.png"));
        SaveWidget(snap, projects, white: true, Path.Combine(dir, "widget-blanco.png"));
    }

    private static void SaveWidget(UsageSnapshot? snap, ProjectReport projects, bool white, string file)
    {
        {
            var s = new Settings { WidgetWhite = white, WidgetTransparency = 15 };
            using var widget = new WidgetForm(s);
            widget.SetData(snap, null);
            widget.SetProjects(projects);
            using var bmp = widget.RenderToBitmap();
            // Sobre un fondo de muestra, para ver la transparencia.
            using var canvas = new Bitmap(bmp.Width + 40, bmp.Height + 40);
            using (var g = Graphics.FromImage(canvas))
            {
                using var bg = new System.Drawing.Drawing2D.LinearGradientBrush(new Rectangle(0, 0, canvas.Width, canvas.Height),
                    Color.FromArgb(40, 90, 140), Color.FromArgb(150, 80, 60), 45f);
                g.FillRectangle(bg, 0, 0, canvas.Width, canvas.Height);
                g.DrawImage(bmp, 20, 20);
            }
            canvas.Save(file, ImageFormat.Png);
        }
    }

    private static void SavePopup(UsageSnapshot? snap, ProjectReport projects, string file)
    {
        using var popup = new PopupForm(new Settings());
        popup.SetData(snap, null);
        popup.SetProjects(projects);
        popup.SetWidgetVisible(true);
        popup.Location = new Point(-4000, -4000); // fuera de la pantalla
        popup.Show();
        Application.DoEvents();
        using var bmp = new Bitmap(popup.Width, popup.Height);
        popup.DrawToBitmap(bmp, new Rectangle(0, 0, popup.Width, popup.Height));
        bmp.Save(file, ImageFormat.Png);
        popup.Hide();
    }

    /// <summary>Franja tipo barra de tareas de Windows 11 con el ícono en cuatro estados (datos de ejemplo), a 2x.</summary>
    private static void SaveTray(string file)
    {
        const int W = 420, H = 104, S = 2;
        using var bmp = new Bitmap(W * S, H * S);
        using var g = Graphics.FromImage(bmp);
        g.ScaleTransform(S, S);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.FromArgb(24, 28, 36)); // escritorio

        // Barra de tareas
        const float barY = 56;
        using (var bar = new SolidBrush(Color.FromArgb(32, 32, 32))) g.FillRectangle(bar, 0, barY, W, H - barY);
        using (var top = new Pen(Color.FromArgb(55, 55, 55))) g.DrawLine(top, 0, barY, W, barY);

        using var ui = new Font("Segoe UI", 9f);
        using var white = new SolidBrush(Color.FromArgb(240, 240, 240));
        using var muted = new SolidBrush(Color.FromArgb(170, 170, 170));

        // Flechita de íconos ocultos
        using (var chev = new Pen(Color.FromArgb(220, 220, 220), 1.4f))
            g.DrawLines(chev, [new PointF(128, 82), new PointF(133, 77), new PointF(138, 82)]);

        // Cuatro estados de ejemplo: verde, naranja, rojo y agotado (100 % = "FL")
        double[] states = [25, 62, 92, 100];
        float x = 150;
        foreach (var pct in states)
        {
            var st = g.Save();
            g.TranslateTransform(x, barY + 10);
            g.ScaleTransform(28f / 32f, 28f / 32f);
            TrayIconRenderer.Draw(g, pct);
            g.Restore(st);
            x += 40;
        }

        // Reloj
        using var fmt = new StringFormat { Alignment = StringAlignment.Far };
        g.DrawString("12:00 p. m.", ui, white, new RectangleF(W - 120, barY + 9, 108, 16), fmt);
        g.DrawString("05/12/2026", ui, muted, new RectangleF(W - 120, barY + 26, 108, 16), fmt);

        // Tooltip de ejemplo sobre el ícono del medio
        string tip = $"{L.T("label.session")}: 62 % · {L.T("resets.short", L.Time(DateTimeOffset.Now.Date.AddHours(4).AddMinutes(40)))} · {L.T("limit.weekly")}: 48 %";
        var size = g.MeasureString(tip, ui);
        var rect = new RectangleF(Math.Min(W - size.Width - 18, 190 + 14 - size.Width / 2), 14, size.Width + 12, 24);
        using (var path = TrayIconRenderer.RoundRect(rect, 4))
        using (var bg = new SolidBrush(Color.FromArgb(43, 43, 43)))
        using (var border = new Pen(Color.FromArgb(80, 80, 80)))
        {
            g.FillPath(bg, path);
            g.DrawPath(border, path);
        }
        g.DrawString(tip, ui, white, rect.X + 6, rect.Y + 4);

        bmp.Save(file, ImageFormat.Png);
    }
}
