using Avalonia;
using Avalonia.Controls;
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

        using var mutex = new Mutex(true, MutexName, out bool first);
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
    private Shell? _shell;

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            _shell = new Shell(this, desktop, AppSettings.LoadUser(), Offline);
        base.OnFrameworkInitializationCompleted();
    }
}
