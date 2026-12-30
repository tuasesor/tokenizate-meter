using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tokenizate.Ui;

public sealed class SectionPref
{
    public string Id { get; set; } = "";
    public bool Visible { get; set; } = true;
}

public sealed class WindowSize
{
    public double Width { get; set; }
    public double Height { get; set; }
}

/// <summary>Fase 2: imagen propia para un rango de % (sin interfaz todavía).</summary>
public sealed class LevelImage
{
    public double From { get; set; }
    public double To { get; set; }
    public string ImagePath { get; set; } = "";
}

/// <summary>Secciones del modo completo, en su orden inicial.</summary>
public static class Sections
{
    public const string Usage = "sessions";
    public const string Models = "models";
    public const string Breakdown = "breakdown";
    public const string Projects = "projects";
    public static readonly string[] All = [Usage, Models, Breakdown, Projects];

    /// <summary>Quita desconocidas y repetidas (manda la primera) y agrega al final las que falten.</summary>
    public static List<SectionPref> Normalize(IEnumerable<SectionPref?>? list)
    {
        var result = new List<SectionPref>();
        foreach (var s in list ?? [])
            if (s is not null && All.Contains(s.Id) && result.All(x => x.Id != s.Id)) result.Add(s);
        foreach (var id in All)
            if (result.All(x => x.Id != id)) result.Add(new SectionPref { Id = id });
        return result;
    }
}

/// <summary>Preferencias de la versión 2 en settings-v2.json, junto a las de la 1.x (que nunca se escriben).</summary>
public sealed class AppSettings
{
    public const string Basic = "basic";
    public const string Full = "full";
    public const string Dark = "dark";
    public const string Light = "light";
    public const string Contrast = "contrast";

    public string Metric { get; set; } = Metrics.Session;
    public string? Language { get; set; }
    public string? RemoteHost { get; set; }
    public string RemoteName { get; set; } = "Ubuntu";
    /// <summary>Transparencia del fondo, 0–90 %.</summary>
    public int Transparency { get; set; } = 15;
    public string Mode { get; set; } = Full;
    public string Theme { get; set; } = Dark;
    public bool Pinned { get; set; }
    public bool Visible { get; set; } = true;
    public List<SectionPref> Sections { get; set; } = Ui.Sections.Normalize(null);
    public int? X { get; set; }
    public int? Y { get; set; }
    /// <summary>Tamaño elegido por el usuario en cada modo; null = la altura se ajusta al contenido.</summary>
    public WindowSize? BasicSize { get; set; }
    public WindowSize? FullSize { get; set; }

    // ---------- Fase 2 (sin interfaz todavía) ----------
    public string? BackgroundImage { get; set; }
    public double BackgroundImageOpacity { get; set; } = 1;
    /// <summary>Clave de la paleta → "#RRGGBB". Se aplican en <see cref="Palette.Resolve"/>.</summary>
    public Dictionary<string, string> Colors { get; set; } = [];
    public List<LevelImage> LevelImages { get; set; } = [];

    public WindowSize? SizeFor(string mode) => mode == Full ? FullSize : BasicSize;

    public void SetSize(string mode, WindowSize? size)
    {
        if (mode == Full) FullSize = size; else BasicSize = size;
    }

    private string? _path; // null = no se guarda (preview)

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static string DataFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tokenizate");

    /// <summary>Ajustes del usuario; la primera vez importa de la 1.x.</summary>
    public static AppSettings LoadUser()
    {
        var path = Path.Combine(DataFolder, "settings-v2.json");
        bool first = !File.Exists(path);
        var s = Load(path, Settings.Load);
        if (first) s.Save();
        return s;
    }

    /// <summary>Lee el archivo; si no existe o está dañado, parte de lo que dé <paramref name="import"/>.</summary>
    public static AppSettings Load(string path, Func<Settings> import)
    {
        JsonObject? o = null;
        try { if (File.Exists(path)) o = JsonNode.Parse(File.ReadAllText(path)) as JsonObject; }
        catch (Exception) { /* archivo dañado */ }

        var s = o is null ? Import(import()) : Read(o);
        s._path = path;
        s.Validate();
        return s;
    }

    public static AppSettings Import(Settings old) => new()
    {
        Metric = old.Metric,
        Language = old.Language,
        RemoteHost = old.RemoteHost,
        RemoteName = old.RemoteName,
        Transparency = old.WidgetTransparency,
    };

    // Campo por campo: un valor inválido no tira el resto del archivo.
    private static AppSettings Read(JsonObject o)
    {
        var s = new AppSettings();
        void Get<T>(string name, Action<T> set)
        {
            try { if (o[name] is { } node && node.Deserialize<T>() is { } v) set(v); }
            catch (Exception) { /* se queda el valor por defecto */ }
        }
        Get<string>(nameof(Metric), v => s.Metric = v);
        Get<string>(nameof(Language), v => s.Language = v);
        Get<string>(nameof(RemoteHost), v => s.RemoteHost = v);
        Get<string>(nameof(RemoteName), v => s.RemoteName = v);
        Get<int>(nameof(Transparency), v => s.Transparency = v);
        Get<string>(nameof(Mode), v => s.Mode = v);
        Get<string>(nameof(Theme), v => s.Theme = v);
        Get<bool>(nameof(Pinned), v => s.Pinned = v);
        Get<bool>(nameof(Visible), v => s.Visible = v);
        Get<List<SectionPref>>(nameof(Sections), v => s.Sections = v);
        Get<int>(nameof(X), v => s.X = v);
        Get<int>(nameof(Y), v => s.Y = v);
        Get<WindowSize>(nameof(BasicSize), v => s.BasicSize = v);
        Get<WindowSize>(nameof(FullSize), v => s.FullSize = v);
        Get<string>(nameof(BackgroundImage), v => s.BackgroundImage = v);
        Get<double>(nameof(BackgroundImageOpacity), v => s.BackgroundImageOpacity = v);
        Get<Dictionary<string, string>>(nameof(Colors), v => s.Colors = v);
        Get<List<LevelImage>>(nameof(LevelImages), v => s.LevelImages = v);
        return s;
    }

    private void Validate()
    {
        if (Metric is not (Metrics.Session or Metrics.Weekly)) Metric = Metrics.Session;
        if (Mode is not (Basic or Full)) Mode = Full;
        if (Theme is not (Dark or Light or Contrast)) Theme = Dark;
        Language = L.Normalize(Language);
        Transparency = Math.Clamp(Transparency, 0, 90);
        Sections = Ui.Sections.Normalize(Sections);
        if (!IsValid(BasicSize)) BasicSize = null;
        if (!IsValid(FullSize)) FullSize = null;
        BackgroundImageOpacity = double.IsFinite(BackgroundImageOpacity) ? Math.Clamp(BackgroundImageOpacity, 0, 1) : 1;
        LevelImages = LevelImages.Where(x => x is not null).ToList();

        static bool IsValid(WindowSize? z) => z is { Width: >= 100 and < 10000, Height: >= 100 and < 10000 };
    }

    /// <summary>Escritura atómica: temporal + reemplazo.</summary>
    public void Save()
    {
        if (_path is null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, _path, overwrite: true);
        }
        catch (Exception) { /* no es crítico */ }
    }
}
