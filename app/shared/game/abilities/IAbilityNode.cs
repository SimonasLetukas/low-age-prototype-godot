using System;
using System.Collections.Generic;

public interface IAbilityNode
{
    Guid InstanceId { get; set; }
    AbilityId Id { get; }
    string DisplayName { get; }
    string Description { get; }
    string? SpriteLocation { get; }
    TurnPhase TurnPhase { get; }
    IList<ResearchId> ResearchNeeded { get; }
    ActorNode OwnerActor { get; }
    EndsAtNode RemainingCooldown { get; } 
    bool HasButton { get; }

    /// <summary>Whether its button is for using it, not only to read about it (e.g. a passive's).</summary>
    bool IsUsedFromItsButton { get; }

    bool Disabled { get; }
    Core.Ability Ability { get; }

    /// <inheritdoc cref="AbilityNode.GetCostText"/>
    string GetCostText();

    void SetDisabled(bool disabled);
}