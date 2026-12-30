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

    /// <inheritdoc cref="Core.Target.TargetsTiles"/>
    public bool TargetsTiles => Target.TargetsTiles;

    public IEnumerable<Vector2Int> GetTargetPositions(EntityNode caster) => Target.GetTargetPositions();

    public IEnumerable<Core.Tile>? GetTargetTiles(EntityNode caster) => Target.GetTargetTiles();

    public IEnumerable<Vector2> GetGlobalPositionsOfFocusedTargets()
    {
        var globalPositions = new HashSet<Vector2>();
        foreach (var focus in FocusQueue)
        {
            var (targetTile, targetEntity) = Target.TargetsOf(focus);
            var effects = Target.GetEffects(targetTile, targetEntity);
            if (Target.HasSecondAim && targetTile is not null)
                globalPositions.Add(Context.Map.GetGlobalPositionFromMapPosition(targetTile.Position));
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
}
