using System.Windows.Media.Animation;

namespace NovaIsland.App.Animations;

/// <summary>How the island is allowed to move, resolved from the user's and Windows' preferences.</summary>
public readonly record struct MotionProfile(bool Reduced, double Speed, double Bounce)
{
    public static readonly MotionProfile Still = new(true, 1, 0);

    public TimeSpan Time(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds / (Speed <= 0 ? 1 : Speed));

    public static IEasingFunction Out() => new CubicEase { EasingMode = EasingMode.EaseOut };
}
