using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Rectangle = System.Windows.Shapes.Rectangle;
using Ellipse = System.Windows.Shapes.Ellipse;
using System.Windows.Threading;

namespace ThemePack.S3PoC;

/// <summary>
/// S3 PoC: WPF transparent widget + normal click-through + no-activate/no-taskbar,
/// Manager edit overlay (click-through reference border + separate handle window),
/// drag preview in memory, minimal layout-edit -> profile.apply commit/cancel chain.
/// This is an experiments PoC, not the product widgets worker or real Supervisor.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var options = Options.Parse(args);
        Directory.CreateDirectory(options.StateDir);
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var poc = new Poc(options, app);
        app.Startup += (_, _) => poc.Start();
        app.Run();
        return 0;
    }
}

internal sealed class Options
{
    public string StateDir { get; set; } = @"C:\ThemePack\evidence\s3-poc-01";
    public double WidthDip { get; set; } = 280;
    public double HeightDip { get; set; } = 140;
    public int MarginPx { get; set; } = 48;

    public static Options Parse(string[] args)
    {
        var o = new Options();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--state-dir": o.StateDir = args[++i]; break;
                case "--width": o.WidthDip = double.Parse(args[++i]); break;
                case "--height": o.HeightDip = double.Parse(args[++i]); break;
                case "--margin": o.MarginPx = int.Parse(args[++i]); break;
            }
        }
        return o;
    }
}

internal sealed class Poc
{
    private const int GwlStyle = -16;
    private const int GwlExStyle = -20;
    private const long WsExToolWindow = 0x00000080;
    private const long WsExNoActivate = 0x08000000;
    private const long WsExLayered = 0x00080000;
    private const long WsExTransparent = 0x00000020;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private const int WmMouseActivate = 0x0021;
    private const int MaNoActivate = 3;
    private const int SwShowNoActivate = 4;

    private readonly Options _o;
    private readonly Application _app;
    private readonly List<Window> _windows = new();
    private readonly string _logPath;

    private Window _owner = null!;
    private Window _target = null!;
    private Window _widget = null!;
    private Window _pet = null!;
    private Window? _reference;
    private Window? _handle;
    private TextBlock? _targetCounter;
    private DispatcherTimer? _commandTimer;
    private bool _editMode;
    private bool _dragging;
    private int _targetClicks;
    private int _petClicks;
    private Point _dragStartCursorPx;
    private double _dragStartLeftDip;
    private double _dragStartTopDip;
    private double _lastCommittedLeftDip;
    private double _lastCommittedTopDip;
    private int _profileRevision = 1;
    private int _activeEpoch = 1;
    private int _dpi;
    private double _scale;
    private Rect _workPx;
    private bool _initialized;

    public Poc(Options options, Application app)
    {
        _o = options;
        _app = app;
        _logPath = Path.Combine(options.StateDir, "s3-log.txt");
    }

    public void Start()
    {
        try
        {
            InitDpiAndWorkArea();
            Log($"start pid={Environment.ProcessId} dpi={_dpi} scale={_scale:F3} workPx={Fmt(_workPx)}");
            CreateOwner();
            CreateTarget();
            CreateWidget();
            CreatePet();
            ComputeInitialDip();
            _lastCommittedLeftDip = _widget.Left;
            _lastCommittedTopDip = _widget.Top;
            if (!File.Exists(Path.Combine(_o.StateDir, "profile.json")))
            {
                WriteProfileAndActive();
            }
            _commandTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _commandTimer.Tick += (_, _) => PollCommand();
            _commandTimer.Start();
            _initialized = true;
            WriteState("ready");
            Log("ready");
        }
        catch (Exception ex)
        {
            Log($"ERROR start: {ex}");
            _app.Shutdown(1);
        }
    }

    private void InitDpiAndWorkArea()
    {
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        _dpi = GetDpiForSystem();
        _scale = _dpi / 96.0;
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        var mon = MonitorFromPoint(new POINT { X = 0, Y = 0 }, 1);
        GetMonitorInfo(mon, ref mi);
        _workPx = new Rect(mi.rcWork.Left, mi.rcWork.Top, mi.rcWork.Right - mi.rcWork.Left, mi.rcWork.Bottom - mi.rcWork.Top);
    }

