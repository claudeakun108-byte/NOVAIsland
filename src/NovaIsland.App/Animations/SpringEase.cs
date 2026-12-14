using System.Windows;
using System.Windows.Media.Animation;
using NovaIsland.Core.Island;

namespace NovaIsland.App.Animations;

public sealed class SpringEase : EasingFunctionBase
{
    // The default mode is EaseOut, which would mirror the curve. EaseIn passes it through unchanged.
    public SpringEase() => EasingMode = EasingMode.EaseIn;

    protected override double EaseInCore(double normalizedTime) => Spring.Evaluate(normalizedTime);

    protected override Freezable CreateInstanceCore() => new SpringEase();
}
