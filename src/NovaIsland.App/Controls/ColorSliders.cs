using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using NovaIsland.Core.Theming;

namespace NovaIsland.App.Controls;

/// <summary>A small colour picker: hue, saturation and lightness, bound to a "#RRGGBB" string.</summary>
public sealed class ColorSliders : StackPanel
{
    public static readonly DependencyProperty HexProperty = DependencyProperty.Register(
        nameof(Hex), typeof(string), typeof(ColorSliders),
        new FrameworkPropertyMetadata("#000000", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
            (d, _) => ((ColorSliders)d).FromHex()));

    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(ColorSliders),
        new PropertyMetadata("", (d, e) => ((ColorSliders)d)._title.Text = (string)e.NewValue));

    private readonly TextBlock _title = new();
    private readonly Border _sample = new() { Width = 16, Height = 16, CornerRadius = new CornerRadius(8) };
    private readonly Slider _hue = Create(360, "Rona");
    private readonly Slider _saturation = Create(1, "Saturasi");
    private readonly Slider _lightness = Create(1, "Kecerahan");
    private bool _syncing;

    public ColorSliders()
    {
        var header = new DockPanel { LastChildFill = false, Margin = new Thickness(0, 0, 0, 4) };
        header.Children.Add(_title);
        DockPanel.SetDock(_sample, Dock.Right);
        header.Children.Add(_sample);
        _title.SetResourceReference(StyleProperty, "Text.Label");
        Children.Add(header);

        foreach (var slider in new[] { _hue, _saturation, _lightness })
        {
            slider.ValueChanged += (_, _) => FromSliders();
            Children.Add(slider);
        }

        _hue.Background = Spectrum(Enumerable.Range(0, 7).Select(i => Rgb.FromHsl(i * 60, 0.85, 0.6)));
        FromHex();
    }

    public string Hex
    {
        get => (string)GetValue(HexProperty);
        set => SetValue(HexProperty, value);
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    private static Slider Create(double maximum, string name)
    {
        var slider = new Slider
        {
            Maximum = maximum,
            SmallChange = maximum / 36,
            LargeChange = maximum / 8,
            Margin = new Thickness(0, 3, 0, 3),
        };
        slider.SetResourceReference(StyleProperty, "Slider.Spectrum");
        AutomationProperties.SetName(slider, name);
        return slider;
    }

    private static LinearGradientBrush Spectrum(IEnumerable<Rgb> colours)
    {
        var list = colours.ToList();
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (var i = 0; i < list.Count; i++)
        {
            brush.GradientStops.Add(new GradientStop(
                Color.FromRgb(list[i].R, list[i].G, list[i].B), (double)i / (list.Count - 1)));
        }

        return brush;
    }

    private void FromHex()
    {
        if (_syncing)
        {
            return;
        }

        _syncing = true;
        var (hue, saturation, lightness) = Rgb.Parse(Hex, default).ToHsl();
        _hue.Value = hue;
        _saturation.Value = saturation;
        _lightness.Value = lightness;
        _syncing = false;
        Paint();
    }

    private void FromSliders()
    {
        if (_syncing)
        {
            return;
        }

        _syncing = true;
        Hex = Rgb.FromHsl(_hue.Value, _saturation.Value, _lightness.Value).Hex;
        _syncing = false;
        Paint();
    }

    private void Paint()
    {
        var colour = Rgb.FromHsl(_hue.Value, _saturation.Value, _lightness.Value);
        _sample.Background = new SolidColorBrush(Color.FromRgb(colour.R, colour.G, colour.B));
        _saturation.Background = Spectrum(
            [Rgb.FromHsl(_hue.Value, 0, _lightness.Value), Rgb.FromHsl(_hue.Value, 1, _lightness.Value)]);
        _lightness.Background = Spectrum(
        [
            Rgb.FromHsl(_hue.Value, _saturation.Value, 0), Rgb.FromHsl(_hue.Value, _saturation.Value, 0.5),
            Rgb.FromHsl(_hue.Value, _saturation.Value, 1),
        ]);
    }
}
