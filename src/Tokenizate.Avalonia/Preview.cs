using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;

namespace Tokenizate.Ui;

/// <summary>Capturas PNG a 2x del widget y de los ajustes, sin consultar la API ni tocar los ajustes reales.</summary>
internal static class Preview
{
    public static int Save(string dir, bool demo)
    {
        Directory.CreateDirectory(dir);
        Program.BuildAvaloniaApp().SetupWithoutStarting();

        UsageSnapshot? snap;
        ProjectReport projects;
        if (demo)
        {
            L.Lang = L.Es;
            var now = DateTimeOffset.Now;
            // Los mismos datos de ejemplo que las capturas de la versión 1.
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
            // Sin SSH: solo los proyectos de este equipo.
            projects = Task.Run(() => ProjectUsage.CollectAsync(null, "",
                ModelUsage.WeekStart(snap?.SevenDay, DateTimeOffset.Now))).GetAwaiter().GetResult();
        }

        var lang = L.Lang;
        void Widget(string name, string mode, string theme, double width, string? language = null, AppSettings? custom = null)
        {
            L.Lang = language ?? lang;
            var settings = custom ?? new AppSettings { Theme = theme };
            settings.Mode = mode;
            SetTheme(settings);
            var monitor = new UsageMonitor(settings, offline: true);
            var view = new WidgetView(settings, monitor, new WidgetActions(() => { }, _ => { }, () => { }, () => []));
            monitor.Set(snap, projects);
            view.Rebuild();
            var frame = new Panel { Children = { view.Root, view.Grip } };
            // Fondo de muestra, para ver la transparencia.
            var canvas = new Border
            {
                Padding = new Thickness(20),
                Background = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                    GradientStops = { new GradientStop(Color.FromRgb(40, 90, 140), 0), new GradientStop(Color.FromRgb(150, 80, 60), 1) },
                },
                Child = frame,
            };
            Render(canvas, width + 40, Path.Combine(dir, name + ".png"));
        }

        Widget("completo-oscuro", AppSettings.Full, AppSettings.Dark, 380);
        Widget("completo-claro", AppSettings.Full, AppSettings.Light, 380);
        Widget("completo-contraste", AppSettings.Full, AppSettings.Contrast, 380);
        Widget("basico-oscuro", AppSettings.Basic, AppSettings.Dark, 340);
        Widget("basico-claro", AppSettings.Basic, AppSettings.Light, 340);
        Widget("completo-en", AppSettings.Full, AppSettings.Dark, 380, L.En);
        Widget("completo-angosto", AppSettings.Full, AppSettings.Dark, 280);

        // Ejemplo personalizado: fondo, colores e imágenes hechos por código, en una carpeta temporal.
        var folder = Directory.CreateTempSubdirectory("tokenizate-preview-").FullName;
        try
        {
            var personal = Personal(folder);
            Widget("completo-personal", AppSettings.Full, AppSettings.Dark, 380, custom: personal);
            Widget("completo-personal-angosto", AppSettings.Full, AppSettings.Dark, 280, custom: personal);

            L.Lang = lang;
            personal.Language = lang;
            Settings("ajustes-apariencia", personal, 1);
            Settings("ajustes-imagenes", personal, 2);
        }
        finally
        {
            try { Directory.Delete(folder, recursive: true); } catch (Exception) { }
        }

        L.Lang = lang;
        Settings("ajustes", new AppSettings { Language = lang }, 0);

        // Datos ocultos: la lista desplegada en Ajustes y el widget con todo oculto.
        var some = new AppSettings { Language = lang, Hidden = [Items.Pace, Items.Model("Sonnet 5.5"), Items.Project(projects.Rows.Count > 0 ? projects.Rows[0] : new("x", "y", 1, 1))] };
        Settings("ajustes-secciones", some, 3, expand: true);
        var none = new AppSettings { Theme = AppSettings.Dark };
        foreach (var section in none.Sections) section.Visible = false;
        Widget("todo-oculto", AppSettings.Full, AppSettings.Dark, 340, custom: none);
        L.Lang = lang;

