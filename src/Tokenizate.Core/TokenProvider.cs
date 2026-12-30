using System.Diagnostics;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tokenizate;

/// <summary>
/// Entrega un access token vigente del inicio de sesión de Claude Code.
/// Relee .credentials.json en cada consulta (Claude Code puede haberlo renovado) y, si ya venció:
///   1) corre "claude auth status" oculto, por si la CLI lo renueva sin consumir uso;
///   2) si sigue vencido, hace el refresh OAuth estándar igual que la CLI
///      (POST https://platform.claude.com/v1/oauth/token con el refreshToken y el client_id de Claude Code)
///      y escribe el resultado de vuelta en .credentials.json de forma atómica.
/// En macOS Claude Code guarda la sesión en el llavero, no en el archivo: ahí solo se lee (con "security")
/// y la renovación se deja siempre a la CLI, para no escribir en el llavero.
/// Los tokens nunca se registran ni se muestran.
/// </summary>
public sealed class TokenProvider(HttpClient http)
{
    private const string TokenUrl = "https://platform.claude.com/v1/oauth/token";
    private const string ClientId = "9d1c250a-e61b-44d9-88ed-5944d1962f5e"; // client_id público de Claude Code
    private static readonly TimeSpan Margin = TimeSpan.FromMinutes(2);
    private readonly SemaphoreSlim _lock = new(1, 1);

    private sealed record Creds(string? AccessToken, string? RefreshToken, DateTimeOffset? ExpiresAt, string[] Scopes);

