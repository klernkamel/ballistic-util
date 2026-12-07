namespace SquadOverlay.Core;

public readonly record struct WorldPoint(double X, double Y);

public static class MapMath
{
    public static double Distance(WorldPoint from, WorldPoint to)
    {
        double east = to.X - from.X;
        double north = to.Y - from.Y;
        return Math.Sqrt(east * east + north * north);
    }

    /// <summary>0° — север, далее по часовой. Восток — 90°.</summary>
    public static double BearingDegrees(WorldPoint from, WorldPoint to)
    {
        double east = to.X - from.X;
        double north = to.Y - from.Y;
        double degrees = Math.Atan2(east, north) * 180.0 / Math.PI;
        if (degrees < 0)
            degrees += 360.0;
        return degrees;
    }
}
