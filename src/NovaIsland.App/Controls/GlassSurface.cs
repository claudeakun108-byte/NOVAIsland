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
        SetValue(CornersPropertyKey, new CornerRadius(Radius));
        if (_contentHost is not null)
        {
            _contentHost.Clip = new RectangleGeometry(new Rect(RenderSize), Radius, Radius);
        }
    }
}