    /// <summary>Token vigente, o null si no hay sesión de Claude Code.</summary>
    public async Task<string?> GetAsync(bool forceRefresh, CancellationToken ct)
    {
        var c = Read();
        if (c?.AccessToken is null) return null;
        if (!forceRefresh && !IsExpired(c)) return c.AccessToken;

        await _lock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            // Otro proceso (Claude Code) pudo renovarlo mientras esperábamos.
            var before = c.AccessToken;
            c = Read();
            if (c?.AccessToken is null) return null;
            if (c.AccessToken != before && !IsExpired(c)) return c.AccessToken;

            // 1) Que la CLI lo renueve (no consume uso de Claude).
            await RunCliStatusAsync(ct).ConfigureAwait(false);
            var after = Read();
            if (after?.AccessToken is not null && after.AccessToken != before && !IsExpired(after)) return after.AccessToken;

            // 2) Refresh OAuth directo, igual que la CLI.
            return await RefreshAsync(after ?? c, ct).ConfigureAwait(false) ?? c.AccessToken;
        }
        finally { _lock.Release(); }
    }

    private static bool IsExpired(Creds c) => c.ExpiresAt is { } e && e - Margin <= DateTimeOffset.UtcNow;

    private static bool HasFile => File.Exists(UsageClient.CredentialsPath);

    private static Creds? Read()
    {
        try
        {
            var json = HasFile ? File.ReadAllText(UsageClient.CredentialsPath)
                : OperatingSystem.IsMacOS() ? ReadKeychain() : null;
            if (string.IsNullOrWhiteSpace(json)) return null;
            using var doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("claudeAiOauth", out var o) || o.ValueKind != JsonValueKind.Object) return null;
            string? Str(string p) => o.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            DateTimeOffset? exp = o.TryGetProperty("expiresAt", out var e) && e.ValueKind == JsonValueKind.Number
                ? DateTimeOffset.FromUnixTimeMilliseconds(e.GetInt64()) : null;
            var scopes = o.TryGetProperty("scopes", out var s) && s.ValueKind == JsonValueKind.Array
                ? s.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToArray()
                : [];
            return new Creds(Str("accessToken"), Str("refreshToken"), exp, scopes);
        }
        catch (Exception) { return null; } // archivo a medio escribir: se reintenta en el siguiente ciclo
    }

    /// <summary>Sesión de Claude Code en el llavero de macOS (la primera vez macOS puede pedir permiso).</summary>
    private static string? ReadKeychain()
    {
        var psi = new ProcessStartInfo("/usr/bin/security") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "find-generic-password", "-s", "Claude Code-credentials", "-w" }) psi.ArgumentList.Add(a);
        using var p = Process.Start(psi);
        if (p is null) return null;
        _ = p.StandardError.ReadToEndAsync();
        var output = p.StandardOutput.ReadToEndAsync();
        if (!p.WaitForExit(60_000)) { try { p.Kill(true); } catch { } return null; } // el usuario no contestó el permiso
        return p.ExitCode == 0 ? output.GetAwaiter().GetResult() : null;
    }

    private static async Task RunCliStatusAsync(CancellationToken ct)
    {
        var exe = FindClaude();
        if (exe is null) return;
        try
        {
            var psi = new ProcessStartInfo(exe, "auth status")
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true, // la salida se descarta: no se registra
                RedirectStandardError = true,
            };
            using var p = Process.Start(psi);
            if (p is null) return;
            _ = p.StandardOutput.ReadToEndAsync(ct);
            _ = p.StandardError.ReadToEndAsync(ct);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            try { await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { try { p.Kill(true); } catch { } }
        }
        catch (Exception) { /* sin CLI utilizable: seguimos con el refresh directo */ }
    }

    private static string? FindClaude()
    {
        var name = OperatingSystem.IsWindows() ? "claude.exe" : "claude";
        var local = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".local", "bin", name);
        if (File.Exists(local)) return local;
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var f = Path.Combine(dir.Trim(), name);
            if (File.Exists(f)) return f;
        }
        // Una app abierta desde Finder o el escritorio no hereda el PATH de la terminal.
        if (!OperatingSystem.IsWindows())
            foreach (var f in new[] { "/opt/homebrew/bin/claude", "/usr/local/bin/claude" })
                if (File.Exists(f)) return f;
        return null;
    }

    private async Task<string?> RefreshAsync(Creds c, CancellationToken ct)
    {
        // Sin archivo (llavero de macOS) no habría dónde guardar el refresh token nuevo y se perdería la sesión.
        if (!HasFile) return null;
        if (string.IsNullOrEmpty(c.RefreshToken)) return null;
        var body = new Dictionary<string, object>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = c.RefreshToken,
            ["client_id"] = ClientId,
        };
        if (c.Scopes.Length > 0) body["scope"] = string.Join(' ', c.Scopes);

        using var res = await http.PostAsJsonAsync(TokenUrl, body, ct).ConfigureAwait(false);
        if (!res.IsSuccessStatusCode) return null;
        using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
        var r = doc.RootElement;
        if (!r.TryGetProperty("access_token", out var at) || at.ValueKind != JsonValueKind.String) return null;
        var access = at.GetString()!;
        var refresh = r.TryGetProperty("refresh_token", out var rt) && rt.ValueKind == JsonValueKind.String ? rt.GetString() : null;
        long? expiresIn = r.TryGetProperty("expires_in", out var ei) && ei.ValueKind == JsonValueKind.Number ? ei.GetInt64() : null;
        var scope = r.TryGetProperty("scope", out var sc) && sc.ValueKind == JsonValueKind.String ? sc.GetString() : null;

        WriteBack(access, refresh, expiresIn, scope);
        return access;
    }

    /// <summary>Actualiza solo claudeAiOauth en .credentials.json, conservando el resto, con reemplazo atómico.</summary>
    private static void WriteBack(string access, string? refresh, long? expiresIn, string? scope)
    {
        var path = UsageClient.CredentialsPath;
        var root = JsonNode.Parse(File.ReadAllText(path))?.AsObject();
        if (root?["claudeAiOauth"] is not JsonObject o) return;
        o["accessToken"] = access;
        if (refresh is not null) o["refreshToken"] = refresh;
        if (expiresIn is not null) o["expiresAt"] = DateTimeOffset.UtcNow.AddSeconds(expiresIn.Value).ToUnixTimeMilliseconds();
        if (!string.IsNullOrWhiteSpace(scope))
            o["scopes"] = new JsonArray(scope.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(s => (JsonNode)JsonValue.Create(s)!).ToArray());

        var tmp = path + ".tokenizate.tmp";
        if (OperatingSystem.IsWindows())
        {
            File.WriteAllText(tmp, root.ToJsonString());
            File.Replace(tmp, path, null);
            return;
        }
        // El temporal nace con permisos 600, igual que el original: nunca queda legible para otros usuarios.
        File.Delete(tmp);
        var opts = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite };
        using (var w = new StreamWriter(tmp, opts)) w.Write(root.ToJsonString());
        File.Move(tmp, path, overwrite: true);
    }
}
