namespace LowAgeCore;

/// <summary>
/// Applies stat and attack modifications to an actor's stats and size modifications to a doodad: to the base values
/// when the changes are permanent, otherwise as temporary modifications that a <see cref="ModificationRestorer"/> can
/// remove again. A stat copy applies once resolved into the stat modification it makes (<see cref="Resolve"/>, by its
/// buff); other modification types are not handled here.
/// </summary>
/// <param name="stats">Null when the entity has no stats; nothing is applied then.</param>
/// <param name="doodad">Null when the entity is no doodad; its size stays then.</param>
public class ModificationApplier(ActorStats? stats, bool restoreChanges, Doodad? doodad = null) : IModificationVisitor
{
    public void Visit(AttackModification modification)
    {
        if (stats is null)
            return;

        foreach (var attackStat in stats.Attacks)
            attackStat.Apply(modification, restoreChanges is false);
    }

    public void Visit(ClimbingModification modification)
    {
    }

    public void Visit(DurationModification modification)
    {
    }

    public void Visit(ResourceModification modification)
    {
    }

    public void Visit(SizeModification modification) => doodad?.Apply(modification, restoreChanges is false);

    public void Visit(StatCopyModification modification)
    {
    }

    /// <summary>
    /// The stat modification a stat copy makes, copying from the entity given: its change with that entity's stat of the
    /// type (its maximum for a change of the maximum, otherwise its current amount) plus the copy's additional amount;
    /// none when that entity has no such stat.
    /// </summary>
    public static StatModification? Resolve(StatCopyModification copy, Entity? copiedFrom)
    {
        if (copiedFrom is not Actor actor
            || actor.Stats.Combat.FirstOrDefault(stat => stat.StatType.Equals(copy.StatType)) is not { } stat)
            return null;

        var change = copy.Change;
        var copiesMax = change.Equals(Change.SetMax) || change.Equals(Change.AddMax) || change.Equals(Change.SubtractMax)
                        || change.Equals(Change.MultiplyMax);
        return new StatModification(change, (copiesMax ? stat.MaxAmount : stat.CurrentAmount) + copy.Amount,
            copy.StatType);
    }

    public void Visit(StatModification modification)
    {
        if (stats is null)
            return;

        foreach (var stat in stats.Combat)
            stat.Apply(modification, restoreChanges is false);
    }
}
