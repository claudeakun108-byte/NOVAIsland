namespace NovaIsland.Core.Island;

/// <summary>Under-damped spring response, normalised to start at 0 and end at exactly 1.</summary>
public static class Spring
{
    private const double Frequency = 11;

    /// <param name="time">0-1.</param>
    /// <param name="bounce">0 has almost no overshoot, 1 is lively.</param>
    public static double Evaluate(double time, double bounce = 0.5)
    {
        if (time <= 0)
        {
            return 0;
        }

        if (time >= 1)
        {
            return 1;
        }

        var damping = 0.92 - (0.30 * Math.Clamp(bounce, 0, 1));
        var root = Math.Sqrt(1 - (damping * damping));
        var damped = Frequency * root;
        var decay = Math.Exp(-damping * Frequency * time);
        return 1 - (decay * (Math.Cos(damped * time) + (damping / root * Math.Sin(damped * time))));
    }
}
