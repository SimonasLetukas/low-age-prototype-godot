using Godot;

/// <summary>
/// The view of a core <see cref="Core.Ammunition"/>: its box counts what it holds, even none, and its description says
/// how much of how much is left.
/// </summary>
public partial class AmmunitionNode : BehaviourNode
{
    private const string ScenePath = @"res://app/shared/game/behaviours/AmmunitionNode.tscn";

    public static AmmunitionNode InstantiateAsChild(Core.Ammunition behaviour, Node parentNode,
        EntityNode parentEntity)
        => InstantiateAsChild<AmmunitionNode>(ScenePath, behaviour, parentNode, parentEntity);

    private Core.Ammunition Ammunition => (Core.Ammunition)Behaviour;

    public override int? Counter => Ammunition.Amount;

    public override void OnStarted()
    {
        base.OnStarted();
        UpdateDescription();
    }

    protected override void OnCountChanged() => UpdateDescription();

    private void UpdateDescription() => Description = Ammunition.Blueprint.Description +
        $"\n\n{Ammunition.Amount} of {Ammunition.Blueprint.MaxAmmunitionAmount} left.";
}
