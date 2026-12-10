using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using MultipurposePathfinding;
using Newtonsoft.Json;

public partial class TargetNode : ActiveAbilityNode<
        TargetNode.ActivationRequest, 
        TargetNode.PreProcessingResult, 
        TargetFocus>,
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

    protected override void CancelActivation(ActivationRequest request)
    {
        var focus = FocusQueue.FirstOrDefault(f => Equals(f.TargetEntity, request.EntityToTarget?.InstanceId) 
                                                   && Equals(f.TargetTile, request.TileToTarget?.Point));
        
        if (Log.VerboseDebugEnabled)
            Log.Info(nameof(TargetNode), nameof(CancelActivation), 
                $"Found focus '{JsonConvert.SerializeObject(focus)}' for requested entity " +
                $"'{request.EntityToTarget}' and tile '{request.TileToTarget}' in queue " +
                $"'{JsonConvert.SerializeObject(FocusQueue)}'");
        
        if (focus is not null)
        {
            Target.UnmarkTargeted(request.TileToTarget?.Tile, request.EntityToTarget?.Entity);
            
            if (focus.NonConsumableResourcesPaidSoFar.IsEmpty()) 
                RefundResources(ConsumableCost);
            
            RemoveFocus(focus);
        }
        
        if (FocusQueue.IsEmpty())
            RefundAction();
    }
    
    protected override ValidationResult ValidateActivation(ActivationRequest request) 
        => Target.ValidateActivation(request.TileToTarget?.Tile, request.EntityToTarget?.Entity, request.IsRequeued,
            request.UseConsumableResources, CasterConsumesAction);

    protected override AbilityReservationResult HandleReservation(ActivationRequest request)
    {
        Target.MarkTargeted(request.TileToTarget?.Tile, request.EntityToTarget?.Entity);
        
        return base.HandleReservation(request);
    }

    protected override IList<Payment> ReserveResources(ActivationRequest request) => ReserveResources();

    protected override PreProcessingResult CreatePreProcessingResult(ActivationRequest request,
        AbilityReservationResult reservation) => new()
    {
        Reservation = reservation
    };
    
    protected override TargetFocus CreateFocus(ActivationRequest activationRequest, 
        PreProcessingResult preProcessingResult) => Target.CreateFocus(activationRequest.TileToTarget?.Tile, 
        activationRequest.EntityToTarget?.Entity, preProcessingResult.Reservation);

    protected override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(TargetFocus focus) 
        => Target.IsPaymentComplete(focus);

    protected override void ExecuteFocus(TargetFocus focus) => Target.Execute(focus);
    
    protected override ActivationRequest ToActivationRequest(TargetFocus focus, bool forRequeue) => new()
    {
        IsRequeued = forRequeue,
        UseConsumableResources = forRequeue is false && focus.Reservation.ReservedConsumableResources.Any(),
        TileToTarget = focus.TargetTile is null ? null : Context.Map.GetTile(focus.TargetTile),
        EntityToTarget = focus.TargetEntity is null ? null : Context.Entities.GetEntityById(focus.TargetEntity.Value),
    };

    public class ActivationRequest : IConsumableAbilityActivationRequest
    {
        public bool IsRequeued { get; init; }
        public bool UseConsumableResources { get; init; } = true;
        public required Tiles.TileInstance? TileToTarget { get; init; }
        public required EntityNode? EntityToTarget { get; init; }
    }

    public class PreProcessingResult : IActiveAbilityActivationPreProcessingResult
    {
        public AbilityReservationResult Reservation { get; init; } = null!;
    }
}
