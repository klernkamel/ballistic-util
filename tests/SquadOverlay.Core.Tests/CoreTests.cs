using SquadOverlay.Core;
using Xunit;

namespace SquadOverlay.Core.Tests;

public class CoreTests
{
    [Fact]
    public void Distance_and_bearing_follow_the_map_axes()
    {
        var from = new WorldPoint(0, 0);
        var east = new WorldPoint(300, 0);
        var north = new WorldPoint(0, 400);

        Assert.Equal(300, MapMath.Distance(from, east), 3);
        Assert.Equal(90, MapMath.BearingDegrees(from, east), 3);
        Assert.Equal(0, MapMath.BearingDegrees(from, north), 3);
        Assert.Equal(500, MapMath.Distance(from, new WorldPoint(300, 400)), 3);
        Assert.Equal(36.869897, MapMath.BearingDegrees(from, new WorldPoint(300, 400)), 3);
    }

    [Fact]
    public void Keypad_phone_layout_places_subkeypad_center()
    {
        var grid = new MapGrid { OriginX = 0, NorthY = 900, SquareMeters = 300, RowStart = 1 };
        Assert.True(KeypadParser.TryParse("цель B4-3-7, огонь", out var parsed));
        var point = KeypadGrid.ToWorld(parsed, grid);

        Assert.Equal(516.6667, point.X, 3);
        Assert.Equal(-83.3333, point.Y, 3);
    }

    [Fact]
    public void Adjacent_keypad_squares_are_300_meters_east()
    {
        var grid = new MapGrid { OriginX = 0, NorthY = 900, SquareMeters = 300 };
        Assert.True(KeypadParser.TryParse("A1", out var a1));
        Assert.True(KeypadParser.TryParse("B1", out var b1));
        var from = KeypadGrid.ToWorld(a1, grid);
        var to = KeypadGrid.ToWorld(b1, grid);

        Assert.Equal(300, MapMath.Distance(from, to), 3);
        Assert.Equal(90, MapMath.BearingDegrees(from, to), 3);
    }

    [Fact]
    public void Height_grid_interpolates_and_rejects_the_outside()
    {
        var grid = new HeightGrid("demo", 0, 0, 900, 900, 3, 3, new[]
        {
            0d, 10, 20,
            5, 40, 15,
            0, 0, 30
        });

        Assert.True(grid.TrySample(225, 0, out double edge));
        Assert.Equal(5, edge, 3);
        Assert.True(grid.TrySample(450, 450, out double middle));
        Assert.Equal(40, middle, 3);
        Assert.False(grid.TrySample(-1, 0, out _));
    }

    [Fact]
    public void Demo_height_file_uses_the_squadbc_schema()
    {
        var grid = HeightGrid.Load(Path.Combine(RepoRoot(), "assets", "heightgrids", "demo.json"));
        Assert.Equal("demo", grid.Map);
        Assert.Equal(3, grid.Columns);
        Assert.True(grid.TrySample(450, 450, out double middle));
        Assert.Equal(40, middle, 3);
    }

    [Fact]
    public void Flat_mortar_at_50_meters_is_the_steep_end_of_the_scale()
    {
        Assert.True(Trajectory.TrySolve(50, 0, 109.89, 9.80665, true, out double radians, out double flight));
        Assert.Equal(1579.3, Trajectory.ToUnit(radians, "mils"), 1);
        Assert.InRange(flight, 20, 25);
    }

    [Fact]
    public void Uphill_shortens_the_high_arc_elevation()
    {
        var weapon = Mortar();
        var flatGrid = new HeightGrid("flat", 0, 0, 800, 10, 2, 2, new[] { 100.0, 100, 100, 100 });
        var hillGrid = new HeightGrid("hill", 0, 0, 800, 10, 2, 2, new[] { 100.0, 150, 100, 150 });

        var flat = ShotSolution.Build(Shot(weapon, flatGrid));
        var hill = ShotSolution.Build(Shot(weapon, hillGrid));

        double table = weapon.Samples.Single(sample => sample.Range == 800).Elevation;
        Assert.Equal(table, flat.Elevation!.Value, 1);
        Assert.True(hill.Elevation < flat.Elevation - 5);
        Assert.Equal(50, hill.HeightDelta);
    }

