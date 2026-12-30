using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Tokenizate.Ui;

/// <summary>
/// Ventana del widget: sin bordes, esquinas redondeadas, fuera de la barra de tareas, se arrastra y se redimensiona.
/// Sin fijar, en Windows vive detrás de las demás ventanas; en macOS y Linux es una ventana normal
/// (Avalonia no ofrece una forma portable de mandarla al fondo). Fijada, queda al frente en todos.
/// </summary>
internal sealed class WidgetWindow : Window
{
    private const double EdgeZone = 6;
    private const int ScreenMargin = 40;

    private readonly AppSettings _settings;
    private readonly UsageMonitor _monitor;
    private readonly WidgetActions _actions;
    private readonly WidgetView _view;
    private readonly DispatcherTimer _ageTimer = new() { Interval = TimeSpan.FromSeconds(30) };
    private readonly DispatcherTimer _saveTimer = new() { Interval = TimeSpan.FromMilliseconds(600) };
    private string _mode;
    private bool _userSizing, _placed;

    public WidgetWindow(AppSettings settings, UsageMonitor monitor, WidgetActions actions)
    {
        _settings = settings;
        _monitor = monitor;
        _actions = actions;
        _mode = settings.Mode;

        Title = "Tokenízate-meter";
        WindowDecorations = Avalonia.Controls.WindowDecorations.None;
        ShowInTaskbar = false;
        Background = Avalonia.Media.Brushes.Transparent;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        MinWidth = 280;
        MinHeight = 160;
        Width = DefaultWidth(_mode);
        Height = 340;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowActivated = false;
        Icon = TrayImage.Render(null);

        _view = new WidgetView(settings, monitor, actions);
        Content = BuildFrame();
        ApplySize();

        PointerPressed += OnDrag;
        PositionChanged += (_, _) => QueueSave();
        Resized += (_, _) => { if (_userSizing) QueueSave(); };
        SizeChanged += (_, e) => { if (e.WidthChanged && _settings.SizeFor(_mode) is null) QueueFit(); };
        _saveTimer.Tick += (_, _) => SaveBounds();
        _ageTimer.Tick += (_, _) => _view.UpdateAge();
        _ageTimer.Start();
        Opened += (_, _) =>
        {
            Place();
            ApplyZOrder();
            QueueFit();
        };
        if (OperatingSystem.IsWindows()) Win32Properties.AddWndProcHookCallback(this, WndProc);
        Rebuild();
    }

    private static double DefaultWidth(string mode) => mode == AppSettings.Full ? 380 : 340;

    // El widget más las zonas de los bordes para redimensionar.
    private Panel BuildFrame()
    {
        var panel = new Panel();
        panel.Children.Add(_view.Root);
        void Edge(WindowEdge edge, StandardCursorType cursor, Avalonia.Layout.HorizontalAlignment h,
            Avalonia.Layout.VerticalAlignment v, double width = double.NaN, double height = double.NaN)
        {
            var zone = new Border
            {
                Background = Avalonia.Media.Brushes.Transparent,
                Cursor = new Cursor(cursor),
                HorizontalAlignment = h,
                VerticalAlignment = v,
                Width = width,
                Height = height,
            };
            zone.PointerPressed += (_, e) => Resize(edge, e);
            panel.Children.Add(zone);
        }
        var (left, right, wide) = (Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.HorizontalAlignment.Right,
            Avalonia.Layout.HorizontalAlignment.Stretch);
        var (top, bottom, tall) = (Avalonia.Layout.VerticalAlignment.Top, Avalonia.Layout.VerticalAlignment.Bottom,
            Avalonia.Layout.VerticalAlignment.Stretch);
        Edge(WindowEdge.North, StandardCursorType.TopSide, wide, top, height: EdgeZone);
        Edge(WindowEdge.South, StandardCursorType.BottomSide, wide, bottom, height: EdgeZone);
        Edge(WindowEdge.West, StandardCursorType.LeftSide, left, tall, width: EdgeZone);
        Edge(WindowEdge.East, StandardCursorType.RightSide, right, tall, width: EdgeZone);
        const double c = EdgeZone * 2;
        Edge(WindowEdge.NorthWest, StandardCursorType.TopLeftCorner, left, top, c, c);
        Edge(WindowEdge.NorthEast, StandardCursorType.TopRightCorner, right, top, c, c);
        Edge(WindowEdge.SouthWest, StandardCursorType.BottomLeftCorner, left, bottom, c, c);

        // Esquina inferior derecha: con marca; doble clic ajusta la altura al contenido.
        _view.Grip.Cursor = new Cursor(StandardCursorType.BottomRightCorner);
        _view.Grip.PointerPressed += (_, e) =>
        {
            if (e.ClickCount == 2 && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                e.Handled = true;
                FitHeight();
                _userSizing = true;
                QueueSave();
            }
            else Resize(WindowEdge.SouthEast, e);
        };
        panel.Children.Add(_view.Grip);
        return panel;
    }

