using System.Diagnostics;
using System.Text.Json;

namespace Tokenizate;

/// <summary>Tokens de un proyecto de Claude Code (entrada + salida + escritura de caché; sin lecturas de caché) hoy y en los últimos 7 días.</summary>
public sealed record ProjectRow(string Name, string Machine, long Today, long Week);

/// <param name="RemoteProblem">Nombre del equipo remoto que no respondió (null si todo bien).</param>
public sealed record ProjectReport(IReadOnlyList<ProjectRow> Rows, string? RemoteProblem, DateTimeOffset At);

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

    public static async Task<ProjectReport> CollectAsync(string? remoteHost, string remoteName)
    {
        var rows = new List<ProjectRow>();
        try { rows.AddRange(await Task.Run(ScanLocal).ConfigureAwait(false)); }
        catch (Exception) { /* sin datos locales */ }

        string? problem = null;
        if (!string.IsNullOrWhiteSpace(remoteHost))
        {
            try { rows.AddRange(await FetchRemoteAsync(remoteHost.Trim(), remoteName).ConfigureAwait(false)); }
            catch (Exception ex) { problem = remoteName; LastRemoteError = ex.GetType().Name + ": " + ex.Message; }
        }

        rows.Sort((a, b) => b.Today != a.Today ? b.Today.CompareTo(a.Today) : b.Week.CompareTo(a.Week));
        return new ProjectReport(rows, problem, DateTimeOffset.Now);
    }

    // ---------- Este equipo (misma lógica que el script de Python) ----------

    private static List<ProjectRow> ScanLocal()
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
            {
                if (File.GetLastWriteTime(file) < cutoff) continue;
                using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var sr = new StreamReader(fs);
                while (sr.ReadLine() is { } line)
                {
                    if (!line.Contains("\"usage\"")) continue;
                    try
                    {
                        using var doc = JsonDocument.Parse(line);
                        var o = doc.RootElement;
                        if (!o.TryGetProperty("message", out var m) || m.ValueKind != JsonValueKind.Object
                            || !m.TryGetProperty("usage", out var u) || u.ValueKind != JsonValueKind.Object) continue;
                        var key = Str(m, "id") ?? Str(o, "requestId");
                        if (key is not null && !seen.Add(key)) continue;
                        if (Str(o, "timestamp") is not { } ts || !DateTimeOffset.TryParse(ts, out var when)) continue;
                        var d = when.ToLocalTime().Date;
                        if (d < weekStart) continue;
                        if (Str(o, "cwd") is { Length: > 0 } cwd && (path.Length == 0 || cwd.Length < path.Length))
                        {
                            path = cwd;
                            name = Path.GetFileName(cwd.TrimEnd('\\', '/')) is { Length: > 0 } n ? n : cwd;
                        }
                        long sum = 0;
                        foreach (var f in Fields)
                            if (u.TryGetProperty(f, out var v) && v.ValueKind == JsonValueKind.Number) sum += v.GetInt64();
                        w += sum;
                        if (d == today) t += sum;
                    }
                    catch (JsonException) { }
                }
            }
            if (w > 0) result.Add(new ProjectRow(name, "Windows", t, w));
        }
        return result;
    }

    private static string? Str(JsonElement e, string p) =>
        e.TryGetProperty(p, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    // ---------- Equipo remoto por SSH ----------

    private static async Task<List<ProjectRow>> FetchRemoteAsync(string host, string machine)
    {
        string script;
        using (var s = typeof(ProjectUsage).Assembly.GetManifestResourceStream("Tokenizate.summary.py")!)
        using (var r = new StreamReader(s)) script = await r.ReadToEndAsync().ConfigureAwait(false);

        var psi = new ProcessStartInfo(FindSsh(), $"-o BatchMode=yes -o ConnectTimeout=8 {host} python3 -")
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
        var sys = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "OpenSSH", "ssh.exe");
        return File.Exists(sys) ? sys : "ssh";
    }

    /// <summary>1.2 M / 480 k / 950.</summary>
    public static string Format(long n) =>
        n >= 1_000_000 ? $"{n / 1_000_000.0:0.#} M" : n >= 1_000 ? $"{n / 1_000.0:0} k" : n.ToString();
}
