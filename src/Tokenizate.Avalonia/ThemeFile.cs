using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Tokenizate.Ui;

/// <summary>
/// Temas .tokentheme: zip con theme.json e imágenes. Solo apariencia (tema, transparencia, fondo, colores y tramos);
/// nunca equipo remoto, idioma, posición, elementos ocultos, rutas ni nombres originales.
/// Al importar todo es entrada no confiable: no se extrae nada por ruta, se leen con tope solo las entradas
/// esperadas y o se aplica completo o no cambia nada.
/// </summary>
public static partial class ThemeFile
{
    public const string Extension = "tokentheme";
    public const long MaxZip = 20 * 1024 * 1024;
    public const int MaxEntries = 40;
    public const long MaxJson = 1024 * 1024;
    private const string JsonName = "theme.json";
    private const string BackgroundName = "background.png";

    [GeneratedRegex(@"^level-[01][0-9]\.png\z")]
    private static partial Regex LevelName();

    public static byte[] Export(AppSettings s)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            // Devuelve el nombre dentro del zip, o null si no hay imagen o ya no existe.
            string? Add(string? stored, string name)
            {
                if (s.CustomFolder is not { } folder || !CustomImages.IsOurName(stored)) return null;
                var path = Path.Combine(folder, stored!);
                if (!File.Exists(path)) return null;
                using var file = File.OpenRead(path);
                var data = CustomImages.ReadLimited(file, CustomImages.MaxBytes);
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(data);
                return name;
            }

            var levels = new JsonArray();
            for (int i = 0; i < s.LevelImages.Count; i++)
                levels.Add(new JsonObject { ["from"] = s.LevelImages[i].From, ["image"] = Add(s.LevelImages[i].Image, $"level-{i:00}.png") });
            var colors = new JsonObject();
            foreach (var (key, value) in s.Colors) colors[key] = value;
            var json = new JsonObject
            {
                ["format"] = Extension,
                ["version"] = 1,
                ["theme"] = s.Theme,
                ["transparency"] = s.Transparency,
                ["background"] = new JsonObject
                {
                    ["image"] = Add(s.BackgroundImage, BackgroundName),
                    ["mode"] = s.BackgroundMode,
                    ["dim"] = s.BackgroundDim,
                },
                ["colors"] = colors,
                ["levels"] = levels,
            };
            using var w = new StreamWriter(zip.CreateEntry(JsonName).Open());
            w.Write(json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        if (buffer.Length > MaxZip) throw new PersonalizationException("err.theme.big");
        return buffer.ToArray();
    }

    private sealed record Imported(string Theme, int Transparency, byte[]? Background, string Mode, int Dim,
        Dictionary<string, string> Colors, List<(int From, byte[]? Image)> Levels);

    /// <summary>Aplica el tema a los ajustes y los guarda. Si algo falla lanza <see cref="PersonalizationException"/> sin cambiar nada.</summary>
    public static void Import(Stream input, AppSettings s)
    {
        Imported theme;
        try { theme = Read(CustomImages.ReadLimited(input, MaxZip, "err.theme.big")); }
        catch (PersonalizationException) { throw; }
        catch (Exception) { throw new PersonalizationException("err.theme"); }

        var folder = s.CustomFolder ?? throw new PersonalizationException("err.save");
        var written = new List<string>();
        var before = s.Appearance();
        var oldImages = s.Images();
        try
        {
            string Store(byte[] png)
            {
                var name = CustomImages.Store(folder, png);
                written.Add(name);
                return name;
            }
            var background = theme.Background is null ? null : Store(theme.Background);
            var levels = theme.Levels.Select(l => new LevelImage { From = l.From, Image = l.Image is null ? "" : Store(l.Image) }).ToList();
            s.SetAppearance(new Appearance(theme.Theme, theme.Transparency, background, theme.Mode, theme.Dim, theme.Colors, levels));
            if (!s.Save()) throw new PersonalizationException("err.save");
        }
        catch (Exception ex)
        {
            s.SetAppearance(before);
            CustomImages.Delete(folder, written);
            throw ex as PersonalizationException ?? new PersonalizationException("err.save");
        }
        CustomImages.Delete(folder, oldImages.Except(s.Images()));
    }

