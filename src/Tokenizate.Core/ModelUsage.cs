using System.Text.RegularExpressions;

namespace Tokenizate;

/// <summary>Una fila de "Por modelo": nombre legible, tokens de la semana y % del total. Name vacío = "Otros".</summary>
public sealed record ModelRow(string Name, long Tokens, double Percent);

/// <summary>Reparto de tokens de Claude Code por modelo desde el inicio de la semana de uso.</summary>
public static partial class ModelUsage
{
    /// <summary>Filas visibles; lo demás se junta en "Otros".</summary>
    public const int MaxRows = 4;

    /// <summary>Inicio de la semana de uso (reinicio semanal − 7 días), o null si no se conoce el reinicio.</summary>
    /// <remarks>Si la lectura guardada es vieja y su reinicio ya pasó, avanza a la semana en curso.</remarks>
    public static DateTimeOffset? WeekStart(UsageLimit? weekly, DateTimeOffset now)
    {
        if (weekly?.ResetsAt is not { } reset) return null;
        while (reset <= now) reset = reset.AddDays(7);
        return reset.AddDays(-7);
    }

    /// <summary>"claude-opus-5-5" → "Opus 5.5"; "claude-3-5-sonnet-20241022" → "Sonnet 3.5". Si no lo reconoce, el id tal cual.</summary>
    public static string DisplayName(string id)
    {
        var m = NewStyle().Match(id);
        if (!m.Success) m = OldStyle().Match(id);
        if (!m.Success) return id;
        var family = m.Groups["f"].Value;
        var version = m.Groups["v"].Value.Replace('-', '.');
        return char.ToUpperInvariant(family[0]) + family[1..] + (version.Length > 0 ? " " + version : "");
    }

    // Versión: uno o dos números de 1–2 dígitos; así la fecha final (20241022) no se confunde con la versión.
    [GeneratedRegex(@"claude-(?<f>[a-z]+)(-(?<v>\d{1,2}(-\d{1,2})?)(?!\d))?")]
    private static partial Regex NewStyle();

    [GeneratedRegex(@"claude-(?<v>\d{1,2}(-\d{1,2})?)-(?<f>[a-z]+)")]
    private static partial Regex OldStyle();

    /// <summary>Agrupa por nombre legible, ordena de mayor a menor y deja <see cref="MaxRows"/> filas + "Otros".</summary>
    public static List<ModelRow> Rows(IReadOnlyDictionary<string, long> tokensById)
    {
        var groups = tokensById.Where(x => x.Value > 0)
            .GroupBy(x => DisplayName(x.Key))
            .Select(x => (Name: x.Key, Tokens: x.Sum(y => y.Value)))
            .OrderByDescending(x => x.Tokens).ThenBy(x => x.Name, StringComparer.Ordinal)
            .ToList();
        double total = groups.Sum(x => x.Tokens);
        var rows = groups.Take(MaxRows).Select(x => new ModelRow(x.Name, x.Tokens, 100 * x.Tokens / total)).ToList();
        long rest = groups.Skip(MaxRows).Sum(x => x.Tokens);
        if (rest > 0) rows.Add(new ModelRow("", rest, 100 * rest / total));
        return rows;
    }

    /// <summary>Pruebas (Tokenizate.exe --selftest). Devuelve los fallos.</summary>
    public static List<string> SelfTest()
    {
        var fails = new List<string>();
        void Name(string id, string expected)
        {
            if (DisplayName(id) != expected) fails.Add($"{id} → {DisplayName(id)} (esperado {expected})");
        }
        void Check(bool ok, string what) { if (!ok) fails.Add(what); }

        Name("claude-opus-5-5", "Opus 5.5");
        Name("claude-opus-5-6[1m]", "Opus 5.6");
        Name("claude-opus-5", "Opus 5");
        Name("claude-sonnet-4-20250514", "Sonnet 4");
        Name("claude-haiku-4-5-20251001", "Haiku 4.5");
        Name("claude-3-5-sonnet-20241022", "Sonnet 3.5");
        Name("us.anthropic.claude-opus-4-1-20250805-v1:0", "Opus 4.1");
        Name("otro-modelo", "otro-modelo");

        var rows = Rows(new Dictionary<string, long>
        {
            ["claude-opus-5-5"] = 300, ["claude-opus-5-5[1m]"] = 200, ["claude-sonnet-5-5"] = 250, ["claude-haiku-5-5"] = 100,
            ["claude-opus-5"] = 80, ["claude-sonnet-5"] = 40, ["claude-haiku-4-5"] = 30, ["<synthetic>"] = 0,
        });
        Check(rows.Count == MaxRows + 1, "4 filas + Otros");
        Check(rows[0] is { Name: "Opus 5.5", Tokens: 500, Percent: 50 }, "junta variantes del mismo modelo y ordena");
        Check(rows[^1] is { Name: "", Tokens: 70, Percent: 7 }, "Otros suma lo demás");
        Check(Rows(new Dictionary<string, long>()).Count == 0, "sin uso → sin filas");

        var reset = new DateTimeOffset(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);
        var weekly = new UsageLimit(UsageClient.WeeklyName, 50, reset);
        Check(WeekStart(weekly, reset.AddDays(-3)) == reset.AddDays(-7), "inicio = reinicio − 7 días");
        Check(WeekStart(weekly, reset.AddHours(1)) == reset, "lectura vieja: avanza a la semana en curso");
        Check(WeekStart(null, reset) is null, "sin reinicio → sin inicio");
        return fails;
    }
}
