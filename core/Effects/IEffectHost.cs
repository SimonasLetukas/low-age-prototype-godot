using System.Collections.Generic;

namespace LowAgeCore;

/// <summary>
/// Operations effects perform on entities that are still carried out by the engine layer (they involve behaviour
/// nodes, notifications and destruction of views). Moves into the core with the entity lifecycle.
/// </summary>
public interface IEffectHost
{
    /// <summary>The damage pipeline of the target: type resolution, interception, armour, shields, health.</summary>
    (int Damage, bool IsLethal) ReceiveDamage(Entity target, Actor source, int amount, DamageType type,
        bool ignoreArmour, bool ignoreShields, bool isSimulation, ActorStats? dealtWith = null, DryRun? dryRun = null);

    void Heal(Entity target, int amount, bool isShields);

    void Destroy(Entity target, Entity? source, bool triggersOnDeathBehaviours);

    /// <summary>The entity leaves the game without dying (see <see cref="Entity.Depart"/>).</summary>
    void Depart(Entity target, Entity? source, Ability? through);

    /// <param name="belongsTo">Whose they are, for those that allow an owner (see <see cref="Behaviour.BelongsTo"/>).</param>
    void AddBehaviours(Entity target, IEnumerable<BehaviourId> behaviours, EffectChain history,
        Entity? belongsTo = null);

    /// <summary>The tiles the attacker's attack of the type reaches (see <see cref="Actor.GetAttackTargetTiles"/>).</summary>
    IList<Tile> GetAttackTargetTiles(Actor attacker, AttackType attackType);

    /// <summary>Whether something occupying space could be put on the area right away (<see cref="GameMap.IsFree"/>).</summary>
    bool IsFree(LowAgeCommon.Area area, bool isOnHighGround);

    /// <summary>
    /// Creates a doodad of the player around the position (see <see cref="Doodad.AreaAround"/>), on the level given,
    /// complete at once, as the last effect of the chain. Its id comes from the game's random source, so this is only
    /// called while effects execute (every peer does).
    /// </summary>
    Doodad CreateDoodad(Data.Doodad blueprint, Player player, LowAgeCommon.Vector2Int centre, bool isOnHighGround, 
        EffectChain createdBy);

    /// <summary>
    /// Creates a unit of the player on the tile (its primary tile, on the tile's level), placed and complete at once,
    /// as the last effect of the chain. Its id comes from the game's random source, so this is only called while
    /// effects execute (every peer does).
    /// </summary>
    Unit CreateUnit(Data.Unit blueprint, Player player, Tile tile, EffectChain createdBy);

    /// <summary>
    /// Whether a unit of the blueprint and the player, climbing so, could be created on the tile (see
    /// <see cref="GameMap.CanStandOn(Data.Unit, MultipurposePathfinding.LowHighGroundConnector, Player, Tile,
    /// Entity?)"/>),
    /// as if the entity it would replace, if any, weren't there.
    /// </summary>
    bool CanCreateUnitOn(Data.Unit blueprint, MultipurposePathfinding.LowHighGroundConnector climbing, Player player,
        Tile tile, Entity? replacing = null);

    /// <summary>
    /// Creates a structure of the player with its primary tile at the position, turned so, placed and complete at once, as
    /// the last effect of the chain. Its id comes from the game's random source, so this is only called while effects
    /// execute (every peer does).
    /// </summary>
    Structure CreateStructure(Data.Structure blueprint, Player player, LowAgeCommon.Vector2Int position,
        IsometricRotation rotation, EffectChain createdBy);

    /// <summary>
    /// Whether a structure of the blueprint could be created there, turned so (see
    /// <see cref="GameMap.CanStandOn(Data.Structure, LowAgeCommon.Vector2Int, IsometricRotation, Entity?)"/>), as if the
    /// entity it would replace, if any, weren't there.
    /// </summary>
    bool CanCreateStructureOn(Data.Structure blueprint, LowAgeCommon.Vector2Int position, IsometricRotation rotation,
        Entity? replacing = null);

    /// <summary>
    /// What the actor works on waits for the one about to replace it (<see cref="Actor.KeepWorkFor"/>).
    /// </summary>
    void KeepWork(Actor of, Data.Actor forReplacement);

    /// <summary>
    /// The entity took another's place: with the work kept for it, if any (<see cref="Actor.TakeOverWork"/>; executions
    /// still on their way to the replaced one are its too), and everyone is told
    /// (<see cref="EntityRegistry.EntityReplaced"/>).
    /// </summary>
    void AnnounceReplacement(Entity replaced, Entity by, bool takesOverWork = false);

    /// <summary>Turns the actor's ability into another (see <see cref="Actor.ReplaceAbility"/>).</summary>
    void ReplaceAbility(Actor actor, Ability replaced, Data.Ability by);

    /// <summary>
    /// Whether a tether of the blueprint may take hold of the owner, tied to the source (see
    /// <see cref="Movement.CanTether"/>).
    /// </summary>
    ValidationResult CanTether(Data.Tether tether, Entity owner, Entity source);

    /// <summary>
    /// The one coming within the leash of a tether of the blueprint between the owner and the source does so (see
    /// <see cref="Movement.JoinTether"/>).
    /// </summary>
    void JoinTether(Data.Tether tether, Entity owner, Entity source);

    /// <summary>Holds tiles for an entity coming there (see <see cref="GameMap.Reserve"/>).</summary>
    void Reserve(Reservation reservation);

    void Release(Reservation reservation);

    /// <summary>Whether the unit could be on the tile right away (see <see cref="GameMap.CanStandOn"/>).</summary>
    bool CanStandOn(Unit unit, Tile tile);

    /// <summary>Moves the unit to the tile at once (see <see cref="GameMap.TeleportUnit"/>).</summary>
    void Teleport(Unit unit, Tile to);

    /// <summary>
    /// Pushes the entity steps towards the direction, spending nothing (see <see cref="Movement.Push"/>); whether
    /// something stopped it.
    /// </summary>
    bool Push(Entity entity, LowAgeCommon.Vector2Int direction, int length);

    /// <summary>
    /// Where a push would take the entity, with the entities given as moved where they were moved to, and what it
    /// would drag (see <see cref="Movement.PlanPush"/>); none when it stands on no tile.
    /// </summary>
    PushPlan? PlanPush(Entity entity, LowAgeCommon.Vector2Int direction, int length,
        IReadOnlyCollection<MultipurposePathfinding.MovedEntity> moved);

    /// <summary>
    /// The collision searches of the doodads acting on the entity entering the tiles (see
    /// <see cref="Collisions.ActingOnEntering"/>), each ready to run on it.
    /// </summary>
    IList<Search> CollisionsOnEntering(Entity entity, IReadOnlyCollection<Tile> tiles);
}
