using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// Creates an entity of the initiator's player where its target is, complete at once, keeping this chain as the one
/// that created it (<see cref="Entity.CreatedBy"/>), with its initial behaviours applied by this chain:
/// <list type="bullet">
/// <item>a doodad in its centre, on its level: a target tile, or the centre of a target entity, as a doodad of the
/// entity's size would have it (so one of that size covers the entity, see <see cref="Doodad.AreaAround"/>; by default
/// the initiator itself, see <see cref="Data.CreateEntity"/>). It can't be created where another of its type on that level
/// doesn't share its tile (<see cref="Doodad.CanShareTile"/>);</item>
/// <item>a unit with its primary tile on the target tile (on its level) or on a target entity's primary tile, where a
/// unit of its size and player could stand, climbing as the initial behaviours make it climb
/// (<see cref="IEffectHost.CanCreateUnitOn"/>; so never on the entity itself, unless it replaces it).
/// Unlike a built one it has no cost, help or progress: it is born at once.</item>
/// </list>
/// Replacing (<see cref="Data.CreateEntity.Replaces"/>), the unit or structure may stand where its target entity stands as
/// if that one weren't there; executed, the replaced entity is destroyed without its on-death behaviours, then the other is
/// created on its primary tile (a structure turned as it was), with its work when the data says so
/// (<see cref="Data.CreateEntity.TakesOverWork"/>), and everyone is told (<see cref="IEffectHost.AnnounceReplacement"/>).
/// Creating a structure that replaces nothing is not implemented (refused by a content check).
/// </summary>
public class CreateEntity : Effect, IClassFromBlueprint<Data.CreateEntity>
{
    public new Data.CreateEntity Blueprint { get; }

    private Tile? TargetTile => FoundTargets.OfType<Tile>().FirstOrDefault()
                                ?? FoundTargets.OfType<Entity>().Select(EntityTileOf).FirstOrDefault();

    /// <summary>
    /// Where on the entity it creates: a unit or a structure on the tile of its point, a doodad on the tile it stands on in its centre,
    /// at that tile's level (a larger unit may stand on both, see <see cref="TileGrid.GetOccupiedTiles"/>).
    /// </summary>
    private Tile? EntityTileOf(Entity entity) => DoodadToCreate is null
        ? Context.Tiles.GetTileOf(entity)
        : Context.Tiles.GetOccupiedTiles(entity).FirstOrDefault(tile => tile.Position.Equals(
            entity.PrimaryPosition + new Vector2Int(entity.Size.X / 2, entity.Size.Y / 2)));

    private Data.Doodad? DoodadToCreate => Context.Content.Entities.Doodads
        .FirstOrDefault(doodad => doodad.Id.Equals(Blueprint.EntityToCreate));

    private Data.Unit? UnitToCreate => Context.Content.Entities.Units
        .FirstOrDefault(unit => unit.Id.Equals(Blueprint.EntityToCreate));

    private Data.Structure? StructureToCreate => Context.Content.Entities.Structures
        .FirstOrDefault(structure => structure.Id.Equals(Blueprint.EntityToCreate));

    public CreateEntity(Data.CreateEntity blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    /// <summary>The entity a replacing creation takes the place of (none when it doesn't replace).</summary>
    private Entity? Replaced => Blueprint.Replaces ? FoundTargets.OfType<Entity>().FirstOrDefault() : null;

    public override bool Execute()
    {
        if (IsValidated is false || TargetTile is not { } tile)
            return false;

        var replaced = Replaced;
        var rotation = RotationOf(replaced);
        if (Blueprint.TakesOverWork && replaced is Actor working
                                    && (UnitToCreate ?? (Data.Actor?)StructureToCreate) is { } replacement)
            Context.Host.KeepWork(working, replacement);
        if (replaced is not null)
            Context.Host.Destroy(replaced, History.SourceEntityOrNull, triggersOnDeathBehaviours: false);

        Entity created;
        if (DoodadToCreate is { } doodad)
            created = Context.Host.CreateDoodad(doodad, InitiatorPlayer, tile.Position, tile.IsHighGroundTile, History);
        else if (UnitToCreate is { } unit)
            created = Context.Host.CreateUnit(unit, InitiatorPlayer, tile, History);
        else if (StructureToCreate is { } structure)
            created = Context.Host.CreateStructure(structure, InitiatorPlayer, tile.Position, rotation, History);
        else
            return false;

        Context.Host.AddBehaviours(created, Blueprint.InitialEntityBehaviours, History,
            EntityOfChain(Blueprint.BehaviourOwner));
        if (replaced is not null)
            Context.Host.AnnounceReplacement(replaced, created, Blueprint.TakesOverWork);
        return true;
    }

    private static IsometricRotation RotationOf(Entity? entity)
        => entity is Actor actor ? actor.Rotation : IsometricRotation.BottomRight;

    /// <summary>
    /// The unit or structure that wasn't created, and why: a player waits for it to appear. A doodad left out is no news (e.g.
    /// where one of its type that can't stack lies already, as Pyre's flames on a tile it walks back over).
    /// </summary>
    public override string? RefusalToTell(ValidationResult refusal)
        => (UnitToCreate ?? (Data.Actor?)StructureToCreate) is { } actor
        ? $"{actor.DisplayName} couldn't be created: {refusal.Message}"
        : null;

    protected override ValidationResult ValidateOwnRules()
    {
        if (DoodadToCreate is null && UnitToCreate is null && (StructureToCreate is null || Replaced is null))
            return ValidationResult.Invalid("Creating this is not implemented.");

        if (TargetTile is not { } tile)
            return ValidationResult.Invalid("There is no tile to create it on.");

        var fits = DoodadToCreate is { } doodad
            ? DoodadFits(doodad, tile)
            : StructureToCreate is { } structure
                ? Context.Host.CanCreateStructureOn(structure, tile.Position, RotationOf(Replaced), Replaced)
                : Context.Host.CanCreateUnitOn(UnitToCreate!, ClimbingOfCreated, InitiatorPlayer, tile, Replaced);

        return fits
            ? ValidationResult.Valid
            : ValidationResult.Invalid("There is something in the way already.");
    }

    private LowHighGroundConnector ClimbingOfCreated => MovementRules.Climbing(Context.Content.Behaviours
        .OfType<Data.Buff>()
        .Where(buff => Blueprint.InitialEntityBehaviours.Contains(buff.Id))
        .SelectMany(buff => buff.InitialModifications.OfType<ClimbingModification>()));

    private bool DoodadFits(Data.Doodad blueprint, Tile tile) => Context.Tiles
        .GetTiles(Doodad.AreaAround(tile.Position, Doodad.SizeOf(blueprint, InitiatorEntity), Context.MapSize).ToList(),
            tile.IsHighGroundTile)
        .OfType<Tile>()
        .SelectMany(covered => covered.GetDoodads())
        .All(there => Doodad.CanShareTile(blueprint, there.Blueprint,
            InitiatorPlayer.Team.IsAllyTo(there.Player.Team)));

    protected override IList<IFilterItem> GetFilters() => [];
}
