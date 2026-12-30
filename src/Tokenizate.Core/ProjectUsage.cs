using System.Diagnostics;
using System.Text.Json;

namespace Tokenizate;

/// <summary>Tokens de un proyecto de Claude Code (entrada + salida + escritura de caché; sin lecturas de caché) hoy y en los últimos 7 días.</summary>
public sealed record ProjectRow(string Name, string Machine, long Today, long Week);

/// <param name="RemoteProblem">Nombre del equipo remoto que no respondió (null si todo bien).</param>
/// <param name="Models">Tokens por modelo desde el inicio de la semana de uso (null si no se sabe cuándo empezó).</param>
public sealed record ProjectReport(IReadOnlyList<ProjectRow> Rows, string? RemoteProblem, DateTimeOffset At,
    IReadOnlyList<ModelRow>? Models = null);

/// <summary>
/// Uso por proyecto: lee los .jsonl de Claude Code de este equipo y, si hay un equipo remoto configurado,
/// ejecuta allá scripts/tokenizate-summary.py por SSH (BatchMode, sin instalar nada: el script va por stdin).
/// Nunca lee ni muestra el texto de las conversaciones, solo los contadores de message.usage.
/// </summary>
public static class ProjectUsage
{
    // Sin cache_read_input_tokens: es la relectura barata del contexto y dominaría la cifra.
    private static readonly string[] Fields = ["input_tokens", "output_tokens", "cache_creation_input_tokens"];

    /// <summary>Último error del equipo remoto (para diagnóstico; no contiene secretos).</summary>
    public static string? LastRemoteError { get; private set; }

    /// <param name="modelsSince">Inicio de la semana de uso, para sumar por modelo; null = sin resumen por modelo.</param>
    public static async Task<ProjectReport> CollectAsync(string? remoteHost, string remoteName, DateTimeOffset? modelsSince)
    {
        var rows = new List<ProjectRow>();
        var models = new Dictionary<string, long>(); // id del modelo → tokens, de todos los equipos
        try { rows.AddRange(await Task.Run(() => ScanLocal(models, modelsSince)).ConfigureAwait(false)); }
        catch (Exception) { /* sin datos locales */ }

        string? problem = null;
        if (!string.IsNullOrWhiteSpace(remoteHost))
        {
            try { rows.AddRange(await FetchRemoteAsync(remoteHost.Trim(), remoteName, models, modelsSince).ConfigureAwait(false)); }
            catch (Exception ex) { problem = remoteName; LastRemoteError = ex.GetType().Name + ": " + ex.Message; }
        }

        rows.Sort((a, b) => b.Today != a.Today ? b.Today.CompareTo(a.Today) : b.Week.CompareTo(a.Week));
        return new ProjectReport(rows, problem, DateTimeOffset.Now, modelsSince is null ? null : ModelUsage.Rows(models));
    }

    private static void AddTokens(Dictionary<string, long> models, string model, long tokens) =>
        models[model] = models.GetValueOrDefault(model) + tokens;

    private static string ThisMachine => OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsMacOS() ? "Mac" : "Linux";

    // ---------- Este equipo (misma lógica que el script de Python) ----------

    private static List<ProjectRow> ScanLocal(Dictionary<string, long> models, DateTimeOffset? modelsSince)
    {
        var root = Path.Combine(Path.GetDirectoryName(UsageClient.CredentialsPath)!, "projects");
        var result = new List<ProjectRow>();
        if (!Directory.Exists(root)) return result;

        var today = DateTime.Now.Date;
        var weekStart = today.AddDays(-6);
        var cutoff = DateTime.Now.AddDays(-8);
        var seen = new HashSet<string>();

        foreach (var dir in Directory.EnumerateDirectories(root))
        {
            string name = Path.GetFileName(dir), path = "";
            long t = 0, w = 0;
            foreach (var file in Directory.EnumerateFiles(dir, "*.jsonl"))
                foreach (var r in ReadResponses(file, cutoff, seen))
                {
                    if (r.When >= modelsSince) AddTokens(models, r.Model, r.Tokens);
                    var d = r.When.ToLocalTime().Date;
                    if (d < weekStart) continue;
                    if (r.Cwd is { Length: > 0 } cwd && (path.Length == 0 || cwd.Length < path.Length))
                    {
                        path = cwd;
                        name = Path.GetFileName(cwd.TrimEnd('\\', '/')) is { Length: > 0 } n ? n : cwd;
                    }
                    w += r.Tokens;
                    if (d == today) t += r.Tokens;
                }
            if (w > 0) result.Add(new ProjectRow(name, ThisMachine, t, w));
        }

        // Los subagentes escriben en subcarpetas (<proyecto>/<sesión>/subagents/) y suelen usar otro modelo:
        // cuentan en el resumen por modelo; las cifras por proyecto siguen siendo las de la conversación principal.
        if (modelsSince is not null)
            foreach (var dir in Directory.EnumerateDirectories(root))
                foreach (var session in Directory.EnumerateDirectories(dir))
                    foreach (var file in Directory.EnumerateFiles(session, "*.jsonl", SearchOption.AllDirectories))
                        foreach (var r in ReadResponses(file, cutoff, seen))
                            if (r.When >= modelsSince) AddTokens(models, r.Model, r.Tokens);
        return result;
    }

