namespace LowAgeCore;

/// <summary>
/// Changes an actor's stats (or a doodad's size) while it lasts (initial modifications, restored on end when
/// configured) and/or when it ends (final modifications).
/// </summary>
public class Buff : Behaviour, IClassFromBlueprint<Data.Buff>
{
    public new Data.Buff Blueprint { get; }

    /// <summary>The size changes a buff applies to its entity while it lasts.</summary>
    public static IEnumerable<SizeModification> SizeChangesOf(Data.Buff blueprint)
        => blueprint.InitialModifications.OfType<SizeModification>();

    private bool _isEnding;

    public Buff(Data.Buff blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    /// <summary>
    /// Adds the buff's modification flags to its owner, applies its initial modifications and runs its initial
    /// effects.
    /// </summary>
    public override void Start()
    {
        foreach (var flag in Blueprint.ModificationFlags)
            Owner.AddModificationFlag(flag);

        ApplyInitialModifications((Owner as Actor)?.Stats);
        HandleEffects(Blueprint.InitialEffects);
    }

    /// <summary>
    /// Removes its flags, restores its initial modifications (if configured) and, unless on-death behaviours are
    /// blocked, applies its final modifications and runs its final effects.
    /// </summary>
    public override void End(bool triggersOnDeathBehaviours)
    {
        if (IsBeingDestroyed || _isEnding)
            return;

        _isEnding = true; // Its final effects can destroy its owner, which ends it again

        Withdraw();

        if (triggersOnDeathBehaviours)
        {
            ApplyFinalModifications((Owner as Actor)?.Stats);
            HandleEffects(Blueprint.FinalEffects);
        }

        base.End(triggersOnDeathBehaviours);
    }

    /// <summary>
    /// Its initial modifications as applied: a stat copy resolved when it was applied, so that what it gives back is
    /// what it applied.
    /// </summary>
    private IList<Modification> _initialModifications = [];

    /// <summary>Removes its flags and restores its initial modifications (if configured), once.</summary>
    protected override void Withdraw()
    {
        if (_isWithdrawn)
            return;

        _isWithdrawn = true;
        foreach (var flag in Blueprint.ModificationFlags)
            Owner.RemoveModificationFlag(flag);

        if (Blueprint.RestoreChangesOnEnd)
            RestoreInitialModifications((Owner as Actor)?.Stats);
    }

    private bool _isWithdrawn;

    /// <param name="stats">Null when the entity has no stats; modifications then have no effect.</param>
    public void ApplyInitialModifications(ActorStats? stats)
    {
        var applier = new ModificationApplier(stats, Blueprint.RestoreChangesOnEnd, Owner as Doodad);

        _initialModifications = Blueprint.InitialModifications.Select(Resolved).ToList();
        foreach (var modification in _initialModifications)
            modification.Accept(applier);
    }

    public void RestoreInitialModifications(ActorStats? stats)
    {
        var restorer = new ModificationRestorer(stats, Owner as Doodad);

        foreach (var modification in _initialModifications)
            modification.Accept(restorer);
    }

    public void ApplyFinalModifications(ActorStats? stats)
    {
        var applier = new ModificationApplier(stats, false, Owner as Doodad);

        foreach (var modification in Blueprint.FinalModifications.Select(Resolved))
            modification.Accept(applier);
    }

    /// <summary>
    /// The modification, a stat copy resolved from the entity it copies from (<see cref="ModificationApplier.Resolve"/>):
    /// the buff's owner (<see cref="Location.Self"/>), who applied it (<see cref="Location.Source"/>) or the chain's
    /// origin (<see cref="Location.Origin"/>).
    /// </summary>
    private Modification Resolved(Modification modification)
    {
        if (modification is not StatCopyModification copy)
            return modification;

        var copyFrom = copy.CopyFrom;
        var copiedFrom = copyFrom switch
        {
            _ when copyFrom.Equals(Location.Self) => Owner,
            _ when copyFrom.Equals(Location.Source) || copyFrom.Equals(Location.Inherited) => Applied?.SourceEntityOrNull,
            _ when copyFrom.Equals(Location.Origin) => Applied?.OriginEntityOrNull,
            _ => null
        };
        return (Modification?)ModificationApplier.Resolve(copy, copiedFrom) ?? copy;
    }
}
