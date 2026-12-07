using System.Text.Json;

namespace SquadOverlay.Core;

public sealed class HeightGrid
{
    public string Map { get; }
    public double OriginX { get; }
    public double OriginY { get; }
    public double WidthMeters { get; }
    public double HeightMeters { get; }
    public int Columns { get; }
    public int Rows { get; }
    private readonly double[] _heights;

    public double CellX => Columns <= 1 ? 0 : WidthMeters / (Columns - 1);
    public double CellY => Rows <= 1 ? 0 : HeightMeters / (Rows - 1);

    public HeightGrid(
        string map,
        double originX,
        double originY,
        double widthMeters,
        double heightMeters,
        int columns,
        int rows,
        double[] heights)
    {
        if (columns < 1 || rows < 1)
            throw new InvalidDataException("В сетке высот нет узлов.");
        if (heights.Length != columns * rows)
            throw new InvalidDataException($"В сетке высот {heights.Length} значений, ожидалось {columns * rows}.");

        Map = map;
        OriginX = originX;
        OriginY = originY;
        WidthMeters = widthMeters;
        HeightMeters = heightMeters;
        Columns = columns;
        Rows = rows;
        _heights = heights;
    }

    public static HeightGrid Load(string path) =>
        Parse(File.ReadAllText(path));

    public static HeightGrid Parse(string json)
    {
        var dto = JsonSerializer.Deserialize<HeightGridDto>(json, ContentCatalog.JsonOptions)
            ?? throw new InvalidDataException("Пустая сетка высот.");
        return new HeightGrid(
            dto.Map ?? "",
            dto.OriginX,
            dto.OriginY,
            dto.WidthMeters,
            dto.HeightMeters,
            dto.Columns,
            dto.Rows,
            dto.Heights ?? Array.Empty<double>());
    }

    public bool TrySample(double x, double y, out double height)
    {
        height = 0;
        double fx = Columns == 1 ? 0 : (x - OriginX) / CellX;
        double fy = Rows == 1 ? 0 : (y - OriginY) / CellY;
        const double edge = 1e-6;
        if (fx < -edge || fy < -edge || fx > Columns - 1 + edge || fy > Rows - 1 + edge)
            return false;

        fx = Math.Clamp(fx, 0, Columns - 1);
        fy = Math.Clamp(fy, 0, Rows - 1);
        int x0 = (int)Math.Floor(fx);
        int y0 = (int)Math.Floor(fy);
        int x1 = Math.Min(x0 + 1, Columns - 1);
        int y1 = Math.Min(y0 + 1, Rows - 1);
        double tx = fx - x0;
        double ty = fy - y0;
        double h00 = _heights[y0 * Columns + x0];
        double h10 = _heights[y0 * Columns + x1];
        double h01 = _heights[y1 * Columns + x0];
        double h11 = _heights[y1 * Columns + x1];
        height = h00 * (1 - tx) * (1 - ty)
            + h10 * tx * (1 - ty)
            + h01 * (1 - tx) * ty
            + h11 * tx * ty;
        return true;
    }

    private sealed class HeightGridDto
    {
        public string? Map { get; set; }
        public double OriginX { get; set; }
        public double OriginY { get; set; }
        public double WidthMeters { get; set; }
        public double HeightMeters { get; set; }
        public int Columns { get; set; }
        public int Rows { get; set; }
        public double[]? Heights { get; set; }
    }
}
