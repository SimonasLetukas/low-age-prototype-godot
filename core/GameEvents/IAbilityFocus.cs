namespace LowAgeCore.Events;

/// <summary>
/// Marker for an ability's focus (what an activation targets), serialized inside
/// <see cref="AbilityExecutionRequestedEvent"/>. Implementations live with their ability (e.g. <c>BuildNode+Focus</c>)
/// and are discovered by <see cref="GameEventTypeBinder"/>.
/// </summary>
public interface IAbilityFocus;
