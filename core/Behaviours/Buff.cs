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

        foreach (var flag in Blueprint.ModificationFlags)
            Owner.RemoveModificationFlag(flag);

        if (Blueprint.RestoreChangesOnEnd)
            RestoreInitialModifications((Owner as Actor)?.Stats);

        if (triggersOnDeathBehaviours)
        {
            ApplyFinalModifications((Owner as Actor)?.Stats);
            HandleEffects(Blueprint.FinalEffects);
        }

        base.End(triggersOnDeathBehaviours);
    }

    /// <param name="stats">Null when the entity has no stats; modifications then have no effect.</param>
    public void ApplyInitialModifications(ActorStats? stats)
    {
        var applier = new ModificationApplier(stats, Blueprint.RestoreChangesOnEnd, Owner as Doodad);

        foreach (var modification in Blueprint.InitialModifications)
            modification.Accept(applier);
    }

    public void RestoreInitialModifications(ActorStats? stats)
    {
        var restorer = new ModificationRestorer(stats, Owner as Doodad);

        foreach (var modification in Blueprint.InitialModifications)
            modification.Accept(restorer);
    }

    public void ApplyFinalModifications(ActorStats? stats)
    {
        var applier = new ModificationApplier(stats, false, Owner as Doodad);

        foreach (var modification in Blueprint.FinalModifications)
            modification.Accept(applier);
    }
}
