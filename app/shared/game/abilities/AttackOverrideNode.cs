using Godot;

/// <summary>
/// The view of an ability standing in for an attack (<see cref="Core.AttackOverride"/>): a targeted ability whose button
/// is there to read about it, as a passive's. Attacking uses it.
/// </summary>
public partial class AttackOverrideNode : TargetNode, INodeFromBlueprint<Data.AttackOverride>
{
    private const string ScenePath = @"res://app/shared/game/abilities/AttackOverrideNode.tscn";
    private static AttackOverrideNode Instance() => CachedResources.Instantiate<AttackOverrideNode>(ScenePath);
    public static AttackOverrideNode InstantiateAsChild(Core.Ability core, Data.AttackOverride blueprint, Node parentNode,
        ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }

    public override bool IsUsedFromItsButton => false;

    public void SetBlueprint(Data.AttackOverride blueprint) => base.SetBlueprint(blueprint);
}
