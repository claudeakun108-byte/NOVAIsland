using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NovaIsland.App.Controls;

/// <summary>Reusable glass panel. Its look lives in Themes/LiquidGlass.xaml.</summary>
public sealed class GlassSurface : ContentControl
{
    public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(
        nameof(Radius), typeof(double), typeof(GlassSurface),
        new PropertyMetadata(18.0, (d, _) => ((GlassSurface)d).UpdateShape()));

    public static readonly DependencyProperty IsOpaqueProperty = DependencyProperty.Register(
        nameof(IsOpaque), typeof(bool), typeof(GlassSurface), new PropertyMetadata(false));

    public static readonly DependencyProperty HasBackdropProperty = DependencyProperty.Register(
        nameof(HasBackdrop), typeof(bool), typeof(GlassSurface), new PropertyMetadata(false));

    public static readonly DependencyProperty IsAttachedProperty = DependencyProperty.Register(
        nameof(IsAttached), typeof(bool), typeof(GlassSurface),
        new PropertyMetadata(false, (d, _) => ((GlassSurface)d).UpdateShape()));

    private static readonly DependencyPropertyKey CornersPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(Corners), typeof(CornerRadius), typeof(GlassSurface), new PropertyMetadata(new CornerRadius(18)));

    public static readonly DependencyProperty CornersProperty = CornersPropertyKey.DependencyProperty;

    private FrameworkElement? _contentHost;

    static GlassSurface() => DefaultStyleKeyProperty.OverrideMetadata(
        typeof(GlassSurface), new FrameworkPropertyMetadata(typeof(GlassSurface)));

    public double Radius
    {
        get => (double)GetValue(RadiusProperty);
        set => SetValue(RadiusProperty, value);
    }

    /// <summary>Solid fallback for high contrast or when Windows transparency effects are off.</summary>
    public bool IsOpaque
    {
        get => (bool)GetValue(IsOpaqueProperty);
        set => SetValue(IsOpaqueProperty, value);
    }

    /// <summary>A blurred backdrop is drawn behind, so the body tint can be much lighter.</summary>
    public bool HasBackdrop
    {
        get => (bool)GetValue(HasBackdropProperty);
        set => SetValue(HasBackdropProperty, value);
    }

    /// <summary>Touches the top edge of the screen: the top corners are square, like part of the bezel.</summary>
    public bool IsAttached
    {
        get => (bool)GetValue(IsAttachedProperty);
        set => SetValue(IsAttachedProperty, value);
    }

    public CornerRadius Corners => (CornerRadius)GetValue(CornersProperty);

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _contentHost = GetTemplateChild("PART_Content") as FrameworkElement;
        UpdateShape();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        UpdateShape();
    }

    private void UpdateShape()
    {
        var corners = IsAttached ? new CornerRadius(0, 0, Radius, Radius) : new CornerRadius(Radius);
        SetValue(CornersPropertyKey, corners);
        if (_contentHost is not null)
        {
            _contentHost.Clip = RoundedRectangle(new Rect(RenderSize), corners);
        }
    }

    /// <summary>A rectangle with a separate radius per corner.</summary>
    public static Geometry RoundedRectangle(Rect rect, CornerRadius radius)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(rect.Left + radius.TopLeft, rect.Top), true, true);
            context.LineTo(new Point(rect.Right - radius.TopRight, rect.Top), true, false);
            Arc(context, new Point(rect.Right, rect.Top + radius.TopRight), radius.TopRight);
            context.LineTo(new Point(rect.Right, rect.Bottom - radius.BottomRight), true, false);
            Arc(context, new Point(rect.Right - radius.BottomRight, rect.Bottom), radius.BottomRight);
            context.LineTo(new Point(rect.Left + radius.BottomLeft, rect.Bottom), true, false);
            Arc(context, new Point(rect.Left, rect.Bottom - radius.BottomLeft), radius.BottomLeft);
            context.LineTo(new Point(rect.Left, rect.Top + radius.TopLeft), true, false);
            Arc(context, new Point(rect.Left + radius.TopLeft, rect.Top), radius.TopLeft);
        }

        geometry.Freeze();
        return geometry;

        static void Arc(StreamGeometryContext context, Point to, double radius)
        {
            if (radius > 0)
            {
                context.ArcTo(to, new Size(radius, radius), 0, false, SweepDirection.Clockwise, true, false);
            }
        }
    }
}
