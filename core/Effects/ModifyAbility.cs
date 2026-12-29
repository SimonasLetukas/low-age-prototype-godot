namespace LowAgeCore;

/// <summary>
/// Turns an ability of its target actor (by default the inherited target: a passive's owner) into another, which takes
/// its place (<see cref="Actor.ReplaceAbility"/>: what is left of its cooldown carried over, its planned activations
/// executed first). Nothing happens on an actor without the ability, nor to an ability modified already.
/// </summary>
public class ModifyAbility : Effect, IClassFromBlueprint<Data.ModifyAbility>
{
    public new Data.ModifyAbility Blueprint { get; }

    private Actor? TargetActor => FoundTargets.OfType<Actor>().FirstOrDefault();

    private Ability? Modified => TargetActor?.GetAbility(Blueprint.AbilityToModify);

    private Data.Ability? Modification => Context.Content.Abilities
        .FirstOrDefault(ability => ability.Id.Equals(Blueprint.ModifiedAbility));

    public ModifyAbility(Data.ModifyAbility blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    /// <summary>It only notes what the ability would be turned into (<see cref="DryRun.Modified"/>).</summary>
    public override bool ActsInDryRun => true;

    public override bool Execute()
    {
        if (IsValidated is false || TargetActor is not { } actor || Modified is not { } ability
            || Modification is not { } modification)
            return false;

        if (History.DryRun is { } dryRun)
        {
            dryRun.Modify(actor, modification);
            return true;
        }

        Context.Host.ReplaceAbility(actor, ability, modification);
        return true;
    }

    protected override ValidationResult ValidateOwnRules()
    {
        if (Modification is null)
            return ValidationResult.Invalid("There is no such ability to turn it into.");

        return Modified is null
            ? ValidationResult.Invalid("There is no ability to modify.")
            : ValidationResult.Valid;
    }

    protected override IList<IFilterItem> GetFilters() => [];
}
