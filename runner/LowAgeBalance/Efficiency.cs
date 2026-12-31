namespace LowAgeBalance;

/// <summary>How exactly an <see cref="Efficiency"/> is known.</summary>
public enum Known
{
    /// <summary>It was between two prices tried.</summary>
    Exactly,

    /// <summary>It still won at the dearest enemy tried.</summary>
    AtLeast,

    /// <summary>It still lost at the cheapest enemy tried.</summary>
    AtMost,

    /// <summary>Nobody clearly won at about the same price.</summary>
    About
}

/// <summary>
/// How much of the enemy's price one of the unit's is worth in their matchup: 2 means it breaks even against an army twice
/// as dear, 0.5 that it needs twice as much. Read from how fights end at different prices, where the value crosses 0.
/// </summary>
public sealed record Efficiency(double Value, Known Known)
{
    private const double NoFight = 0.05;

    /// <param name="fights">What the enemy's army costs for each Scrap of the own one, and the value for the own one.</param>
    /// <returns>None when nobody was hurt in any: nothing says who would win.</returns>
    public static Efficiency? Of(IReadOnlyList<(double Ratio, double Value)> fights)
    {
        if (fights.All(fight => Math.Abs(fight.Value) < NoFight))
            return null;

        var points = fights.GroupBy(fight => fight.Ratio)
            .Select(at => (Log: Math.Log(at.Key), Value: Report.Mean(at.Select(fight => fight.Value).ToList())))
            .OrderBy(point => point.Log).ToList();
        if (points.All(point => Report.IsClear(point.Value) is false))
            return new Efficiency(1, Known.About);

        // The dearer the enemy, the worse it should go: the first crossing from winning to not
        for (var i = 1; i < points.Count; i++)
        {
            var (before, after) = (points[i - 1], points[i]);
            if (before.Value.Mean > 0 && after.Value.Mean <= 0)
                return new Efficiency(Math.Exp(before.Log + (after.Log - before.Log) * before.Value.Mean
                    / (before.Value.Mean - after.Value.Mean)), Known.Exactly);
        }

        return points[^1].Value.Mean > 0
            ? new Efficiency(Math.Exp(points[^1].Log), Known.AtLeast)
            : new Efficiency(Math.Exp(points[0].Log), Known.AtMost);
    }
}
