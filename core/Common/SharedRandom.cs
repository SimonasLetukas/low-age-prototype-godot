namespace LowAgeCore;

/// <summary>
/// A random source that every peer of a game seeds the same (the server's seed arrives with
/// <see cref="InitializationCompletedEvent"/>), so rolls match on every peer. Each game owns one, so several games can
/// run in one process.
/// </summary>
public sealed class SharedRandom
{
    public int Seed { get; private set; }

    private Random _random = null!;

    public SharedRandom(int seed) => Set(seed);

    /// <summary>A random source with a new random seed (e.g. the server's, or a game's until its seed arrives).</summary>
    public static SharedRandom WithNewSeed() => new(Guid.NewGuid().GetHashCode());

    /// <summary>Starts the stream again from the seed.</summary>
    public void Set(int seed)
    {
        Seed = seed;
        _random = new Random(seed);
    }

    /// <summary>Rolls a die with the given number of sides (1 to sides).</summary>
    public int Roll(int sides) => _random.Next(1, sides + 1);

    /// <summary>An id every peer gets the same, when they all ask for it at the same point of the game.</summary>
    public Guid NextGuid()
    {
        var bytes = new byte[16];
        _random.NextBytes(bytes);
        return new Guid(bytes);
    }

    public int[] RollMultiple(int sides, int count)
        => Enumerable.Range(0, count).Select(_ => Roll(sides)).ToArray();

    public void Shuffle<T>(T[] values) => _random.Shuffle(values);
}
