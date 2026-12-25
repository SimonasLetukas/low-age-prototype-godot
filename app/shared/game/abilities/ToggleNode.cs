using Godot;

/// <summary>
/// View of a core <see cref="Core.Toggle"/>: its mode and the description of the switch a use would make.
/// </summary>
public partial class ToggleNode : ActiveAbilityNode<ToggleRequest, ToggleFocus>,
    INodeFromBlueprint<Data.Toggle>
{
    private const string ScenePath = @"res://app/shared/game/abilities/ToggleNode.tscn";
    private static ToggleNode Instance() => CachedResources.Instantiate<ToggleNode>(ScenePath);
    public static ToggleNode InstantiateAsChild(Core.Ability core, Data.Toggle blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }

    private Core.Toggle Toggle => (Core.Toggle)Ability;

    /// <summary>Whether it is switched on.</summary>
    public bool IsOn => Toggle.IsOn;

    /// <summary>The description of the switch a use would make (on when it is off).</summary>
    public string NextSwitchDescription => Toggle.NextSwitchDescription;

    public void SetBlueprint(Data.Toggle blueprint) => base.SetBlueprint(blueprint);
}
