using System;
using System.Collections.Generic;
using Godot;

namespace LowAge.app.shared.game.abilities;

public partial class ToggleNode : ActiveAbilityNode<ToggleRequest, ToggleFocus>,
    INodeFromBlueprint<Data.Toggle>
{
    private const string ScenePath = @"res://app/shared/game/abilities/ToggleNode.tscn"; // TODO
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
    
    private Data.Toggle Blueprint { get; set; } = null!;
    
    public void SetBlueprint(Data.Toggle blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;
    }

    protected override ToggleRequest ToCoreRequest(IAbilityActivationRequest request) 
        => throw new System.NotImplementedException();

    public class ActivationRequest : IAbilityActivationRequest
    {
        public bool IsRequeued { get; init; }
        public required bool UseConsumableResources { get; init; }
    }
}