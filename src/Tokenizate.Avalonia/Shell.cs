using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;

namespace Tokenizate.Ui;

/// <summary>Une la bandeja, el widget, los ajustes y los datos.</summary>
internal sealed class Shell
{
    private readonly Application _app;
    private readonly IClassicDesktopStyleApplicationLifetime _desktop;
    private readonly AppSettings _settings;
    private readonly UsageMonitor _monitor;
    private readonly WidgetWindow _widget;
    private readonly TrayIcon? _tray;
    private readonly List<Action> _menuSync = [];
    private SettingsWindow? _settingsWindow;
    private string? _trayKey;

    public Shell(Application app, IClassicDesktopStyleApplicationLifetime desktop, AppSettings settings, bool offline)
    {
        _app = app;
        _desktop = desktop;
        _settings = settings;
        L.Lang = L.Normalize(settings.Language);
        ApplyTheme();
        _monitor = new UsageMonitor(settings, offline);
        _widget = new WidgetWindow(settings, _monitor, new WidgetActions(Apply, OpenSettings,
            () => _ = _monitor.RefreshAsync(), () => Menu(fromWidget: true)));

        try
        {
            _tray = new TrayIcon { Menu = MenuEntry.Native(Menu(fromWidget: false), _menuSync) };
            UpdateTray();
            // En macOS el clic abre el menú y no llega este evento.
            _tray.Clicked += (_, _) => SetVisible(!_widget.IsVisible);
            TrayIcon.SetIcons(app, [_tray]);
        }
        catch (Exception) { _tray = null; }

        _monitor.Changed += () =>
        {
            UpdateTray();
            _widget.Rebuild();
        };
        _monitor.Fresh += MaybeAlert;
        desktop.Exit += (_, _) => { _widget.SaveBounds(); _tray?.Dispose(); };
        if (App.DataFolder is null) Autostart.RefreshPath();
        _monitor.Start();

        // Avalonia no dice si hay bandeja: en Linux (donde puede faltar) el widget siempre arranca visible.
        if (settings.Visible || _tray is null || OperatingSystem.IsLinux()) _widget.Show();
        SyncMenu(); // "Mostrar/Ocultar" según lo que quedó a la vista
    }

    private void MaybeAlert(UsageSnapshot snap)
    {
        var alerts = Alerts.Next(snap, _settings, DateTimeOffset.Now, out var changed);
        if (changed) _settings.Save();
        if (alerts.Count == 0 || Alerts.Version1Running()) return;
        foreach (var a in alerts) Notify(a);
    }

    private bool Notify(Alert a) => Notifier.Show(a, _widget.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero);

    private List<MenuEntry> Menu(bool fromWidget)
    {
        var list = new List<MenuEntry>();
        // En Linux no se ofrece ocultar desde el propio widget: sin bandeja no habría cómo recuperarlo.
        if (!(fromWidget && OperatingSystem.IsLinux()))
            list.Add(new(() => L.T(_widget.IsVisible ? "menu.hide" : "menu.show"),
                () => _widget.IsVisible ? IconKind.EyeOff : IconKind.Eye, () => SetVisible(!_widget.IsVisible)));
        list.Add(new(() => L.T("menu.refresh"), () => IconKind.Refresh, () => _ = _monitor.RefreshAsync()));
        list.Add(MenuEntry.Line);
        list.Add(new(() => L.T("menu.measure.session"), () => IconKind.Clock, () => Change(s => s.Metric = Metrics.Session),
            () => _settings.Metric == Metrics.Session));
        list.Add(new(() => L.T("menu.measure.weekly"), () => IconKind.Calendar, () => Change(s => s.Metric = Metrics.Weekly),
            () => _settings.Metric == Metrics.Weekly));
        list.Add(MenuEntry.Line);
        list.Add(new(() => L.T("menu.mode.basic"), () => IconKind.Compact, () => Change(s => s.Mode = AppSettings.Basic),
            () => _settings.Mode == AppSettings.Basic));
        list.Add(new(() => L.T("menu.mode.full"), () => IconKind.Expand, () => Change(s => s.Mode = AppSettings.Full),
            () => _settings.Mode == AppSettings.Full));
        list.Add(MenuEntry.Line);
        list.Add(new(() => L.T("menu.lang"), () => IconKind.Globe, Children: L.Available
            .Select(lang => new MenuEntry(() => L.NativeName(lang), () => IconKind.Globe,
                () => Change(s => s.Language = lang), () => L.Lang == lang))
            .ToList()));
        list.Add(new(() => L.T("menu.pin.top"), () => IconKind.PinOff, () => Change(s => s.Pinned = !s.Pinned), () => _settings.Pinned));
        list.Add(new(() => L.T("menu.look"), () => IconKind.Image, () => OpenSettings(1)));
        list.Add(new(() => L.T("menu.settings"), () => IconKind.Gear, () => OpenSettings()));
        list.Add(MenuEntry.Line);
        list.Add(new(() => L.T("btn.quit"), () => IconKind.Exit, () => _desktop.Shutdown()));
        return list;
    }

    private void Change(Action<AppSettings> change)
    {
        _widget.SaveBounds(); // con el modo anterior
        change(_settings);
        Apply();
    }

    /// <summary>Guarda y refleja en vivo cualquier cambio de ajustes.</summary>
    private void Apply()
    {
        L.Lang = L.Normalize(_settings.Language);
        _settings.Save();
        // Aplazado: quien pide el cambio suele ser un control que se va a reconstruir.
        Dispatcher.UIThread.Post(() =>
        {
            ApplyTheme();
            _widget.ApplySettings();
            if (_settingsWindow is { } w && !w.ConsumeKeep()) w.Rebuild();
            UpdateTray();
            SyncMenu();
        });
    }

    private void ApplyTheme() =>
        Theming.Apply(_app, _settings.ResolvePalette());

    private void SetVisible(bool visible)
    {
        if (visible) { _widget.Show(); _widget.ApplyZOrder(); }
        else { _widget.SaveBounds(); _widget.Hide(); }
        _settings.Visible = visible;
        _settings.Save();
        SyncMenu();
    }

    private void SyncMenu()
    {
        foreach (var update in _menuSync) update();
    }

    private void UpdateTray()
    {
        if (_tray is null) return;
        var m = _settings.Metric;
        var percent = _monitor.Snapshot is { } s ? Metrics.Selected(s, m)?.Percent : null;
        var image = _settings.TrayImages && percent is { } value ? Levels.For(_settings.LevelImages, value).Image : "";
        var palette = _settings.ResolvePalette();
        var key = $"{percent}|{(percent is { } v ? palette.OnChip(v) : default)}|{image}";
        if (key != _trayKey)
        {
            _trayKey = key;
            _tray.Icon = TrayImage.Render(percent, palette, CustomImages.Load(_settings.CustomFolder, image));
        }
        var text = _monitor.Error is { } e && _monitor.Snapshot is null ? "Tokenízate-meter: " + e : _monitor.TrayText(m);
        _tray.ToolTipText = text.Length <= 127 ? text : text[..127]; // límite de Windows
    }

    public void OpenSettings(int? tab = null)
    {
        if (_settingsWindow is not null)
        {
            if (tab is { } t) _settingsWindow.ShowTab(t);
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(_settings, () =>
        {
            _widget.SaveBounds();
            Apply();
        }, () => (_monitor.Snapshot, _monitor.Projects))
        {
            TestAlert = () => Notify(new("Tokenízate-meter", L.T("alerts.test.body"), false)),
        };
        if (tab is { } first) _settingsWindow.ShowTab(first);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }
}
