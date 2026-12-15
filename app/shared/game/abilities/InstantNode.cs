using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon.Extensions;
using Newtonsoft.Json;

public partial class InstantNode : ActiveAbilityNode<InstantRequest, InstantFocus>,
    INodeFromBlueprint<Data.Instant>
{
    private const string ScenePath = @"res://app/shared/game/abilities/InstantNode.tscn";
    private static InstantNode Instance() => CachedResources.Instantiate<InstantNode>(ScenePath);
    public static InstantNode InstantiateAsChild(Core.Ability core, Data.Instant blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }
    
    public void SetBlueprint(Data.Instant blueprint) => base.SetBlueprint(blueprint);
}
