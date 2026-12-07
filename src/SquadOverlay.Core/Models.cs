namespace SquadOverlay.Core;

public sealed class RangeSample
{
    public double Range { get; set; }
    public double Elevation { get; set; }
}

public sealed class SightMark
{
    public double Range { get; set; }
    public string Label { get; set; } = "";
}

public sealed class LeadMark
{
    public double SpeedKph { get; set; }
    public string Label { get; set; } = "";
}

public sealed class WeaponDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Arc { get; set; } = "";
    public string AngleUnit { get; set; } = "mils";
    public string MarkMode { get; set; } = "";
    public double? MuzzleVelocity { get; set; }
    public double Gravity { get; set; } = 9.80665;
    public double MinRange { get; set; }
    public double MaxRange { get; set; }
    public List<RangeSample> Samples { get; set; } = new();
    public List<SightMark> Marks { get; set; } = new();
    public List<LeadMark> Leads { get; set; } = new();
    public string Notes { get; set; } = "";
}

public sealed class MapDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Image { get; set; }
    public string? HeightGrid { get; set; }
    public double GridOriginX { get; set; }
    public double GridNorthY { get; set; }
    public double SquareMeters { get; set; } = 300;
    public int RowStart { get; set; } = 1;
    public List<string> Aliases { get; set; } = new();

    public MapGrid ToGrid() => new()
    {
        OriginX = GridOriginX,
        NorthY = GridNorthY,
        SquareMeters = SquareMeters,
        RowStart = RowStart
    };
}
