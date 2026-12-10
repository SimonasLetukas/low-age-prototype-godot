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

    protected override InstantRequest ToCoreRequest(IAbilityActivationRequest request) => request switch
    {
        ActivationRequest r => new InstantRequest
        {
            IsRequeued = r.IsRequeued,
            UseConsumableResources = r.UseConsumableResources
        },
        _ => throw new ArgumentException($"Unexpected request '{request.GetType().Name}'.", nameof(request))
    };

    public class ActivationRequest : IAbilityActivationRequest
    {
        public bool IsRequeued { get; init; }
        public required bool UseConsumableResources { get; init; }
    }
}
