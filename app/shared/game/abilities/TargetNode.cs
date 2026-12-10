using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;
using Newtonsoft.Json;

public partial class TargetNode : ActiveAbilityNode<TargetRequest, TargetFocus>,
    INodeFromBlueprint<Data.Target>, IAbilityHasTargetArea
{
    private const string ScenePath = @"res://app/shared/game/abilities/TargetNode.tscn";
    private static TargetNode Instance() => CachedResources.Instantiate<TargetNode>(ScenePath);
    public static TargetNode InstantiateAsChild(Core.Ability core, Data.Target blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }
    
    private Core.Target Target => (Core.Target)Ability;
    
    public void SetBlueprint(Data.Target blueprint) => base.SetBlueprint(blueprint);
    
    public bool WholeMapIsTargeted() => Target.WholeMapIsTargeted;

    public IEnumerable<Vector2Int> GetTargetPositions(EntityNode caster) => Target.GetTargetPositions();

    public IEnumerable<Vector2> GetGlobalPositionsOfFocusedTargets()
    {
        var globalPositions = new HashSet<Vector2>();
        foreach (var focus in FocusQueue)
        {
            var (targetTile, targetEntity) = Target.TargetsOf(focus);
            var effects = Target.GetEffects(targetTile, targetEntity);
            foreach (var effect in effects)
            {
                var targets = effect.Last.FoundTargets;
                foreach (var target in targets)
                {
                    var globalPosition = target switch
                    {
                        Core.Tile tile => Context.Map.GetGlobalPositionFromMapPosition(tile.Position),
                        Core.Entity entity => entity.ToNode().GlobalPosition,
                        _ => throw new NotSupportedException($"Unknown {nameof(ITarget)} type {target.GetType()}")
                    };
                    
                    globalPositions.Add(globalPosition);
                }
            }
        }

        return globalPositions;
    }

    protected override TargetRequest ToCoreRequest(IAbilityActivationRequest request) => request switch
    {
        ActivationRequest r => new TargetRequest
        {
            IsRequeued = r.IsRequeued,
            UseConsumableResources = r.UseConsumableResources,
            Tile = r.TileToTarget?.Tile,
            Entity = r.EntityToTarget?.Entity
        },
        _ => throw new ArgumentException($"Unexpected request '{request.GetType().Name}'.", nameof(request))
    };

    public class ActivationRequest : IAbilityActivationRequest
    {
        public bool IsRequeued { get; init; }
        public bool UseConsumableResources { get; init; } = true;
        public required Tiles.TileInstance? TileToTarget { get; init; }
        public required EntityNode? EntityToTarget { get; init; }
    }
}
