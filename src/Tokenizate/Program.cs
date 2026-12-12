namespace Tokenizate;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Herramienta de desarrollo: Tokenizate.exe --preview <carpeta> [--demo] guarda PNG del popup y del widget
        // con la última lectura guardada, sin consultar la API.
        if (args.Length >= 2 && args[0] == "--preview")
        {
            ApplicationConfiguration.Initialize();
            Preview.Save(args[1], demo: args.Contains("--demo"));
            return;
        }

        using var mutex = new Mutex(true, "Tokenizate-meter-single-instance", out bool first);
        if (!first) return; // ya hay una instancia corriendo

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }
}

/// <summary>Vive en la bandeja: consulta el uso cada 2 min, actualiza el ícono y avisa al 80 %, 95 % y 100 %. Textos en español o inglés (L).</summary>
internal sealed class TrayApp : ApplicationContext
{
    // La consulta de uso tiene límite de frecuencia (429): cada 2 min basta y se espacia más si lo pide.
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan MaxBackoff = TimeSpan.FromMinutes(15);
    private TimeSpan _backoff = Interval;

    private readonly NotifyIcon _tray;
    private readonly Settings _settings = Settings.Load();
    private readonly PopupForm _popup;
    private readonly ToolStripMenuItem _mOpen, _mRefresh, _mSession, _mWeekly, _mWhite, _mPin, _mStartup, _mLang, _mQuit;
    private readonly Dictionary<string, ToolStripMenuItem> _mLangs = [];
    private UsageSnapshot? _last;
    private readonly WidgetForm _widget;
    private readonly ToolStripMenuItem _widgetItem;
    private readonly UsageClient _client = new();
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly System.Windows.Forms.Timer _projTimer = new() { Interval = 5 * 60_000 };
    private bool _projBusy;
    private Icon? _currentIcon;
    private int _lastAlert; // 0, 80, 95 o 100: último umbral avisado en la sesión actual

