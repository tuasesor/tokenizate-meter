namespace Tokenizate;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(true, "Tokenizate-meter-single-instance", out bool first);
        if (!first) return; // ya hay una instancia corriendo

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }
}

/// <summary>Vive en la bandeja: consulta el uso cada minuto, actualiza el ícono y avisa al 80 % y 95 %.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);

    private readonly NotifyIcon _tray;
    private readonly PopupForm _popup = new();
    private readonly Settings _settings = Settings.Load();
    private readonly WidgetForm _widget;
    private readonly ToolStripMenuItem _widgetItem;
    private readonly UsageClient _client = new();
    private readonly System.Windows.Forms.Timer _timer = new();
    private Icon? _currentIcon;
    private int _lastAlert; // 0, 80 o 95: último umbral avisado en la sesión actual

    public TrayApp()
    {
        _widget = new WidgetForm(_settings);
        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir detalle", null, (_, _) => _popup.ShowNearTray());
        menu.Items.Add("Actualizar ahora", null, async (_, _) => await RefreshAsync());
        _widgetItem = new ToolStripMenuItem("Ocultar widget", null, (_, _) => ToggleWidget());
        menu.Items.Add(_widgetItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Salir", null, (_, _) => ExitThread());

        _tray = new NotifyIcon
        {
            Visible = true,
            ContextMenuStrip = menu,
            Text = "Tokenízate-meter: cargando…",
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
        ApplyWidgetVisibility();

        _timer.Interval = (int)Interval.TotalMilliseconds;
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        try
        {
            var snap = await _client.FetchAsync();
            var pct = snap.FiveHour?.Percent ?? 0;
            SetIcon(snap.Worst);
            _tray.Text = Truncate($"Tokenízate-meter: sesión 5 h {Math.Round(pct)} %" +
                (snap.FiveHour?.ResetsAt is { } r ? $" · reinicia {r:h:mm tt}" : "") +
                (snap.SevenDay is { } w ? $" · semana {Math.Round(w.Percent)} %" : ""));
            _popup.SetData(snap, null);
            _widget.SetData(snap, null);
            MaybeAlert(snap);
        }
        catch (Exception ex)
        {
            var msg = ex is UsageException ? ex.Message : "No pude consultar el uso. Reviso de nuevo en un minuto.";
            _tray.Text = Truncate("Tokenízate-meter: " + msg);
            _popup.SetData(null, msg);
            _widget.SetData(null, msg);
            if (_currentIcon is null) SetIcon(null);
        }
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
        _widgetItem.Text = v ? "Ocultar widget" : "Mostrar widget";
        _popup.SetWidgetVisible(v);
    }

    private void MaybeAlert(UsageSnapshot snap)
    {
        var worst = snap.Worst;
        if (worst < 80) { _lastAlert = 0; return; } // al reiniciarse el límite, se rearman los avisos
        int threshold = worst >= 95 ? 95 : 80;
        if (threshold <= _lastAlert) return;
        _lastAlert = threshold;
        var reset = snap.FiveHour?.ResetsAt is { } r ? $" Se reinicia a las {r:h:mm tt}." : "";
        _tray.ShowBalloonTip(8000, $"Llevas {Math.Round(worst)} % de tu límite de Claude",
            (threshold == 95 ? "Estás muy cerca del límite." : "Vas en naranja: modera el uso.") + reset,
            threshold == 95 ? ToolTipIcon.Warning : ToolTipIcon.Info);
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
        _tray.Visible = false;
        _tray.Dispose();
        _popup.Dispose();
        _widget.Dispose();
        _client.Dispose();
        _currentIcon?.Dispose();
        base.ExitThreadCore();
    }
}
