using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Creates a doodad of the initiator's player where its target is (in its centre, on its level): a target tile, or the
/// centre of a target entity, as a doodad of the entity's size would have it (so one of that size covers the entity, see
/// <see cref="Doodad.AreaAround"/>; by default the initiator itself, see <see cref="Data.CreateEntity"/>). It is
/// complete at once, with its initial behaviours applied by this chain, and can't be created where another doodad on
/// that level doesn't share its tile (<see cref="Doodad.CanShareTile"/>). Creating units and structures is not
/// implemented.
/// </summary>
public class CreateEntity : Effect, IClassFromBlueprint<Data.CreateEntity>
{
    public new Data.CreateEntity Blueprint { get; }

    private Tile? TargetTile => FoundTargets.OfType<Tile>().FirstOrDefault()
                                ?? FoundTargets.OfType<Entity>().Select(CentreTileOf).FirstOrDefault();

    private Tile? CentreTileOf(Entity entity) => Context.Tiles.GetTile(entity.PrimaryPosition 
        + new Vector2Int(entity.Size.X / 2, entity.Size.Y / 2), entity.IsOnHighGround);

    private Data.Doodad? DoodadToCreate => Context.Content.Entities.Doodads
        .FirstOrDefault(doodad => doodad.Id.Equals(Blueprint.EntityToCreate));

    public CreateEntity(Data.CreateEntity blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute()
    {
        if (IsValidated is false || TargetTile is not { } tile || DoodadToCreate is not { } blueprint)
            return false;

        var doodad = Context.Host.CreateDoodad(blueprint, InitiatorPlayer, tile.Position, tile.IsHighGroundTile, 
            History);
        Context.Host.AddBehaviours(doodad, Blueprint.InitialEntityBehaviours, History);
        return true;
    }

    protected override ValidationResult ValidateOwnRules()
    {
        if (DoodadToCreate is not { } blueprint)
            return ValidationResult.Invalid("Creating this is not implemented.");

        if (TargetTile is not { } tile)
            return ValidationResult.Invalid("There is no tile to create it on.");

        var canShareTiles = Context.Tiles
            .GetTiles(Doodad.AreaAround(tile.Position, blueprint.Size, Context.MapSize).ToList(), tile.IsHighGroundTile)
            .OfType<Tile>()
            .SelectMany(covered => covered.GetDoodads())
            .All(there => Doodad.CanShareTile(blueprint, there.Blueprint,
                InitiatorPlayer.Team.IsAllyTo(there.Player.Team)));

        return canShareTiles
            ? ValidationResult.Valid
            : ValidationResult.Invalid("There is something in the way already.");
    }

    protected override IList<IFilterItem> GetFilters() => [];
}
