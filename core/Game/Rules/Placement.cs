using LowAgeCommon;

namespace LowAgeCore;

/// <summary>
/// Placing entities: this peer's candidates (its starting entities and its player's placements), their cancellation,
/// the server's confirmations and rejections, and placed entities occupying their tiles.
/// </summary>
public sealed class Placement
{
    private readonly GameWorld _world;
    private readonly Func<Masks> _masks;

    /// <summary>The candidates off the map now (see <see cref="LiftCandidates"/>).</summary>
    private readonly List<LiftedCandidate> _lifted = [];

    public Placement(GameWorld world, Func<Masks> masks)
    {
        _world = world;
        _masks = masks;
        world.Entities.Added += OnEntityAdded;
        world.Entities.EntityPlaced += OnEntityPlaced;
    }

    /// <summary>
    /// This peer's entity becomes a candidate where it stands: its placement is requested from the server and it
    /// occupies its tiles meanwhile. An entity that is not validly placed is destroyed.
    /// </summary>
    /// <returns>Whether it became a candidate.</returns>
    public bool PlaceCandidate(Entity entity)
    {
        if (entity.TryBecomeCandidate() is false)
            return false;

        _world.Request(entity.ToPlacementRequest());
        var view = _world.RequiredMapView;
        view.ShowCandidate(entity);
        StandWherePlaced(entity);
        view.ShowOccupation(entity, _world.RequiredMap.AddOccupation(entity));
        return true;
    }

    /// <summary>
    /// A unit placed (as a candidate, or confirmed) stands on the highest tile at its position, where its placement was
    /// judged (<see cref="GameMap.CanStandWhereItIs"/>), e.g. onto a tower's high ground. A unit an effect creates
    /// stands where the effect put it.
    /// </summary>
    private void StandWherePlaced(Entity entity)
    {
        if (entity is Unit { CreatedBy: null } unit)
            unit.IsPointOnHighGround = _world.RequiredMap.Grid.GetHighestTile(unit.PrimaryPosition)?.IsHighGroundTile
                                       is true;
    }

    /// <summary>
    /// Places the player's starting entities as candidates in their starting area (see
    /// <see cref="StartingPlacement"/>). None of them is complete yet, so one that needs a mask is placed on what those
    /// placed before it will provide (<see cref="Masks.Expect"/>), e.g. the UEE's Gate on its core's Power.
    /// </summary>
    public void PlaceStartingEntities(Player player, Area startingArea)
    {
        var mapSize = _world.RequiredMap.Size;
        var mapCenter = StartingPlacement.MapCenter(mapSize);
        var areaCenter = StartingPlacement.AreaCenter(startingArea);
        var facing = StartingPlacement.Facing(mapCenter, areaCenter);
        var orderedPositions = _world.StartingPositions ?? StartingPlacement.OrderedFarthestFromMapCenter(
            startingArea.ToVectors(), mapCenter, areaCenter);

        var startingEntities = _world.Content.Factions.First(x => x.Id.Equals(player.Faction))
            .GetStartingSetup(_world.Options.StartingSetup).Entities;
        var placed = new List<Actor>();
        for (var i = 0; i < startingEntities.Count; i++)
        {
            var blueprint = _world.EntityBlueprint(startingEntities[i]);
            var seedPosition = orderedPositions[i % orderedPositions.Count];
            if (PlaceStartingEntityUntilSuccessful(blueprint, player, seedPosition, facing, mapCenter, areaCenter)
                is not Actor actor)
                continue;

            placed.Add(actor);
            _masks().Expect(placed);
        }

        _masks().Update();
    }

    /// <summary>
    /// The player cancels their candidate: it is destroyed (and its cancellation sent to the server).
    /// </summary>
    public void CancelCandidate(Player player, Entity entity)
    {
        if (entity.Lifecycle.IsCandidate is false || entity.Player.Equals(player) is false)
            return;

        entity.Destroy(null);
    }

