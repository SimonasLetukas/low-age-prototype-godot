using LowAgeCommon;
using MultipurposePathfinding;

namespace LowAgeCore;

/// <summary>
/// Creates an entity of the initiator's player where its target is, complete at once, keeping this chain as the one
/// that created it (<see cref="Entity.CreatedBy"/>), with its initial behaviours applied by this chain:
/// <list type="bullet">
/// <item>a doodad in its centre, on its level: a target tile, or the centre of a target entity, as a doodad of the
/// entity's size would have it (so one of that size covers the entity, see <see cref="Doodad.AreaAround"/>; by default
/// the initiator itself, see <see cref="Data.CreateEntity"/>). It can't be created where another doodad on that level
/// doesn't share its tile (<see cref="Doodad.CanShareTile"/>);</item>
/// <item>a unit with its primary tile on the target tile (on its level) or on a target entity's primary tile, where a
/// unit of its size and player could stand, climbing as the initial behaviours make it climb
/// (<see cref="IEffectHost.CanCreateUnitOn"/>; so never on the entity itself).
/// Unlike a built one it has no cost, help or progress: it is born at once.</item>
/// </list>
/// Creating structures is not implemented.
/// </summary>
public class CreateEntity : Effect, IClassFromBlueprint<Data.CreateEntity>
{
    public new Data.CreateEntity Blueprint { get; }

    private Tile? TargetTile => FoundTargets.OfType<Tile>().FirstOrDefault()
                                ?? FoundTargets.OfType<Entity>().Select(EntityTileOf).FirstOrDefault();

    private Tile? EntityTileOf(Entity entity) => UnitToCreate is not null
        ? Context.Tiles.GetTile(entity.PrimaryPosition, entity.IsOnHighGround)
        : Context.Tiles.GetTile(entity.PrimaryPosition + new Vector2Int(entity.Size.X / 2, entity.Size.Y / 2),
            entity.IsOnHighGround);

    private Data.Doodad? DoodadToCreate => Context.Content.Entities.Doodads
        .FirstOrDefault(doodad => doodad.Id.Equals(Blueprint.EntityToCreate));

    private Data.Unit? UnitToCreate => Context.Content.Entities.Units
        .FirstOrDefault(unit => unit.Id.Equals(Blueprint.EntityToCreate));

    public CreateEntity(Data.CreateEntity blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute()
    {
        if (IsValidated is false || TargetTile is not { } tile)
            return false;

        Entity created;
        if (DoodadToCreate is { } doodad)
            created = Context.Host.CreateDoodad(doodad, InitiatorPlayer, tile.Position, tile.IsHighGroundTile, History);
        else if (UnitToCreate is { } unit)
            created = Context.Host.CreateUnit(unit, InitiatorPlayer, tile, History);
        else
            return false;

        Context.Host.AddBehaviours(created, Blueprint.InitialEntityBehaviours, History);
        return true;
    }

    /// <summary>What wasn't created, and why.</summary>
    public override string? RefusalToTell(ValidationResult refusal)
        => $"{(DoodadToCreate?.DisplayName ?? UnitToCreate?.DisplayName ?? Blueprint.EntityToCreate.ToString())} " +
           $"couldn't be created: {refusal.Message}";

    protected override ValidationResult ValidateOwnRules()
    {
        if (DoodadToCreate is null && UnitToCreate is null)
            return ValidationResult.Invalid("Creating this is not implemented.");

        if (TargetTile is not { } tile)
            return ValidationResult.Invalid("There is no tile to create it on.");

        var fits = DoodadToCreate is { } doodad
            ? DoodadFits(doodad, tile)
            : Context.Host.CanCreateUnitOn(UnitToCreate!, ClimbingOfCreated, InitiatorPlayer, tile);

        return fits
            ? ValidationResult.Valid
            : ValidationResult.Invalid("There is something in the way already.");
    }

    private LowHighGroundConnector ClimbingOfCreated => MovementRules.Climbing(Context.Content.Behaviours
        .OfType<Data.Buff>()
        .Where(buff => Blueprint.InitialEntityBehaviours.Contains(buff.Id))
        .SelectMany(buff => buff.InitialModifications.OfType<ClimbingModification>()));

    private bool DoodadFits(Data.Doodad blueprint, Tile tile) => Context.Tiles
        .GetTiles(Doodad.AreaAround(tile.Position, blueprint.Size, Context.MapSize).ToList(), tile.IsHighGroundTile)
        .OfType<Tile>()
        .SelectMany(covered => covered.GetDoodads())
        .All(there => Doodad.CanShareTile(blueprint, there.Blueprint,
            InitiatorPlayer.Team.IsAllyTo(there.Player.Team)));

    protected override IList<IFilterItem> GetFilters() => [];
}
