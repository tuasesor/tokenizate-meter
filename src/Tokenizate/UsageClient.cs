using System.Net.Http.Headers;
using System.Text.Json;

namespace Tokenizate;

/// <summary>Un límite con su porcentaje usado (0–100) y la hora en que se reinicia.</summary>
public sealed record UsageLimit(string Name, double Percent, DateTimeOffset? ResetsAt);

public sealed record UsageSnapshot(
    UsageLimit? FiveHour,
    UsageLimit? SevenDay,
    IReadOnlyList<UsageLimit> PerModel,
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
        req.Headers.UserAgent.ParseAdd("tokenizate-meter/0.2");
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
        if (!res.IsSuccessStatusCode)
            throw new UsageException($"Anthropic respondió {(int)res.StatusCode}. Reintento en el siguiente ciclo.");

        await using var stream = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(false);
        return Parse(doc.RootElement);
    }

    internal static UsageSnapshot Parse(JsonElement root)
    {
        UsageLimit? Window(string prop, string name)
        {
            if (!root.TryGetProperty(prop, out var w) || w.ValueKind != JsonValueKind.Object) return null;
            // La API real trae "utilization_precise" (p. ej. 55.5) además de "utilization" redondeado.
            var pct = w.TryGetProperty("utilization_precise", out var up) && up.ValueKind == JsonValueKind.Number
                ? Math.Clamp(up.GetDouble(), 0, 100)
                : ReadPercent(w, "utilization");
            return new UsageLimit(name, pct, ReadDate(w, "resets_at"));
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
                perModel.Add(new UsageLimit(name, ReadPercent(l, "percent"), ReadDate(l, "resets_at")));
            }
        }

        return new UsageSnapshot(Window("five_hour", "Sesión de 5 h"), Window("seven_day", "Semanal"), perModel, DateTimeOffset.Now);
    }

    private static double ReadPercent(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number ? Math.Clamp(v.GetDouble(), 0, 100) : 0;

    private static DateTimeOffset? ReadDate(JsonElement e, string prop) =>
        e.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String
            && DateTimeOffset.TryParse(v.GetString(), out var d) ? d.ToLocalTime() : null;

    public void Dispose() => _http.Dispose();
}

public sealed class UsageException(string message) : Exception(message);
