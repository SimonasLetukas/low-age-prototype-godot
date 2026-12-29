namespace LowAgeCore;

/// <summary>A part of a damage somebody else takes (<see cref="Data.InterceptDamage.ShareWith"/>).</summary>
public readonly record struct Share(Entity To, int Amount, DamageType Type);
