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
    bool Disabled { get; }
    Core.Ability Ability { get; }

    void SetDisabled(bool disabled);
    ValidationResult Activate(IAbilityActivationRequest request);
    void OnExecutionRequested(IAbilityFocus focus);
}