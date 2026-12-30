using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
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
        void Widget(string name, string mode, string theme, double width, string? language = null)
        {
            L.Lang = language ?? lang;
            var settings = new AppSettings { Mode = mode, Theme = theme };
            SetTheme(theme);
            var monitor = new UsageMonitor(settings, offline: true);
            var view = new WidgetView(settings, monitor, new WidgetActions(() => { }, () => { }, () => { }, () => []));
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

        L.Lang = lang;
        SetTheme(AppSettings.Dark);
        // El contenido del panel se pasa a la captura, con el mismo fondo de su ventana.
        var window = new SettingsWindow(new AppSettings { Language = lang }, () => { });
        var scroll = (ScrollViewer)window.Content!;
        var content = (Control)scroll.Content!;
        scroll.Content = null;
        var panel = new Border { Background = window.Background, Child = content };
        Avalonia.Controls.Documents.TextElement.SetForeground(panel, window.Foreground);
        Render(panel, 400, Path.Combine(dir, "ajustes.png"));
        Console.WriteLine("Capturas en " + Path.GetFullPath(dir));
        return 0;
    }

    private static void SetTheme(string theme) =>
        Application.Current!.RequestedThemeVariant = theme == AppSettings.Light ? ThemeVariant.Light : ThemeVariant.Dark;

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