    private readonly record struct Response(DateTimeOffset When, string Model, string? Cwd, long Tokens);

    /// <summary>Respuestas de un .jsonl con su uso, sin repetir las que ya están en <paramref name="seen"/>.</summary>
    private static IEnumerable<Response> ReadResponses(string file, DateTime cutoff, HashSet<string> seen)
    {
        if (File.GetLastWriteTime(file) < cutoff) yield break;
        using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var sr = new StreamReader(fs);
        while (sr.ReadLine() is { } line)
            if (line.Contains("\"usage\"") && ParseResponse(line, seen) is { } r) yield return r;
    }

    private static Response? ParseResponse(string line, HashSet<string> seen)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var o = doc.RootElement;
            if (!o.TryGetProperty("message", out var m) || m.ValueKind != JsonValueKind.Object
                || !m.TryGetProperty("usage", out var u) || u.ValueKind != JsonValueKind.Object) return null;
            var key = Str(m, "id") ?? Str(o, "requestId");
            if (key is not null && !seen.Add(key)) return null;
            if (Str(o, "timestamp") is not { } ts || !DateTimeOffset.TryParse(ts, out var when)) return null;
            long sum = 0;
            foreach (var f in Fields)
                if (u.TryGetProperty(f, out var v) && v.ValueKind == JsonValueKind.Number) sum += v.GetInt64();
            return new Response(when, Str(m, "model") ?? "?", Str(o, "cwd"), sum);
        }
        catch (JsonException) { return null; }
    }

    private static string? Str(JsonElement e, string p) =>
        e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    // ---------- Equipo remoto por SSH ----------

    private static async Task<List<ProjectRow>> FetchRemoteAsync(string host, string machine,
        Dictionary<string, long> models, DateTimeOffset? modelsSince)
    {
        string script;
        using (var s = typeof(ProjectUsage).Assembly.GetManifestResourceStream("Tokenizate.summary.py")!)
        using (var r = new StreamReader(s)) script = await r.ReadToEndAsync().ConfigureAwait(false);

        var psi = new ProcessStartInfo(FindSsh(), $"-o BatchMode=yes -o ConnectTimeout=8 {host} python3 - {modelsSince?.ToUnixTimeSeconds()}")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new System.Text.UTF8Encoding(false), // el script lleva acentos
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("ssh no arrancó");
        await p.StandardInput.WriteAsync(script.Replace("\r\n", "\n")).ConfigureAwait(false);
        p.StandardInput.Close();
        var stdout = p.StandardOutput.ReadToEndAsync();
        var stderr = p.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        try { await p.WaitForExitAsync(cts.Token).ConfigureAwait(false); }
        catch (OperationCanceledException) { try { p.Kill(true); } catch { } throw; }
        if (p.ExitCode != 0)
        {
            var err = (await stderr.ConfigureAwait(false)).Trim();
            throw new InvalidOperationException($"ssh salió con {p.ExitCode}: {(err.Length > 200 ? err[..200] : err)}");
        }

        using var doc = JsonDocument.Parse(await stdout.ConfigureAwait(false));
        var rows = new List<ProjectRow>();
        foreach (var pr in doc.RootElement.GetProperty("projects").EnumerateArray())
        {
            var name = Str(pr, "name") ?? "?";
            rows.Add(new ProjectRow(name, machine, Total(pr, "today"), Total(pr, "week")));
        }
        if (modelsSince is not null && doc.RootElement.TryGetProperty("models_since", out var ms) && ms.ValueKind == JsonValueKind.Object)
            foreach (var model in ms.EnumerateObject())
                AddTokens(models, model.Name, Total(ms, model.Name));
        return rows;
    }

    private static long Total(JsonElement project, string period)
    {
        if (!project.TryGetProperty(period, out var p) || p.ValueKind != JsonValueKind.Object) return 0;
        long sum = 0;
        foreach (var prop in p.EnumerateObject())
            if (prop.Name != "cr" && prop.Value.ValueKind == JsonValueKind.Number) sum += prop.Value.GetInt64(); // sin lecturas de caché
        return sum;
    }

    private static string FindSsh()
    {
        if (!OperatingSystem.IsWindows()) return "ssh";
        var sys = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "OpenSSH", "ssh.exe");
        return File.Exists(sys) ? sys : "ssh";
    }

    /// <summary>1.2 M / 480 k / 950.</summary>
    public static string Format(long n) =>
        n >= 1_000_000 ? $"{n / 1_000_000.0:0.#} M" : n >= 1_000 ? $"{n / 1_000.0:0} k" : n.ToString();
}