    /// <summary>
    /// This peer's candidates leave the map while an event applies (<see cref="Game.Apply"/>), until they are
    /// <see cref="PutBack"/>: the other peers don't have them, so whatever the event does (creating, pushing, dropping
    /// something, judging a tile) must not find them.
    /// </summary>
    public void LiftCandidates()
    {
        if (_world.Map is not { } map)
            return;

        var candidates = _world.Entities.GetCandidates()
            .Where(candidate => _lifted.Any(lifted => lifted.Entity.Equals(candidate)) is false)
            .Select(candidate => (Entity: candidate, Tiles: map.RemoveOccupation(candidate))).ToList();
        _lifted.AddRange(candidates.Select(lifted => new LiftedCandidate(lifted.Entity, lifted.Tiles
            .Select(tile => (tile, (IReadOnlyCollection<Entity>)tile.GetOccupants().ToHashSet())).ToList())));
    }

    /// <summary>
    /// The candidates lifted that still wait for the server stand where they were. One whose tiles changed meanwhile
    /// (something came onto them, is on its way there, or its high ground is gone) is judged as when it was placed: it
    /// stands there as it would be placed now, or its placement is cancelled.
    /// </summary>
    public void PutBack()
    {
        var lifted = _lifted.ToList();
        _lifted.Clear();
        foreach (var candidate in lifted)
        {
            var entity = candidate.Entity;
            if (entity.Lifecycle.IsCandidate is false || entity.Lifecycle.IsBeingDestroyed)
                continue;

            var map = _world.RequiredMap;
            if (candidate.IsAsBefore(map.Grid))
            {
                map.AddOccupation(entity);
                continue;
            }

            StandWherePlaced(entity);
            if (entity.DeterminePlacementValidity(map.Grid.GetHighestTiles(entity.OccupyingPositions), null, false,
                    _world.Resources, _world.Research, _world.Content, map.Grid.EntitiesOn, map.CanStandWhereItIs))
                _world.RequiredMapView.ShowOccupation(entity, map.AddOccupation(entity));
            else
                entity.Destroy(null);
        }
    }

    /// <summary>A candidate off the map, with the tiles it stood on and who else was on each.</summary>
    private sealed record LiftedCandidate(Entity Entity,
        IReadOnlyList<(Tile Tile, IReadOnlyCollection<Entity> Others)> Tiles)
    {
        public bool IsAsBefore(TileGrid grid) => Tiles.All(stoodOn =>
            grid.GetTile(stoodOn.Tile.Position, stoodOn.Tile.IsHighGroundTile) == stoodOn.Tile
            && stoodOn.Tile.Reservation is null
            && stoodOn.Tile.GetOccupants().All(stoodOn.Others.Contains));
    }

    /// <summary>
    /// The server confirmed an entity's placement: this peer's candidate is placed, or another player's entity is
    /// created (with its cost and rotation) and placed where the server decided. Not where something came in the way
    /// meanwhile (the server doesn't know the map): every peer judges the same map (<see cref="LiftCandidates"/>), so it
    /// is placed on none, and its player gets back what it cost.
    /// </summary>
    public void ApplyConfirmed(EntityPlacedResponseEvent @event, IGameHost host)
    {
        var entity = _world.Entities.GetById(@event.InstanceId);
        var created = entity is null;
        if (entity is not null)
        {
            entity.CreationToken = @event.CreationToken;
        }
        else
        {
            var blueprint = _world.Content.Entities.Units.Cast<Data.Entity>()
                .Concat(_world.Content.Entities.Structures)
                .First(x => x.Id.Equals(@event.BlueprintId));
            entity = _world.CreateEntity(blueprint, _world.PlayerOf(@event.PlayerStableId), @event.InstanceId,
                @event.Cost);
            if (entity is Actor actor)
                actor.RotateTo(@event.ActorRotation);
            entity.ForceCandidate(@event.MapPosition, @event.CreationToken);
        }

        StandWherePlaced(entity);
        if (HasRoom(entity) is false)
        {
            entity.Destroy(null);
            return;
        }

        var placed = entity.TryPlace();
        host.OnEntityPlaced(entity, placed || created);
    }

