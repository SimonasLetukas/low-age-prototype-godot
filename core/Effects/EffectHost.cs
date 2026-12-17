namespace LowAgeCore;

/// <summary>
/// Carries out the operations of core effects on the game's core entities and map (shown by its view).
/// </summary>
public sealed class EffectHost(Blueprint content, Func<GameMap> map, Func<IMapView> view) : IEffectHost
{
    public (int Damage, bool IsLethal) ReceiveDamage(Actor target, Actor source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation)
        => target.ReceiveDamage(source, amount, type, ignoreArmour, ignoreShields, isSimulation);

    public void Heal(Actor target, int amount, bool isShields) => target.Heal(amount, isShields);

    public void Destroy(Entity target, Entity? source, bool triggersOnDeathBehaviours)
        => target.Destroy(source, triggersOnDeathBehaviours);

    public void AddBehaviours(Entity target, IEnumerable<BehaviourId> behaviours, EffectChain history)
        => target.AddBehaviours(behaviours, history, content);

    public void Reserve(Reservation reservation) => map().Reserve(reservation, view());

    public void Release(Reservation reservation) => map().Release(reservation, view());

    public bool CanStandOn(Unit unit, Tile tile) => map().CanStandOn(unit, tile);

    public void Teleport(Unit unit, Tile to) => map().TeleportUnit(unit, to, view());
}