    public TrayApp()
    {
        FirstRun();
        _popup = new PopupForm(_settings);
        _widget = new WidgetForm(_settings);
        var menu = new ContextMenuStrip();
        _mOpen = new ToolStripMenuItem("", null, (_, _) => _popup.ShowNearTray());
        _mRefresh = new ToolStripMenuItem("", null, async (_, _) => await RefreshAsync());
        _widgetItem = new ToolStripMenuItem("", null, (_, _) => ToggleWidget());
        _mPin = new ToolStripMenuItem("", null, (_, _) => _widget.SetPinned(!_settings.WidgetPinned));
        menu.Items.AddRange([_mOpen, _mRefresh, _widgetItem, _mPin, new ToolStripSeparator()]);
        _mSession = new ToolStripMenuItem("", null, (_, _) => SetMetric(Metrics.Session));
        _mWeekly = new ToolStripMenuItem("", null, (_, _) => SetMetric(Metrics.Weekly));
        _mWhite = new ToolStripMenuItem("", null, (_, _) => { _settings.WidgetWhite = !_settings.WidgetWhite; _settings.Save(); ApplySettings(); });
        menu.Items.AddRange([_mSession, _mWeekly, _mWhite, new ToolStripSeparator()]);
        _mLang = new ToolStripMenuItem("");
        foreach (var lang in L.Available)
        {
            var item = new ToolStripMenuItem(L.NativeName(lang), null, (_, _) => SetLanguage(lang));
            _mLangs[lang] = item;
            _mLang.DropDownItems.Add(item);
        }
        _mStartup = new ToolStripMenuItem("", null, (_, _) =>
        {
            try { Startup.SetEnabled(!Startup.IsEnabled()); } catch (Exception) { }
            _mStartup!.Checked = Startup.IsEnabled();
        });
        _mQuit = new ToolStripMenuItem("", null, (_, _) => ExitThread());
        menu.Items.AddRange([_mLang, _mStartup, new ToolStripSeparator(), _mQuit]);

        _tray = new NotifyIcon
        {
            Visible = true,
            ContextMenuStrip = menu,
            Text = "Tokenízate-meter: " + L.T("tray.loading"),
        };
        SetIcon(null);
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) return;
            if (_popup.Visible) _popup.Hide(); else _popup.ShowNearTray();
        };

        _popup.RefreshRequested += async (_, _) => await RefreshAsync();
        _popup.QuitRequested += (_, _) => ExitThread();
        _popup.WidgetToggleRequested += (_, _) => ToggleWidget();
        _popup.SettingsChanged += (_, _) => ApplySettings();
        _widget.PinChanged += (_, _) => SyncMenu();
        SyncMenu();
        ApplyWidgetVisibility();

        // Mientras llega la primera lectura, se muestra la última guardada.
        if (UsageClient.LoadCached() is { } cached)
        {
            _last = cached;
            UpdateTray();
            _popup.SetData(cached, null);
            _widget.SetData(cached, null);
        }

        _timer.Interval = (int)Interval.TotalMilliseconds;
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();

        // Uso por proyecto (este equipo + el remoto por SSH) cada 5 min, en segundo plano.
        _projTimer.Tick += async (_, _) => await RefreshProjectsAsync();
        _projTimer.Start();
        _ = RefreshProjectsAsync();
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        try
        {
            var snap = await _client.FetchAsync();
            _last = snap;
            UpdateTray();
            _popup.SetData(snap, null);
            _widget.SetData(snap, null);
            MaybeAlert(snap);
            _backoff = Interval;
            _timer.Interval = (int)Interval.TotalMilliseconds;
        }
        catch (RateLimitedException rl)
        {
            // Se conserva la última lectura y se espera lo que pida la API (o el doble cada vez, hasta 15 min).
            _backoff = TimeSpan.FromTicks(Math.Min(MaxBackoff.Ticks, _backoff.Ticks * 2));
            var wait = rl.RetryAfter is { } ra && ra > TimeSpan.Zero ? ra : _backoff;
            _timer.Interval = (int)Math.Max(30_000, wait.TotalMilliseconds);
            var msg = L.T("ratelimit", L.Time(DateTimeOffset.Now.Add(wait)));
            _popup.SetData(null, msg);
            _widget.SetData(null, msg);
            if (_last is null) { _tray.Text = Truncate("Tokenízate-meter: " + msg); if (_currentIcon is null) SetIcon(null); }
        }
        catch (Exception ex)
        {
            var msg = ex is UsageException ? ex.Message : L.T("error.generic");
            _tray.Text = Truncate("Tokenízate-meter: " + msg);
            _popup.SetData(null, msg);
            _widget.SetData(null, msg);
            if (_currentIcon is null) SetIcon(null);
        }
    }

    /// <summary>Ícono y tooltip según el límite elegido en "Medir".</summary>
    private void UpdateTray()
    {
        if (_last is not { } snap) return;
        var m = _settings.Metric;
        var sel = Metrics.Selected(snap, m);
        var other = Metrics.Other(snap, m);
        SetIcon(sel?.Percent);
        _tray.Text = Truncate($"{Metrics.Label(m)}: {Math.Round(sel?.Percent ?? 0)} %" +
            (sel?.ResetsAt is { } r ? " · " + L.T("resets.short", L.ShortReset(r)) : "") +
            (other is not null ? $" · {L.LimitName(other)}: {Math.Round(other.Percent)} %" : ""));
    }

    private void SetMetric(string metric)
    {
        _settings.Metric = metric;
        _settings.Save();
        ApplySettings();
    }

    private void SetLanguage(string lang)
    {
        L.Lang = lang;
        _settings.Language = lang;
        _settings.Save();
        ApplySettings();
    }

    private void ApplySettings()
    {
        SyncMenu();
        _popup.SyncSettings();
        _widget.ApplySettings();
        UpdateTray();
    }

    /// <summary>Primera vez: inicio con Windows activado y acceso en el menú Inicio. Después, solo se actualiza la ruta.</summary>
    private void FirstRun()
    {
        try
        {
            if (!_settings.FirstRunDone)
            {
                Startup.SetEnabled(true);
                Startup.EnsureStartMenuShortcut();
                _settings.FirstRunDone = true;
                _settings.Save();
            }
            else
            {
                Startup.RefreshPath();
                Startup.EnsureStartMenuShortcut(onlyIfExists: true);
            }
        }
        catch (Exception) { /* no es crítico */ }
    }

    private void SyncMenu()
    {
        _mOpen.Text = L.T("menu.open");
        _mRefresh.Text = L.T("menu.refresh");
        _widgetItem.Text = L.T(_settings.WidgetVisible ? "btn.hide" : "btn.show");
        _mPin.Text = L.T("menu.pin");
        _mPin.Checked = _settings.WidgetPinned;
        _mSession.Text = L.T("menu.measure.session");
        _mWeekly.Text = L.T("menu.measure.weekly");
        _mWhite.Text = L.T("white");
        _mLang.Text = L.T("menu.lang");
        foreach (var (lang, item) in _mLangs) item.Checked = lang == L.Lang;
        _mStartup.Text = L.T("menu.startup");
        _mQuit.Text = L.T("btn.quit");
        _mStartup.Checked = Startup.IsEnabled();
        _mSession.Checked = _settings.Metric == Metrics.Session;
        _mWeekly.Checked = _settings.Metric == Metrics.Weekly;
        _mWhite.Checked = _settings.WidgetWhite;
    }

    private async Task RefreshProjectsAsync()
    {
        if (_projBusy) return;
        _projBusy = true;
        try
        {
            var report = await ProjectUsage.CollectAsync(_settings.RemoteHost, _settings.RemoteName);
            _popup.SetProjects(report);
            _widget.SetProjects(report);
        }
        catch (Exception) { /* no es crítico: se reintenta en 5 min */ }
        finally { _projBusy = false; }
    }

    private void ToggleWidget()
    {
        _settings.WidgetVisible = !_settings.WidgetVisible;
        _settings.Save();
        ApplyWidgetVisibility();
    }

    private void ApplyWidgetVisibility()
    {
        var v = _settings.WidgetVisible;
        if (v) _widget.Show(); else _widget.Hide();
        _widgetItem.Text = L.T(v ? "btn.hide" : "btn.show");
        _popup.SetWidgetVisible(v);
    }

    private void MaybeAlert(UsageSnapshot snap)
    {
        var worst = snap.Worst;
        if (worst < 80) { _lastAlert = 0; return; } // al reiniciarse el límite, se rearman los avisos
        int threshold = worst >= 100 ? 100 : worst >= 95 ? 95 : 80;
        if (threshold <= _lastAlert) return;
        _lastAlert = threshold;
        // La hora de reinicio del límite más apretado.
        var tight = (snap.SevenDay?.Percent ?? 0) > (snap.FiveHour?.Percent ?? 0) ? snap.SevenDay : snap.FiveHour;
        var reset = tight?.ResetsAt is { } r ? " " + L.Resets(r) + "." : "";
        var (title, body, icon) = threshold switch
        {
            100 => (L.T("alert.full.title"), L.T("alert.full.body") + reset, ToolTipIcon.Error),
            95 => (L.T("alert.title", Math.Round(worst)), L.T("alert.95") + reset, ToolTipIcon.Warning),
            _ => (L.T("alert.title", Math.Round(worst)), L.T("alert.80") + reset, ToolTipIcon.Info),
        };
        _tray.ShowBalloonTip(8000, title, body, icon);
    }

    private void SetIcon(double? percent)
    {
        var old = _currentIcon;
        _currentIcon = TrayIconRenderer.Render(percent);
        _tray.Icon = _currentIcon;
        old?.Dispose();
    }

    // NotifyIcon.Text admite como máximo 127 caracteres.
    private static string Truncate(string s) => s.Length <= 127 ? s : s[..124] + "…";

    protected override void ExitThreadCore()
    {
        _timer.Stop();
        _projTimer.Stop();
        _tray.Visible = false;
        _tray.Dispose();
        _popup.Dispose();
        _widget.Dispose();
        _client.Dispose();
        _currentIcon?.Dispose();
        base.ExitThreadCore();
    }
}
