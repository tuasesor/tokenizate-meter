using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace Tokenizate.Ui;

internal static class Program
{
    // Nombre distinto al de la 1.x: las dos versiones pueden estar abiertas a la vez.
    private const string MutexName = "Tokenizate-meter-v2-single-instance";

    [STAThread]
    private static int Main(string[] args)
    {
        // Herramienta de desarrollo: --preview <carpeta> [--demo] guarda PNG sin consultar la API ni tocar ajustes.
        int p = Array.IndexOf(args, "--preview");
        if (p >= 0)
        {
            if (p + 1 >= args.Length) { Console.WriteLine("Uso: --preview <carpeta> [--demo]"); return 1; }
            return Preview.Save(args[p + 1], demo: args.Contains("--demo"));
        }

        if (args.Contains("--selftest")) return SelfTest.Run();

        // Desarrollo: --data <carpeta> usa otros ajustes v2 (y otro mutex) sin tocar los del usuario;
        // con él, --settings <0-3> abre Ajustes en esa pestaña.
        var mutexName = MutexName;
        int d = Array.IndexOf(args, "--data");
        if (d >= 0)
        {
            if (d + 1 >= args.Length) { Console.WriteLine("Uso: --data <carpeta>"); return 1; }
            App.DataFolder = Path.GetFullPath(args[d + 1]);
            var hash = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(App.DataFolder.ToUpperInvariant()));
            mutexName += "-" + Convert.ToHexString(hash, 0, 8);
            int t = Array.IndexOf(args, "--settings");
            if (t >= 0 && t + 1 < args.Length && int.TryParse(args[t + 1], out var tab)) App.OpenTab = tab;
        }

        using var mutex = new Mutex(true, mutexName, out bool first);
        if (!first) return 0; // ya hay una instancia corriendo

        // --offline: nunca llama a la API ni a SSH, solo muestra la lectura guardada.
        App.Offline = args.Contains("--offline");
        return BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont();
}

internal sealed class App : Application
{
    public static bool Offline;
    public static string? DataFolder;
    public static int? OpenTab;
    private Shell? _shell;

    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        // Los íconos de los menús son imágenes de 16x16, sin importar los píxeles del bitmap.
        Styles.Add(new Style(x => x.OfType<MenuItem>().Descendant().OfType<Image>())
        {
            Setters =
            {
                new Setter(Layoutable.WidthProperty, 16.0),
                new Setter(Layoutable.HeightProperty, 16.0),
                new Setter(Image.StretchProperty, Stretch.Uniform),
            },
        });
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            _shell = new Shell(this, desktop, AppSettings.LoadUser(DataFolder), Offline);
            if (OpenTab is { } tab) _shell.OpenSettings(tab);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
