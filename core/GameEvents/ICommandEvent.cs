namespace LowAgeCore;

/// <summary>
/// A game event carrying out a player's command, so what applying it brings about is that player's doing (e.g. the
/// <see cref="EventLog"/> tells a player nothing new of their own commands). Implemented explicitly: it is no part of
/// the event's serialized shape.
/// </summary>
public interface ICommandEvent
{
    /// <summary>Whether the player commanded it, in the game as it is right before it is applied.</summary>
    bool IsCommandOf(Player player, GameWorld world);
}
