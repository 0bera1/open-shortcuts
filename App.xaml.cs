using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using OpenShortcut.Models;
using OpenShortcut.Services;
using OpenShortcut.Views;

namespace OpenShortcut;

public partial class App : Application
{
    private const string MutexName = @"Local\OpenShortcut.Instance";
    private const string ShowSettingsEventName = @"Local\OpenShortcut.ShowSettings";

    private Mutex? _mutex;
    private EventWaitHandle? _showSettingsEvent;
    private RegisteredWaitHandle? _showSettingsWait;
    private SettingsService? _settingsService;
    private KeyboardHookService? _keyboardHook;
    private TrayIconService? _trayIcon;
    private OverlayWindow? _overlay;
    private SettingsWindow? _settingsWindow;
    private bool _ownsMutex;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool background = false;
        foreach (string argument in e.Args)
        {
            if (string.Equals(argument, "--background", StringComparison.OrdinalIgnoreCase))
            {
                background = true;
            }
        }

        // If another copy is already running, ask it to show its settings window and leave.
        _showSettingsEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowSettingsEventName);
        _mutex = new Mutex(initiallyOwned: true, MutexName, out bool createdNew);
        _ownsMutex = createdNew;
        if (!createdNew)
        {
            _showSettingsEvent.Set();
            Shutdown(0);
            return;
        }

        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _showSettingsWait = ThreadPool.RegisterWaitForSingleObject(
            _showSettingsEvent,
            (_, _) =>
            {
                if (_exiting)
                {
                    return;
                }

                try
                {
                    Dispatcher.BeginInvoke(new Action(ShowSettings));
                }
                catch
                {
                    // The dispatcher may already be shutting down.
                }
            },
            null,
            Timeout.Infinite,
            executeOnlyOnce: false);

        var settingsService = new SettingsService();
        settingsService.Load();
        _settingsService = settingsService;
        settingsService.Changed += OnSettingsChanged;

        bool firstRun = settingsService.IsFirstRun;
        AppSettings snapshot = settingsService.GetSnapshot();

        StartupService.Sync(snapshot.StartWithWindows, out string? startupError);

        if (firstRun)
        {
            settingsService.TrySave(out _);
        }

        var keyboardHook = new KeyboardHookService { ThresholdMs = snapshot.DoubleShiftMs };
        keyboardHook.DoubleShiftPressed += OnDoubleShift;
        bool hookStarted = keyboardHook.Start();
        _keyboardHook = keyboardHook;

        _trayIcon = new TrayIconService(ShowSettings, ExitApplication);

        if (!string.IsNullOrEmpty(startupError))
        {
            _trayIcon.ShowError("Başlangıç ayarı uygulanamadı", startupError);
        }

        if (!hookStarted)
        {
            _trayIcon.ShowError(
                "Shift + Shift dinlenemiyor",
                "Klavye kancası başlatılamadı. Uygulamayı yeniden başlatmayı deneyin.");
        }

        if (firstRun || !background)
        {
            ShowSettings();
        }
    }

    private void OnSettingsChanged(AppSettings settings)
    {
        if (_keyboardHook is not null)
        {
            _keyboardHook.ThresholdMs = settings.DoubleShiftMs;
        }

        if (_exiting)
        {
            return;
        }

        if (!StartupService.Sync(settings.StartWithWindows, out string? error) && !string.IsNullOrEmpty(error))
        {
            Dispatcher.BeginInvoke(new Action(() =>
                _trayIcon?.ShowError("Başlangıç ayarı güncellenemedi", error)));
        }
    }

    private void OnDoubleShift()
    {
        if (_exiting)
        {
            return;
        }

        try
        {
            Dispatcher.BeginInvoke(new Action(ToggleWheel));
        }
        catch
        {
            // Ignore events that arrive while shutting down.
        }
    }

    private void ToggleWheel()
    {
        if (_exiting || _settingsService is null)
        {
            return;
        }

        if (_overlay is not null && _overlay.IsShowing)
        {
            _overlay.Dismiss();
            return;
        }

        if (FullscreenDetector.IsForegroundFullscreen())
        {
            return;
        }

        if (_overlay is null)
        {
            _overlay = new OverlayWindow();
            _overlay.ActionChosen += OnActionChosen;
        }

        _overlay.ShowOverlay(_settingsService.GetSnapshot());
    }

    private void OnActionChosen(ActionId action)
    {
        if (!ActionLauncher.TryLaunch(action, out string? error) && !string.IsNullOrEmpty(error))
        {
            _trayIcon?.ShowError("İşlem başlatılamadı", error);
        }
    }

    private void ShowSettings()
    {
        if (_exiting || _settingsService is null)
        {
            return;
        }

        if (_overlay is not null && _overlay.IsShowing)
        {
            _overlay.Dismiss();
        }

        if (_settingsWindow is null)
        {
            _settingsWindow = new SettingsWindow(_settingsService);
            _settingsWindow.Closed += (_, _) => _settingsWindow = null;
            _settingsWindow.Show();
            return;
        }

        if (_settingsWindow.WindowState == WindowState.Minimized)
        {
            _settingsWindow.WindowState = WindowState.Normal;
        }

        _settingsWindow.Show();

        if (_settingsWindow.WindowState == WindowState.Normal)
        {
            _settingsWindow.Topmost = true;
            _settingsWindow.Topmost = false;
        }

        _settingsWindow.Activate();

        IntPtr handle = new WindowInteropHelper(_settingsWindow).Handle;
        if (handle != IntPtr.Zero)
        {
            SetForegroundWindow(handle);
        }
    }

    private void ExitApplication()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        Shutdown(0);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogError(e.Exception);
        _trayIcon?.ShowError("Beklenmeyen bir hata oluştu", e.Exception.Message);
        e.Handled = true;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _exiting = true;
        base.OnExit(e);

        _keyboardHook?.Dispose();
        _keyboardHook = null;

        _trayIcon?.Dispose();
        _trayIcon = null;

        try
        {
            _showSettingsWait?.Unregister(null);
        }
        catch
        {
            // Ignore cleanup failures during shutdown.
        }

        _showSettingsWait = null;
        _showSettingsEvent?.Dispose();
        _showSettingsEvent = null;

        if (_ownsMutex)
        {
            try
            {
                _mutex?.ReleaseMutex();
            }
            catch
            {
                // The mutex may already have been released.
            }
        }

        _mutex?.Dispose();
        _mutex = null;
        _ownsMutex = false;
    }

    private static void LogError(Exception exception)
    {
        try
        {
            string folder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "OpenShortcut");
            Directory.CreateDirectory(folder);
            string line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {exception}{Environment.NewLine}{Environment.NewLine}";
            File.AppendAllText(Path.Combine(folder, "errors.log"), line, Encoding.UTF8);
        }
        catch
        {
            // Logging must never throw.
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);
}
