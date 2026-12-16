using MultipurposePathfinding;

namespace LowAgeCore;

public class Player : IEquatable<Player>
{
    /// <summary>
    /// Used to represent multiplayer peer ID, should not be used to calculate equality in-game.
    /// </summary>
    public required int Id { get; init; }
    
    /// <summary>
    /// Used to calculate equality (and hash code) in-game. Only changed in the lobby (selecting the original player of
    /// a saved game) — never while the player is a key in a hashed collection.
    /// </summary>
    public required int StableId { get; set; }
    
    public required string Name { get; init; }
    public required FactionId Faction { get; set; }
    public required Team Team { get; set; }
    public required bool Ready { get; set; }

    /// <summary>
    /// Played by the computer (an AI seat): its <see cref="Id"/> is no network peer's, and it is always ready.
    /// </summary>
    public bool IsAi { get; init; }

    public bool Equals(Player? other)
    {
        if (other is null) return false;
        if (ReferenceEquals(this, other)) return true;
        return StableId == other.StableId;
    }

    public override bool Equals(object? obj)
    {
        if (obj is null) return false;
        if (ReferenceEquals(this, obj)) return true;
        if (obj.GetType() != GetType()) return false;
        return Equals((Player)obj);
    }

    /// <summary>
    /// Must be consistent with <see cref="Equals(Player?)"/>: based on <see cref="StableId"/>, not the peer
    /// <see cref="Id"/>, which differs for the same player after reconnecting or loading a saved game.
    /// </summary>
    public override int GetHashCode() => StableId.GetHashCode();
}