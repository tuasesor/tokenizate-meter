using System.Net.Http.Headers;
using System.Text.Json;

namespace Tokenizate;

/// <summary>Un límite con su porcentaje usado (0–100) y la hora en que se reinicia.</summary>
/// <remarks>Severity es la que reporta la API en limits[] ("normal", "warning", …), si viene.</remarks>
public sealed record UsageLimit(string Name, double Percent, DateTimeOffset? ResetsAt, string? Severity = null);

/// <summary>Una fila de "En qué lo usas": nombre (Claude Code, Chats…) y % del uso semanal.</summary>
public sealed record UsageShare(string Key, string Name, double Percent);

public sealed record UsageSnapshot(
    UsageLimit? FiveHour,
    UsageLimit? SevenDay,
    IReadOnlyList<UsageLimit> PerModel,
    IReadOnlyList<UsageShare> Breakdown,
    DateTimeOffset FetchedAt)
{
    /// <summary>El límite más apretado: es el que manda en el color del semáforo.</summary>
    public double Worst => Math.Max(FiveHour?.Percent ?? 0, SevenDay?.Percent ?? 0);
}

/// <summary>
/// Lee el uso de la suscripción con el inicio de sesión de Claude Code
/// (%USERPROFILE%\.claude\.credentials.json → claudeAiOauth.accessToken).
/// El token solo se envía a api.anthropic.com y nunca se guarda ni se registra.
/// Nota: este endpoint no está documentado oficialmente y puede cambiar.
/// </summary>
public sealed class UsageClient : IDisposable
{
    private const string Endpoint = "https://api.anthropic.com/api/oauth/usage";
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };
    private readonly TokenProvider _tokens;

    public UsageClient() => _tokens = new TokenProvider(_http);

    private Task<HttpResponseMessage> SendAsync(string token, CancellationToken ct)
    {
        var req = new HttpRequestMessage(HttpMethod.Get, Endpoint);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.Add("anthropic-beta", "oauth-2025-04-20");
        req.Headers.UserAgent.ParseAdd("tokenizate-meter/0.4.1");
        return _http.SendAsync(req, ct);
    }

    public static string CredentialsPath
    {
        get
        {
            var dir = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
            if (string.IsNullOrWhiteSpace(dir))
                dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
            return Path.Combine(dir, ".credentials.json");
        }
    }

    public async Task<UsageSnapshot> FetchAsync(CancellationToken ct = default)
    {
        var token = await _tokens.GetAsync(forceRefresh: false, ct).ConfigureAwait(false)
            ?? throw new UsageException("No encontré tu sesión de Claude Code. Abre una terminal y corre: claude auth login");

        var res = await SendAsync(token, ct).ConfigureAwait(false);
        if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            // El token pudo vencer antes de lo previsto: se renueva una vez y se reintenta.
            res.Dispose();
            var fresh = await _tokens.GetAsync(forceRefresh: true, ct).ConfigureAwait(false);
            if (fresh is null || fresh == token)
                throw new UsageException("Tu sesión de Claude Code expiró. Corre: claude auth login");
            res = await SendAsync(fresh, ct).ConfigureAwait(false);
        }
        using var owned = res;
        if (res.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw new UsageException("Tu sesión de Claude Code expiró. Corre: claude auth login");
        if ((int)res.StatusCode == 429)
        {
            // Demasiadas consultas: la API dice cuánto esperar (Retry-After); si no, se usa el respaldo del llamador.
            var ra = res.Headers.RetryAfter;
            TimeSpan? wait = ra?.Delta ?? (ra?.Date is { } d ? d - DateTimeOffset.UtcNow : null);
            throw new RateLimitedException(wait);
        }
        if (!res.IsSuccessStatusCode)
            throw new UsageException($"Anthropic respondió {(int)res.StatusCode}. Reintento en el siguiente ciclo.");

        var json = await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        using var doc = JsonDocument.Parse(json);
        var snap = Parse(doc.RootElement, DateTimeOffset.Now);
        SaveCache(json); // la respuesta no contiene secretos
        return snap;
    }

    private static string CachePath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Tokenizate", "last-usage.json");

    private static void SaveCache(string json)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CachePath)!);
            File.WriteAllText(CachePath, json);
        }
        catch (Exception) { /* no es crítico */ }
    }

    /// <summary>Última lectura guardada, para mostrar algo al arrancar mientras llega la nueva.</summary>
    public static UsageSnapshot? LoadCached()
    {
        try
        {
            if (!File.Exists(CachePath)) return null;
            using var doc = JsonDocument.Parse(File.ReadAllText(CachePath));
            return Parse(doc.RootElement, new DateTimeOffset(File.GetLastWriteTime(CachePath)));
        }
        catch (Exception) { return null; }
    }

    internal static UsageSnapshot Parse(JsonElement root, DateTimeOffset fetchedAt)
    {
        // Severidad por grupo ("session", "weekly") tomada de limits[] sin modelo.
        var severities = new Dictionary<string, string>();
        if (root.TryGetProperty("limits", out var lim0) && lim0.ValueKind == JsonValueKind.Array)
            foreach (var l in lim0.EnumerateArray())
                if (l.TryGetProperty("group", out var g) && g.ValueKind == JsonValueKind.String
                    && l.TryGetProperty("severity", out var sv) && sv.ValueKind == JsonValueKind.String
                    && (!l.TryGetProperty("scope", out var sc) || sc.ValueKind != JsonValueKind.Object))
                    severities[g.GetString()!] = sv.GetString()!;

        UsageLimit? Window(string prop, string name, string group)
        {
            if (!root.TryGetProperty(prop, out var w) || w.ValueKind != JsonValueKind.Object) return null;
            // La API real trae "utilization_precise" (p. ej. 55.5) además de "utilization" redondeado.
            var pct = w.TryGetProperty("utilization_precise", out var up) && up.ValueKind == JsonValueKind.Number
                ? Math.Clamp(up.GetDouble(), 0, 100)
                : ReadPercent(w, "utilization");
            return new UsageLimit(name, pct, ReadDate(w, "resets_at"), severities.GetValueOrDefault(group));
        }

        var perModel = new List<UsageLimit>();
        if (root.TryGetProperty("limits", out var limits) && limits.ValueKind == JsonValueKind.Array)
        {
            foreach (var l in limits.EnumerateArray())
            {
                // En la API real, limits[] repite la sesión ("session") y la semana ("weekly") con scope = null.
                // Esos ya se muestran arriba, así que aquí solo entran los límites con modelo (scope.model).
                if (!l.TryGetProperty("scope", out var scope) || scope.ValueKind != JsonValueKind.Object
                    || !scope.TryGetProperty("model", out var model) || model.ValueKind != JsonValueKind.Object)
                    continue;
                var name = model.TryGetProperty("display_name", out var dn) && dn.ValueKind == JsonValueKind.String
                    ? dn.GetString() ?? "Modelo" : "Modelo";
                var sev = l.TryGetProperty("severity", out var s) && s.ValueKind == JsonValueKind.String ? s.GetString() : null;
                perModel.Add(new UsageLimit(name, ReadPercent(l, "percent"), ReadDate(l, "resets_at"), sev));
            }
        }

        // "En qué lo usas": seven_day_breakdown.rows[] → display_name + percent (reparto del uso semanal).
        var breakdown = new List<UsageShare>();
        if (root.TryGetProperty("seven_day_breakdown", out var bd) && bd.ValueKind == JsonValueKind.Object
            && bd.TryGetProperty("rows", out var rows) && rows.ValueKind == JsonValueKind.Array)
        {
            foreach (var r in rows.EnumerateArray())
            {
                var name = r.TryGetProperty("display_name", out var dn) && dn.ValueKind == JsonValueKind.String ? dn.GetString() : null;
                if (string.IsNullOrWhiteSpace(name)) continue;
                var key = r.TryGetProperty("key", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString() ?? "" : "";
                breakdown.Add(new UsageShare(key, TranslateShare(name), ReadPercent(r, "percent")));
            }
            breakdown.Sort((a, b) => b.Percent.CompareTo(a.Percent));
        }

        return new UsageSnapshot(Window("five_hour", "Sesión de 5 h", "session"), Window("seven_day", "Semanal", "weekly"),
            perModel, breakdown, fetchedAt);
    }

    private static string TranslateShare(string name) => name switch
    {
        "Other" => "Otros",
        _ => name,
    };

    private static double ReadPercent(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Clamp(v.GetDouble(), 0, 100) : 0;

    private static DateTimeOffset? ReadDate(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(v.GetString(), out var d) ? d.ToLocalTime() : null;

    public void Dispose() => _http.Dispose();
}

public class UsageException(string message) : Exception(message);

/// <summary>La API respondió 429 (demasiadas consultas).</summary>
public sealed class RateLimitedException(TimeSpan? retryAfter)
    : UsageException("Anthropic pidió esperar antes de volver a consultar.")
{
    public TimeSpan? RetryAfter { get; } = retryAfter;
}