        // El contenido del panel se pasa a la captura, con el mismo fondo de su ventana.
        void Settings(string name, AppSettings settings, int tab, bool expand = false)
        {
            SetTheme(settings);
            var window = new SettingsWindow(settings, () => { }, () => (snap, projects));
            window.ShowTab(tab);
            if (expand)
                foreach (var id in Sections.All) window.Expand(id);
            var content = (Control)window.Content!;
            window.Content = null;
            var panel = new Border { Background = window.Background, Child = content };
            Avalonia.Controls.Documents.TextElement.SetForeground(panel, window.Foreground);
            Render(panel, 470, Path.Combine(dir, name + ".png"));
        }
        Console.WriteLine("Capturas en " + Path.GetFullPath(dir));
        return 0;
    }

    private static void SetTheme(AppSettings settings) => Theming.Apply(Application.Current!, settings.ResolvePalette());

    private static AppSettings Personal(string folder)
    {
        var s = new AppSettings
        {
            Folder = folder,
            Transparency = 8,
            BackgroundDim = 45,
            Colors = new()
            {
                ["Accent"] = "#FFB86B", ["Background"] = "#1B1030", ["Text"] = "#FFF4E6",
                ["Low"] = "#4FD1C5", ["Mid"] = "#B57BFF", ["High"] = "#FF5C8A",
            },
            LevelImages = Levels.Default(),
        };
        s.BackgroundImage = CustomImages.Store(s.CustomFolder!, Draw(900, 1200, g =>
        {
            g.DrawRectangle(new LinearGradientBrush
            {
                StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                GradientStops = { new GradientStop(Color.FromRgb(255, 140, 80), 0), new GradientStop(Color.FromRgb(110, 40, 160), 0.5), new GradientStop(Color.FromRgb(20, 110, 150), 1) },
            }, null, new Rect(0, 0, 900, 1200));
            foreach (var (x, y, r) in new[] { (720, 180, 170), (140, 620, 240), (760, 960, 200) })
                g.DrawEllipse(new SolidColorBrush(Colors.White, 0.28), null, new Point(x, y), r, r);
        }));
        // Una carita distinta por tramo.
        for (int i = 0; i < s.LevelImages.Count; i++)
        {
            var color = s.ResolvePalette().Scale(s.LevelImages[i].From);
            var mouth = 40 - i * 9;
            s.LevelImages[i].Image = CustomImages.Store(s.CustomFolder!, Draw(128, 128, g =>
            {
                g.DrawEllipse(Palette.Brush(color), null, new Point(64, 64), 60, 60);
                var ink = Palette.Brush(Palette.On(color));
                g.DrawEllipse(ink, null, new Point(44, 48), 9, 9);
                g.DrawEllipse(ink, null, new Point(84, 48), 9, 9);
                var path = new StreamGeometry();
                using (var c = path.Open())
                {
                    c.BeginFigure(new Point(34, 88), false);
                    c.QuadraticBezierTo(new Point(64, 88 + mouth), new Point(94, 88));
                    c.EndFigure(false);
                }
                g.DrawGeometry(null, new Pen(ink, 8) { LineCap = PenLineCap.Round }, path);
            }));
        }
        return s;
    }

    private static byte[] Draw(int width, int height, Action<DrawingContext> paint)
    {
        using var bmp = new RenderTargetBitmap(new PixelSize(width, height));
        using (var g = bmp.CreateDrawingContext()) paint(g);
        using var buffer = new MemoryStream();
        bmp.Save(buffer, PngBitmapEncoderOptions.Default);
        return buffer.ToArray();
    }

    // En una ventana fuera de pantalla (para que apliquen los estilos), acomodando a la altura del contenido.
    private static void Render(Control canvas, double width, string file)
    {
        var window = new Window
        {
            Content = canvas,
            Width = width,
            Height = 400,
            WindowDecorations = WindowDecorations.None,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(-10000, -10000),
            ShowActivated = false,
            ShowInTaskbar = false,
        };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        // Dos pasadas: el encabezado reacomoda según el ancho real.
        double height = 0;
        for (int i = 0; i < 2; i++)
        {
            canvas.InvalidateMeasure();
            canvas.Measure(new Size(width, double.PositiveInfinity));
            height = Math.Ceiling(canvas.DesiredSize.Height);
            canvas.Arrange(new Rect(0, 0, width, height));
            Dispatcher.UIThread.RunJobs();
        }
        canvas.Measure(new Size(width, double.PositiveInfinity));
        canvas.Arrange(new Rect(0, 0, width, height));
        using var bmp = new RenderTargetBitmap(new PixelSize((int)width * 2, (int)height * 2), new Vector(192, 192));
        bmp.Render(canvas);
        bmp.Save(file, PngBitmapEncoderOptions.Default);
        window.Close();
    }
}
