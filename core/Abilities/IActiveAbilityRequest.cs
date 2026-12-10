namespace LowAgeCore;

/// <summary>
/// A request to activate an active ability (by its owner's player, or rebuilt from a focus to cancel or requeue it).
/// </summary>
public interface IActiveAbilityRequest
{
    /// <summary>The focus is activated again after a phase (its action and resources were already reserved).</summary>
    bool IsRequeued { get; init; }

    bool UseConsumableResources { get; init; }
}

public sealed class InstantRequest : IActiveAbilityRequest
{
    public bool IsRequeued { get; init; }
    public bool UseConsumableResources { get; init; } = true;
}

public sealed class TargetRequest : IActiveAbilityRequest
{
    public bool IsRequeued { get; init; }
    public bool UseConsumableResources { get; init; } = true;
    public required Tile? Tile { get; init; }
    public required Entity? Entity { get; init; }
}

public sealed class BuildRequest : IActiveAbilityRequest
{
    public bool IsRequeued { get; init; }
    public required bool UseConsumableResources { get; init; }
    public required bool EntityAlreadyPlaced { get; init; }
    public required Entity? EntityToBuild { get; init; }
}

public sealed class ResearchRequest : IActiveAbilityRequest
{
    public bool IsRequeued { get; init; }
    public required bool UseConsumableResources { get; init; }
    public required ResearchId ResearchId { get; init; }
}

public sealed class ToggleRequest : IActiveAbilityRequest
{
    public bool IsRequeued { get; init; }
    public required bool UseConsumableResources { get; init; }
}
