namespace LowAgeCore;

/// <summary>
/// An entity left the game without dying (<see cref="Data.Destroy.IgnoreOnDeath"/>), e.g. to operate a machine.
/// </summary>
/// <param name="Through">The ability that took it out of the game (none when no ability started the effects).</param>
public sealed record Departure(Ability? Through);
