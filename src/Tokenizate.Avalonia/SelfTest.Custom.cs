using System.IO.Compression;
using System.Text;
using SkiaSharp;

namespace Tokenizate.Ui;

/// <summary>Pruebas de la personalización y de los datos ocultos.</summary>
internal static partial class SelfTest
{
    private static List<string> CustomTests()
    {
        var fails = new List<string>();
        void Check(bool ok, string what) { if (!ok) fails.Add(what); }
        var dir = Directory.CreateTempSubdirectory("tokenizate-selftest-").FullName;
        try
        {
            ScaleAndLevels(Check);
            Hidden(Check, dir);
            Images(Check, dir);
            Themes(Check, dir);
        }
        catch (Exception ex) { fails.Add("personalización: " + ex.GetType().Name + ": " + ex.Message); }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch (Exception) { }
        }
        return fails;
    }

    private static void ScaleAndLevels(Action<bool, string> check)
    {
        var p = Palette.Resolve(AppSettings.Dark, new Dictionary<string, string> { ["Low"] = "#000000", ["Mid"] = "#808080", ["High"] = "#FF0000" });
        check(Palette.Hex(p.Scale(0)) == "#000000" && Palette.Hex(p.Scale(50)) == "#808080" && Palette.Hex(p.Scale(100)) == "#FF0000"
            && Palette.Hex(p.Scale(25)) == "#404040" && Palette.Hex(p.Scale(75)) == "#C04040" && p.Scale(400) == p.Scale(100), "interpolación de la escala");
        check(Palette.Resolve(AppSettings.Dark).Scale(70) == Palette.From(UsageLevel.ColorFor(70)), "sin colores propios, la escala de siempre");
        check(Palette.Ratio(p.OnChip(0), p.ChipBackground) >= 3, "la escala oscura se ve en la pantallita");
        var light = Palette.Resolve(AppSettings.Dark, new Dictionary<string, string> { ["Background"] = "#FFFFFF", ["Text"] = "#101010" });
        check(light.IsLight && Palette.Ratio(light.Muted, light.Background) >= 4.5, "texto secundario derivado");

        var def = Levels.Default();
        check(def.Count == 10 && def[0].From == 0 && def[^1].From == 95, "tramos por defecto");
        var n = Levels.Normalize([new() { From = 70 }, null, new() { From = 300 }, new() { From = 20 }, new() { From = 70 }]);
        check(string.Join(",", n.Select(x => x.From)) == "0,70,100", "tramos ordenados, sin repetidos y desde 0");
        check(Levels.For(n, 69.9).From == 0 && Levels.For(n, 70).From == 70 && Levels.For([], 100).From == 95, "tramo de un %");
        var list = Levels.Default();
        check(Levels.SetFrom(list, 1, 99) == 19 && Levels.SetFrom(list, 1, -4) == 1 && Levels.SetFrom(list, 0, 30) == 0, "el inicio no rebasa a sus vecinos");
        int count = list.Count;
        check(Levels.Add(list) && list.Count == count + 1 && list.Select(x => x.From).SequenceEqual(list.Select(x => x.From).Order().Distinct()), "agregar tramo");
        Levels.Remove(list, 0);
        check(list.Count == count + 1 && list[0].From == 0, "el primer tramo no se quita");
    }

    private static void Hidden(Action<bool, string> check, string dir)
    {
        var projects = new ProjectReport(
            [new("secreto", "Ubuntu", 900, 900), new("web", "Windows", 100, 100), new("viejo", "Windows", 0, 5)],
            null, DateTimeOffset.Now, [new("Opus", 900, 75), new("Sonnet", 300, 25)]);
        var hidden = new HashSet<string> { Items.Model("Opus"), Items.Project(projects.Rows[0]), Items.Limit("Modelo que hoy no hay") };
        var models = Items.Models(projects, hidden).ToList();
        check(models is [{ Name: "Sonnet", Percent: 25 }], "ocultar un modelo no recalcula los demás");
        check(Items.Projects(projects, hidden).Select(x => x.Name).SequenceEqual(["web"]), "oculta un proyecto por nombre y equipo");
        check(Items.Known(Sections.Projects, null, projects, hidden).Any(x => x.Label == "secreto · Ubuntu"), "el oculto sigue en Ajustes");
        check(Items.Known(Sections.Usage, null, null, hidden).Any(x => x.Label == "Modelo que hoy no hay"), "oculto sin datos sigue en Ajustes");

        var file = Path.Combine(dir, "hidden.json");
        var s = AppSettings.Load(file, () => new Settings());
        s.Hidden.UnionWith([Items.Session, Items.Project(projects.Rows[0]), "basura"]);
        s.Save();
        var back = AppSettings.Load(file, () => new Settings());
        check(back.Hidden.SetEquals([Items.Session, Items.Project(projects.Rows[0])]), "guarda los ocultos con clave estable");
    }

    private static byte[] Picture(int w, int h, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bmp = new SKBitmap(w, h);
        bmp.Erase(SKColors.CornflowerBlue);
        using var data = bmp.Encode(format, 90);
        return data.ToArray();
    }

    private static string? Error(Action action)
    {
        try { action(); return null; }
        catch (PersonalizationException ex) { return ex.Key; }
    }

    private static (int W, int H) Size(byte[] png)
    {
        using var data = SKData.CreateCopy(png);
        using var codec = SKCodec.Create(data);
        return (codec.Info.Width, codec.Info.Height);
    }

    private static void Images(Action<bool, string> check, string dir)
    {
        check(Size(CustomImages.Prepare(Picture(3000, 1000), 256)) == (256, 85), "reduce al lado mayor");
        check(Size(CustomImages.Prepare(Picture(40, 30, SKEncodedImageFormat.Jpeg), 2560)) == (40, 30), "acepta JPG sin agrandar");
        check(Error(() => CustomImages.Prepare(Encoding.UTF8.GetBytes("no soy imagen"), 256)) == "err.image", "rechaza lo que no es imagen");
        check(Error(() => CustomImages.Prepare(Picture(20, 20, SKEncodedImageFormat.Webp), 256)) == "err.image", "solo PNG y JPG");
        check(Error(() => CustomImages.Prepare(Picture(2000, 2000)[..200], 256)) == "err.image", "imagen cortada");
        check(Error(() => CustomImages.Prepare(Picture(8001, 2), 256)) == "err.image.dim", "dimensiones máximas");
        check(Error(() => CustomImages.ReadLimited(new MemoryStream(new byte[100]), 99)) == "err.image.big", "tope de bytes reales");

        var folder = Path.Combine(dir, "limpieza", "custom");
        var mine = CustomImages.Store(folder, Picture(8, 8));
        var foreign = Path.Combine(folder, "foto.png");
        var outside = Path.Combine(dir, "limpieza", "img-" + new string('a', 32) + ".png");
        File.WriteAllText(foreign, "x");
        File.WriteAllText(outside, "x");
        CustomImages.Delete(folder, [mine, "foto.png", "../" + Path.GetFileName(outside), outside]);
        check(!File.Exists(Path.Combine(folder, mine)) && File.Exists(foreign) && File.Exists(outside), "la limpieza no borra archivos ajenos");
        var broken = "img-" + new string('b', 32) + ".png";
        File.WriteAllText(Path.Combine(folder, broken), "dañada");
        check(CustomImages.Load(folder, broken) is null && CustomImages.Load(folder, "img-" + new string('c', 32) + ".png") is null,
            "imagen dañada o faltante: fondo normal");
    }

    private static byte[] Zip(params (string Name, byte[] Data)[] entries)
    {
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
            foreach (var (name, data) in entries)
            {
                using var s = zip.CreateEntry(name, CompressionLevel.SmallestSize).Open();
                s.Write(data);
            }
        return buffer.ToArray();
    }

    private static byte[] Json(string image = "null", string levels = "[]", string colors = "{}", int transparency = 10) => Encoding.UTF8.GetBytes(
        $$"""{"format":"tokentheme","version":1,"theme":"light","transparency":{{transparency}},"background":{"image":{{image}},"mode":"tile","dim":20},"colors":{{colors}},"levels":{{levels}}}""");

    private static void Themes(Action<bool, string> check, string dir)
    {
        var source = AppSettings.Load(Path.Combine(dir, "origen", "settings-v2.json"), () => new Settings());
        source.RemoteHost = "usuario@equipo-privado";
        source.RemoteName = "NombrePrivado";
        source.Language = "en";
        source.X = 1234;
        source.Hidden.Add("project:Equipo\u001fProyectoPrivado");
        source.Theme = AppSettings.Contrast;
        source.BackgroundImage = CustomImages.Store(source.CustomFolder!, Picture(100, 50));
        source.BackgroundMode = AppSettings.Fit;
        source.BackgroundDim = 55;
        source.Colors["Accent"] = "#AA00BB";
        source.LevelImages = Levels.Default();
        source.LevelImages[3].Image = CustomImages.Store(source.CustomFolder!, Picture(20, 20));
        var zip = ThemeFile.Export(source);

        using (var archive = new ZipArchive(new MemoryStream(zip)))
        {
            var names = archive.Entries.Select(e => e.FullName).Order().ToList();
            check(names.SequenceEqual(["background.png", "level-03.png", "theme.json"]), "entradas del tema: " + string.Join(",", names));
            using var reader = new StreamReader(archive.GetEntry("theme.json")!.Open());
            var json = reader.ReadToEnd();
            check(!new[] { "privado", "Privado", "Remote", "Language", "\"X\"", "img-", "custom", ":\\" }.Any(json.Contains), "el tema no lleva datos privados");
        }

        var target = AppSettings.Load(Path.Combine(dir, "destino", "settings-v2.json"), () => new Settings());
        target.RemoteHost = "se-conserva";
        var old = CustomImages.Store(target.CustomFolder!, Picture(9, 9));
        target.BackgroundImage = old;
        target.Save();
        ThemeFile.Import(new MemoryStream(zip), target);
        var back = AppSettings.Load(Path.Combine(dir, "destino", "settings-v2.json"), () => new Settings());
        check(back is { Theme: AppSettings.Contrast, BackgroundMode: AppSettings.Fit, BackgroundDim: 55, RemoteHost: "se-conserva" }
            && back.Colors["Accent"] == "#AA00BB" && back.LevelImages.Count == 10 && back.Images().Count == 2
            && back.Images().All(i => File.Exists(Path.Combine(back.CustomFolder!, i))), "ida y vuelta de un tema");
        check(!File.Exists(Path.Combine(target.CustomFolder!, old)), "al importar se borra la imagen que ya no se usa");

        var before = File.ReadAllText(Path.Combine(dir, "destino", "settings-v2.json"));
        var files = Directory.GetFiles(Path.Combine(dir, "destino"), "*", SearchOption.AllDirectories).Order().ToList();
        void Rejects(string what, byte[] data)
        {
            var error = Error(() => ThemeFile.Import(new MemoryStream(data), target));
            check(error?.StartsWith("err.theme") == true || error?.StartsWith("err.image") == true, "se aceptó " + what);
        }
        var png = Picture(10, 10);
        var bigJson = new byte[ThemeFile.MaxJson + 1];
        Array.Fill(bigJson, (byte)' ');
        Rejects("basura en vez de zip", [1, 2, 3, 4]);
        Rejects("un zip sin theme.json", Zip(("../theme.json", Json()), ("C:/theme.json", Json())));
        Rejects("una ruta con ../", Zip(("theme.json", Json("\"../background.png\"")), ("../background.png", png)));
        Rejects("un nombre de tramo con ruta", Zip(("theme.json", Json(levels: """[{"from":0,"image":"a/level-00.png"}]""")), ("a/level-00.png", png)));
        Rejects("theme.json enorme", Zip(("theme.json", bigJson)));
        Rejects("una bomba comprimida", Zip(("theme.json", Json("\"background.png\"")), ("background.png", new byte[CustomImages.MaxBytes + 1])));
        Rejects("json inválido", Zip(("theme.json", Encoding.UTF8.GetBytes("{no"))));
        Rejects("demasiadas entradas", Zip([("theme.json", Json()), .. Enumerable.Range(0, ThemeFile.MaxEntries).Select(i => ($"x{i}", new byte[1]))]));
        Rejects("un zip de más de 20 MB", new byte[ThemeFile.MaxZip + 1]);
        Rejects("una imagen dañada", Zip(("theme.json", Json("\"background.png\"")), ("background.png", [1, 2, 3])));
        Rejects("una imagen de más de 8000 px", Zip(("theme.json", Json("\"background.png\"")), ("background.png", Picture(8001, 2))));
        Rejects("la segunda imagen dañada", Zip(("theme.json", Json("\"background.png\"", """[{"from":0,"image":"level-00.png"}]""")),
            ("background.png", png), ("level-00.png", [9])));
        Rejects("un color inválido", Zip(("theme.json", Json(colors: """{"Accent":"red"}"""))));
        Rejects("una clave de color desconocida", Zip(("theme.json", Json(colors: """{"Otra":"#000000"}"""))));
        Rejects("transparencia fuera de rango", Zip(("theme.json", Json(transparency: 100))));
        Rejects("tramos desordenados", Zip(("theme.json", Json(levels: """[{"from":0,"image":null},{"from":0,"image":null}]"""))));
        check(File.ReadAllText(Path.Combine(dir, "destino", "settings-v2.json")) == before
            && Directory.GetFiles(Path.Combine(dir, "destino"), "*", SearchOption.AllDirectories).Order().SequenceEqual(files)
            && target.Theme == AppSettings.Contrast, "un tema rechazado no cambia nada");
    }
}
