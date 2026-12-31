using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using Ability = LowAgeCore.Ability;

/// <summary>
/// View of a core <see cref="Core.Ability"/>: shows it (name, description, button, cooldown) and passes requests and
/// execution requests between the UI, the game events and the core ability.
/// Note: since visualisation in-game is not needed, this abstract class has no node/scene. 
/// </summary>
public abstract partial class AbilityNode : Node2D, INodeFromBlueprint<Data.Ability>, IAbilityNode
{
    public Guid InstanceId { get; set; } = Guid.NewGuid();
    public AbilityId Id { get; private set; } = null!;
    public string DisplayName { get; private set; } = null!;
    public string Description { get; private set; } = null!;
    public string? SpriteLocation { get; private set; }
    public TurnPhase TurnPhase { get; private set; } = null!;
    public IList<ResearchId> ResearchNeeded { get; private set; } = [];
    public ActorNode OwnerActor { get; protected set; } = null!;
    public EndsAtNode RemainingCooldown { get; private set; } = null!;
    public bool HasButton { get; private set; }
    public virtual bool IsUsedFromItsButton => true;
    public bool Disabled => Ability.Disabled;
    public Ability Ability { get; protected set; } = null!;

    protected IList<Payment> ConsumableCost => Ability.ConsumableCost;
    protected IList<Payment> NonConsumableCost => Ability.NonConsumableCost;
    protected GameContext Context => OwnerActor.Context;
    
    private Data.Ability Blueprint { get; set; } = null!;

    public void SetBlueprint(Data.Ability blueprint)
    {
        Blueprint = blueprint;
        Id = Blueprint.Id;
        DisplayName = Blueprint.DisplayName;
        Description = Blueprint.Description;
        SpriteLocation = VisualData.Instance.Of(Blueprint.Id)?.Look.Image;
        TurnPhase = Blueprint.TurnPhase;
        ResearchNeeded = Blueprint.ResearchNeeded;
        CoreViews.Register(Ability, this);
        RemainingCooldown = EndsAtNode.InstantiateAsChild(Ability.Cooldown, this, OwnerActor);
        HasButton = Blueprint.HasButton;
    }

    /// <summary>
    /// What the ability itself costs and how long that takes, or how far it got while it is activated (only its player
    /// learns that); empty when it costs nothing.
    /// </summary>
    public string GetCostText()
    {
        if (Blueprint.Cost.Count == 0)
            return string.Empty;

        var text = $"Cost: {Context.Resources.StringifyResources(Blueprint.Cost)}.";
        if (OwnerActor.Player.Equals(Players.Instance.Current) is false)
            return text;

        if (Ability.Progress is { } progress)
            return progress.Cost.Any() ? $"{text}\n\nIn progress: will finish in {GetProductionText(progress)}." : text;

        return Ability.TurnsNeeded is { } turns
            ? $"{text} With the current income it will take " +
              $"{(turns == int.MaxValue ? "too long" : $"{turns} turn(s) to produce")}."
            : text;
    }

    /// <summary>The turns left and the production they come from.</summary>
    protected string GetProductionText(Core.AbilityProgress progress)
    {
        var resources = Context.Resources;
        var income = resources.GetNonConsumableResources(resources.GetActualPlayerIncome(OwnerActor.Player, 1f, 1))
            .Where(payment => progress.Cost.Any(cost => cost.Resource.Equals(payment.Resource)))
            .ToList();
        var remaining = resources.SubtractResources(progress.Cost, progress.PaidSoFar, true);
        var turns = progress.TurnsLeft == int.MaxValue ? "too many" : progress.TurnsLeft.ToString();
        return $"{turns} turns (with a combined production of {resources.StringifyResources(income)}, which is used to " +
               $"cover the remaining {resources.StringifyResources(remaining)} production)";
    }

    public virtual void SetDisabled(bool disabled) => Ability.SetDisabled(disabled);

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj is not IAbilityNode other) return false;
        
        return Id.Equals(other.Id) 
               && OwnerActor.InstanceId.Equals(other.OwnerActor.InstanceId);
    }
    
    [SuppressMessage("ReSharper", "NonReadonlyMemberInGetHashCode")]
    public override int GetHashCode() => HashCode.Combine(Id, OwnerActor.InstanceId);

    public override string ToString() => $"{Blueprint.DisplayName} ability of {OwnerActor}";
}
