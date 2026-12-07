namespace SquadOverlay.Core;

public static class SightSolver
{
    public static string DescribeRange(double meters, IReadOnlyList<SightMark> marks, string? mode)
    {
        if (marks.Count == 0)
            return "";

        var ordered = marks.OrderBy(mark => mark.Range).ToList();
        if (string.Equals(mode, "inside-max", StringComparison.OrdinalIgnoreCase))
        {
            var limit = ordered[^1];
            return meters <= limit.Range
                ? $"Держи марку «{limit.Label}»."
                : $"Дальше {limit.Range:0} м марка «{limit.Label}» уже не держит прямую.";
        }

        return DescribeBracket(meters, ordered, "Риска", "риски", "м");
    }

    public static string DescribeLead(double speedKph, IReadOnlyList<LeadMark> leads)
    {
        if (leads.Count == 0)
            return "";
        if (speedKph <= 0)
            return "Цель стоит, боковое упреждение не нужно.";

        var marks = leads
            .Select(lead => new SightMark { Range = lead.SpeedKph, Label = lead.Label })
            .ToList();
        return DescribeBracket(speedKph, marks, "Метка", "метки", "км/ч");
    }

    private static string DescribeBracket(
        double value,
        IReadOnlyList<SightMark> ordered,
        string exactNoun,
        string edgeNoun,
        string unit)
    {
        const double exact = 2.0;
        var nearest = ordered.MinBy(mark => Math.Abs(mark.Range - value))!;
        if (Math.Abs(nearest.Range - value) <= exact)
            return $"{exactNoun} «{nearest.Label}» ({nearest.Range:0} {unit}).";
        if (value < ordered[0].Range)
            return $"Ближе {edgeNoun} «{ordered[0].Label}» ({ordered[0].Range:0} {unit}).";
        if (value > ordered[^1].Range)
            return $"Дальше {edgeNoun} «{ordered[^1].Label}» ({ordered[^1].Range:0} {unit}).";

        var lower = ordered.Last(mark => mark.Range < value);
        var upper = ordered.First(mark => mark.Range > value);
        double toLower = Math.Abs(value - lower.Range);
        double toUpper = Math.Abs(value - upper.Range);
        if (Math.Abs(toLower - toUpper) < 0.5)
            return $"Ровно между «{lower.Label}» ({lower.Range:0} {unit}) и «{upper.Label}» ({upper.Range:0} {unit}).";

        var closer = toLower <= toUpper ? lower : upper;
        return $"Между «{lower.Label}» ({lower.Range:0} {unit}) и «{upper.Label}» ({upper.Range:0} {unit}), ближе к «{closer.Label}».";
    }
}
