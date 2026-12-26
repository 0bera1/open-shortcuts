using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using OpenShortcut.Controls;
using OpenShortcut.Models;

namespace OpenShortcut.Views;

/// <summary>
/// The transparent, topmost window that hosts the radial shortcut wheel. The window
/// is only as large as the wheel itself, which keeps rendering fast and lets clicks
/// outside the wheel go to the application underneath (the wheel then closes).
/// </summary>
public partial class OverlayWindow : Window
{
    private const uint MONITOR_DEFAULTTONEAREST = 2;
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;
    private const long WS_EX_APPWINDOW = 0x00040000L;
    private const uint SWP_NOACTIVATE = 0x0010;
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    private AppSettings _settings = new();
    private IntPtr _hwnd;
    private double _dpiScale = 1.0;
    private double _effectiveScale = 1.0;
    private double _canvasSize;
    private double _wheelCenter;
    private int _windowLeftPx;
    private int _windowTopPx;
    private int _windowSizePx;
    private Direction? _selected;
    private bool _ready;
    private bool _closing;

    public OverlayWindow()
    {
        InitializeComponent();
        SourceInitialized += OnSourceInitialized;
    }

    public event Action<ActionId>? ActionChosen;

    public event Action? Dismissed;

    public bool IsShowing => IsVisible && !_closing;

    public void ShowOverlay(AppSettings settings)
    {
        if (IsShowing)
        {
            return;
        }

        _settings = settings.Clone();
        _settings.Normalize();

        Wheel.ApplySettings(_settings);
        Wheel.SelectedDirection = null;
        Root.Cursor = Cursors.Arrow;
        _selected = null;
        _closing = false;
        _ready = false;

        ComputeLayout();

        Width = _canvasSize;
        Height = _canvasSize;
        Wheel.Width = _canvasSize;
        Wheel.Height = _canvasSize;
        Canvas.SetLeft(Wheel, 0);
        Canvas.SetTop(Wheel, 0);

        Wheel.BeginAnimation(OpacityProperty, null);
        Wheel.Opacity = 0;

        if (_hwnd != IntPtr.Zero)
        {
            ApplyNativeBounds();
        }

        if (!IsVisible)
        {
            Show();
        }
        else
        {
            Activate();
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(AfterShown));
    }

    public void Dismiss()
    {
        if (!IsVisible || _closing)
        {
            return;
        }

        _closing = true;
        _ready = false;

        Wheel.SelectedDirection = null;
        _selected = null;
        Root.Cursor = Cursors.Arrow;
        Wheel.BeginAnimation(OpacityProperty, null);
        Wheel.Opacity = 0;

        Hide();
        _closing = false;
        Dismissed?.Invoke();
    }

    private void ComputeLayout()
    {
        GetCursorPos(out POINT cursorPx);

        IntPtr monitor = MonitorFromPoint(cursorPx, MONITOR_DEFAULTTONEAREST);
        if (monitor == IntPtr.Zero)
        {
            monitor = MonitorFromWindow(GetDesktopWindow(), MONITOR_DEFAULTTONEAREST);
        }

        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
        {
            info = new MonitorInfo
            {
                Size = Marshal.SizeOf<MonitorInfo>(),
                Monitor = new Rect32 { Left = 0, Top = 0, Right = 1920, Bottom = 1080 }
            };
        }

        _dpiScale = GetMonitorScale(monitor);

        Rect32 screen = info.Monitor;
        int monitorWidthPx = Math.Max(1, screen.Right - screen.Left);
        int monitorHeightPx = Math.Max(1, screen.Bottom - screen.Top);
        double monitorWidthDip = monitorWidthPx / _dpiScale;
        double monitorHeightDip = monitorHeightPx / _dpiScale;

        double fitScale = Math.Min(
            (monitorWidthDip - 8.0) / RadialMenuView.DesignSize,
            (monitorHeightDip - 8.0) / RadialMenuView.DesignSize);
        _effectiveScale = Math.Clamp(Math.Min(_settings.Scale, fitScale), 0.45, 1.6);
        _canvasSize = RadialMenuView.DesignSize * _effectiveScale;
        _wheelCenter = _canvasSize / 2.0;
        _windowSizePx = Math.Max(1, (int)Math.Round(_canvasSize * _dpiScale));

        if (_settings.Position == MenuPosition.Cursor)
        {
            int desiredLeft = (int)Math.Round(cursorPx.X - _windowSizePx / 2.0);
            int desiredTop = (int)Math.Round(cursorPx.Y - _windowSizePx / 2.0);

            _windowLeftPx = ClampWindowPosition(desiredLeft, screen.Left, screen.Right, _windowSizePx);
            _windowTopPx = ClampWindowPosition(desiredTop, screen.Top, screen.Bottom, _windowSizePx);

            int centerX = _windowLeftPx + _windowSizePx / 2;
            int centerY = _windowTopPx + _windowSizePx / 2;
            if (Math.Abs(centerX - cursorPx.X) > 1 || Math.Abs(centerY - cursorPx.Y) > 1)
            {
                // Keep the pointer in the hub when the wheel had to be nudged away from a screen edge.
                SetCursorPos(centerX, centerY);
            }
        }
        else
        {
            _windowLeftPx = screen.Left + (monitorWidthPx - _windowSizePx) / 2;
            _windowTopPx = screen.Top + (monitorHeightPx - _windowSizePx) / 2;
        }
    }

