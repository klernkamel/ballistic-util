namespace SquadOverlay.Core;

public sealed class SolutionRequest
{
    public required WeaponDefinition Weapon { get; init; }
    public WorldPoint? Shooter { get; init; }
    public WorldPoint? Target { get; init; }
    public HeightGrid? Heights { get; init; }
    public double? RangefinderMeters { get; init; }
    public bool PreferRangefinder { get; init; }
    public double LeadSpeedKph { get; init; }
}

public sealed class ShotSolution
{
    public double? DistanceMeters { get; init; }
    public double? BearingDegrees { get; init; }
    public double? ShooterHeight { get; init; }
    public double? TargetHeight { get; init; }
    public double? HeightDelta { get; init; }
    public double? Elevation { get; init; }
    public string ElevationUnit { get; init; } = "";
    public double? Hold { get; init; }
    public double? FlightSeconds { get; init; }
    public string SightText { get; init; } = "";
    public string LeadText { get; init; } = "";
    public string Warning { get; init; } = "";

    public static ShotSolution Build(SolutionRequest request)
    {
        var weapon = request.Weapon;
        var warnings = new List<string>();
        double? distance = request.RangefinderMeters;
        double? bearing = null;
        double? shooterHeight = null;
        double? targetHeight = null;
        double? heightDelta = null;

        if (request.PreferRangefinder && request.RangefinderMeters is double)
        {
            distance = request.RangefinderMeters;
            warnings.Add("Дистанция с дальномера, рельеф не учтён.");
        }
        else if (request.Shooter is WorldPoint from && request.Target is WorldPoint to)
        {
            distance = MapMath.Distance(from, to);
            bearing = MapMath.BearingDegrees(from, to);
            if (request.Heights != null)
            {
                bool shooterKnown = request.Heights.TrySample(from.X, from.Y, out double shooterSample);
                bool targetKnown = request.Heights.TrySample(to.X, to.Y, out double targetSample);
                if (shooterKnown && targetKnown)
                {
                    shooterHeight = shooterSample;
                    targetHeight = targetSample;
                    heightDelta = targetSample - shooterSample;
                }
                else
                {
                    warnings.Add("Точка вне сетки высот, перепад не учтён.");
                }
            }
        }
        else if (distance is null)
        {
            return new ShotSolution { Warning = "Поставь стрелка и цель на карте или сними дистанцию." };
        }
        else
        {
            warnings.Add("Дистанция с дальномера, рельеф не учтён.");
        }

        double range = distance.Value;
        double delta = heightDelta ?? 0;
        if (range < weapon.MinRange || range > weapon.MaxRange)
            warnings.Add($"Вне дальности {weapon.MinRange:0}–{weapon.MaxRange:0} м.");

        bool highArc = weapon.Category == "mortar"
            || string.Equals(weapon.Arc, "high", StringComparison.OrdinalIgnoreCase);
        if (weapon.Category == "gun" || string.Equals(weapon.Arc, "low", StringComparison.OrdinalIgnoreCase))
            highArc = false;

        double? elevation = null;
        double? flight = null;
        bool solved = TryElevation(weapon, range, delta, highArc, out elevation, out flight);
        if (!solved && weapon.Category is "mortar" or "gun")
            warnings.Add("Выстрел не достаёт по дальности или перепаду высот.");

        string sight = "";
        double? hold = null;
        if (weapon.Category == "gun" && elevation is double bore)
        {
            double slope = Trajectory.ToUnit(Math.Atan2(delta, range), weapon.AngleUnit);
            hold = bore - slope;
            string unitName = string.Equals(weapon.AngleUnit, "degrees", StringComparison.OrdinalIgnoreCase) ? "°" : "тыс.";
            sight = hold >= 0
                ? $"Выше цели на {hold.Value:0.0} {unitName}"
                : $"Ниже цели на {Math.Abs(hold.Value):0.0} {unitName}";
        }
        else if (weapon.Marks.Count > 0)
        {
            sight = SightSolver.DescribeRange(range, weapon.Marks, weapon.MarkMode);
        }

        string lead = weapon.Category == "mortar"
            ? "Миномёт кладётся по углу, боковое упреждение не считается."
            : "";
        if (weapon.Leads.Count > 0)
            lead = SightSolver.DescribeLead(request.LeadSpeedKph, weapon.Leads);
        else if (weapon.Category == "gun" && request.LeadSpeedKph > 0 && flight is double time && range > 0)
        {
            double leadMeters = request.LeadSpeedKph / 3.6 * time;
            double leadMils = Math.Atan2(leadMeters, range) * Trajectory.MilsPerRadian;
            lead = $"В сторону движения на {leadMils:0.0} тыс. при {request.LeadSpeedKph:0} км/ч.";
        }

        return new ShotSolution
        {
            DistanceMeters = range,
            BearingDegrees = bearing,
            ShooterHeight = shooterHeight,
            TargetHeight = targetHeight,
            HeightDelta = heightDelta,
            Elevation = elevation,
            ElevationUnit = weapon.AngleUnit,
            Hold = hold,
            FlightSeconds = flight,
            SightText = sight,
            LeadText = lead,
            Warning = string.Join(" ", warnings)
        };
    }

    private static bool TryElevation(
        WeaponDefinition weapon,
        double range,
        double heightDelta,
        bool highArc,
        out double? elevation,
        out double? flight)
    {
        elevation = null;
        flight = null;
        var table = new ElevationTable(weapon.Samples);
        bool tableKnown = table.TryInterpolate(range, out double tableFlat);

        if (weapon.MuzzleVelocity is not double velocity || velocity <= 0)
        {
            if (!tableKnown || heightDelta != 0)
                return tableKnown && heightDelta == 0 && Assign(tableFlat, null, out elevation, out flight);
            return Assign(tableFlat, null, out elevation, out flight);
        }

        bool flatKnown = Trajectory.TrySolve(range, 0, velocity, weapon.Gravity, highArc, out double flatRadians, out _);
        bool actualKnown = Trajectory.TrySolve(range, heightDelta, velocity, weapon.Gravity, highArc, out double actualRadians, out double timeOfFlight);
        if (actualKnown)
            flight = timeOfFlight;

        if (tableKnown && flatKnown && actualKnown)
        {
            double flatUnit = Trajectory.ToUnit(flatRadians, weapon.AngleUnit);
            double actualUnit = Trajectory.ToUnit(actualRadians, weapon.AngleUnit);
            elevation = tableFlat + (actualUnit - flatUnit);
            return true;
        }

        if (actualKnown)
        {
            elevation = Trajectory.ToUnit(actualRadians, weapon.AngleUnit);
            return true;
        }

        if (tableKnown && heightDelta == 0)
        {
            elevation = tableFlat;
            return true;
        }

        return false;
    }

    private static bool Assign(double value, double? time, out double? elevation, out double? flight)
    {
        elevation = value;
        flight = time;
        return true;
    }
}
