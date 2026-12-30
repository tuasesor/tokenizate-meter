namespace Tokenizate.Ui;

/// <summary>Un dato que se puede ocultar. La clave no depende del idioma.</summary>
public sealed record Item(string Key, string Label);

/// <summary>
/// Datos sueltos del widget que se pueden ocultar (se guardan en <see cref="AppSettings.Hidden"/>).
/// Ocultar no recalcula nada: los demás conservan su %.
/// </summary>
public static class Items
{
    public const string Session = "session";
    public const string Weekly = "weekly";
    public const string Pace = "pace";
    private const int MaxProjects = 5;

    public static string Limit(string name) => "limit:" + name;
    public static string Model(string name) => "model:" + name;
    public static string Share(UsageShare s) => "share:" + (s.Key.Length > 0 ? s.Key : s.Name);
    public static string Project(ProjectRow p) => $"project:{p.Machine}\u001f{p.Name}";

    public static bool IsKey(string? key) => key is Session or Weekly or Pace
        || (key is { Length: < 600 } && new[] { "limit:", "model:", "share:", "project:" }.Any(key.StartsWith));

    public static IEnumerable<ModelRow> Models(ProjectReport? r, ICollection<string> hidden) =>
        (r?.Models ?? []).Where(m => !hidden.Contains(Model(m.Name)));

    public static IEnumerable<UsageShare> Shares(UsageSnapshot s, ICollection<string> hidden) =>
        s.Breakdown.Where(x => !hidden.Contains(Share(x)));

    /// <summary>Los 5 proyectos de hoy, sin contar los ocultos.</summary>
    public static IEnumerable<ProjectRow> Projects(ProjectReport r, ICollection<string> hidden) =>
        r.Rows.Where(x => x.Today > 0 && !hidden.Contains(Project(x))).Take(MaxProjects);

    /// <summary>Nombre visible de una clave, haya datos o no.</summary>
    public static string Label(string key)
    {
        var value = key[(key.IndexOf(':') + 1)..];
        if (key == Session) return L.T("limit.session");
        if (key == Weekly) return L.T("limit.weekly");
        if (key == Pace) return L.T("item.pace");
        if (key.StartsWith("model:")) return value.Length == 0 ? L.T("share.other") : value;
        if (key.StartsWith("share:"))
            return value switch { "claude_code" => "Claude Code", "chat" => "Chats", "cowork" => "Cowork", "other" or "Other" => L.T("share.other"), _ => value };
        if (key.StartsWith("project:"))
        {
            var parts = value.Split('\u001f', 2);
            return parts.Length == 2 ? $"{parts[1]} · {parts[0]}" : value;
        }
        return value;
    }

    /// <summary>Elementos conocidos de una sección: los que tienen datos y los ocultos aunque hoy no los tengan.</summary>
    public static List<Item> Known(string section, UsageSnapshot? s, ProjectReport? r, ICollection<string> hidden)
    {
        var list = new List<Item>();
        void Add(string key, string? label = null)
        {
            if (list.All(x => x.Key != key)) list.Add(new Item(key, label ?? Label(key)));
        }
        string prefix;
        switch (section)
        {
            case Sections.Usage:
                Add(Session); Add(Weekly); Add(Pace);
                foreach (var m in s?.PerModel ?? []) Add(Limit(m.Name), L.LimitName(m));
                prefix = "limit:";
                break;
            case Sections.Models:
                foreach (var m in r?.Models ?? []) Add(Model(m.Name));
                prefix = "model:";
                break;
            case Sections.Breakdown:
                foreach (var x in s?.Breakdown ?? []) Add(Share(x), L.ShareName(x));
                prefix = "share:";
                break;
            default:
                foreach (var p in (r?.Rows ?? []).Where(x => x.Today > 0).Take(15)) Add(Project(p));
                prefix = "project:";
                break;
        }
        foreach (var key in hidden.Where(k => k.StartsWith(prefix)).Order()) Add(key);
        return list;
    }
}
