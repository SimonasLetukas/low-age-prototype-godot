using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Carries out the operations of core effects on the game's core entities and map (shown by its view).
/// </summary>
/// <param name="createEntity">Creates and sets up an entity (see <see cref="Game.CreateEntity"/>).</param>
/// <param name="movement">The game's movement rules (pushes).</param>
/// <param name="collisions">The game's collisions (what doodads do to who enters them).</param>
/// <param name="registry">The game's entities (the creation token of a created unit).</param>
public sealed class EffectHost(Blueprint content, SharedRandom random, Func<GameMap> map, Func<IMapView> view,
    Func<Data.Entity, Player, Guid, IList<Payment>, Entity> createEntity, Func<Movement> movement,
    Func<Collisions> collisions, Func<EntityRegistry> registry) : IEffectHost
{
    public (int Damage, bool IsLethal) ReceiveDamage(Entity target, Actor source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation, ActorStats? dealtWith = null, DryRun? dryRun = null)
        => target.Vitals!.ReceiveDamage(source, amount, type, ignoreArmour, ignoreShields, isSimulation, dealtWith, dryRun);

    public void Heal(Entity target, int amount, bool isShields) => target.Vitals!.Heal(amount, isShields);

    public void Destroy(Entity target, Entity? source, bool triggersOnDeathBehaviours)
        => target.Destroy(source, triggersOnDeathBehaviours);

    public void Depart(Entity target, Entity? source, Ability? through) => target.Depart(source, through);

    public void AddBehaviours(Entity target, IEnumerable<BehaviourId> behaviours, EffectChain history,
        Entity? belongsTo = null) => target.AddBehaviours(behaviours, history, content, belongsTo);

    public IList<Tile> GetAttackTargetTiles(Actor attacker, AttackType attackType)
        => attacker.GetAttackTargetTiles(attackType, map());

    public Doodad CreateDoodad(Data.Doodad blueprint, Player player, Vector2Int centre, bool isOnHighGround, 
        EffectChain createdBy)
    {
        var doodad = (Doodad)createEntity(blueprint, player, random.NextGuid(), []);
        doodad.CreateAround(centre, isOnHighGround, map().Size, createdBy);
        doodad.ForceCandidate(doodad.PrimaryPosition, 0);
        doodad.TryPlace();
        return doodad;
    }

    public bool IsFree(LowAgeCommon.Area area, bool isOnHighGround) => map().IsFree(area, isOnHighGround);

    public Unit CreateUnit(Data.Unit blueprint, Player player, Tile tile, EffectChain createdBy)
    {
        var token = registry().NextCreationToken();
        var unit = (Unit)createEntity(blueprint, player, random.NextGuid(), []);
        unit.CreateAt(tile, createdBy);
        unit.ForceCandidate(unit.PrimaryPosition, token);
        unit.TryPlace();
        view().ShowCreated(unit);
        return unit;
    }

    public bool CanCreateUnitOn(Data.Unit blueprint, MultipurposePathfinding.LowHighGroundConnector climbing,
        Player player, Tile tile, Entity? replacing = null)
        => map().CanStandOn(blueprint, climbing, player, tile, replacing);

    public Structure CreateStructure(Data.Structure blueprint, Player player, Vector2Int position,
        IsometricRotation rotation, EffectChain createdBy)
    {
        var token = registry().NextCreationToken();
        var structure = (Structure)createEntity(blueprint, player, random.NextGuid(), []);
        structure.CreateAt(position, rotation, createdBy);
        structure.ForceCandidate(position, token);
        structure.TryPlace();
        view().ShowCreated(structure);
        return structure;
    }

    public bool CanCreateStructureOn(Data.Structure blueprint, Vector2Int position, IsometricRotation rotation,
        Entity? replacing = null) => map().CanStandOn(blueprint, position, rotation, replacing);

    public void KeepWork(Actor of, Data.Actor forReplacement) => of.KeepWorkFor(forReplacement);

    public void AnnounceReplacement(Entity replaced, Entity by, bool takesOverWork = false)
    {
        if (takesOverWork && replaced is Actor from && by is Actor to)
        {
            to.TakeOverWork(from);
            registry().SetSuccessor(from, to);
        }

        registry().RaiseEntityReplaced(replaced, by);
    }

    public void ReplaceAbility(Actor actor, Ability replaced, Data.Ability by) => actor.ReplaceAbility(replaced, by);

    public ValidationResult CanTether(Data.Tether tether, Entity owner, Entity source)
        => movement().CanTether(tether, owner, source);

    public void JoinTether(Data.Tether tether, Entity owner, Entity source)
        => movement().JoinTether(tether, owner, source);

    public void Reserve(Reservation reservation) => map().Reserve(reservation, view());

    public void Release(Reservation reservation) => map().Release(reservation, view());

    public bool CanStandOn(Unit unit, Tile tile) => map().CanStandOn(unit, tile);

    public void Teleport(Unit unit, Tile to) => map().TeleportUnit(unit, to, view());

    public bool Push(Entity entity, Vector2Int direction, int length) => movement().Push(entity, direction, length);

    public PushPlan? PlanPush(Entity entity, Vector2Int direction, int length,
        IReadOnlyCollection<MultipurposePathfinding.MovedEntity> moved)
        => movement().PlanPush(entity, direction, length, moved) is { } path
            ? new PushPlan(path, movement().Carried(entity, path))
            : null;

    public IList<Search> CollisionsOnEntering(Entity entity, IReadOnlyCollection<Tile> tiles)
        => collisions().SearchesOnEntering(entity, tiles);
}
