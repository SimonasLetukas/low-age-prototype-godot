namespace LowAgeCore;

/// <summary>
/// Removes temporary stat and attack modifications added by a <see cref="ModificationApplier"/>.
/// </summary>
/// <param name="stats">Null when the entity has no stats; nothing is removed then.</param>
public class ModificationRestorer(ActorStats? stats) : IModificationVisitor
{
    public void Visit(AttackModification modification)
    {
        if (stats is null)
            return;

        foreach (var attackStat in stats.Attacks)
            attackStat.Remove(modification);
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

    public void Visit(SizeModification modification)
    {
    }

    public void Visit(StatCopyModification modification)
    {
    }

    public void Visit(StatModification modification)
    {
        if (stats is null)
            return;

        foreach (var stat in stats.Combat)
            stat.Remove(modification);
    }
}
