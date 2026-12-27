namespace LowAgeData;

/// <summary>
/// Various changes to the <see cref="Entity"/> stats and effects executed at the start and end. Entity flags live on
/// buffs only (decided): a buff changes its actor's state and stats, and flags on other behaviours would blur which
/// behaviour does which job (e.g. the Shack's exchange disables the Shack through a buff waiting for the exchange's
/// income to end, rather than the income removing it, which would miss an income removed another way).
/// </summary>
public class Buff : Behaviour
{
    public Buff(
        BehaviourId id,
        string displayName, 
        string description,
        IList<EntityModificationFlag>? modificationFlags = null,
        IList<Modification>? initialModifications = null,
        IList<EffectId>? initialEffects = null,
        IList<Modification>? finalModifications = null,
        IList<EffectId>? finalEffects = null,
        EndsAt? endsAt = null,
        bool? canStack = null,
        bool? canResetDuration = null,
        Alignment? alignment = null,
        IList<Trigger>? triggers = null,
        bool? removeOnConditionsMet = null,
        IList<EffectId>? conditionalEffects = null,
        bool? restoreChangesOnEnd = null,
        bool? ownerAllowed = null,
        bool? hasSameInstanceForAllOwners = null) 
        : base(
            id, 
            displayName, 
            description, 
            endsAt ?? EndsAt.Death,
            alignment ?? Alignment.Neutral,
            canStack,
            canResetDuration,
            triggers,
            removeOnConditionsMet,
            conditionalEffects,
            ownerAllowed, 
            hasSameInstanceForAllOwners)
    {
        ModificationFlags = modificationFlags ?? new List<EntityModificationFlag>();
        InitialModifications = initialModifications ?? new List<Modification>();
        InitialEffects = initialEffects ?? new List<EffectId>();
        FinalModifications = finalModifications ?? new List<Modification>();
        FinalEffects = finalEffects ?? new List<EffectId>();
        RestoreChangesOnEnd = restoreChangesOnEnd ?? false;
    }

    /// <summary>
    /// Added at the start of behaviour, removed however it stops: at its end, at its owner's death or removed by its
    /// trigger (<see cref="Behaviour.RemoveOnConditionsMet"/>).
    /// </summary>
    public IList<EntityModificationFlag> ModificationFlags { get; }
        
    /// <summary>
    /// Added at the start of behaviour.
    /// </summary>
    public IList<Modification> InitialModifications { get; }
        
    /// <summary>
    /// Executed when behaviour is added.
    /// </summary>
    public IList<EffectId> InitialEffects { get; }
        
    /// <summary>
    /// Added right before the <see cref="EndsAt"/> or before <see cref="Entity"/> is destroyed.
    /// Final changes are non-restorable.
    /// </summary>
    public IList<Modification> FinalModifications { get; }
        
    /// <summary>
    /// Executed right before the <see cref="EndsAt"/> or before <see cref="Entity"/> is destroyed.
    /// </summary>
    public IList<EffectId> FinalEffects { get; }

    /// <summary>
    /// If true, counter-acts the <see cref="InitialModifications"/> however the buff stops: at its end, at its owner's
    /// death or removed by its trigger (<see cref="Behaviour.RemoveOnConditionsMet"/>); otherwise they stay.
    /// </summary>
    public bool RestoreChangesOnEnd { get; }
}