    private static Imported Read(byte[] data)
    {
        using var zip = new ZipArchive(new MemoryStream(data), ZipArchiveMode.Read);
        if (zip.Entries.Count > MaxEntries) throw new PersonalizationException("err.theme.big");

        // Solo por nombre exacto y esperado; lo demás del zip se ignora.
        byte[] Entry(string name, long max)
        {
            var found = zip.Entries.Where(e => e.FullName == name).Take(2).ToList();
            if (found.Count != 1) throw new PersonalizationException("err.theme");
            using var stream = found[0].Open();
            return CustomImages.ReadLimited(stream, max, "err.theme.big");
        }

        var json = Entry(JsonName, MaxJson).AsMemory();
        if (json.Span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF])) json = json[3..];
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        void Require(bool ok) { if (!ok) throw new PersonalizationException("err.theme"); }
        JsonElement Get(JsonElement e, string name)
        {
            Require(e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out _));
            return e.GetProperty(name);
        }
        string Text(JsonElement e) { Require(e.ValueKind == JsonValueKind.String); return e.GetString()!; }
        int Number(JsonElement e, int min, int max)
        {
            int n = 0;
            Require(e.ValueKind == JsonValueKind.Number && e.TryGetInt32(out n) && n >= min && n <= max);
            return n;
        }

        Require(Text(Get(root, "format")) == Extension);
        Number(Get(root, "version"), 1, 1);
        var theme = Text(Get(root, "theme"));
        Require(theme is AppSettings.Dark or AppSettings.Light or AppSettings.Contrast);
        var transparency = Number(Get(root, "transparency"), 0, 90);

        var bg = Get(root, "background");
        var mode = Text(Get(bg, "mode"));
        Require(mode is AppSettings.Fill or AppSettings.Fit or AppSettings.Tile);
        var dim = Number(Get(bg, "dim"), 0, AppSettings.MaxDim);

        var colors = new Dictionary<string, string>();
        var colorsElement = Get(root, "colors");
        Require(colorsElement.ValueKind == JsonValueKind.Object);
        foreach (var c in colorsElement.EnumerateObject())
        {
            var hex = Text(c.Value);
            Require(Palette.Keys.Contains(c.Name) && Palette.TryParse(hex, out _) && colors.TryAdd(c.Name, hex));
        }

        var levelsElement = Get(root, "levels");
        Require(levelsElement.ValueKind == JsonValueKind.Array && levelsElement.GetArrayLength() <= Levels.Max);
        var list = new List<(int From, string? Image)>();
        foreach (var l in levelsElement.EnumerateArray())
        {
            var from = Number(Get(l, "from"), 0, 100);
            Require(list.Count == 0 ? from == 0 : from > list[^1].From);
            var image = Get(l, "image");
            string? name = image.ValueKind == JsonValueKind.Null ? null : Text(image);
            Require(name is null || LevelName().IsMatch(name));
            list.Add((from, name));
        }

        var backgroundElement = Get(bg, "image");
        byte[]? background = null;
        if (backgroundElement.ValueKind != JsonValueKind.Null)
        {
            Require(Text(backgroundElement) == BackgroundName);
            background = CustomImages.Prepare(Entry(BackgroundName, CustomImages.MaxBytes), CustomImages.BackgroundSide);
        }
        var levels = list.Select(l => (l.From, l.Image is null ? null
            : CustomImages.Prepare(Entry(l.Image, CustomImages.MaxBytes), CustomImages.LevelSide))).ToList();

        return new Imported(theme, transparency, background, mode, dim, colors, levels);
    }
}
