namespace OriginalCircuit.Eda.ComponentGenerator.Geometry;

/// <summary>
/// Rounding to a grid that is robust to floating-point noise: a value within 1e-9 of a grid line
/// counts as on it, so 2.4000000000000004 rounds up to 2.4, not 2.6.
/// </summary>
public static class Snap
{
    private const double Epsilon = 1e-9;

    /// <summary>The nearest multiple of <paramref name="grid"/> (halves round away from zero).</summary>
    public static double Nearest(double value, double grid) =>
        grid <= 0 ? value : Clean(Math.Round((value / grid) + (Math.Sign(value) * Epsilon), MidpointRounding.AwayFromZero) * grid);

    /// <summary>The smallest multiple of <paramref name="grid"/> not below <paramref name="value"/>.</summary>
    public static double Up(double value, double grid) =>
        grid <= 0 ? value : Clean(Math.Ceiling((value / grid) - Epsilon) * grid);

    /// <summary>The largest multiple of <paramref name="grid"/> not above <paramref name="value"/>.</summary>
    public static double Down(double value, double grid) =>
        grid <= 0 ? value : Clean(Math.Floor((value / grid) + Epsilon) * grid);

    /// <summary>Removes binary noise below a nanometre (and negative zero).</summary>
    public static double Clean(double value)
    {
        double r = Math.Round(value, 6);
        return r == 0 ? 0 : r;
    }
}
