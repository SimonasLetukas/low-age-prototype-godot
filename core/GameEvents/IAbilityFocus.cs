namespace LowAgeCore.Events;

/// <summary>
/// Marker for an ability's focus (what an activation targets), serialized inside
/// <see cref="AbilityExecutionRequestedEvent"/>. Implementations live with their ability (as a nested <c>Focus</c>
/// class) and are discovered by <see cref="GameEventTypeBinder"/> in the assemblies it is given.
/// </summary>
public interface IAbilityFocus;
