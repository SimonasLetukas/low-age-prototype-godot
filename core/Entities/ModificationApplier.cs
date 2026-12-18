namespace LowAgeCore;

/// <summary>
/// Applies stat and attack modifications to an actor's stats and size modifications to a doodad: to the base values
/// when the changes are permanent, otherwise as temporary modifications that a <see cref="ModificationRestorer"/> can
/// remove again. Other modification types are not handled here.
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

    public void Visit(StatModification modification)
    {
        if (stats is null)
            return;

        foreach (var stat in stats.Combat)
            stat.Apply(modification, restoreChanges is false);
    }
}
