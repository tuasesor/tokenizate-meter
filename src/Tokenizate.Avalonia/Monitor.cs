using Avalonia.Threading;

namespace Tokenizate.Ui;

/// <summary>
/// Datos de la app, con el mismo comportamiento que la versión 1: uso cada 2 min (más espaciado ante 429)
/// y proyectos cada 5 min.
/// </summary>
internal sealed class UsageMonitor
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(30);
    // Una lectura así de reciente se reutiliza en lugar de consultar otra vez. Si la escribió otra instancia
    // (la 1.x abierta, que consulta cada 2 min) se le da más margen: mientras ella funcione, aquí no se llama a la API
    // ni se renueva la sesión, para que no lo hagan dos procesos a la vez.
    private static readonly TimeSpan FreshOwn = TimeSpan.FromSeconds(110);
    private static readonly TimeSpan FreshOther = TimeSpan.FromSeconds(180);
    private DateTimeOffset _ownFetch;

    private readonly AppSettings _settings;
    private readonly bool _offline;
    private readonly DispatcherTimer _timer = new() { Interval = Interval };
    private readonly DispatcherTimer _projTimer = new() { Interval = TimeSpan.FromMinutes(5) };
    private UsageClient? _client;
    private TimeSpan _backoff = Interval;
    private bool _busy, _projBusy;
    private DateTimeOffset? _modelsSince; // semana con la que se calculó el último resumen por modelo

    public UsageSnapshot? Snapshot { get; private set; }
    public ProjectReport? Projects { get; private set; }
    public string? Error { get; private set; }

    public event Action? Changed;
    /// <summary>Llegó una lectura reciente (no una guardada de hace rato): se evalúan los avisos.</summary>
    public event Action<UsageSnapshot>? Fresh;

    public UsageMonitor(AppSettings settings, bool offline)
    {
        _settings = settings;
        _offline = offline;
        _timer.Tick += async (_, _) => await RefreshAsync();
        _projTimer.Tick += async (_, _) => await RefreshProjectsAsync();
    }

    /// <summary>Datos fijos (preview).</summary>
    public void Set(UsageSnapshot? snap, ProjectReport? projects, string? error = null)
    {
        (Snapshot, Projects, Error) = (snap, projects, error);
        Changed?.Invoke();
    }

    public void Start()
    {
        Snapshot = UsageClient.LoadCached(); // mientras llega la primera lectura
        _timer.Start();
        _projTimer.Start();
        _ = RefreshProjectsAsync();
        _ = RefreshAsync();
    }

    public async Task RefreshAsync()
    {
        if (_busy) return;
        _busy = true;
        try
        {
            var cached = UsageClient.LoadCached();
            if (_offline || (cached is not null && DateTimeOffset.Now - cached.FetchedAt
                < (cached.FetchedAt > _ownFetch.AddSeconds(5) ? FreshOther : FreshOwn)))
            {
                if (cached is not null) Apply(cached);
                else Changed?.Invoke();
                return;
            }

            var snap = await (_client ??= new UsageClient()).FetchAsync();
            _ownFetch = DateTimeOffset.Now;
            StatusLog.Write("ok");
            Apply(snap);
        }
        catch (RateLimitedException rl)
        {
            // Se conserva la última lectura y se espera lo que pida la API (o el doble cada vez).
            StatusLog.Write("429");
            _backoff = TimeSpan.FromTicks(Math.Min(MaxBackoff.Ticks, _backoff.Ticks * 2));
            var wait = rl.RetryAfter is { } ra && ra > TimeSpan.Zero ? ra : _backoff;
            _timer.Interval = TimeSpan.FromMilliseconds(Math.Clamp(wait.TotalMilliseconds, 30_000, int.MaxValue));
            Error = L.T("ratelimit", L.Time(DateTimeOffset.Now.Add(wait)));
            Changed?.Invoke();
        }
        catch (Exception ex)
        {
            StatusLog.Write("error: " + ex.GetType().Name + ": " + ex.Message);
            Error = ex is UsageException ? ex.Message : L.T("error.generic");
            Changed?.Invoke();
        }
        finally { _busy = false; }
    }

    private void Apply(UsageSnapshot snap)
    {
        Snapshot = snap;
        Error = null;
        _backoff = Interval;
        _timer.Interval = Interval;
        Changed?.Invoke();
        if (DateTimeOffset.Now - snap.FetchedAt < TimeSpan.FromMinutes(5)) Fresh?.Invoke(snap);
        // Semana nueva (o primera lectura): el resumen por modelo se rehace sin esperar los 5 min.
        // La API varía la hora por fracciones de segundo; solo cuenta un cambio real.
        if (ModelUsage.WeekStart(snap.SevenDay, DateTimeOffset.Now) is { } start
            && (_modelsSince is not { } prev || (start - prev).Duration() > TimeSpan.FromMinutes(5)))
            _ = RefreshProjectsAsync();
    }

    private async Task RefreshProjectsAsync()
    {
        if (_projBusy) return;
        _projBusy = true;
        try
        {
            var since = ModelUsage.WeekStart(Snapshot?.SevenDay, DateTimeOffset.Now);
            Projects = await ProjectUsage.CollectAsync(_offline ? null : _settings.RemoteHost, _settings.RemoteName, since);
            _modelsSince = since;
            Changed?.Invoke();
        }
        catch (Exception) { /* no es crítico: se reintenta en 5 min */ }
        finally { _projBusy = false; }
    }

    // ---------- Textos derivados ----------

    /// <summary>Tooltip de la bandeja, igual que en la versión 1.</summary>
    public string TrayText(string metric)
    {
        if (Snapshot is not { } snap) return "Tokenízate-meter: " + (Error ?? L.T("tray.loading"));
        var sel = Metrics.Selected(snap, metric);
        var other = Metrics.Other(snap, metric);
        return $"{Metrics.Label(metric)}: {Math.Round(sel?.Percent ?? 0)} %" +
            (sel?.ResetsAt is { } r ? " · " + L.T("resets.short", L.ShortReset(r)) : "") +
            (other is not null ? $" · {L.LimitName(other)}: {Math.Round(other.Percent)} %" : "") +
            (Pace.For(snap.SevenDay, DateTimeOffset.Now) is { } pace ? " · " + L.T("pace.tray", Pace.ShortName(pace.State)) : "");
    }
}
