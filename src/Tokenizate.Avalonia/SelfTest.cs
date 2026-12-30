namespace Tokenizate.Ui;

/// <summary>Pruebas sin interfaz: Tokenizate2 --selftest (código de salida 0 = todo bien).</summary>
internal static partial class SelfTest
{
    public static int Run()
    {
        List<string> fails = [.. Pace.SelfTest(), .. ModelUsage.SelfTest(), .. SectionTests(), .. SettingsTests(), .. PaletteTests(), .. CustomTests(), .. AlertTests()];
        Console.WriteLine(fails.Count == 0 ? "OK: ritmo, uso por modelo, secciones, ajustes, colores, ocultos, imágenes, temas, avisos y arranque" : "FALLAN:\n- " + string.Join("\n- ", fails));
        return fails.Count == 0 ? 0 : 1;
    }

    private static List<string> SectionTests()
    {
        var fails = new List<string>();
        void Check(bool ok, string what) { if (!ok) fails.Add(what); }
        string Ids(IEnumerable<SectionPref> l) => string.Join(",", l.Select(x => x.Id));

        Check(Ids(Sections.Normalize(null)) == "sessions,models,breakdown,projects", "orden inicial de secciones");
        var mixed = Sections.Normalize(
        [
            new() { Id = "projects", Visible = false }, null, new() { Id = "otra" }, new() { Id = "projects" }, new() { Id = "models" },
        ]);
        Check(Ids(mixed) == "projects,models,sessions,breakdown", "quita desconocidas y repetidas, agrega faltantes: " + Ids(mixed));
        Check(!mixed[0].Visible && mixed[1].Visible && mixed[2].Visible, "conserva la visibilidad (manda la primera)");
        return fails;
    }

    private static List<string> SettingsTests()
    {
        var fails = new List<string>();
        void Check(bool ok, string what) { if (!ok) fails.Add(what); }
        var lang = L.Lang;
        var dir = Directory.CreateTempSubdirectory("tokenizate-selftest-").FullName;
        try
        {
            var file = Path.Combine(dir, "settings-v2.json");
            var old = new Settings
            {
                Metric = Metrics.Weekly, Language = "en", RemoteHost = "usuario@equipo", RemoteName = "Servidor", WidgetTransparency = 40,
                WidgetPinned = true,
            };

            var s = AppSettings.Load(file, () => old);
            Check(s is { Metric: Metrics.Weekly, Language: "en", RemoteHost: "usuario@equipo", RemoteName: "Servidor", Transparency: 40 },
                "importa de la 1.x");
            Check(!s.Pinned && s.Mode == AppSettings.Full && !File.Exists(file), "solo importa lo previsto y leer no escribe");

            s.Theme = AppSettings.Light;
            s.FullSize = new WindowSize { Width = 400, Height = 500 };
            s.Colors["Accent"] = "#112233";
            s.LevelImages.Add(new LevelImage { From = 0, Image = "img-" + new string('0', 32) + ".png" });
            s.Sections.Reverse();
            s.Save();
            var back = AppSettings.Load(file, () => throw new InvalidOperationException("no debe importar"));
            Check(back is { Theme: AppSettings.Light, FullSize.Height: 500, BasicSize: null, Transparency: 40 }, "guarda y relee");
            Check(back.Colors["Accent"] == "#112233" && back.LevelImages.Count == 1 && back.Sections[0].Id == Sections.Projects,
                "guarda colores, imágenes y orden");
            Check(!File.Exists(file + ".tmp"), "no deja el temporal");

            File.WriteAllText(file, """
                {"Metric":"mensual","Mode":7,"Theme":"rosa","Transparency":500,"Sections":[{"Id":"x"},{"Id":"models"}],
                 "BasicSize":{"Width":-1,"Height":20},"Colors":null,"LevelImages":[null],"Pinned":true}
                """);
            var bad = AppSettings.Load(file, () => old);
            Check(bad is { Metric: Metrics.Session, Mode: AppSettings.Full, Theme: AppSettings.Dark, Transparency: 90, Pinned: true,
                BasicSize: null } && bad.LevelImages.Count == 0, "valores inválidos se corrigen");
            Check(bad.Sections.Count == 4 && bad.Sections[0].Id == Sections.Models, "secciones normalizadas al leer");

            File.WriteAllText(file, "{esto no es json");
            Check(AppSettings.Load(file, () => old).Metric == Metrics.Weekly, "archivo dañado: vuelve a importar");
        }
        catch (Exception ex) { fails.Add("ajustes: " + ex.GetType().Name + ": " + ex.Message); }
        finally
        {
            L.Lang = lang;
            try { Directory.Delete(dir, recursive: true); } catch (Exception) { }
        }
        return fails;
    }

    private static List<string> PaletteTests()
    {
        var fails = new List<string>();
        foreach (var theme in new[] { AppSettings.Dark, AppSettings.Light, AppSettings.Contrast })
        {
            var p = Palette.Resolve(theme);
            foreach (var (name, color) in new[]
            {
                ("texto", p.Text), ("tenue", p.Muted), ("acento", p.Accent), ("aviso", p.Warning), ("error", p.Error),
            })
                if (Palette.Ratio(color, p.Background) < 4.5) fails.Add($"contraste {theme}/{name} {Palette.Ratio(color, p.Background):0.0}");
            for (int pct = 0; pct <= 100; pct += 5)
                if (Palette.Ratio(p.Readable(Palette.From(UsageLevel.ColorFor(pct))), p.Background) < 4.5)
                    fails.Add($"contraste del semáforo en {theme} al {pct} %");
        }
        var custom = Palette.Resolve(AppSettings.Dark, new Dictionary<string, string> { ["Accent"] = "#FF0000", ["Text"] = "rojo" });
        if (custom.Accent != Avalonia.Media.Colors.Red || custom.Text != Palette.Resolve(AppSettings.Dark).Text)
            fails.Add("colores personalizados");
        return fails;
    }
}