    private void CreateOwner()
    {
        _owner = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ShowInTaskbar = false, ShowActivated = false, Width = 1, Height = 1,
            Left = -2000, Top = -2000, WindowStartupLocation = WindowStartupLocation.Manual, Title = "ThemePackS3Owner",
        };
        _owner.Show();
        var h = Hwnd(_owner);
        SetExStyle(h, GetExStyle(h) | WsExToolWindow | WsExNoActivate);
        _windows.Add(_owner);
        Log($"owner hwnd=0x{h.ToInt64():X} ex=0x{GetExStyle(h):X}");
    }

    private void CreateTarget()
    {
        var grid = new Grid { Background = new SolidColorBrush(Color.FromRgb(0x20, 0x28, 0x33)) };
        var title = new TextBlock
        {
            Text = "ThemePack S3 Target (behind widget) - left click increments the counter",
            Foreground = Brushes.White, FontSize = 18, Margin = new Thickness(28, 24, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
        };
        _targetCounter = new TextBlock
        {
            Text = "target clicks: 0", Foreground = Brushes.LightGreen, FontSize = 28,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        grid.Children.Add(title);
        grid.Children.Add(_targetCounter);
        grid.MouseLeftButtonDown += (_, e) =>
        {
            _targetClicks++;
            _targetCounter.Text = $"target clicks: {_targetClicks}";
            var p = e.GetPosition(grid);
            AppendLine("target-log.txt", $"{DateTimeOffset.Now:O} target click count={_targetClicks} x={p.X:F1} y={p.Y:F1}");
            Log($"target.click count={_targetClicks} x={p.X:F1} y={p.Y:F1}");
            WriteState(_editMode ? "editing" : "ready");
        };
        _target = new Window
        {
            Title = "ThemePack S3 Target", Content = grid, WindowState = WindowState.Maximized,
            WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = true,
            Left = 0, Top = 0, Topmost = false,
        };
        _target.Show();
        _windows.Add(_target);
        Log($"target hwnd=0x{Hwnd(_target).ToInt64():X}");
    }

    private void CreateWidget()
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(18),
            Background = new SolidColorBrush(Color.FromArgb(0xDD, 0x1B, 0x23, 0x32)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x88, 0xFF, 0xFF, 0xFF)),
            BorderThickness = new Thickness(1),
            Effect = null,
            Margin = new Thickness(2),
        };
        var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(22, 0, 22, 0) };
        stack.Children.Add(new TextBlock
        {
            Text = "ThemePack S3 widget", Foreground = Brushes.White, FontSize = 22,
            FontFamily = new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold,
        });
        stack.Children.Add(new TextBlock
        {
            Text = "normal: WS_EX_TRANSPARENT click-through", Foreground = new SolidColorBrush(Color.FromRgb(0x9F, 0xC8, 0xFF)),
            FontSize = 12, Margin = new Thickness(0, 8, 0, 0),
        });
        stack.Children.Add(new TextBlock
        {
            Text = "edit: Manager handle only", Foreground = new SolidColorBrush(Color.FromRgb(0xF4, 0xC5, 0x6A)),
            FontSize = 12, Margin = new Thickness(0, 3, 0, 0),
        });
        border.Child = stack;
        _widget = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize,
            Width = _o.WidthDip, Height = _o.HeightDip, Content = border, Title = "ThemePackS3Widget",
            WindowStartupLocation = WindowStartupLocation.Manual, Topmost = false, Owner = _target,
        };
        var h = Hwnd(_widget);
        // SourceInitialized happens during Show; ensure styles are applied after Show too.
        _widget.Show();
        h = Hwnd(_widget);
        var ex = GetExStyle(h);
        SetExStyle(h, ex | WsExToolWindow | WsExNoActivate | WsExLayered | WsExTransparent);
        var src = HwndSource.FromHwnd(h);
        src?.AddHook(WidgetWndProc);
        SetForegroundNoActivate(h);
        Log($"widget hwnd=0x{h.ToInt64():X} style=0x{GetStyle(h):X8} ex=0x{GetExStyle(h):X8} showActivated=false");
        _windows.Add(_widget);
    }

    private IntPtr WidgetWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmMouseActivate)
        {
            handled = true;
            return new IntPtr(MaNoActivate);
        }
        return IntPtr.Zero;
    }

    private void ComputeInitialDip()
    {
        var wPx = _o.WidthDip * _scale;
        var hPx = _o.HeightDip * _scale;
        var leftPx = _workPx.Right - _o.MarginPx - wPx;
        var topPx = _workPx.Bottom - _o.MarginPx - hPx;
        _widget.Left = leftPx / _scale;
        _widget.Top = topPx / _scale;
        Log($"initial dip=({_widget.Left:F2},{_widget.Top:F2}) sizeDip=({_o.WidthDip},{_o.HeightDip}) offsetPx=({- _o.MarginPx},{- _o.MarginPx})");
    }

    private void CreatePet()
    {
        var canvas = new Canvas { Background = Brushes.Transparent };
        var ellipse = new Ellipse
        {
            Width = 160, Height = 160, Fill = new SolidColorBrush(Color.FromRgb(0xFF, 0x8A, 0x3D)),
            Stroke = new SolidColorBrush(Color.FromRgb(0xFF, 0xD0, 0x8A)), StrokeThickness = 4,
        };
        Canvas.SetLeft(ellipse, 20);
        Canvas.SetTop(ellipse, 20);
        canvas.Children.Add(ellipse);
        var label = new TextBlock
        {
            Text = "PET", FontSize = 28, FontWeight = FontWeights.Bold,
            Foreground = new SolidColorBrush(Color.FromRgb(0x2B, 0x15, 0x00)),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        label.Width = 160; label.TextAlignment = TextAlignment.Center;
        Canvas.SetLeft(label, 20); Canvas.SetTop(label, 86);
        canvas.Children.Add(label);
        canvas.MouseLeftButtonDown += (_, e) =>
        {
            _petClicks++;
            var p = e.GetPosition(canvas);
            AppendLine("pet-log.txt", $"{DateTimeOffset.Now:O} pet click count={_petClicks} x={p.X:F1} y={p.Y:F1}");
            Log($"pet.click count={_petClicks} x={p.X:F1} y={p.Y:F1}");
            WriteState(_editMode ? "editing" : "ready");
            e.Handled = true;
        };
        _pet = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize,
            Width = 200, Height = 200, Left = 140, Top = 140, WindowStartupLocation = WindowStartupLocation.Manual,
            Topmost = false, Owner = _target, Content = canvas, Title = "ThemePackS3Pet",
        };
        _pet.Show();
        var h = Hwnd(_pet);
        SetExStyle(h, GetExStyle(h) | WsExToolWindow | WsExNoActivate | WsExLayered);
        HwndSource.FromHwnd(h)?.AddHook(PetWndProc);
        SetForegroundNoActivate(h);
        _windows.Add(_pet);
        Log($"pet hwnd=0x{h.ToInt64():X} ex=0x{GetExStyle(h):X} (opaque ellipse + transparent corners; per-pixel alpha hit test)");
    }

    private IntPtr PetWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmMouseActivate) { handled = true; return new IntPtr(MaNoActivate); }
        return IntPtr.Zero;
    }

    private void SetForegroundNoActivate(IntPtr hwnd)
    {
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate | SwpShowWindow);
        ShowWindow(hwnd, SwShowNoActivate);
    }

    private void PollCommand()
    {
        if (!_initialized) return;
        var p = Path.Combine(_o.StateDir, "command.txt");
        if (!File.Exists(p)) return;
        string cmd;
        try { cmd = File.ReadAllText(p).Trim().ToLowerInvariant(); File.Delete(p); } catch { return; }
        Log($"command={cmd}");
        switch (cmd)
        {
            case "begin": BeginEdit(); break;
            case "commit": if (_editMode) { CommitEdit(); } else { Log("layout.commit ignored: not editing"); } break;
            case "cancel": CancelEdit(); break;
            case "quit": Quit(); break;
        }
    }

    private void BeginEdit()
    {
        if (_editMode) { Log("layout.begin ignored: already editing"); return; }
        _editMode = true;
        _lastCommittedLeftDip = _widget.Left;
        _lastCommittedTopDip = _widget.Top;
        if (_reference == null) CreateReference();
        if (_handle == null) CreateHandle();
        _reference!.Show();
        _handle!.Show();
        ApplyOverlayGeometry();
        SetForegroundNoActivate(Hwnd(_reference));
        SetForegroundNoActivate(Hwnd(_handle));
        SetExStyle(Hwnd(_handle), GetExStyle(Hwnd(_handle)) | WsExToolWindow | WsExNoActivate);
        Log($"layout.begin widget=0x{Hwnd(_widget).ToInt64():X} handle=0x{Hwnd(_handle).ToInt64():X} ref=0x{Hwnd(_reference).ToInt64():X}");
        WriteState("editing");
    }

    private void CreateReference()
    {
        var grid = new Grid { Background = Brushes.Transparent, IsHitTestVisible = false };
        var rect = new Rectangle
        {
            Stroke = new SolidColorBrush(Color.FromArgb(0xEE, 0xFF, 0xC1, 0x07)), StrokeThickness = 2,
            StrokeDashArray = new DoubleCollection { 4, 3 }, RadiusX = 22, RadiusY = 22,
            Fill = new SolidColorBrush(Color.FromArgb(0x0D, 0xFF, 0xC1, 0x07)),
        };
        grid.Children.Add(rect);
        _reference = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize,
            WindowStartupLocation = WindowStartupLocation.Manual, Topmost = false, Owner = _target,
            Content = grid, Title = "ThemePackS3Reference", IsHitTestVisible = false,
        };
        _reference.Show();
        var h = Hwnd(_reference);
        SetExStyle(h, GetExStyle(h) | WsExToolWindow | WsExNoActivate | WsExLayered | WsExTransparent);
        SetForegroundNoActivate(h);
        _windows.Add(_reference);
        Log($"reference hwnd=0x{h.ToInt64():X} ex=0x{GetExStyle(h):X} (visual layer, click-through, per-item)");
    }

    private void CreateHandle()
    {
        var border = new Border
        {
            CornerRadius = new CornerRadius(18), Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xB3, 0x00)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(0x3A, 0x2A, 0x00)), BorderThickness = new Thickness(1.5),
        };
        border.Child = new TextBlock
        {
            Text = "\u2725", Foreground = new SolidColorBrush(Color.FromRgb(0x2B, 0x20, 0x00)),
            FontSize = 18, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _handle = new Window
        {
            WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent,
            ShowInTaskbar = false, ShowActivated = false, ResizeMode = ResizeMode.NoResize,
            Width = 36, Height = 36, WindowStartupLocation = WindowStartupLocation.Manual, Topmost = false,
            Owner = _target, Content = border, Title = "ThemePackS3Handle", Cursor = Cursors.SizeAll,
        };
        _handle.Show();
        var h = Hwnd(_handle);
        SetExStyle(h, GetExStyle(h) | WsExToolWindow | WsExNoActivate);
        HwndSource.FromHwnd(h)?.AddHook(HandleWndProc);
        _handle.MouseLeftButtonDown += HandleMouseDown;
        _handle.MouseMove += HandleMouseMove;
        _handle.MouseLeftButtonUp += HandleMouseUp;
        _handle.LostMouseCapture += (_, _) => _dragging = false;
        SetForegroundNoActivate(h);
        _windows.Add(_handle);
        Log($"handle hwnd=0x{h.ToInt64():X} ex=0x{GetExStyle(h):X} (interactive, noactivate, per-item)");
    }

    private IntPtr HandleWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmMouseActivate) { handled = true; return new IntPtr(MaNoActivate); }
        return IntPtr.Zero;
    }

    private void HandleMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (!_editMode || _handle == null) return;
        _dragging = true;
        GetCursorPos(out var p);
        _dragStartCursorPx = new Point(p.X, p.Y);
        _dragStartLeftDip = _widget.Left;
        _dragStartTopDip = _widget.Top;
        _handle.CaptureMouse();
        e.Handled = true;
        Log($"handle.down cursorPx=({p.X},{p.Y}) widgetDip=({_widget.Left:F1},{_widget.Top:F1})");
    }

    private void HandleMouseMove(object sender, MouseEventArgs e)
    {
        if (!_dragging || _handle == null) return;
        GetCursorPos(out var p);
        var dx = (p.X - _dragStartCursorPx.X) / _scale;
        var dy = (p.Y - _dragStartCursorPx.Y) / _scale;
        var maxLeft = _workPx.Width / _scale - _widget.Width;
        var maxTop = _workPx.Height / _scale - _widget.Height;
        var nl = Math.Clamp(_dragStartLeftDip + dx, 0, Math.Max(0, maxLeft));
        var nt = Math.Clamp(_dragStartTopDip + dy, 0, Math.Max(0, maxTop));
        _widget.Left = nl;
        _widget.Top = nt;
        ApplyOverlayGeometry();
        Log($"layout.preview draftDip=({nl:F1},{nt:F1}) offsetPx=({CurrentOffsetX()},{CurrentOffsetY()}) inMemoryOnly=true");
        WriteState("editing");
    }

    private void HandleMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging || _handle == null) return;
        _dragging = false;
        _handle.ReleaseMouseCapture();
        e.Handled = true;
        var moved = Math.Abs(_widget.Left - _dragStartLeftDip) > 0.5 || Math.Abs(_widget.Top - _dragStartTopDip) > 0.5;
        Log($"handle.up moved={moved}");
        WriteState(moved ? "previewed" : "editing");
    }

    private void ApplyOverlayGeometry()
    {
        if (_reference != null)
        {
            _reference.Left = _widget.Left - 10;
            _reference.Top = _widget.Top - 10;
            _reference.Width = _widget.Width + 20;
            _reference.Height = _widget.Height + 20;
        }
        if (_handle != null)
        {
            _handle.Left = _widget.Left + _widget.Width - 18;
            _handle.Top = _widget.Top + _widget.Height - 18;
        }
    }

    private void CommitEdit()
    {
        Log("layout.commit outcome=commit profile.apply begin");
        var beforeRev = _profileRevision;
        var beforeEpoch = _activeEpoch;
        _profileRevision++;
        _activeEpoch++;
        WriteProfileAndActive();
        _lastCommittedLeftDip = _widget.Left;
        _lastCommittedTopDip = _widget.Top;
        Log($"profile.apply ok revision {beforeRev}->{_profileRevision} active epoch {beforeEpoch}->{_activeEpoch} (minimal in-PoC chain; not Supervisor)");
        EndEdit("commit");
        Log($"layout.end outcome=commit geometryDip=({_widget.Left:F1},{_widget.Top:F1}) offsetPx=({CurrentOffsetX()},{CurrentOffsetY()})");
    }

    private void CancelEdit()
    {
        if (!_editMode) { Log("layout.cancel ignored: not editing"); return; }
        _widget.Left = _lastCommittedLeftDip;
        _widget.Top = _lastCommittedTopDip;
        Log($"layout.cancel restoringDip=({_lastCommittedLeftDip:F1},{_lastCommittedTopDip:F1}) profileRevision={_profileRevision} activeEpoch={_activeEpoch}");
        EndEdit("cancelled");
        Log("layout.end outcome=cancelled profileUnchanged=true");
    }

    private void EndEdit(string outcome)
    {
        _editMode = false;
        _dragging = false;
        try { _handle?.Hide(); } catch { }
        try { _reference?.Hide(); } catch { }
        SetForegroundNoActivate(Hwnd(_widget));
        WriteState(outcome == "commit" ? "committed" : "cancelled");
    }

    private void Quit()
    {
        try { _commandTimer?.Stop(); } catch { }
        Log("quit");
        WriteState("quitting");
        foreach (var w in _windows.AsEnumerable().Reverse())
        {
            try { w.Close(); } catch { }
        }
        _app.Shutdown(0);
    }

    private int CurrentOffsetX() => (int)Math.Round((_widget.Left + _widget.Width) * _scale - _workPx.Right);
    private int CurrentOffsetY() => (int)Math.Round((_widget.Top + _widget.Height) * _scale - _workPx.Bottom);

    private void WriteProfileAndActive()
    {
        var geometry = new Dictionary<string, object?>
        {
            ["displayId"] = "primary", ["anchor"] = "bottom-right",
            ["offset"] = new Dictionary<string, object?> { ["x"] = CurrentOffsetX(), ["y"] = CurrentOffsetY(), ["unit"] = "px" },
            ["size"] = new Dictionary<string, object?> { ["width"] = _o.WidthDip, ["height"] = _o.HeightDip, ["unit"] = "px" },
            ["opacity"] = 1.0,
        };
        var profile = new Dictionary<string, object?>
        {
            ["revision"] = _profileRevision,
            ["options"] = new Dictionary<string, object?> { ["widgets.s3.geometry"] = geometry },
        };
        var active = new Dictionary<string, object?>
        {
            ["epoch"] = _activeEpoch,
            ["surface"] = "widgets",
            ["geometry"] = geometry,
        };
        WriteAtomic("profile.json", JsonSerializer.Serialize(profile, new JsonSerializerOptions { WriteIndented = true }));
        WriteAtomic("active.json", JsonSerializer.Serialize(active, new JsonSerializerOptions { WriteIndented = true }));
    }

    private void WriteState(string phase)
    {
        if (!_initialized && phase != "ready") return;
        try
        {
            var wRect = GetRect(Hwnd(_widget));
            var state = new Dictionary<string, object?>
            {
                ["phase"] = phase, ["editMode"] = _editMode, ["dpi"] = _dpi, ["scale"] = _scale,
                ["workAreaPx"] = new[] { (int)_workPx.Left, (int)_workPx.Top, (int)_workPx.Right, (int)_workPx.Bottom },
                ["widgetDip"] = new[] { Math.Round(_widget.Left, 2), Math.Round(_widget.Top, 2), _widget.Width, _widget.Height },
                ["widgetRectPx"] = new[] { wRect.Left, wRect.Top, wRect.Right, wRect.Bottom },
                ["handleRectPx"] = _handle != null && _editMode ? RectToArray(GetRect(Hwnd(_handle))) : null,
                ["referenceRectPx"] = _reference != null && _editMode ? RectToArray(GetRect(Hwnd(_reference))) : null,
                ["targetClicks"] = _targetClicks, ["profileRevision"] = _profileRevision, ["activeEpoch"] = _activeEpoch,
                ["petClicks"] = _petClicks, ["petRectPx"] = _pet != null ? RectToArray(GetRect(Hwnd(_pet))) : null,
                ["petOpaquePx"] = _pet != null ? new[] { (int)Math.Round((_pet.Left + 100) * _scale), (int)Math.Round((_pet.Top + 100) * _scale) } : null,
                ["petTransparentPx"] = _pet != null ? new[] { (int)Math.Round((_pet.Left + 10) * _scale), (int)Math.Round((_pet.Top + 10) * _scale) } : null,
                ["petHwnd"] = _pet != null ? Hwnd(_pet).ToInt64() : 0,
                ["widgetHwnd"] = Hwnd(_widget).ToInt64(), ["handleHwnd"] = _handle != null ? Hwnd(_handle).ToInt64() : 0,
                ["ownerHwnd"] = Hwnd(_target).ToInt64(), ["foreground"] = ForegroundInfo(),
                ["targetHwnd"] = Hwnd(_target).ToInt64(),
            };
            WriteAtomic("state.json", JsonSerializer.Serialize(state, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            Log($"WriteState error: {ex.Message}");
        }
    }

    private static int[] RectToArray(Rect r) => new[] { (int)r.Left, (int)r.Top, (int)r.Right, (int)r.Bottom };
    private static string Fmt(Rect r) => $"({r.Left},{r.Top})-({r.Right},{r.Bottom})";

    private void WriteAtomic(string fileName, string content)
    {
        var tmp = Path.Combine(_o.StateDir, fileName + ".tmp");
        var dst = Path.Combine(_o.StateDir, fileName);
        File.WriteAllText(tmp, content, new UTF8Encoding(false));
        File.Move(tmp, dst, true);
    }

    private void AppendLine(string fileName, string line)
    {
        lock (_logPath)
        {
            File.AppendAllText(Path.Combine(_o.StateDir, fileName), line + "\n", Encoding.UTF8);
        }
    }

    private void Log(string message)
    {
        AppendLine("s3-log.txt", $"{DateTimeOffset.Now:O} {message}");
    }

    private static IntPtr Hwnd(Window w) => new WindowInteropHelper(w).Handle;
    private static Rect GetRect(IntPtr h)
    {
        GetWindowRect(h, out var r);
        return new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
    }

    private static string ForegroundInfo()
    {
        var h = GetForegroundWindow();
        var sb = new StringBuilder(256);
        GetClassName(h, sb, 256);
        var tb = new StringBuilder(256);
        GetWindowText(h, tb, 256);
        return $"hwnd=0x{h.ToInt64():X} class={sb} title='{tb}'";
    }

    private static long GetStyle(IntPtr h) => GetWindowLongPtr(h, GwlStyle).ToInt64();
    private static long GetExStyle(IntPtr h) => GetWindowLongPtr(h, GwlExStyle).ToInt64();
    private static void SetExStyle(IntPtr h, long ex) => SetWindowLongPtr(h, GwlExStyle, new IntPtr(ex));

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct MONITORINFO { public int cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    [DllImport("user32.dll")] private static extern IntPtr SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] private static extern int GetDpiForSystem();
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint flags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr hMon, ref MONITORINFO mi);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int idx, IntPtr v);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
}
