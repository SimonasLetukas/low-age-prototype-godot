namespace LowAgeCore;

/// <summary>For how long a player doesn't want to be asked about an actor in the planning phase (<see cref="LocalPlayer.SleepOf"/>).</summary>
public enum Sleep
{
    None,
    /// <summary>Until the next planning phase.</summary>
    ThisTurn,
    /// <summary>Until the player wakes it.</summary>
    ForGood
}
