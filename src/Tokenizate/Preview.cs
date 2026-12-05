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
            var now = DateTimeOffset.Now;
            snap = new UsageSnapshot(
                new UsageLimit("Sesión de 5 h", 42, now.AddHours(2.5), "normal"),
                new UsageLimit("Semanal", 81, now.AddDays(2), "warning"),
                [],
                [new("claude_code", "Claude Code", 61), new("chat", "Chats", 27), new("cowork", "Cowork", 12), new("other", "Otros", 0)],
                now.AddMinutes(-1));
            projects = new ProjectReport(
                [new("mi-app-web", "Ubuntu", 1_240_000, 5_800_000), new("api-clientes", "Windows", 486_000, 2_100_000), new("scripts", "Windows", 52_000, 300_000)],
                null, now);
        }
        else
        {
            snap = UsageClient.LoadCached();
            var cfg = Settings.Load();
            projects = ProjectUsage.CollectAsync(cfg.RemoteHost, cfg.RemoteName).GetAwaiter().GetResult();
        }

        var settings = new Settings();
        using (var popup = new PopupForm(settings))
        {
            popup.SetData(snap, null);
            popup.SetProjects(projects);
            popup.SetWidgetVisible(true);
            popup.Location = new Point(-4000, -4000); // fuera de la pantalla
            popup.Show();
            Application.DoEvents();
            using var bmp = new Bitmap(popup.Width, popup.Height);
            popup.DrawToBitmap(bmp, new Rectangle(0, 0, popup.Width, popup.Height));
            bmp.Save(Path.Combine(dir, "popup.png"), ImageFormat.Png);
            popup.Hide();
        }

        foreach (var white in new[] { false, true })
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
            canvas.Save(Path.Combine(dir, white ? "widget-blanco.png" : "widget.png"), ImageFormat.Png);
        }
    }
}
