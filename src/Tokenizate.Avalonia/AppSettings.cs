using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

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

/// <summary>Lo que viaja en un tema: solo cómo se ve.</summary>
public sealed record Appearance(string Theme, int Transparency, string? BackgroundImage, string BackgroundMode, int BackgroundDim,
    Dictionary<string, string> Colors, List<LevelImage> LevelImages);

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
    public const string Fill = "fill";
    public const string Fit = "fit";
    public const string Tile = "tile";
    public const int MaxDim = 80;

    public string Metric { get; set; } = Metrics.Session;
    public string? Language { get; set; }
    public string? RemoteHost { get; set; }
    public string RemoteName { get; set; } = "Ubuntu";
    /// <summary>Transparencia del fondo, 0–90 %.</summary>
    public int Transparency { get; set; } = 15;
    public string Mode { get; set; } = Full;
    public string Theme { get; set; } = Dark;
    public bool Pinned { get; set; }
    /// <summary>Avisos del sistema al 80, 95 y 100 %.</summary>
    public bool LimitAlerts { get; set; } = true;
    /// <summary>Aviso diario si el uso semanal va arriba del ritmo.</summary>
    public bool PaceAlert { get; set; } = true;
    /// <summary>Último umbral avisado (0, 80, 95 o 100) y último día de ritmo avisado, para no repetir al reabrir.</summary>
    public int LastAlert { get; set; }
    public string? LastPaceAlert { get; set; }
    public bool Visible { get; set; } = true;
    public List<SectionPref> Sections { get; set; } = Ui.Sections.Normalize(null);
    public int? X { get; set; }
    public int? Y { get; set; }
    /// <summary>Tamaño elegido por el usuario en cada modo; null = la altura se ajusta al contenido.</summary>
    public WindowSize? BasicSize { get; set; }
    public WindowSize? FullSize { get; set; }

    /// <summary>Datos sueltos que no se muestran (claves de <see cref="Items"/>).</summary>
    public HashSet<string> Hidden { get; set; } = [];

    // ---------- Personalización ----------
    /// <summary>Nombre del archivo en custom/ (nunca una ruta).</summary>
    public string? BackgroundImage { get; set; }
    public string BackgroundMode { get; set; } = Fill;
    /// <summary>Velo del color de fondo del tema sobre la imagen, 0–80 %.</summary>
    public int BackgroundDim { get; set; } = 40;
    /// <summary>Clave de <see cref="Palette.Keys"/> → "#RRGGBB". Se aplican en <see cref="Palette.Resolve"/>.</summary>
    public Dictionary<string, string> Colors { get; set; } = [];
    /// <summary>Vacía = los tramos por defecto, sin imágenes.</summary>
    public List<LevelImage> LevelImages { get; set; } = [];
    public bool TrayImages { get; set; }

    /// <summary>Carpeta de datos de estos ajustes.</summary>
    [JsonIgnore] public string? Folder { get; set; }
    [JsonIgnore] public string? CustomFolder => Folder is null ? null : Path.Combine(Folder, "custom");

    public Palette ResolvePalette() => Palette.Resolve(Theme, Colors);

    /// <summary>Imágenes propias en uso.</summary>
    public List<string> Images() =>
        LevelImages.Select(x => x.Image).Append(BackgroundImage ?? "").Where(CustomImages.IsOurName).Distinct().ToList();

    public Appearance Appearance() => new(Theme, Transparency, BackgroundImage, BackgroundMode, BackgroundDim,
        new(Colors), LevelImages.Select(x => new LevelImage { From = x.From, Image = x.Image }).ToList());

    public void SetAppearance(Appearance a)
    {
        (Theme, Transparency, BackgroundImage, BackgroundMode, BackgroundDim, Colors, LevelImages) =
            (a.Theme, a.Transparency, a.BackgroundImage, a.BackgroundMode, a.BackgroundDim, a.Colors, a.LevelImages);
    }

    /// <summary>Aplica un cambio, guarda y borra las imágenes propias que dejaron de usarse.</summary>
    public void Replace(Action change)
    {
        var before = Images();
        change();
        if (Save() && CustomFolder is { } folder) CustomImages.Delete(folder, before.Except(Images()));
    }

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
    public static AppSettings LoadUser(string? folder = null)
    {
        var path = Path.Combine(folder ?? DataFolder, "settings-v2.json");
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
        s.Folder = Path.GetDirectoryName(Path.GetFullPath(path));
        s.Validate();
        return s;
    }

    public static AppSettings Import(Settings old) => new()
    {
        Metric = old.Metric,
        Language = old.Language,
        RemoteHost = old.RemoteHost,
        RemoteName = old.RemoteName,
        PaceAlert = old.PaceAlert,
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
        Get<bool>(nameof(LimitAlerts), v => s.LimitAlerts = v);
        Get<bool>(nameof(PaceAlert), v => s.PaceAlert = v);
        Get<int>(nameof(LastAlert), v => s.LastAlert = v);
        Get<string>(nameof(LastPaceAlert), v => s.LastPaceAlert = v);
        Get<bool>(nameof(Visible), v => s.Visible = v);
        Get<List<SectionPref>>(nameof(Sections), v => s.Sections = v);
        Get<int>(nameof(X), v => s.X = v);
        Get<int>(nameof(Y), v => s.Y = v);
        Get<WindowSize>(nameof(BasicSize), v => s.BasicSize = v);
        Get<WindowSize>(nameof(FullSize), v => s.FullSize = v);
        Get<string>(nameof(BackgroundImage), v => s.BackgroundImage = v);
        Get<HashSet<string>>(nameof(Hidden), v => s.Hidden = v);
        Get<string>(nameof(BackgroundMode), v => s.BackgroundMode = v);
        Get<int>(nameof(BackgroundDim), v => s.BackgroundDim = v);
        Get<bool>(nameof(TrayImages), v => s.TrayImages = v);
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
        Hidden = Hidden.Where(Items.IsKey).Take(500).ToHashSet();
        if (!CustomImages.IsOurName(BackgroundImage)) BackgroundImage = null;
        if (BackgroundMode is not (Fill or Fit or Tile)) BackgroundMode = Fill;
        BackgroundDim = Math.Clamp(BackgroundDim, 0, MaxDim);
        Colors = Colors.Where(c => Palette.Keys.Contains(c.Key) && Palette.TryParse(c.Value, out _)).ToDictionary();
        LevelImages = Levels.Normalize(LevelImages);
        foreach (var level in LevelImages)
            if (!CustomImages.IsOurName(level.Image)) level.Image = "";

        static bool IsValid(WindowSize? z) => z is { Width: >= 100 and < 10000, Height: >= 100 and < 10000 };
    }

    /// <summary>Escritura atómica: temporal + reemplazo.</summary>
    public bool Save()
    {
        if (_path is null) return true;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            var tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(this, Json));
            File.Move(tmp, _path, overwrite: true);
            return true;
        }
        catch (Exception) { return false; }
    }
}
