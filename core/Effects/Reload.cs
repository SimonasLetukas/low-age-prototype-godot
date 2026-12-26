namespace LowAgeCore;

/// <summary>
/// Its targets' ammunition of the blueprint it names gets back what a reload recovers, up to its maximum (a full one
/// stays as it is). Nothing in a dry run.
/// </summary>
public class Reload : Effect, IClassFromBlueprint<Data.Reload>
{
    public new Data.Reload Blueprint { get; }

    public Reload(Data.Reload blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        foreach (var ammunition in FoundTargets.OfType<Entity>().SelectMany(entity => entity.Behaviours)
                     .OfType<Ammunition>()
                     .Where(ammunition => ammunition.Blueprint.Id.Equals(Blueprint.AmmunitionToTarget))
                     .ToList())
            ammunition.Reload();

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => [];
}