    /// <summary>Whether what holds for any placement, whatever its content, holds where the entity is.</summary>
    private bool HasRoom(Entity entity) => PlacementRules.IsGenerallyValid(
                                               _world.RequiredMap.Grid.GetHighestTiles(entity.OccupyingPositions),
                                               entity.Player, null, false)
                                           && (entity is not Unit unit || _world.RequiredMap.CanStandWhereItIs(unit));

    /// <summary>Candidates the server rejected (e.g. overlapping another player's) are destroyed.</summary>
    public void CancelRejected(IEnumerable<Guid> cancelledCandidates)
    {
        foreach (var id in cancelledCandidates)
        {
            var entity = _world.Entities.GetById(id);
            if (entity is null || entity.Lifecycle.IsCandidate is false)
                continue;

            entity.Destroy(null);
        }
    }

    /// <returns>The entity placed; none where it fits nowhere.</returns>
    private Entity? PlaceStartingEntityUntilSuccessful(Data.Entity blueprint, Player player, Vector2Int seedPosition,
        IsometricRotation facing, (float X, float Y) mapCenter, (float X, float Y) areaCenter)
    {
        if (TryPlaceStartingEntity(blueprint, player, seedPosition, facing) is { } atSeed)
            return atSeed;

        var mapSize = _world.RequiredMap.Size;
        for (var radius = 1; radius < StartingPlacement.MaxPlacementRadius; radius++)
        {
            var positions = new Circle(radius, radius - 1).ToPositions(seedPosition, mapSize);
            foreach (var position in StartingPlacement.OrderedFarthestFromMapCenter(positions, mapCenter, areaCenter))
            {
                if (TryPlaceStartingEntity(blueprint, player, position, facing) is { } nearby)
                    return nearby;
            }
        }

        return null;
    }

    private Entity? TryPlaceStartingEntity(Data.Entity blueprint, Player player, Vector2Int position,
        IsometricRotation facing)
    {
        var entity = _world.CreateEntity(blueprint, player, _world.NewEntityId(), []);
        entity.PrimaryPosition = position;
        if (entity is Actor actor)
            actor.RotateTo(facing);
        entity.AddOnBuildBehaviour(BehaviourId.Shared.StartingEntityBuildable, _world.Content, _world.Resources);
        entity.DeterminePlacementValidity(_world.RequiredMap.Grid.GetHighestTiles(entity.OccupyingPositions), null,
            false, _world.Resources, _world.Research, _world.Content, _world.RequiredMap.Grid.EntitiesOn,
            _world.RequiredMap.CanStandWhereItIs);
        return PlaceCandidate(entity) ? entity : null;
    }

    /// <summary>A placed entity occupies its tiles.</summary>
    private void OnEntityPlaced(Entity entity)
    {
        StandWherePlaced(entity);
        _world.RequiredMapView.ShowOccupation(entity, _world.RequiredMap.AddOccupation(entity));
    }

    /// <summary>This peer's candidates are cancelled with the server when destroyed.</summary>
    private void OnEntityAdded(Entity entity) => entity.Destroyed += OnEntityDestroyedAfterNotifications;

    /// <summary>
    /// A destroyed candidate of this peer's player is cancelled with the server (after everyone was told about the
    /// destruction).
    /// </summary>
    private void OnEntityDestroyedAfterNotifications(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        entity.Destroyed -= OnEntityDestroyedAfterNotifications;
        if (entity.Lifecycle.IsCandidate is false || entity.Player.Equals(_world.Perspective) is false)
            return;

        _world.Request(new EntityCandidatePlacementCancelledEvent
        {
            InstanceId = entity.InstanceId,
            PlayerStableId = entity.Player.StableId
        });
    }
}
