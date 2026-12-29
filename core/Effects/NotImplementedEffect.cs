namespace LowAgeCore;

/// <summary>An effect of a type the core doesn't implement: it never validates, saying so, and does nothing.</summary>
public class NotImplementedEffect(Data.Effect blueprint, EffectChain history, IList<ITarget> initialTargets,
    Player initiatorPlayer, Entity? initiatorEntity)
    : Effect(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
{
    public override bool Execute() => false;

    protected override ValidationResult ValidateOwnRules()
        => ValidationResult.Invalid($"{Blueprint.Id} can't be used: {Blueprint.GetType().Name} is not implemented.");

    protected override IList<IFilterItem> GetFilters() => [];
}
