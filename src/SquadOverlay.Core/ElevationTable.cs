namespace SquadOverlay.Core;

public sealed class ElevationTable
{
    private readonly (double Range, double Elevation)[] _samples;

    public ElevationTable(IEnumerable<RangeSample> samples)
    {
        _samples = samples
            .OrderBy(sample => sample.Range)
            .Select(sample => (sample.Range, sample.Elevation))
            .ToArray();
    }

    public bool TryInterpolate(double range, out double elevation)
    {
        elevation = 0;
        if (_samples.Length == 0)
            return false;
        if (range < _samples[0].Range || range > _samples[^1].Range)
            return false;
        if (_samples.Length == 1)
        {
            elevation = _samples[0].Elevation;
            return true;
        }

        int upper = 1;
        while (upper < _samples.Length - 1 && _samples[upper].Range < range)
            upper++;
        var left = _samples[upper - 1];
        var right = _samples[upper];
        double span = right.Range - left.Range;
        double blend = span <= 0 ? 0 : (range - left.Range) / span;
        elevation = left.Elevation + (right.Elevation - left.Elevation) * blend;
        return true;
    }
}
