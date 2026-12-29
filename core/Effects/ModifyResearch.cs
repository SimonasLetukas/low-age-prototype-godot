namespace LowAgeCore;

/// <summary>
/// Gives the initiator's player research (<see cref="Data.ModifyResearch.ResearchToAdd"/>), as studying it would. Taking
/// research away is not implemented (refused by a content check).
/// </summary>
public class ModifyResearch : Effect, IClassFromBlueprint<Data.ModifyResearch>
{
    public new Data.ModifyResearch Blueprint { get; }

    public ModifyResearch(Data.ModifyResearch blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute()
    {
        if (IsValidated is false)
            return false;

        foreach (var research in Blueprint.ResearchToAdd)
            Context.Research.GainResearch(InitiatorPlayer, research);

        return true;
    }

    protected override IList<IFilterItem> GetFilters() => [];
}
