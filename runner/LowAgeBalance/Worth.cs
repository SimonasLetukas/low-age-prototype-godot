namespace LowAgeBalance;

/// <summary>
/// What each kind of unit is worth in fights, whatever it costs: one number each, so that the sums of the armies' worths
/// explain the fights' values best, <c>value = tanh(steepness * ln(worth of the first / worth of the second))</c>.
/// </summary>
public sealed class Worth
{
    private readonly Dictionary<string, int> _index;
    private readonly double[] _logs;
    private readonly double _steepness;

    private Worth(Dictionary<string, int> index, double[] logs, double steepness)
    {
        _index = index;
        _logs = logs;
        _steepness = steepness;
    }

    public IEnumerable<string> Units => _index.Keys;

    /// <summary>The unit's worth; the average unit's is 1.</summary>
    public double Of(string unit) => Math.Exp(_logs[_index[unit]]);

    private double Of(IReadOnlyDictionary<string, int> army) => army.Sum(unit => unit.Value * Of(unit.Key));

    public double Expected(Fight fight) => Math.Tanh(_steepness * Math.Log(Of(fight.First) / Of(fight.Second)));

    public static Worth Fit(IReadOnlyList<(Fight Fight, double Value)> results)
    {
        var index = results.SelectMany(result => result.Fight.First.Keys.Concat(result.Fight.Second.Keys)).Distinct()
            .Select((unit, i) => (unit, i)).ToDictionary(each => each.unit, each => each.i);
        // The last parameter is the steepness's logarithm; Adam finds them
        var parameters = new double[index.Count + 1];
        var (mean, spread) = (new double[parameters.Length], new double[parameters.Length]);
        for (var step = 1; step <= 1500; step++)
        {
            var slope = new double[parameters.Length];
            var steepness = Math.Exp(parameters[^1]);
            foreach (var (fight, value) in results)
            {
                var first = fight.First.Sum(unit => unit.Value * Math.Exp(parameters[index[unit.Key]]));
                var second = fight.Second.Sum(unit => unit.Value * Math.Exp(parameters[index[unit.Key]]));
                var lead = Math.Log(first / second);
                var expected = Math.Tanh(steepness * lead);
                var error = 2 * (expected - value) * (1 - expected * expected) / results.Count;
                foreach (var unit in fight.First)
                    slope[index[unit.Key]] += error * steepness * unit.Value * Math.Exp(parameters[index[unit.Key]]) / first;
                foreach (var unit in fight.Second)
                    slope[index[unit.Key]] -= error * steepness * unit.Value * Math.Exp(parameters[index[unit.Key]]) / second;
                slope[^1] += error * steepness * lead;
            }

            for (var i = 0; i < parameters.Length; i++)
            {
                slope[i] += 0.0005 * parameters[i]; // what no fight says stays average
                mean[i] = 0.9 * mean[i] + 0.1 * slope[i];
                spread[i] = 0.999 * spread[i] + 0.001 * slope[i] * slope[i];
                parameters[i] -= 0.03 * (mean[i] / (1 - Math.Pow(0.9, step)))
                                 / (Math.Sqrt(spread[i] / (1 - Math.Pow(0.999, step))) + 1e-8);
            }
        }

        var average = parameters[..^1].Average();
        return new Worth(index, parameters[..^1].Select(log => log - average).ToArray(), Math.Exp(parameters[^1]));
    }
}