    [Fact]
    public void Impossible_height_is_a_warning_not_a_number()
    {
        var weapon = Mortar();
        var grid = new HeightGrid("cliff", 0, 0, 800, 10, 2, 2, new[] { 0.0, 5000, 0, 5000 });
        var solution = ShotSolution.Build(Shot(weapon, grid));

        Assert.Null(solution.Elevation);
        Assert.Contains("не достаёт", solution.Warning);
    }

    [Fact]
    public void Tandem_170_meters_is_closer_to_150()
    {
        var tandem = Weapon("rpg7-tandem");
        var solution = ShotSolution.Build(new SolutionRequest
        {
            Weapon = tandem,
            RangefinderMeters = 170,
            LeadSpeedKph = 35
        });

        Assert.Equal(170, solution.DistanceMeters);
        Assert.Contains("ближе к «150»", solution.SightText);
        Assert.Contains("Ровно между «3»", solution.LeadText);
    }

    [Fact]
    public void Tandem_50_meters_uses_the_double_mark()
    {
        var solution = ShotSolution.Build(new SolutionRequest
        {
            Weapon = Weapon("rpg7-tandem"),
            RangefinderMeters = 50,
            LeadSpeedKph = 0
        });

        Assert.Contains("сдвоенная", solution.SightText);
        Assert.Contains("не нужно", solution.LeadText);
    }

    [Fact]
    public void Nlaw_hold_changes_past_600_meters()
    {
        var nlaw = Weapon("nlaw");
        var inside = ShotSolution.Build(new SolutionRequest { Weapon = nlaw, RangefinderMeters = 400 });
        var outside = ShotSolution.Build(new SolutionRequest { Weapon = nlaw, RangefinderMeters = 700 });

        Assert.Contains("Держи марку", inside.SightText);
        Assert.Contains("Дальше 600", outside.SightText);
        Assert.Contains("Вне дальности", outside.Warning);
    }

    [Fact]
    public void Gun_hold_is_above_the_target_on_flat_ground()
    {
        var gun = Weapon("bmp-30");
        var solution = ShotSolution.Build(new SolutionRequest
        {
            Weapon = gun,
            RangefinderMeters = 500,
            LeadSpeedKph = 30
        });

        Assert.True(solution.Hold > 0);
        Assert.Contains("Выше цели", solution.SightText);
        Assert.Contains("В сторону движения", solution.LeadText);
    }

    [Fact]
    public void Technical_mortar_reports_degrees()
    {
        var solution = ShotSolution.Build(new SolutionRequest
        {
            Weapon = Weapon("technical-mortar"),
            RangefinderMeters = 50
        });

        Assert.Equal("degrees", solution.ElevationUnit);
        Assert.InRange(solution.Elevation!.Value, 88, 89.5);
    }

    [Fact]
    public void Catalog_loads_authored_weapons_and_the_demo_map_once()
    {
        string root = RepoRoot();
        var weapons = ContentCatalog.LoadWeapons(Path.Combine(root, "data", "weapons"));
        var maps = ContentCatalog.LoadMaps(
            Path.Combine(root, "data", "maps.json"),
            Path.Combine(root, "assets", "heightgrids"));

        Assert.Contains(weapons, weapon => weapon.Id == "rpg7-heat");
        Assert.Contains(weapons, weapon => weapon.Id == "tank-ap");
        Assert.True(weapons.Count >= 11);
        Assert.Single(maps, map => map.Id == "demo");
        Assert.Equal("Полигон", ContentCatalog.MatchTitle(maps, "OCR полигон 12")!.Name);
    }

    [Fact]
    public void Rangefinder_text_keeps_the_first_distance()
    {
        Assert.True(RangeReader.TryParseMeters("RNG 450m", out double meters));
        Assert.Equal(450, meters);
    }

    private static SolutionRequest Shot(WeaponDefinition weapon, HeightGrid grid) => new()
    {
        Weapon = weapon,
        Heights = grid,
        Shooter = new WorldPoint(0, 0),
        Target = new WorldPoint(800, 0),
        LeadSpeedKph = 0
    };

    private static WeaponDefinition Mortar() => Weapon("standard-mortar");

    private static WeaponDefinition Weapon(string id) =>
        ContentCatalog.LoadWeapons(Path.Combine(RepoRoot(), "data", "weapons")).Single(weapon => weapon.Id == id);

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "SquadOverlay.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Не найден корень решения.");
    }
}
