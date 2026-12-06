using LowAgeData.Domain.Factions;
using MultipurposePathfinding;

namespace LowAgeCore.Players;

public class Player : IEquatable<Player>
{
    /// <summary>
    /// Used to represent multiplayer peer ID, should not be used to calculate equality in-game.
    /// </summary>
    public required int Id { get; init; }
    
    /// <summary>
    /// Used to calculate equality in-game.
    /// </summary>
    public required int StableId { get; set; }
    
    public required string Name { get; init; }
    public required FactionId Faction { get; set; }
    public required Team Team { get; set; }
    public required bool Ready { get; set; }
    public bool Defeated { get; set; }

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

    public override int GetHashCode()
    {
        return Id.GetHashCode();
    }
}