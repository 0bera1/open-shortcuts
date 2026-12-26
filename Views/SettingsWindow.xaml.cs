using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using OpenShortcut.Controls;
using OpenShortcut.Models;
using OpenShortcut.Services;

namespace OpenShortcut.Views;

public partial class SettingsWindow : Window
{
    private static readonly Brush ToastSuccessBrush = Freeze(new SolidColorBrush(Color.FromRgb(0x7F, 0xE3, 0xB0)));
    private static readonly Brush ToastErrorBrush = Freeze(new SolidColorBrush(Color.FromRgb(0xFF, 0x9E, 0x9E)));

    private readonly SettingsService _service;
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _toastTimer;
    private AppSettings _working;
    private bool _loading = true;

    public SettingsWindow(SettingsService service)
    {
        _service = service;
        InitializeComponent();

        _working = service.GetSnapshot();

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            SaveNow();
        };

        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.4) };
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            FadeToast(0, 220);
        };

        UpCombo.ItemsSource = ActionCatalog.All;
        RightCombo.ItemsSource = ActionCatalog.All;
        DownCombo.ItemsSource = ActionCatalog.All;
        LeftCombo.ItemsSource = ActionCatalog.All;

        SettingsPathText.Text = service.SettingsPath;
        SettingsPathText.ToolTip = service.SettingsPath;
        ToastText.MaxWidth = 430;
        ToastText.TextTrimming = TextTrimming.CharacterEllipsis;

        RefreshFromWorking();
        ShowPage(0);
        _loading = false;
    }

    private static Brush Freeze(SolidColorBrush brush)
    {
        brush.Freeze();
        return brush;
    }

    // ---------------------------------------------------------------- navigation

    private void NavShortcuts_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        ShowPage(0);
    }

    private void NavAppearance_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        ShowPage(1);
    }

    private void NavGeneral_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        ShowPage(2);
    }

    private void ShowPage(int index)
    {
        ShortcutsPage.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        AppearancePage.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        GeneralPage.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        PreviewPanel.Visibility = index == 2 ? Visibility.Collapsed : Visibility.Visible;

        switch (index)
        {
            case 0:
                PageTitle.Text = "Kısayollar";
                PageSubtitle.Text = "Tekerlekteki dört yönü istediğiniz işleme atayın. Değişiklikler otomatik kaydedilir.";
                break;
            case 1:
                PageTitle.Text = "Görünüm";
                PageSubtitle.Text = "Tekerleğin temasını, konumunu, boyutunu ve saydamlığını ayarlayın.";
                break;
            default:
                PageTitle.Text = "Genel";
                PageSubtitle.Text = "Başlangıç davranışı, tam ekran koruması ve uygulama tercihleri.";
                break;
        }

        PreviewWheel.SelectedDirection = null;
    }

    // ---------------------------------------------------------------- state sync

    private void RefreshFromWorking()
    {
        _loading = true;
        try
        {
            UpCombo.SelectedItem = ActionCatalog.Get(_working.Up);
            RightCombo.SelectedItem = ActionCatalog.Get(_working.Right);
            DownCombo.SelectedItem = ActionCatalog.Get(_working.Down);
            LeftCombo.SelectedItem = ActionCatalog.Get(_working.Left);

            ThemeLightRadio.IsChecked = _working.Theme == MenuTheme.Light;
            ThemeDarkRadio.IsChecked = _working.Theme == MenuTheme.Dark;

            PositionCursorRadio.IsChecked = _working.Position == MenuPosition.Cursor;
            PositionCenterRadio.IsChecked = _working.Position == MenuPosition.ScreenCenter;

            SizeSlider.Value = _working.Scale;
            OpacitySlider.Value = _working.Opacity;
            HintsToggle.IsChecked = _working.ShowHints;

            StartupToggle.IsChecked = _working.StartWithWindows;
            DoubleShiftSlider.Value = _working.DoubleShiftMs;

            UpdateValueLabels();
            RefreshPreview();
        }
        finally
        {
            _loading = false;
        }
    }

    private void Commit(bool immediate = false)
    {
        if (_loading)
        {
            return;
        }

        _working = _service.Apply(_working);
        UpdateValueLabels();
        RefreshPreview();

        _saveTimer.Stop();
        if (immediate)
        {
            SaveNow();
        }
        else
        {
            _saveTimer.Start();
        }
    }

    private void UpdateValueLabels()
    {
        SizeValueText.Text = $"%{Math.Round(_working.Scale * 100):0}";
        OpacityValueText.Text = $"%{Math.Round(_working.Opacity * 100):0}";
        DoubleShiftValueText.Text = $"{_working.DoubleShiftMs} ms";
    }

    private void RefreshPreview()
    {
        PreviewWheel.ApplySettings(_working);
        PreviewSurface.Background = (Brush)FindResource(_working.Theme == MenuTheme.Dark ? "PreviewDarkBrush" : "PreviewLightBrush");
    }

    private void SaveNow()
    {
        _saveTimer.Stop();
        if (_service.TrySave(out string? error))
        {
            ShowToast("Değişiklikler kaydedildi", isError: false);
        }
        else
        {
            ShowToast("Ayarlar kaydedilemedi" + (string.IsNullOrWhiteSpace(error) ? string.Empty : ": " + error), isError: true);
        }
    }

    private void ShowToast(string message, bool isError)
    {
        ToastText.Text = message;
        ToastText.ToolTip = isError ? message : null;
        ToastIcon.Icon = isError ? "Info" : "CheckmarkCircle";
        ToastIcon.Fill = isError ? ToastErrorBrush : ToastSuccessBrush;

        FadeToast(1, 130);
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void FadeToast(double targetOpacity, int milliseconds)
    {
        var animation = new DoubleAnimation(targetOpacity, TimeSpan.FromMilliseconds(milliseconds))
        {
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        Toast.BeginAnimation(UIElement.OpacityProperty, animation);
    }

    // ---------------------------------------------------------------- shortcuts page

    private void ActionCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        if (sender is ComboBox { Tag: string tag, SelectedItem: ShortcutAction action } &&
            Enum.TryParse(tag, out Direction direction))
        {
            _working.SetAction(direction, action.Id);
            Commit();
        }
    }

    private void ResetShortcuts_Click(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        _working.ResetShortcuts();

        _loading = true;
        try
        {
            UpCombo.SelectedItem = ActionCatalog.Get(_working.Up);
            RightCombo.SelectedItem = ActionCatalog.Get(_working.Right);
            DownCombo.SelectedItem = ActionCatalog.Get(_working.Down);
            LeftCombo.SelectedItem = ActionCatalog.Get(_working.Left);
        }
        finally
        {
            _loading = false;
        }

        Commit(immediate: true);
    }

    // ---------------------------------------------------------------- appearance page

    private void Theme_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        if (sender is RadioButton { Tag: string tag } && Enum.TryParse(tag, out MenuTheme theme))
        {
            if (_working.Theme == theme)
            {
                return;
            }

            _working.Theme = theme;
            Commit();
        }
    }

    private void Position_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        if (sender is RadioButton { Tag: string tag } && Enum.TryParse(tag, out MenuPosition position))
        {
            if (_working.Position == position)
            {
                return;
            }

            _working.Position = position;
            Commit();
        }
    }

    private void SizeSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading)
        {
            return;
        }

        _working.Scale = Math.Round(SizeSlider.Value, 2);
        Commit();
    }

    private void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading)
        {
            return;
        }

        _working.Opacity = Math.Round(OpacitySlider.Value, 2);
        Commit();
    }

    private void HintsToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        _working.ShowHints = HintsToggle.IsChecked == true;
        Commit();
    }

    // ---------------------------------------------------------------- general page

    private void StartupToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        _working.StartWithWindows = StartupToggle.IsChecked == true;
        Commit();
    }

    private void DoubleShiftSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading)
        {
            return;
        }

        _working.DoubleShiftMs = (int)Math.Round(DoubleShiftSlider.Value);
        Commit();
    }

    private void OpenSettingsFolder_Click(object sender, RoutedEventArgs e)
    {
        string? directory = Path.GetDirectoryName(_service.SettingsPath);
        if (string.IsNullOrEmpty(directory))
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(directory);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"\"{directory}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            ShowToast("Klasör açılamadı: " + ex.Message, isError: true);
        }
    }

    private void ResetAll_Click(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        _working = new AppSettings();
        _working = _service.Apply(_working);
        RefreshFromWorking();
        SaveNow();
    }

    // ---------------------------------------------------------------- live preview

    private void Preview_MouseMove(object sender, MouseEventArgs e)
    {
        double size = PreviewWheel.ActualWidth;
        if (size <= 0)
        {
            return;
        }

        Point point = e.GetPosition(PreviewWheel);
        double dx = point.X - size / 2.0;
        double dy = point.Y - size / 2.0;
        double deadZone = size * 100.0 / RadialMenuView.DesignSize;

        Direction? direction = null;
        if (dx * dx + dy * dy >= deadZone * deadZone)
        {
            if (Math.Abs(dx) >= Math.Abs(dy))
            {
                direction = dx > 0 ? Direction.Right : Direction.Left;
            }
            else
            {
                direction = dy > 0 ? Direction.Down : Direction.Up;
            }
        }

        PreviewWheel.SelectedDirection = direction;
    }

    private void Preview_MouseLeave(object sender, MouseEventArgs e)
    {
        PreviewWheel.SelectedDirection = null;
    }

    // ---------------------------------------------------------------- window chrome

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject source && IsInsideButton(source))
        {
            return;
        }

        try
        {
            DragMove();
        }
        catch (InvalidOperationException)
        {
            // The mouse button was released before the drag started.
        }
    }

    private static bool IsInsideButton(DependencyObject source)
    {
        DependencyObject? current = source;
        while (current is not null)
        {
            if (current is ButtonBase)
            {
                return true;
            }

            current = current is Visual ? VisualTreeHelper.GetParent(current) : LogicalTreeHelper.GetParent(current);
        }

        return false;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void Window_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        _saveTimer.Stop();
        _service.TrySave(out _);
    }
}
