using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Styling;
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
    private double? _trayPercent = -1;

    public Shell(Application app, IClassicDesktopStyleApplicationLifetime desktop, AppSettings settings, bool offline)
    {
        _app = app;
        _desktop = desktop;
        _settings = settings;
        L.Lang = L.Normalize(settings.Language);
        ApplyThemeVariant();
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
        desktop.Exit += (_, _) => { _widget.SaveBounds(); _tray?.Dispose(); };
        _monitor.Start();

        // Avalonia no dice si hay bandeja: en Linux (donde puede faltar) el widget siempre arranca visible.
        if (settings.Visible || _tray is null || OperatingSystem.IsLinux()) _widget.Show();
    }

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
        list.Add(new(() => L.T("menu.settings"), () => IconKind.Gear, OpenSettings));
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
            ApplyThemeVariant();
            _widget.ApplySettings();
            if (_settingsWindow is { } w && !w.ConsumeSliding()) w.Rebuild();
            UpdateTray();
            SyncMenu();
        });
    }

    private void ApplyThemeVariant() =>
        _app.RequestedThemeVariant = _settings.Theme == AppSettings.Light ? ThemeVariant.Light : ThemeVariant.Dark;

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
        if (percent != _trayPercent)
        {
            _trayPercent = percent;
            _tray.Icon = TrayImage.Render(percent);
        }
        var text = _monitor.Error is { } e && _monitor.Snapshot is null ? "Tokenízate-meter: " + e : _monitor.TrayText(m);
        _tray.ToolTipText = text.Length <= 127 ? text : text[..127]; // límite de Windows
    }

    private void OpenSettings()
    {
        if (_settingsWindow is not null) { _settingsWindow.Activate(); return; }
        _settingsWindow = new SettingsWindow(_settings, () =>
        {
            _widget.SaveBounds();
            Apply();
        });
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
    }
}
