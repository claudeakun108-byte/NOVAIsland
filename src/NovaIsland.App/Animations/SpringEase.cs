using System.Windows;
using System.Windows.Media.Animation;
using NovaIsland.Core.Island;

namespace NovaIsland.App.Animations;

public sealed class SpringEase : EasingFunctionBase
{
    public static readonly DependencyProperty BounceProperty = DependencyProperty.Register(
        nameof(Bounce), typeof(double), typeof(SpringEase), new PropertyMetadata(0.5));

    // The default mode is EaseOut, which would mirror the curve. EaseIn passes it through unchanged.
    public SpringEase() => EasingMode = EasingMode.EaseIn;

    public double Bounce
    {
        get => (double)GetValue(BounceProperty);
        set => SetValue(BounceProperty, value);
    }

    protected override double EaseInCore(double normalizedTime) => Spring.Evaluate(normalizedTime, Bounce);

    protected override Freezable CreateInstanceCore() => new SpringEase();
}
