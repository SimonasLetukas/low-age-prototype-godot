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
    INodeFromBlueprint<Target>, IAbilityHasTargetArea
{
    private const string ScenePath = @"res://app/shared/game/abilities/TargetNode.tscn";
    private static TargetNode Instance() => CachedResources.Instantiate<TargetNode>(ScenePath);
    public static TargetNode InstantiateAsChild(Core.Ability core, Target blueprint, Node parentNode, ActorNode owner)
    {
        var ability = Instance();
        ability.Ability = core;
        ability.OwnerActor = owner;
        parentNode.AddChild(ability);
        ability.SetBlueprint(blueprint);
        return ability;
    }
    
    private Target Blueprint { get; set; } = null!;
    private IShape TargetArea { get; set; } = null!;
    private IList<EffectId> Effects { get; set; } = null!;
    
    public void SetBlueprint(Target blueprint)
    {
        base.SetBlueprint(blueprint);
        Blueprint = blueprint;
        TargetArea = Blueprint.TargetArea;
        Effects = Blueprint.Effects;
    }
    
    public bool WholeMapIsTargeted() => TargetArea is Data.Map;

    public IEnumerable<Vector2Int> GetTargetPositions(EntityNode caster)
    {
        var mapSize = Context.Session.MapSize;
        return TargetArea.ToPositions(caster, mapSize);
    }

    public IEnumerable<Vector2> GetGlobalPositionsOfFocusedTargets()
    {
        var globalPositions = new HashSet<Vector2>();
        foreach (var focus in FocusQueue)
        {
            var request = ToActivationRequest(focus, false);
            var effects = GetEffects((ActivationRequest)request);
            foreach (var effect in effects)
            {
                var targets = effect.Last.FoundTargets;
                foreach (var target in targets)
                {
                    var globalPosition = target switch
                    {
                        Tiles.TileInstance tile => Context.Map.GetGlobalPositionFromMapPosition(tile.Position),
                        EntityNode entity => entity.GlobalPosition,
                        _ => throw new NotSupportedException($"Unknown {nameof(ITargetable)} type {target.GetType()}")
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
            RemoveTargetedBy(request.EntityToTarget);
            RemoveTargetedBy(request.TileToTarget);
            
            if (focus.NonConsumableResourcesPaidSoFar.IsEmpty()) 
                RefundResources(ConsumableCost);
            
            RemoveFocus(focus);
        }
        
        if (FocusQueue.IsEmpty())
            RefundAction();
    }
    
    protected override ValidationResult ValidateActivation(ActivationRequest request) => AbilityValidator.With([
            new AbilityValidator.PlayerHasResearch
            {
                Research = Context.Research,
                Player = OwnerActor.Player,
                ResearchNeeded = Blueprint.ResearchNeeded,
            },
            new AbilityValidator.CorrectTurnPhase
            {
                CurrentTurnPhase = Context.Turns.CurrentPhase,
                RequiredTurnPhase = Blueprint.TurnPhase,
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.ActorHasEnoughAction
            {
                ActionEconomy = OwnerActor.ActionEconomy,
                ActionNeeded = CasterConsumesAction,
                IsRequeued = request.IsRequeued
            },
            new AbilityValidator.CooldownCompleted
            {
                Cooldown = RemainingCooldown.EndsAt
            },
            new AbilityValidator.TargetWithinArea
            {
                AvailablePositions = GetTargetPositions(OwnerActor),
                TargetPositions = GetTargetedPositions(request)
            },
            new AbilityValidator.HasEnoughConsumableResources
            {
                Resources = Context.Resources,
                UseConsumableResources = request.UseConsumableResources,
                ConsumableCost = ConsumableCost,
                Player = OwnerActor.Player
            },
            new AbilityValidatorNode.EffectsValidatorsPass
            {
                Effects = GetEffects(request)
            }
        ])
        .Validate();

    protected override AbilityReservationResult HandleReservation(ActivationRequest request)
    {
        AddTargetedBy(request.EntityToTarget);
        AddTargetedBy(request.TileToTarget);
        
        return base.HandleReservation(request);
    }

    protected override IList<Payment> ReserveResources(ActivationRequest request) => ReserveResources();

    protected override PreProcessingResult CreatePreProcessingResult(ActivationRequest request,
        AbilityReservationResult reservation) => new()
    {
        Reservation = reservation
    };
    
    protected override TargetFocus CreateFocus(ActivationRequest activationRequest, PreProcessingResult preProcessingResult)
        => new TargetFocus
        {
            Requeued = false,
            Reservation = preProcessingResult.Reservation,
            TargetEntity = activationRequest.EntityToTarget?.InstanceId,
            TargetTile = activationRequest.TileToTarget?.Point
        };

    protected override bool ExecutePostPaymentAndDetermineIfPaymentCompleted(TargetFocus focus)
    {
        if (focus.Reservation.IsReservedFor(Context.Session.Perspective!) is false)
        {
            if (focus.TargetEntity is not null)
                AddTargetedBy(Context.Entities.GetEntityById(focus.TargetEntity.Value));
            
            if (focus.TargetTile is not null)
                AddTargetedBy(Context.Map.GetTile(focus.TargetTile));
        }
        
        return Context.Resources.IsPaymentComplete(NonConsumableCost, focus.NonConsumableResourcesPaidSoFar);
    }

    protected override void ExecuteFocus(TargetFocus focus)
    {
        if (focus.TargetEntity is not null)
            RemoveTargetedBy(Context.Entities.GetEntityById(focus.TargetEntity.Value));
            
        if (focus.TargetTile is not null)
            RemoveTargetedBy(Context.Map.GetTile(focus.TargetTile));
        
        // Must be after clearing TargetedBy because validation may use this ability to check for
        // targeted ability condition.
        var effects = GetEffects((ActivationRequest)ToActivationRequest(focus, false)).ToList();
        var validationResult = AbilityValidator
            .With([new AbilityValidatorNode.EffectsValidatorsPass { Effects = effects }])
            .Validate();
        
        if (Log.DebugEnabled)
            Log.Info(nameof(TargetNode), nameof(ExecuteFocus), 
                $"{this} executing focus '{JsonConvert.SerializeObject(focus)}' effects with validation " +
                $"result '{JsonConvert.SerializeObject(validationResult)}'");
        
        if (validationResult.IsValid)
        {
            foreach (var effect in effects)
            {
                effect.ExecuteLast();
            }
            
            RemainingCooldown.ResetDuration();
        }
    }

    private IEnumerable<Vector2Int> GetTargetedPositions(ActivationRequest request)
    {
        var positions = new HashSet<Vector2Int>();
        
        if (request.TileToTarget is not null)
            positions.Add(request.TileToTarget.Position);

        if (request.EntityToTarget is not null)
        {
            foreach (var position in request.EntityToTarget.EntityOccupyingPositions)
            {
                positions.Add(position);
            }
        }
        
        return positions;
    }

    private IEnumerable<EffectChain> GetEffects(ActivationRequest request)
    {
        var initialTargets = new List<ITargetable>();
        
        if (request.TileToTarget is not null)
            initialTargets.Add(request.TileToTarget);
        
        if (request.EntityToTarget is not null)
            initialTargets.Add(request.EntityToTarget);
        
        foreach (var effectId in Effects)
        {
            var effects = new EffectChain(Context.Effects, effectId, initialTargets.ToCore(), OwnerActor.Player, 
                OwnerActor.Entity);
            yield return effects;
        }
    }
    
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

    /// <summary>
    /// Marks the target (node and core) as targeted by this ability.
    /// </summary>
    private void AddTargetedBy(ITargetable? target)
    {
        if (target is null)
            return;
        
        target.TargetedBy.Add(this);
        target.ToCore().TargetedBy.Add(Ability);
    }

    private void RemoveTargetedBy(ITargetable? target)
    {
        if (target is null)
            return;
        
        target.TargetedBy.Remove(this);
        target.ToCore().TargetedBy.Remove(Ability);
    }
}
