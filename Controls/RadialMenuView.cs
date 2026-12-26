using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using OpenShortcut.Models;

namespace OpenShortcut.Controls;

/// <summary>
/// The radial shortcut wheel. It is rendered in a fixed 680 x 680 design space and
/// scaled to whatever size the host gives it.
/// </summary>
public sealed class RadialMenuView : FrameworkElement
{
    public const double DesignSize = 680;
    public const double CenterXY = 340;
    public const double OuterRadius = 242;
    public const double InnerRadius = 126;

    private const double WedgeHalfSpan = 43.8;
    private const double WedgeCornerRadius = 16;
    private const double HaloRadius = 115;
    private const double DiscRadius = 101;
    private const double ChipRadius = 29;

    private static readonly CultureInfo TrCulture = CultureInfo.GetCultureInfo("tr-TR");
    private static readonly FontFamily DisplayFamily = new("Segoe UI Variable Display, Segoe UI");
    private static readonly FontFamily TextFamily = new("Segoe UI Variable Text, Segoe UI");
    private static readonly Typeface DisplaySemiBold = new(DisplayFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface DisplayBold = new(DisplayFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface TextSemiBold = new(TextFamily, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface TextMedium = new(TextFamily, FontStyles.Normal, FontWeights.Medium, FontStretches.Normal);
    private static readonly Typeface TextBold = new(TextFamily, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);

    private static readonly Palette LightPalette = Palette.CreateLight();
    private static readonly Palette DarkPalette = Palette.CreateDark();

    private static readonly IReadOnlyDictionary<Direction, Geometry> WedgeGeometries = BuildWedgeGeometries();

    private readonly Dictionary<Direction, double> _highlight = new()
    {
        [Direction.Up] = 0,
        [Direction.Right] = 0,
        [Direction.Down] = 0,
        [Direction.Left] = 0
    };

    private readonly Dictionary<Direction, double> _target = new()
    {
        [Direction.Up] = 0,
        [Direction.Right] = 0,
        [Direction.Down] = 0,
        [Direction.Left] = 0
    };

    private bool _loaded;
    private bool _isAnimating;
    private long _lastFrameTick;

    public static readonly DependencyProperty SelectedDirectionProperty = DependencyProperty.Register(
        nameof(SelectedDirection),
        typeof(Direction?),
        typeof(RadialMenuView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnSelectedDirectionChanged));

    public static readonly DependencyProperty IsDarkProperty = DependencyProperty.Register(
        nameof(IsDark),
        typeof(bool),
        typeof(RadialMenuView),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowHintsProperty = DependencyProperty.Register(
        nameof(ShowHints),
        typeof(bool),
        typeof(RadialMenuView),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty UpActionProperty = DependencyProperty.Register(
        nameof(UpAction),
        typeof(ShortcutAction),
        typeof(RadialMenuView),
        new FrameworkPropertyMetadata(ActionCatalog.Get(ActionId.TaskManager), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RightActionProperty = DependencyProperty.Register(
        nameof(RightAction),
        typeof(ShortcutAction),
        typeof(RadialMenuView),
        new FrameworkPropertyMetadata(ActionCatalog.Get(ActionId.DefaultBrowser), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DownActionProperty = DependencyProperty.Register(
        nameof(DownAction),
        typeof(ShortcutAction),
        typeof(RadialMenuView),
        new FrameworkPropertyMetadata(ActionCatalog.Get(ActionId.ThisPc), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LeftActionProperty = DependencyProperty.Register(
        nameof(LeftAction),
        typeof(ShortcutAction),
        typeof(RadialMenuView),
        new FrameworkPropertyMetadata(ActionCatalog.Get(ActionId.Terminal), FrameworkPropertyMetadataOptions.AffectsRender));

    public RadialMenuView()
    {
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    public Direction? SelectedDirection
    {
        get => (Direction?)GetValue(SelectedDirectionProperty);
        set => SetValue(SelectedDirectionProperty, value);
    }

    public bool IsDark
    {
        get => (bool)GetValue(IsDarkProperty);
        set => SetValue(IsDarkProperty, value);
    }

    public bool ShowHints
    {
        get => (bool)GetValue(ShowHintsProperty);
        set => SetValue(ShowHintsProperty, value);
    }

    public ShortcutAction UpAction
    {
        get => (ShortcutAction)GetValue(UpActionProperty);
        set => SetValue(UpActionProperty, value);
    }

    public ShortcutAction RightAction
    {
        get => (ShortcutAction)GetValue(RightActionProperty);
        set => SetValue(RightActionProperty, value);
    }

    public ShortcutAction DownAction
    {
        get => (ShortcutAction)GetValue(DownActionProperty);
        set => SetValue(DownActionProperty, value);
    }

    public ShortcutAction LeftAction
    {
        get => (ShortcutAction)GetValue(LeftActionProperty);
        set => SetValue(LeftActionProperty, value);
    }

    public void ApplySettings(AppSettings settings)
    {
        UpAction = ActionCatalog.Get(settings.Up);
        RightAction = ActionCatalog.Get(settings.Right);
        DownAction = ActionCatalog.Get(settings.Down);
        LeftAction = ActionCatalog.Get(settings.Left);
        IsDark = settings.Theme == MenuTheme.Dark;
        ShowHints = settings.ShowHints;
    }

    public ShortcutAction GetAction(Direction direction) => direction switch
    {
        Direction.Up => UpAction,
        Direction.Right => RightAction,
        Direction.Down => DownAction,
        Direction.Left => LeftAction,
        _ => RightAction
    };

    private static void OnSelectedDirectionChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var view = (RadialMenuView)d;
        view.UpdateTargets();
        view.InvalidateVisual();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _loaded = true;
        UpdateTargets();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _loaded = false;
        StopAnimation();
    }

    private void UpdateTargets()
    {
        Direction? selected = SelectedDirection;
        foreach (Direction direction in DirectionInfo.All)
        {
            _target[direction] = selected == direction ? 1.0 : 0.0;
        }

        if (!_loaded)
        {
            foreach (Direction direction in DirectionInfo.All)
            {
                _highlight[direction] = _target[direction];
            }

            return;
        }

        StartAnimationIfNeeded();
    }

    private void StartAnimationIfNeeded()
    {
        if (!_loaded)
        {
            return;
        }

        bool needsAnimation = false;
        foreach (Direction direction in DirectionInfo.All)
        {
            if (Math.Abs(_target[direction] - _highlight[direction]) > 0.002)
            {
                needsAnimation = true;
                break;
            }
        }

        if (needsAnimation && !_isAnimating)
        {
            _isAnimating = true;
            _lastFrameTick = Environment.TickCount64;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void StopAnimation()
    {
        if (_isAnimating)
        {
            _isAnimating = false;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        long now = Environment.TickCount64;
        double dt = Math.Clamp((now - _lastFrameTick) / 1000.0, 0.001, 0.05);
        _lastFrameTick = now;

        double factor = 1.0 - Math.Exp(-dt * 20.0);
        bool any = false;
        foreach (Direction direction in DirectionInfo.All)
        {
            double diff = _target[direction] - _highlight[direction];
            if (Math.Abs(diff) > 0.002)
            {
                _highlight[direction] += diff * factor;
                any = true;
            }
            else
            {
                _highlight[direction] = _target[direction];
            }
        }

        if (!any)
        {
            StopAnimation();
        }

        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);

        double size = Math.Min(ActualWidth, ActualHeight);
        if (size <= 0)
        {
            return;
        }

        double scale = size / DesignSize;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        Palette palette = IsDark ? DarkPalette : LightPalette;

        dc.PushTransform(new ScaleTransform(scale, scale));

        DrawBackdrop(dc, palette);

        foreach (Direction direction in DirectionInfo.All)
        {
            DrawWedge(dc, direction, palette, dpi);
        }

        DrawCenter(dc, palette, dpi);

        if (ShowHints)
        {
            DrawHints(dc, palette, dpi);
        }

        dc.Pop();
    }

    private static void DrawBackdrop(DrawingContext dc, Palette palette)
    {
        var center = new Point(CenterXY, CenterXY);
        dc.DrawEllipse(palette.ShadowBrush, null, center, OuterRadius + 46, OuterRadius + 46);

        double plateRadius = OuterRadius + 16;
        dc.DrawEllipse(palette.PlateFill, palette.PlatePen, center, plateRadius, plateRadius);
    }

    private void DrawWedge(DrawingContext dc, Direction direction, Palette palette, double dpi)
    {
        Geometry geometry = WedgeGeometries[direction];
        double h = _highlight[direction];

        dc.DrawGeometry(palette.WedgeBaseFill, palette.WedgeBasePen, geometry);

        if (h < 0.995)
        {
            DrawWedgeContent(dc, direction, selected: false, palette, dpi);
        }

        if (h <= 0.005)
        {
            return;
        }

        bool pushed = h < 0.995;
        if (pushed)
        {
            dc.PushOpacity(h);
        }

        dc.DrawGeometry(null, palette.WedgeSelectedGlowPen, geometry);
        dc.DrawGeometry(palette.WedgeSelectedFill, palette.WedgeSelectedPen, geometry);
        DrawWedgeContent(dc, direction, selected: true, palette, dpi);

        if (pushed)
        {
            dc.Pop();
        }
    }

    private void DrawWedgeContent(DrawingContext dc, Direction direction, bool selected, Palette palette, double dpi)
    {
        ShortcutAction action = GetAction(direction);
        (Point chip, Point label, double maxLabelWidth) = GetWedgeLayout(direction);

        if (selected)
        {
            dc.DrawEllipse(palette.ChipSelectedGlow, null, chip, ChipRadius + 7, ChipRadius + 7);
            dc.DrawEllipse(palette.ChipSelectedFill, palette.ChipSelectedPen, chip, ChipRadius, ChipRadius);
            DrawIconCentered(dc, action.IconKey, chip, 31, palette.IconSelected);
        }
        else
        {
            dc.DrawEllipse(palette.ChipBaseFill, palette.ChipBasePen, chip, ChipRadius, ChipRadius);
            DrawIconCentered(dc, action.IconKey, chip, 31, palette.IconBase);
        }

        Brush textBrush = selected ? palette.WedgeSelectedText : palette.WedgeBaseText;
        DrawCenteredText(dc, action.WheelLabel, TextSemiBold, 15.2, textBrush, label.X, label.Y, maxLabelWidth, dpi, 10.5, centerVertically: true);
    }

    private void DrawCenter(DrawingContext dc, Palette palette, double dpi)
    {
        var center = new Point(CenterXY, CenterXY);
        Direction? selected = SelectedDirection;

        dc.DrawEllipse(palette.CenterHaloFill, selected.HasValue ? palette.CenterHaloAccentPen : palette.CenterHaloPen, center, HaloRadius, HaloRadius);
        dc.DrawEllipse(palette.CenterDiscFill, selected.HasValue ? palette.CenterDiscAccentPen : palette.CenterDiscPen, center, DiscRadius, DiscRadius);

        if (selected is Direction direction)
        {
            ShortcutAction action = GetAction(direction);
            string[] lines = action.CenterLines;
            int lineCount = Math.Max(1, lines.Length);
            double fontSize = lineCount == 1 ? 26.0 : 23.0;
            double lineHeight = fontSize * 1.24;
            double blockHeight = 30 + 8 + lineCount * lineHeight;
            double top = CenterXY - blockHeight / 2.0;

            DrawIconCentered(dc, action.IconKey, new Point(CenterXY, top + 15), 30, palette.CenterIconAccent);

            double textTop = top + 30 + 8;
            for (int i = 0; i < lineCount; i++)
            {
                DrawCenteredText(
                    dc,
                    lines[i],
                    DisplaySemiBold,
                    fontSize,
                    palette.CenterText,
                    CenterXY,
                    textTop + i * lineHeight + lineHeight / 2.0,
                    176,
                    dpi,
                    14.5,
                    centerVertically: true);
            }
        }
        else
        {
            DrawSpacedCenteredText(dc, "OPEN SHORTCUT", TextBold, 11, palette.BrandAccent, CenterXY, CenterXY - 36, 1.45, dpi);
            DrawCenteredText(dc, "Yön seç", DisplaySemiBold, 26, palette.CenterText, CenterXY, CenterXY - 9, 176, dpi, 17.0, centerVertically: true);
        }
    }

    private static void DrawHints(DrawingContext dc, Palette palette, double dpi)
    {
        // Top trigger pill:  ●  [Shift] + [Shift]
        const double pillHeight = 36;
        double pillY = 20;
        double pillCenterY = pillY + pillHeight / 2.0;

        FormattedText shiftText = MakeText("Shift", TextSemiBold, 12.5, palette.HintKeyText, dpi);
        FormattedText plusText = MakeText("+", TextMedium, 13, palette.HintText, dpi);
        double keyWidth = Math.Ceiling(shiftText.Width) + 22;
        double keyHeight = 23;
        double dot = 7;
        const double padding = 15;
        const double gapDotKey = 10;
        const double gapPlus = 6;

        double totalWidth = padding + dot + gapDotKey + keyWidth + gapPlus + plusText.Width + gapPlus + keyWidth + padding;
        double pillX = CenterXY - totalWidth / 2.0;
        var pillRect = new Rect(pillX, pillY, totalWidth, pillHeight);
        dc.DrawRoundedRectangle(palette.HintPillFill, palette.HintPillPen, pillRect, pillHeight / 2.0, pillHeight / 2.0);

        double x = pillX + padding;
        dc.DrawEllipse(palette.BrandAccent, null, new Point(x + dot / 2.0, pillCenterY), dot / 2.0, dot / 2.0);
        x += dot + gapDotKey;

        DrawKeyCap(dc, palette, new Rect(x, pillCenterY - keyHeight / 2.0, keyWidth, keyHeight), shiftText);
        x += keyWidth + gapPlus;

        dc.DrawText(plusText, new Point(x, pillCenterY - plusText.Height / 2.0));
        x += plusText.Width + gapPlus;

        DrawKeyCap(dc, palette, new Rect(x, pillCenterY - keyHeight / 2.0, keyWidth, keyHeight), shiftText);

        // Bottom usage hint.
        const string hint = "Fareyle yön seç  ·  Sol tık: aç  ·  Sağ tık: kapat";
        FormattedText hintText = MakeText(hint, TextMedium, 12.5, palette.HintText, dpi);
        const double footerHeight = 32;
        const double footerY = 628;
        const double footerCenterY = footerY + footerHeight / 2.0;
        const double pointerSize = 13;
        const double footerPadLeft = 15;
        const double footerPadRight = 17;
        const double pointerGap = 8;

        double footerWidth = footerPadLeft + pointerSize + pointerGap + hintText.Width + footerPadRight;
        double footerX = CenterXY - footerWidth / 2.0;
        dc.DrawRoundedRectangle(palette.HintPillFill, palette.HintPillPen, new Rect(footerX, footerY, footerWidth, footerHeight), footerHeight / 2.0, footerHeight / 2.0);

        DrawIconCentered(dc, "Pointer", new Point(footerX + footerPadLeft + pointerSize / 2.0, footerCenterY - 0.5), pointerSize, palette.BrandAccent);
        dc.DrawText(hintText, new Point(footerX + footerPadLeft + pointerSize + pointerGap, footerCenterY - hintText.Height / 2.0));

        // A small nod to the reference design: mouse diagram with the left button highlighted.
        DrawMouseGlyph(dc, new Point(58, 224), palette);
    }

    private static void DrawKeyCap(DrawingContext dc, Palette palette, Rect rect, FormattedText text)
    {
        dc.DrawRoundedRectangle(palette.HintKeyFill, palette.HintKeyPen, rect, 6.5, 6.5);
        dc.DrawText(text, new Point(rect.X + (rect.Width - text.Width) / 2.0, rect.Y + (rect.Height - text.Height) / 2.0));
    }

    private static void DrawMouseGlyph(DrawingContext dc, Point center, Palette palette)
    {
        const double halfW = 18;
        const double halfH = 28;
        double left = center.X - halfW;
        double right = center.X + halfW;
        double top = center.Y - halfH;
        double bottom = center.Y + halfH;
        double splitY = center.Y - 8;

        // Left button area (highlighted with the brand accent).
        var button = new StreamGeometry();
        using (StreamGeometryContext ctx = button.Open())
        {
            ctx.BeginFigure(new Point(center.X, top + 1), true, true);
            ctx.LineTo(new Point(left + 9, top + 1), true, false);
            ctx.ArcTo(new Point(left + 1, top + 9), new Size(8, 8), 0, false, SweepDirection.Counterclockwise, true, false);
            ctx.LineTo(new Point(left + 1, splitY), true, false);
            ctx.LineTo(new Point(center.X, splitY), true, false);
        }

        button.Freeze();
        dc.DrawGeometry(palette.MouseAccentFill, null, button);

        dc.DrawRoundedRectangle(null, palette.MousePen, new Rect(left, top, halfW * 2, halfH * 2), halfW, halfW);

        var lines = new StreamGeometry();
        using (StreamGeometryContext ctx = lines.Open())
        {
            ctx.BeginFigure(new Point(left, splitY), false, false);
            ctx.LineTo(new Point(right, splitY), true, false);
            ctx.BeginFigure(new Point(center.X, top), false, false);
            ctx.LineTo(new Point(center.X, splitY), true, false);
        }

        lines.Freeze();
        dc.DrawGeometry(null, palette.MousePen, lines);

        // Tiny accent glint above the mouse.
        dc.DrawEllipse(palette.BrandAccent, null, new Point(center.X, top - 13), 2.2, 2.2);
    }

    private static (Point Chip, Point Label, double MaxLabelWidth) GetWedgeLayout(Direction direction) => direction switch
    {
        Direction.Up => (new Point(CenterXY, CenterXY - 182), new Point(CenterXY, CenterXY - 140), 158),
        Direction.Down => (new Point(CenterXY, CenterXY + 182), new Point(CenterXY, CenterXY + 140), 158),
        Direction.Right => (new Point(CenterXY + 184, CenterXY - 11.5), new Point(CenterXY + 184, CenterXY + 32), 102),
        Direction.Left => (new Point(CenterXY - 184, CenterXY - 11.5), new Point(CenterXY - 184, CenterXY + 32), 102),
        _ => (new Point(CenterXY, CenterXY - 182), new Point(CenterXY, CenterXY - 140), 158)
    };

    private static FormattedText MakeText(string text, Typeface typeface, double fontSize, Brush brush, double dpi) =>
        new(text, TrCulture, FlowDirection.LeftToRight, typeface, fontSize, brush, dpi);

    private static void DrawCenteredText(
        DrawingContext dc,
        string text,
        Typeface typeface,
        double fontSize,
        Brush brush,
        double centerX,
        double y,
        double maxWidth,
        double dpi,
        double minFontSize,
        bool centerVertically)
    {
        FormattedText ft = MakeText(text, typeface, fontSize, brush, dpi);
        if (ft.Width > maxWidth && ft.Width > 0)
        {
            fontSize = Math.Max(minFontSize, fontSize * (maxWidth / ft.Width) * 0.995);
            ft = MakeText(text, typeface, fontSize, brush, dpi);
        }

        double top = centerVertically ? y - ft.Height / 2.0 : y;
        dc.DrawText(ft, new Point(centerX - ft.Width / 2.0, top));
    }

    private static void DrawSpacedCenteredText(
        DrawingContext dc,
        string text,
        Typeface typeface,
        double fontSize,
        Brush brush,
        double centerX,
        double top,
        double spacing,
        double dpi)
    {
        var glyphs = new List<(FormattedText Text, double X)>(text.Length);
        double total = 0;
        foreach (char ch in text)
        {
            FormattedText glyph = MakeText(ch.ToString(), typeface, fontSize, brush, dpi);
            if (ch == ' ')
            {
                total += glyph.Width + spacing * 2.4;
                continue;
            }

            glyphs.Add((glyph, total));
            total += glyph.Width + spacing;
        }

        total -= spacing;
        double startX = centerX - total / 2.0;
        foreach ((FormattedText glyph, double x) in glyphs)
        {
            dc.DrawText(glyph, new Point(startX + x, top));
        }
    }

    private static void DrawIconCentered(DrawingContext dc, string iconKey, Point center, double size, Brush brush)
    {
        Geometry geometry = IconPool.Get(iconKey);
        Rect bounds = geometry.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        double scale = Math.Min(size / bounds.Width, size / bounds.Height);
        double tx = center.X - (bounds.X + bounds.Width / 2.0) * scale;
        double ty = center.Y - (bounds.Y + bounds.Height / 2.0) * scale;
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, tx, ty));
        dc.DrawGeometry(brush, null, geometry);
        dc.Pop();
    }

    private static Point Polar(double radius, double degrees)
    {
        double radians = degrees * Math.PI / 180.0;
        return new Point(CenterXY + radius * Math.Cos(radians), CenterXY + radius * Math.Sin(radians));
    }

    private static IReadOnlyDictionary<Direction, Geometry> BuildWedgeGeometries()
    {
        var result = new Dictionary<Direction, Geometry>();
        foreach (Direction direction in DirectionInfo.All)
        {
            result[direction] = CreateWedgeGeometry(DirectionInfo.AxisAngle(direction));
        }
        return result;
    }

    private static Geometry CreateWedgeGeometry(double axisAngle)
    {
        double a0 = axisAngle - WedgeHalfSpan;
        double a1 = axisAngle + WedgeHalfSpan;
        double cr = WedgeCornerRadius;
        double outerTrim = cr / OuterRadius * 180.0 / Math.PI;
        double innerTrim = cr / InnerRadius * 180.0 / Math.PI;

        Point oArcStart = Polar(OuterRadius, a0 + outerTrim);
        Point oArcEnd = Polar(OuterRadius, a1 - outerTrim);
        Point oCorner1 = Polar(OuterRadius, a1);
        Point oLineEnd = Polar(OuterRadius - cr, a1);

        Point iLineStart = Polar(InnerRadius + cr, a1);
        Point iCorner1 = Polar(InnerRadius, a1);
        Point iArcStart = Polar(InnerRadius, a1 - innerTrim);
        Point iArcEnd = Polar(InnerRadius, a0 + innerTrim);
        Point iCorner0 = Polar(InnerRadius, a0);
        Point iLineEnd = Polar(InnerRadius + cr, a0);

        Point oLineStart = Polar(OuterRadius - cr, a0);
        Point oCorner0 = Polar(OuterRadius, a0);

        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(oArcStart, true, true);
            ctx.ArcTo(oArcEnd, new Size(OuterRadius, OuterRadius), 0, false, SweepDirection.Clockwise, true, false);
            ctx.QuadraticBezierTo(oCorner1, oLineEnd, true, false);
            ctx.LineTo(iLineStart, true, false);
            ctx.QuadraticBezierTo(iCorner1, iArcStart, true, false);
            ctx.ArcTo(iArcEnd, new Size(InnerRadius, InnerRadius), 0, false, SweepDirection.Counterclockwise, true, false);
            ctx.QuadraticBezierTo(iCorner0, iLineEnd, true, false);
            ctx.LineTo(oLineStart, true, false);
            ctx.QuadraticBezierTo(oCorner0, oArcStart, true, false);
        }

        geometry.Freeze();
        return geometry;
    }

    private sealed class Palette
    {
        public required Brush WedgeBaseFill { get; init; }
        public required Pen WedgeBasePen { get; init; }
        public required Brush WedgeSelectedFill { get; init; }
        public required Pen WedgeSelectedPen { get; init; }
        public required Pen WedgeSelectedGlowPen { get; init; }
        public required Brush ChipBaseFill { get; init; }
        public required Pen ChipBasePen { get; init; }
        public required Brush ChipSelectedFill { get; init; }
        public required Pen ChipSelectedPen { get; init; }
        public required Brush ChipSelectedGlow { get; init; }
        public required Brush WedgeBaseText { get; init; }
        public required Brush WedgeSelectedText { get; init; }
        public required Brush IconBase { get; init; }
        public required Brush IconSelected { get; init; }
        public required Brush CenterHaloFill { get; init; }
        public required Pen CenterHaloPen { get; init; }
        public required Pen CenterHaloAccentPen { get; init; }
        public required Brush CenterDiscFill { get; init; }
        public required Pen CenterDiscPen { get; init; }
        public required Pen CenterDiscAccentPen { get; init; }
        public required Brush CenterText { get; init; }
        public required Brush CenterIconAccent { get; init; }
        public required Brush BrandAccent { get; init; }
        public required Brush HintPillFill { get; init; }
        public required Pen HintPillPen { get; init; }
        public required Brush HintKeyFill { get; init; }
        public required Pen HintKeyPen { get; init; }
        public required Brush HintKeyText { get; init; }
        public required Brush HintText { get; init; }
        public required Brush PlateFill { get; init; }
        public required Pen PlatePen { get; init; }
        public required Brush ShadowBrush { get; init; }
        public required Brush MousePenBrush { get; init; }
        public required Pen MousePen { get; init; }
        public required Brush MouseAccentFill { get; init; }

        public static Palette CreateLight() => new()
        {
            WedgeBaseFill = Gradient(0xF7, (340, 95), (340, 600), (0xD9, 0xDC, 0xE2), (0xB5, 0xBA, 0xC3)),
            WedgeBasePen = PenOf(Solid(0xA6FFFFFF), 1.5),
            WedgeSelectedFill = Gradient(0xFF, (340, 95), (340, 600), (0xFF, 0xFF, 0xFF), (0xEF, 0xF1, 0xF4)),
            WedgeSelectedPen = PenOf(Solid(0xFFFF7A45), 2.4),
            WedgeSelectedGlowPen = PenOf(Solid(0x52FF7A45), 10),
            ChipBaseFill = Solid(0x2217191F),
            ChipBasePen = PenOf(Solid(0x1F17191F), 1.2),
            ChipSelectedFill = GradientAbs(0xFF, (120, 130), (560, 560), (0xFF, 0x98, 0x53), (0xFF, 0x69, 0x3B)),
            ChipSelectedPen = PenOf(Solid(0x4DFFFFFF), 1.2),
            ChipSelectedGlow = Solid(0x3DFF7A45),
            WedgeBaseText = Solid(0xFF232730),
            WedgeSelectedText = Solid(0xFF15171C),
            IconBase = Solid(0xFF232730),
            IconSelected = Solid(0xFFFFFFFF),
            CenterHaloFill = GradientAbs(0xFA, (250, 225), (430, 455), (0xF3, 0xF4, 0xF6), (0xCF, 0xD3, 0xDA)),
            CenterHaloPen = PenOf(Solid(0xD9FFFFFF), 1.6),
            CenterHaloAccentPen = PenOf(Solid(0xCCFF7A45), 2.2),
            CenterDiscFill = GradientAbs(0xFF, (430, 420), (550, 620), (0xFF, 0xFF, 0xFF), (0xEE, 0xF0, 0xF3)),
            CenterDiscPen = PenOf(Solid(0xFFFFFFFF), 2.0),
            CenterDiscAccentPen = PenOf(Solid(0xFFFF7A45), 2.4),
            CenterText = Solid(0xFF15171C),
            CenterIconAccent = Solid(0xFFF26A3A),
            BrandAccent = Solid(0xFFF26A3A),
            HintPillFill = Solid(0xED191C23),
            HintPillPen = PenOf(Solid(0x24FFFFFF), 1.0),
            HintKeyFill = Solid(0x28FFFFFF),
            HintKeyPen = PenOf(Solid(0x4DFFFFFF), 1.0),
            HintKeyText = Solid(0xFFF7F8FA),
            HintText = Solid(0xE6F5F6F8),
            PlateFill = Solid(0x30FFFFFF),
            PlatePen = PenOf(Solid(0x66FFFFFF), 1.5),
            ShadowBrush = Shadow(0x66, 0x30, 0x10),
            MousePenBrush = Solid(0xE620242E),
            MousePen = PenOf(Solid(0xE620242E), 2.2),
            MouseAccentFill = Solid(0xFFFF7A45)
        };

        public static Palette CreateDark() => new()
        {
            WedgeBaseFill = Gradient(0xF7, (340, 95), (340, 600), (0x32, 0x38, 0x46), (0x1F, 0x24, 0x2D)),
            WedgeBasePen = PenOf(Solid(0xFF3D4657), 1.5),
            WedgeSelectedFill = Gradient(0xFF, (340, 95), (340, 600), (0x4A, 0x54, 0x69), (0x33, 0x3A, 0x4B)),
            WedgeSelectedPen = PenOf(Solid(0xFFFF874D), 2.4),
            WedgeSelectedGlowPen = PenOf(Solid(0x55FF874D), 10),
            ChipBaseFill = Solid(0x1FFFFFFF),
            ChipBasePen = PenOf(Solid(0x24FFFFFF), 1.2),
            ChipSelectedFill = GradientAbs(0xFF, (120, 130), (560, 560), (0xFF, 0xA2, 0x58), (0xFF, 0x70, 0x3F)),
            ChipSelectedPen = PenOf(Solid(0x4DFFFFFF), 1.2),
            ChipSelectedGlow = Solid(0x40FF874D),
            WedgeBaseText = Solid(0xFFF1F3F6),
            WedgeSelectedText = Solid(0xFFFFFFFF),
            IconBase = Solid(0xFFF1F3F6),
            IconSelected = Solid(0xFFFFFFFF),
            CenterHaloFill = GradientAbs(0xFA, (250, 225), (430, 455), (0x26, 0x2B, 0x36), (0x16, 0x1A, 0x22)),
            CenterHaloPen = PenOf(Solid(0xFF3C4454), 1.6),
            CenterHaloAccentPen = PenOf(Solid(0xE6FF874D), 2.2),
            CenterDiscFill = GradientAbs(0xFF, (430, 420), (550, 620), (0x1A, 0x1E, 0x27), (0x0D, 0x10, 0x15)),
            CenterDiscPen = PenOf(Solid(0xFF3A4252), 2.0),
            CenterDiscAccentPen = PenOf(Solid(0xFFFF874D), 2.4),
            CenterText = Solid(0xFFF6F7F9),
            CenterIconAccent = Solid(0xFFFF995B),
            BrandAccent = Solid(0xFFFF995B),
            HintPillFill = Solid(0xED12151C),
            HintPillPen = PenOf(Solid(0x24FFFFFF), 1.0),
            HintKeyFill = Solid(0x24FFFFFF),
            HintKeyPen = PenOf(Solid(0x4DFFFFFF), 1.0),
            HintKeyText = Solid(0xFFF7F8FA),
            HintText = Solid(0xE6F2F4F7),
            PlateFill = Solid(0x660D1016),
            PlatePen = PenOf(Solid(0x26FFFFFF), 1.5),
            ShadowBrush = Shadow(0x8C, 0x00, 0x00),
            MousePenBrush = Solid(0xE6E8EBF0),
            MousePen = PenOf(Solid(0xE6E8EBF0), 2.2),
            MouseAccentFill = Solid(0xFFFF8A4C)
        };

        private static Color ColorOf(byte a, byte r, byte g, byte b) => System.Windows.Media.Color.FromArgb(a, r, g, b);

        private static SolidColorBrush Solid(uint argb)
        {
            var brush = new SolidColorBrush(System.Windows.Media.Color.FromArgb(
                (byte)(argb >> 24),
                (byte)(argb >> 16),
                (byte)(argb >> 8),
                (byte)argb));
            brush.Freeze();
            return brush;
        }

        private static Pen PenOf(Brush brush, double thickness)
        {
            var pen = new Pen(brush, thickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            pen.Freeze();
            return pen;
        }

        private static LinearGradientBrush Gradient(byte alpha, (double X, double Y) start, (double X, double Y) end, (byte R, byte G, byte B) from, (byte R, byte G, byte B) to)
        {
            return GradientAbs(alpha, start, end, from, to);
        }

        private static LinearGradientBrush GradientAbs(byte alpha, (double X, double Y) start, (double X, double Y) end, (byte R, byte G, byte B) from, (byte R, byte G, byte B) to)
        {
            var brush = new LinearGradientBrush
            {
                MappingMode = BrushMappingMode.Absolute,
                StartPoint = new Point(start.X, start.Y),
                EndPoint = new Point(end.X, end.Y),
                GradientStops =
                {
                    new GradientStop(ColorOf(alpha, from.R, from.G, from.B), 0.0),
                    new GradientStop(ColorOf(alpha, to.R, to.G, to.B), 1.0)
                }
            };
            brush.Freeze();
            return brush;
        }

        private static RadialGradientBrush Shadow(byte alpha, byte r, byte g)
        {
            var brush = new RadialGradientBrush
            {
                Center = new Point(0.5, 0.5),
                GradientOrigin = new Point(0.5, 0.5),
                RadiusX = 0.5,
                RadiusY = 0.5,
                GradientStops =
                {
                    new GradientStop(ColorOf(alpha, r, g, 16), 0.0),
                    new GradientStop(ColorOf(alpha, r, g, 16), 0.84),
                    new GradientStop(ColorOf((byte)(alpha / 2), r, g, 16), 0.93),
                    new GradientStop(ColorOf(0, r, g, 16), 1.0)
                }
            };
            brush.Freeze();
            return brush;
        }
    }
}
