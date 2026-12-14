namespace NovaIsland.Core.Island;

/// <summary>Under-damped spring response, normalised to start at 0 and end at exactly 1.</summary>
public static class Spring
{
    private const double Damping = 0.72;
    private const double Frequency = 11;

    public static double Evaluate(double time)
    {
        if (time <= 0)
        {
            return 0;
        }

        if (time >= 1)
        {
            return 1;
        }

        var root = Math.Sqrt(1 - (Damping * Damping));
        var damped = Frequency * root;
        var decay = Math.Exp(-Damping * Frequency * time);
        return 1 - (decay * (Math.Cos(damped * time) + (Damping / root * Math.Sin(damped * time))));
    }
}
