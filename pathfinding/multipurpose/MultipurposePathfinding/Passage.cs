namespace MultipurposePathfinding;

/// <summary>
/// What a mover passes beyond what lets its team through. Each <see cref="PathfindingEntity"/> decides whether it lets
/// a mover with a passage through (its rule is given the passage); an entity never blocks a mover for having one, so a
/// passage only adds to what a mover passes. Standing doesn't depend on it: a mover stands only where every entity lets
/// it stand, whatever it passes.
/// </summary>
/// <param name="ThroughUnits">The mover asks to pass the entities that let a mover through units pass, whatever their
/// team (which entities those are is theirs to say).</param>
public readonly record struct Passage(bool ThroughUnits)
{
    /// <summary>Passes only what lets its team through.</summary>
    public static Passage None => default;

    /// <summary>Also passes what lets a mover through units pass.</summary>
    public static Passage Units => new(true);

    public bool IsNone => ThroughUnits is false;

    public override string ToString() => ThroughUnits ? "through units" : "none";
}