    private static int ClampWindowPosition(int desired, int monitorStart, int monitorEnd, int windowSize)
    {
        int min = monitorStart;
        int max = monitorEnd - windowSize;
        if (min >= max)
        {
            return monitorStart + ((monitorEnd - monitorStart) - windowSize) / 2;
        }

        return Math.Clamp(desired, min, max);
    }

    private static double GetMonitorScale(IntPtr monitor)
    {
        if (monitor != IntPtr.Zero)
        {
            try
            {
                if (GetDpiForMonitor(monitor, 0, out uint dpiX, out _) == 0 && dpiX > 0)
                {
                    return dpiX / 96.0;
                }
            }
            catch
            {
                // Fall back to 96 DPI below.
            }
        }

        return 1.0;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        ApplyNativeBounds();
    }

    private void ApplyNativeBounds()
    {
        if (_hwnd == IntPtr.Zero)
        {
            return;
        }

        long exStyle = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
        long updated = (exStyle | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
        if (updated != exStyle)
        {
            SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(updated));
        }

        SetWindowPos(_hwnd, HWND_TOPMOST, _windowLeftPx, _windowTopPx, _windowSizePx, _windowSizePx, SWP_NOACTIVATE);
    }

    private void AfterShown()
    {
        if (_closing || !IsVisible)
        {
            return;
        }

        Activate();
        ForceForeground(_hwnd);
        Root.Focus();
        Keyboard.Focus(Root);

        UpdateSelectionForCurrentCursor();
        _ready = true;
        BeginEntranceAnimation();
    }

    private void BeginEntranceAnimation()
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        double from = _settings.Position == MenuPosition.Cursor ? 0.9 : 0.86;
        var scale = new ScaleTransform(from, from);
        Wheel.RenderTransformOrigin = new Point(0.5, 0.5);
        Wheel.RenderTransform = scale;

        var opacityAnimation = new DoubleAnimation(0, _settings.Opacity, TimeSpan.FromMilliseconds(120))
        {
            EasingFunction = ease
        };
        var scaleAnimation = new DoubleAnimation(from, 1.0, TimeSpan.FromMilliseconds(170))
        {
            EasingFunction = ease
        };

        Wheel.BeginAnimation(OpacityProperty, opacityAnimation);
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, scaleAnimation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, scaleAnimation);
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_ready)
        {
            return;
        }

        UpdateSelection(e.GetPosition(Root));
    }

    private void UpdateSelectionForCurrentCursor()
    {
        GetCursorPos(out POINT cursorPx);
        var point = new Point(
            (cursorPx.X - _windowLeftPx) / _dpiScale,
            (cursorPx.Y - _windowTopPx) / _dpiScale);
        UpdateSelection(point);
    }

    private void UpdateSelection(Point pointer)
    {
        double dx = pointer.X - _wheelCenter;
        double dy = pointer.Y - _wheelCenter;
        double deadZone = 100.0 * _effectiveScale;

        Direction? direction;
        if (dx * dx + dy * dy < deadZone * deadZone)
        {
            direction = null;
        }
        else if (Math.Abs(dx) >= Math.Abs(dy))
        {
            direction = dx > 0 ? Direction.Right : Direction.Left;
        }
        else
        {
            direction = dy > 0 ? Direction.Down : Direction.Up;
        }

        if (_selected == direction)
        {
            return;
        }

        _selected = direction;
        Wheel.SelectedDirection = direction;
        Root.Cursor = direction.HasValue ? Cursors.Hand : Cursors.Arrow;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_ready || _closing)
        {
            return;
        }

        UpdateSelection(e.GetPosition(Root));
        e.Handled = true;

        if (_selected is Direction direction)
        {
            ActionId action = Wheel.GetAction(direction).Id;
            Dismiss();
            ActionChosen?.Invoke(action);
        }
        else
        {
            Dismiss();
        }
    }

    private void Window_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_closing)
        {
            return;
        }

        e.Handled = true;
        Dismiss();
    }

    private void Window_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Middle && !_closing)
        {
            e.Handled = true;
            Dismiss();
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && !_closing)
        {
            e.Handled = true;
            Dismiss();
        }
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            if (_ready && IsVisible && !_closing && !IsActive)
            {
                Dismiss();
            }
        }));
    }

    private static void ForceForeground(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        IntPtr foreground = GetForegroundWindow();
        uint foregroundThread = GetWindowThreadProcessId(foreground, out _);
        uint currentThread = GetCurrentThreadId();
        bool attached = false;

        try
        {
            if (foregroundThread != 0 && foregroundThread != currentThread)
            {
                attached = AttachThreadInput(currentThread, foregroundThread, true);
            }

            BringWindowToTop(hwnd);
            SetForegroundWindow(hwnd);
            SetFocus(hwnd);
        }
        finally
        {
            if (attached)
            {
                AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public Rect32 Monitor;
        public Rect32 Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetCursorPos(int x, int y);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromPoint(POINT point, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDesktopWindow();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr monitor, int dpiType, out uint dpiX, out uint dpiY);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr newValue);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool attach);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool BringWindowToTop(IntPtr hwnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern IntPtr SetFocus(IntPtr hwnd);
}
