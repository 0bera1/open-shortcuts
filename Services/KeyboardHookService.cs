using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace OpenShortcut.Services;

/// <summary>
/// Installs a low-level keyboard hook on its own message-loop thread and raises
/// <see cref="DoubleShiftPressed"/> when Shift is tapped twice in quick succession.
/// </summary>
public sealed class KeyboardHookService : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_KEYUP = 0x0101;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_SYSKEYUP = 0x0105;
    private const uint WM_QUIT = 0x0012;

    private const int VK_SHIFT = 0x10;
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12;
    private const int VK_LWIN = 0x5B;
    private const int VK_RWIN = 0x5C;
    private const int VK_LSHIFT = 0xA0;
    private const int VK_RSHIFT = 0xA1;

    private readonly ManualResetEventSlim _ready = new(false);
    private LowLevelKeyboardProc? _hookProc;
    private Thread? _thread;
    private uint _threadId;
    private IntPtr _hookId = IntPtr.Zero;
    private volatile bool _hookInstalled;
    private int _thresholdMs = 420;

    private bool _leftDown;
    private bool _rightDown;
    private bool _swallowUntilRelease;
    private long _lastShiftUpTick;

    public event Action? DoubleShiftPressed;

    public int ThresholdMs
    {
        get => Volatile.Read(ref _thresholdMs);
        set => Volatile.Write(ref _thresholdMs, Math.Clamp(value, 150, 2000));
    }

    public bool IsHookInstalled => _hookInstalled;

    public int LastErrorCode { get; private set; }

    public bool Start()
    {
        if (_thread is not null)
        {
            return _hookInstalled;
        }

        _ready.Reset();
        _thread = new Thread(HookThread)
        {
            IsBackground = true,
            Name = "OpenShortcut.KeyboardHook"
        };
        _thread.Start();

        _ready.Wait(TimeSpan.FromSeconds(3));
        return _hookInstalled;
    }

    public void Stop()
    {
        Thread? thread = _thread;
        if (thread is null)
        {
            return;
        }

        if (_threadId != 0)
        {
            PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        }

        if (!thread.Join(1500))
        {
            // The thread is a background thread, so it will not keep the process alive.
        }

        _thread = null;
        _threadId = 0;
        _hookInstalled = false;
        _hookId = IntPtr.Zero;
    }

    public void Dispose()
    {
        Stop();
        _ready.Dispose();
    }

    private void HookThread()
    {
        _threadId = GetCurrentThreadId();
        _hookProc = HookCallback;
        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, GetModuleHandle(null), 0);

        if (_hookId == IntPtr.Zero)
        {
            LastErrorCode = Marshal.GetLastWin32Error();
            _hookInstalled = false;
            _ready.Set();
            return;
        }

        _hookInstalled = true;
        _ready.Set();

        while (GetMessage(out MSG msg, IntPtr.Zero, 0, 0) > 0)
        {
            TranslateMessage(ref msg);
            DispatchMessage(ref msg);
        }

        if (_hookId != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hookId);
            _hookId = IntPtr.Zero;
        }

        _hookInstalled = false;
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int message = wParam.ToInt32();
            int vkCode = Marshal.ReadInt32(lParam);
            bool isDown = message == WM_KEYDOWN || message == WM_SYSKEYDOWN;
            bool isUp = message == WM_KEYUP || message == WM_SYSKEYUP;

            if (isDown || isUp)
            {
                if (vkCode == VK_SHIFT || vkCode == VK_LSHIFT || vkCode == VK_RSHIFT)
                {
                    int scanCode = Marshal.ReadInt32(lParam, 4) & 0xFF;
                    bool isRight = vkCode == VK_RSHIFT || (vkCode == VK_SHIFT && scanCode == 0x36);

                    if (isDown)
                    {
                        HandleShiftDown(isRight);
                    }
                    else
                    {
                        HandleShiftUp(isRight);
                    }
                }
                else if (isDown)
                {
                    // Any other key between the two Shift taps cancels the sequence.
                    _lastShiftUpTick = 0;
                    _swallowUntilRelease = false;
                }
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    private void HandleShiftDown(bool isRight)
    {
        if (isRight)
        {
            if (_rightDown)
            {
                return; // Auto-repeat while held.
            }

            _rightDown = true;
        }
        else
        {
            if (_leftDown)
            {
                return; // Auto-repeat while held.
            }

            _leftDown = true;
        }

        if (IsOtherModifierDown())
        {
            _lastShiftUpTick = 0;
            _swallowUntilRelease = false;
            return;
        }

        long now = Environment.TickCount64;
        if (_lastShiftUpTick != 0 && now - _lastShiftUpTick <= ThresholdMs)
        {
            _lastShiftUpTick = 0;
            _swallowUntilRelease = true;
            DoubleShiftPressed?.Invoke();
        }
        else
        {
            _lastShiftUpTick = 0;
            _swallowUntilRelease = false;
        }
    }

    private void HandleShiftUp(bool isRight)
    {
        if (isRight)
        {
            _rightDown = false;
        }
        else
        {
            _leftDown = false;
        }

        if (_leftDown || _rightDown)
        {
            return;
        }

        if (_swallowUntilRelease)
        {
            _swallowUntilRelease = false;
            _lastShiftUpTick = 0;
        }
        else
        {
            _lastShiftUpTick = Environment.TickCount64;
        }
    }

    private static bool IsOtherModifierDown()
    {
        return IsKeyDown(VK_CONTROL) || IsKeyDown(VK_MENU) || IsKeyDown(VK_LWIN) || IsKeyDown(VK_RWIN);
    }

    private static bool IsKeyDown(int virtualKey)
    {
        return (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public UIntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
        public uint lPrivate;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TranslateMessage(ref MSG lpMsg);

    [DllImport("user32.dll")]
    private static extern IntPtr DispatchMessage(ref MSG lpMsg);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);
}
