using System;
using System.Windows;
using System.Windows.Media;

namespace OpenShortcut.Controls;

/// <summary>
/// Draws one of the bundled Fluent vector icons with a solid fill.
/// </summary>
public sealed class IconView : FrameworkElement
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon),
        typeof(string),
        typeof(IconView),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty = DependencyProperty.Register(
        nameof(Fill),
        typeof(Brush),
        typeof(IconView),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public string? Icon
    {
        get => (string?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public Brush? Fill
    {
        get => (Brush?)GetValue(FillProperty);
        set => SetValue(FillProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        if (Icon is null || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        Geometry geometry = IconPool.Get(Icon);
        Rect bounds = geometry.Bounds;
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        double available = Math.Min(ActualWidth, ActualHeight) * 0.94;
        double scale = Math.Min(available / bounds.Width, available / bounds.Height);
        double x = (ActualWidth - bounds.Width * scale) / 2.0 - bounds.X * scale;
        double y = (ActualHeight - bounds.Height * scale) / 2.0 - bounds.Y * scale;

        drawingContext.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
        drawingContext.DrawGeometry(Fill ?? Brushes.Black, null, geometry);
        drawingContext.Pop();
    }
}
