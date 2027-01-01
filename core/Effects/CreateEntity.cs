using LowAgeCommon;
using LowAgeCommon.Extensions;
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
/// Where something is in the way, all of this happens on the closest free tile within its
/// <see cref="Data.CreateEntity.FallbackDistance"/>.
/// </summary>
public class CreateEntity : Effect, IClassFromBlueprint<Data.CreateEntity>
{
    public new Data.CreateEntity Blueprint { get; }

    /// <summary>The tile of its target, or the one it falls back to when something is in the way there.</summary>
    private Tile? TargetTile => AimedTile is { } aimed && Blueprint.FallbackDistance > 0 && Fits(aimed) is false
        ? FallbackTile(aimed) ?? aimed
        : AimedTile;

    private Tile? AimedTile => FoundTargets.OfType<Tile>().FirstOrDefault()
                               ?? FoundTargets.OfType<Entity>().Select(EntityTileOf).FirstOrDefault();

    /// <summary>
    /// The closest tile within its fallback distance where it fits, on the same level if there is one (of equally close
    /// ones always the same, on every peer).
    /// </summary>
    private Tile? FallbackTile(Tile aimed) => new Data.Circle(Blueprint.FallbackDistance)
        .ToPositions(aimed.Position, Context.MapSize)
        .SelectMany(position => new[] { Context.Tiles.GetTile(position, false), Context.Tiles.GetTile(position, true) })
        .OfType<Tile>()
        .OrderBy(tile => tile.IsHighGroundTile != aimed.IsHighGroundTile)
        .ThenBy(tile => SquaredDistance(tile.Position, aimed.Position))
        .ThenBy(tile => tile.Position.Y)
        .ThenBy(tile => tile.Position.X)
        .FirstOrDefault(Fits);

    private static int SquaredDistance(Vector2Int a, Vector2Int b)
        => (a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y);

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

    /// <summary>In a dry run, it records what it would create where (see <see cref="DryRun.Created"/>).</summary>
    public override bool ActsInDryRun => true;

    /// <summary>What it would create, and the area it would cover (none when there is no tile, or nothing to create).</summary>
    public Creation? Planned
    {
        get
        {
            if (TargetTile is not { } tile || Created is not { } blueprint)
                return null;

            var area = blueprint switch
            {
                Data.Doodad doodad => DoodadArea(doodad, tile),
                Data.Structure structure => new Area(tile.Position, SizeOf(structure)),
                Data.Unit unit => new Area(tile.Position, Vector2Int.One * unit.Size),
                _ => new Area(tile.Position, Vector2Int.One)
            };
            return new Creation(blueprint, area, tile.IsHighGroundTile, InitiatorPlayer, InitiatorEntity);
        }
    }

    private Data.Entity? Created => DoodadToCreate ?? (Data.Entity?)UnitToCreate ?? StructureToCreate;

    private Vector2Int SizeOf(Data.Structure structure)
    {
        var footprint = new StructureFootprint(structure);
        for (var turns = IsometricRotation.BottomRight.CountTo(RotationOf(Replaced)); turns > 0; turns--)
            footprint.RotateClockwise();
        return footprint.Size;
    }

    public override bool Execute()
    {
        if (IsValidated is false || TargetTile is not { } tile)
            return false;

        if (History.DryRun is { } dryRun)
        {
            if (Planned is { } planned)
                dryRun.Create(planned);
            return true;
        }

        var replaced = Replaced;
        var rotation = RotationOf(replaced);
        if (Blueprint.TakesOverWork && replaced is Actor working
                                    && (UnitToCreate ?? (Data.Actor?)StructureToCreate) is { } replacement)
            Context.Host.KeepWork(working, replacement);
        if (replaced is not null)
            Context.Host.Destroy(replaced, History.SourceEntityOrNull, triggersOnDeathBehaviours: false);

        Entity created;
        if (DoodadToCreate is { } doodad)
            created = Context.Host.CreateDoodad(doodad, InitiatorPlayer, DoodadCentre(doodad, tile), tile.IsHighGroundTile,
                History);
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
    /// The unit or structure that wasn't created, and why: a player waits for it to appear, as for a doodad whose place
    /// they chose. Any other doodad left out is no news (e.g. where one of its type that can't stack lies already, as
    /// Pyre's flames on a tile it walks back over).
    /// </summary>
    public override string? RefusalToTell(ValidationResult refusal)
        => Created is { } blueprint && (blueprint is Data.Doodad is false || NeedsAFreePlace)
            ? $"{blueprint.DisplayName} couldn't be created: {refusal.Message}"
            : null;

    /// <summary>
    /// A doodad that occupies space created on a tile (not on an entity it then stands with) needs that place free, as
    /// anything standing there would.
    /// </summary>
    private bool NeedsAFreePlace => DoodadToCreate is { OccupiesSpace: true } && FoundTargets.OfType<Tile>().Any();

    protected override ValidationResult ValidateOwnRules()
    {
        if (DoodadToCreate is null && UnitToCreate is null && (StructureToCreate is null || Replaced is null))
            return ValidationResult.Invalid("Creating this is not implemented.");

        if (TargetTile is not { } tile)
            return ValidationResult.Invalid("There is no tile to create it on.");

        return Fits(tile)
            ? ValidationResult.Valid
            : ValidationResult.Invalid("There is something in the way already.");
    }

    private bool Fits(Tile tile) => DoodadToCreate is { } doodad
        ? DoodadFits(doodad, tile)
        : StructureToCreate is { } structure
            ? Context.Host.CanCreateStructureOn(structure, tile.Position, RotationOf(Replaced), Replaced)
            : UnitToCreate is { } unit
              && Context.Host.CanCreateUnitOn(unit, ClimbingOfCreated, InitiatorPlayer, tile, Replaced);

    private LowHighGroundConnector ClimbingOfCreated => MovementRules.Climbing(Context.Content.Behaviours
        .OfType<Data.Buff>()
        .Where(buff => Blueprint.InitialEntityBehaviours.Contains(buff.Id))
        .SelectMany(buff => buff.InitialModifications.OfType<ClimbingModification>()));

    private bool DoodadFits(Data.Doodad blueprint, Tile tile)
        => (NeedsAFreePlace is false || Context.Host.IsFree(
               new Area(tile.Position, Doodad.SizeOf(blueprint, InitiatorEntity)), tile.IsHighGroundTile))
           && Context.Tiles.GetTiles(DoodadArea(blueprint, tile).ToList(), tile.IsHighGroundTile)
               .OfType<Tile>()
               .SelectMany(covered => covered.GetDoodads())
               .All(there => Doodad.CanShareTile(blueprint, there.Blueprint,
                   InitiatorPlayer.Team.IsAllyTo(there.Player.Team)));

    private Area DoodadArea(Data.Doodad blueprint, Tile tile)
        => Doodad.AreaAround(DoodadCentre(blueprint, tile), Doodad.SizeOf(blueprint, InitiatorEntity), Context.MapSize);

    /// <summary>
    /// The tile, in the doodad's centre; one standing on a tile it needs free starts at that tile, as a unit would.
    /// </summary>
    private Vector2Int DoodadCentre(Data.Doodad blueprint, Tile tile)
    {
        if (NeedsAFreePlace is false)
            return tile.Position;

        var size = Doodad.SizeOf(blueprint, InitiatorEntity);
        return tile.Position + new Vector2Int(size.X / 2, size.Y / 2);
    }

    protected override IList<IFilterItem> GetFilters() => [];
}
