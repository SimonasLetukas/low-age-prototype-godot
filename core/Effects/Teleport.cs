namespace LowAgeCore;

/// <summary>
/// Moves the chain's current entity (its initiator, a unit) to the target tile at once. With a wait before
/// (<see cref="Data.Teleport.WaitBefore"/>) the tile is reserved for the unit (passable, hovering it hovers the
/// unit) and the unit gets the wait; when the wait completes, the reservation is released and the unit teleports if
/// the move still holds (the effect's validators pass again and the unit can stand there); the wait ending any other
/// way (e.g. with the unit) only releases the reservation.
/// </summary>
public class Teleport : Effect, IClassFromBlueprint<Data.Teleport>
{
    public new Data.Teleport Blueprint { get; }

    public Teleport(Data.Teleport blueprint, EffectChain history, IList<ITarget> initialTargets,
        Player initiatorPlayer, Entity? initiatorEntity)
        : base(blueprint, history, initialTargets, initiatorPlayer, initiatorEntity)
    {
        Blueprint = blueprint;
    }

    public override bool Execute()
    {
        if (IsValidated is false || InitiatorEntity is not Unit unit || FoundTargets.OfType<Tile>().FirstOrDefault()
                is not { } target)
            return false;

        if (Blueprint.WaitBefore is not { } waitId)
            return TryTeleport(unit, target);

        var reservation = new Reservation
        {
            Tile = target, Size = unit.Size.X, For = unit, Passable = true, HoverTarget = unit
        };
        Context.Host.Reserve(reservation);
        var waitsBefore = unit.Behaviours.OfType<Wait>().ToHashSet();
        Context.Host.AddBehaviours(unit, [waitId], History);

        if (unit.Behaviours.OfType<Wait>().FirstOrDefault(wait => wait.Blueprint.Id.Equals(waitId)
                                                                  && waitsBefore.Contains(wait) is false) is not { } wait)
        {
            Context.Host.Release(reservation);
            return false;
        }

        wait.Completed += OnWaitCompleted;
        wait.Ended += OnWaitEnded;
        return true;

        void OnWaitCompleted(Wait _)
        {
            wait.Completed -= OnWaitCompleted;
            Context.Host.Release(reservation);
            TryTeleport(unit, target);
        }

        void OnWaitEnded(Behaviour _)
        {
            wait.Completed -= OnWaitCompleted;
            wait.Ended -= OnWaitEnded;
            Context.Host.Release(reservation);
        }
    }

    /// <summary>
    /// Teleports the unit when the move still holds: the unit is alive, the tile still exists on its level, the
    /// effect's validators pass on it and the unit can stand there.
    /// </summary>
    private bool TryTeleport(Unit unit, Tile target)
    {
        if (unit.Lifecycle.IsBeingDestroyed || Context.Entities.GetById(unit.InstanceId) is null
            || Context.Tiles.GetTile(target.Position, target.Point.IsHighGround) is not { } tile)
            return false;

        var validation = ValidationHandler
            .Validate(Blueprint.Validators, Context.Resources, Context.Research, Context.Content)
            .With([tile])
            .WithMasksOf(Context.Tiles)
            .With(History, validator => History.SearchResult(validator, [tile]))
            .Handle();
        if (validation.IsValid is false || Context.Host.CanStandOn(unit, tile) is false)
            return false;

        Context.Host.Teleport(unit, tile);
        return true;
    }

    protected override IList<IFilterItem> GetFilters() => [];
}
