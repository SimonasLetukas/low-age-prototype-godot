namespace LowAgeCore;

/// <summary>
/// Makes its owner wait for something to happen when its duration runs out (e.g. a teleport at the end of the action
/// phase): it completes then and applies its next behaviour, if any. Ending any other way (e.g. with its owner) is
/// not completing.
/// </summary>
public class Wait : Behaviour, IClassFromBlueprint<Data.Wait>
{
    /// <summary>The wait completed: its duration ran out, before it ends.</summary>
    public event Action<Wait> Completed = delegate { };

    public new Data.Wait Blueprint { get; }

    private GameNotifications? _notifications;

    public Wait(Data.Wait blueprint) : base(blueprint)
    {
        Blueprint = blueprint;
    }

    public override void StartInGame(GameNotifications notifications) => _notifications = notifications;

    protected override void LeaveGame(GameNotifications notifications)
    {
        _notifications = null;
        base.LeaveGame(notifications);
    }

    /// <summary>
    /// When it ends because its duration ran out, it completed first: it tells so, then its owner gets the next
    /// behaviour (as applied by the wait's own chain). Once: what completing sets off can end it again (e.g. its owner
    /// replaced by its next behaviour).
    /// </summary>
    public override void End(bool triggersOnDeathBehaviours)
    {
        if (IsBeingDestroyed || IsEnding)
            return;

        IsEnding = true;
        if (Duration.HasCompleted())
            Complete();

        base.End(triggersOnDeathBehaviours);
    }

    private void Complete()
    {
        Completed(this);

        if (Blueprint.NextBehaviour is not { } next || _notifications is not { } notifications)
            return;

        var blueprint = notifications.Effects().Content.Behaviours.FirstOrDefault(behaviour => behaviour.Id.Equals(next));
        if (blueprint is not null && Create(blueprint) is { } nextBehaviour)
            Owner.ApplyBehaviour(nextBehaviour, History, true);
    }
}
