namespace SquadOverlay.Core;

public static class Trajectory
{
    public const double MilsPerRadian = 6400.0 / (2.0 * Math.PI);

    public static double ToUnit(double radians, string? unit) =>
        string.Equals(unit, "degrees", StringComparison.OrdinalIgnoreCase)
            ? radians * 180.0 / Math.PI
            : radians * MilsPerRadian;

    public static bool TrySolve(
        double distance,
        double heightDelta,
        double muzzleVelocity,
        double gravity,
        bool highArc,
        out double radians,
        out double timeOfFlight)
    {
        radians = 0;
        timeOfFlight = 0;
        if (distance <= 0 || muzzleVelocity <= 0 || gravity <= 0)
            return false;

        double coefficient = gravity * distance * distance / (2 * muzzleVelocity * muzzleVelocity);
        double discriminant = distance * distance - 4 * coefficient * (coefficient + heightDelta);
        if (discriminant < 0)
        {
            if (discriminant > -1e-4)
                discriminant = 0;
            else
                return false;
        }

        double root = Math.Sqrt(discriminant);
        double tangent = highArc
            ? (distance + root) / (2 * coefficient)
            : (distance - root) / (2 * coefficient);
        if (highArc && tangent <= 0)
            return false;
        if (double.IsNaN(tangent) || double.IsInfinity(tangent))
            return false;

        radians = Math.Atan(tangent);
        double cosine = Math.Cos(radians);
        if (cosine < 1e-4)
            return false;

        timeOfFlight = distance / (muzzleVelocity * cosine);
        return true;
    }
}