    private void Resize(WindowEdge edge, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _userSizing = true;
        e.Handled = true;
        BeginResizeDrag(edge, e);
    }

    private void OnDrag(object? sender, PointerPressedEventArgs e)
    {
        if (e.Handled || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        // Se arrastra desde cualquier zona sin control.
        for (var v = e.Source as Visual; v is not null; v = v.GetVisualParent())
            if (v is Button or Avalonia.Controls.Primitives.ScrollBar or MenuItem) return;
        BeginMoveDrag(e);
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        // Alt+F4 oculta (queda en la bandeja); en Linux, donde puede no haber bandeja, cierra la app.
        if (e.CloseReason is not (WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown))
        {
            if (OperatingSystem.IsLinux()) (Application.Current?.ApplicationLifetime
                as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown();
            else { e.Cancel = true; Hide(); }
        }
    }

    // ---------- Contenido ----------

    public void Rebuild()
    {
        _view.Rebuild();
        QueueFit();
    }

    public void ApplySettings()
    {
        if (_mode != _settings.Mode)
        {
            _mode = _settings.Mode;
            ApplySize();
        }
        ApplyZOrder();
        Rebuild();
    }

    // ---------- Posición y tamaño ----------

    private void ApplySize()
    {
        _userSizing = false;
        var size = _settings.SizeFor(_mode);
        Width = size?.Width ?? DefaultWidth(_mode);
        if (size is not null) Height = size.Height;
    }

    /// <summary>Mientras el usuario no elija un tamaño, la altura sigue al contenido.</summary>
    private void QueueFit() => Dispatcher.UIThread.Post(() =>
    {
        if (_settings.SizeFor(_mode) is null && !_userSizing) FitHeight();
    }, DispatcherPriority.Background);

    private void FitHeight()
    {
        if (!IsVisible) return;
        UpdateLayout();
        var h = _view.DesiredHeight;
        if ((Screens.ScreenFromWindow(this) ?? Screens.Primary) is { } screen)
        {
            h = Math.Min(h, screen.WorkingArea.Height / screen.Scaling - 16);
            Height = Math.Max(MinHeight, h);
            // Que no se salga por abajo.
            var bottom = Position.Y + (int)(Height * screen.Scaling);
            if (bottom > screen.WorkingArea.Bottom)
                Position = Position.WithY(Math.Max(screen.WorkingArea.Y, screen.WorkingArea.Bottom - (int)(Height * screen.Scaling)));
        }
        else Height = Math.Max(MinHeight, h);
    }

    private void Place()
    {
        if (_placed) return;
        _placed = true;
        if (_settings is { X: int x, Y: int y })
        {
            // Visible si al menos un pedazo del encabezado cae en alguna pantalla.
            var header = new PixelRect(x + 40, y + 10, 80, 20);
            if (Screens.All.Any(s => s.WorkingArea.Intersects(header))) { Position = new PixelPoint(x, y); return; }
        }
        if ((Screens.Primary ?? Screens.All.FirstOrDefault()) is { } screen)
        {
            var wa = screen.WorkingArea;
            Position = new PixelPoint(wa.Right - (int)((Width + ScreenMargin) * screen.Scaling), wa.Y + (int)(ScreenMargin * screen.Scaling));
        }
    }

    private void QueueSave()
    {
        if (!_placed) return;
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveBounds()
    {
        _saveTimer.Stop();
        if (!_placed || !IsVisible || WindowState != WindowState.Normal) return;
        _settings.X = Position.X;
        _settings.Y = Position.Y;
        if (_userSizing) _settings.SetSize(_mode, new WindowSize { Width = ClientSize.Width, Height = ClientSize.Height });
        _settings.Save();
    }

    // ---------- Orden de ventanas (solo Windows) ----------

    private const uint WM_WINDOWPOSCHANGING = 0x46;
    private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10;
    private static readonly IntPtr HWND_BOTTOM = new(1);

    [StructLayout(LayoutKind.Sequential)]
    private struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_WINDOWPOSCHANGING && !_settings.Pinned)
        {
            // Cada vez que Windows quiera cambiar el orden, va al fondo. No se marca como atendido:
            // los clics siguen llegando a los botones.
            var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
            if ((pos.flags & SWP_NOZORDER) == 0)
            {
                pos.hwndInsertAfter = HWND_BOTTOM;
                Marshal.StructureToPtr(pos, lParam, false);
            }
        }
        return IntPtr.Zero;
    }

    public void ApplyZOrder()
    {
        Topmost = _settings.Pinned;
        if (!_settings.Pinned && OperatingSystem.IsWindows() && TryGetPlatformHandle() is { } h)
            SetWindowPos(h.Handle, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }
}
