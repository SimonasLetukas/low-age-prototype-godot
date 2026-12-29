using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Runtime countdown of a <see cref="Data.EndsAt"/> (a behaviour's duration or an ability's cooldown): counts down at the
/// start or end of planning phases, action phases or the owner's own actions, or lasts until the owner's death, or
/// is instant.
/// </summary>
public class EndsAt : IClassFromBlueprint<Data.EndsAt>, IComparable<EndsAt>
{
    public event Action<EndsAt> Updated = delegate { };
    public event Action<EndsAt> Completed = delegate { };

    public Data.EndsAt Blueprint { get; }
    public int Counter { get; private set; }

    private bool IsInstant { get; }
    private bool EndsOnDeath { get; }
    private int MaxCounter { get; }
    private Timing TriggersOn { get; }
    private TurnPhase? Phase { get; } // when null, the timing is implicitly understood as the owner's "action"

    private static readonly
        IReadOnlyList<(Data.EndsAt Blueprint, int MaxCounter, Timing TriggersOn, TurnPhase? Phase)> Countdowns =
    [
        (Data.EndsAt.StartOf.Next.Action, 1, Timing.Start, null),
        (Data.EndsAt.StartOf.Next.Planning, 1, Timing.Start, TurnPhase.Planning),
        (Data.EndsAt.StartOf.Next.ActionPhase, 1, Timing.Start, TurnPhase.Action),
        (Data.EndsAt.StartOf.Second.Action, 2, Timing.Start, null),
        (Data.EndsAt.StartOf.Second.Planning, 2, Timing.Start, TurnPhase.Planning),
        (Data.EndsAt.StartOf.Second.ActionPhase, 2, Timing.Start, TurnPhase.Action),
        (Data.EndsAt.StartOf.Third.Action, 3, Timing.Start, null),
        (Data.EndsAt.StartOf.Third.Planning, 3, Timing.Start, TurnPhase.Planning),
        (Data.EndsAt.StartOf.Third.ActionPhase, 3, Timing.Start, TurnPhase.Action),
        (Data.EndsAt.StartOf.Fourth.Action, 4, Timing.Start, null),
        (Data.EndsAt.StartOf.Fourth.Planning, 4, Timing.Start, TurnPhase.Planning),
        (Data.EndsAt.StartOf.Fourth.ActionPhase, 4, Timing.Start, TurnPhase.Action),
        (Data.EndsAt.StartOf.Tenth.Planning, 10, Timing.Start, TurnPhase.Planning),
        (Data.EndsAt.EndOf.This.Action, 1, Timing.End, null),
        (Data.EndsAt.EndOf.This.Planning, 1, Timing.End, TurnPhase.Planning),
        (Data.EndsAt.EndOf.This.ActionPhase, 1, Timing.End, TurnPhase.Action),
        (Data.EndsAt.EndOf.Next.Action, 2, Timing.End, null),
        (Data.EndsAt.EndOf.Next.Planning, 2, Timing.End, TurnPhase.Planning),
        (Data.EndsAt.EndOf.Next.ActionPhase, 2, Timing.End, TurnPhase.Action),
        (Data.EndsAt.EndOf.Second.Action, 3, Timing.End, null),
        (Data.EndsAt.EndOf.Second.Planning, 3, Timing.End, TurnPhase.Planning),
        (Data.EndsAt.EndOf.Second.ActionPhase, 3, Timing.End, TurnPhase.Action),
        (Data.EndsAt.EndOf.Third.Action, 4, Timing.End, null),
        (Data.EndsAt.EndOf.Third.Planning, 4, Timing.End, TurnPhase.Planning),
        (Data.EndsAt.EndOf.Third.ActionPhase, 4, Timing.End, TurnPhase.Action),
        (Data.EndsAt.EndOf.Fourth.Action, 5, Timing.End, null),
        (Data.EndsAt.EndOf.Fourth.Planning, 5, Timing.End, TurnPhase.Planning),
        (Data.EndsAt.EndOf.Fourth.ActionPhase, 5, Timing.End, TurnPhase.Action),
    ];

    public EndsAt(Data.EndsAt blueprint)
    {
        Blueprint = blueprint;

        if (blueprint.Equals(Data.EndsAt.Death))
        {
            EndsOnDeath = true;
            MaxCounter = int.MaxValue;
            Counter = int.MaxValue;
        }

        if (blueprint.Equals(Data.EndsAt.Instant))
            IsInstant = true;

        foreach (var countdown in Countdowns.Where(c => c.Blueprint.Equals(blueprint)))
        {
            MaxCounter = countdown.MaxCounter;
            TriggersOn = countdown.TriggersOn;
            Phase = countdown.Phase;
        }
    }

    public bool DurationIsFullyReset()
    {
        if (EndsOnDeath)
            return true;

        var hasDuration = HasDuration();
        if (hasDuration is false)
            return true;

        return Counter >= MaxCounter;
    }

    /// <summary>
    /// Resets the duration to the full amount if it <see cref="HasDuration"/>. Otherwise, immediately triggers
    /// <see cref="Completed"/>.
    /// </summary>
    public void ResetDuration()
    {
        var hasDuration = HasDuration();

        if (hasDuration && EndsOnDeath is false)
            Counter = MaxCounter;

        Updated(this);

        if (hasDuration is false)
            Completed(this);
    }

    public bool HasCompleted() => IsInstant || Counter <= 0;

    /// <summary>
    /// Takes over what is left of another countdown (a replaced ability's cooldown), at most its own length: none when
    /// that one has completed.
    /// </summary>
    public void CarryOver(EndsAt other)
    {
        if (EndsOnDeath || IsInstant)
            return;

        Counter = other.HasCompleted() || other.EndsOnDeath ? 0 : Math.Min(other.Counter, MaxCounter);
        Updated(this);
    }

    /// <summary>
    /// Changes what is left of the countdown, in its own counts (phases or actions): adds to it (also beyond its own
    /// length), subtracts from it or sets it. With nothing left it completes at once, as if it had run out. One lasting
    /// until its owner's death, instant or already completed is unchanged, as by any other change
    /// (<see cref="IsSupported"/>).
    /// </summary>
    public void Modify(Change change, int amount)
    {
        if (CountsDown is false || HasCompleted() || IsSupported(change) is false)
            return;

        Counter = Math.Max(0, change switch
        {
            _ when change.DoesAdd() => Counter + amount,
            _ when change.DoesSubtract() => Counter - amount,
            _ => amount
        });
        Updated(this);

        if (HasCompleted())
            Completed(this);
    }

    /// <summary>Whether what is left of a countdown can be changed so.</summary>
    public static bool IsSupported(Change change) => change.Equals(Change.AddCurrent)
                                                     || change.Equals(Change.SubtractCurrent)
                                                     || change.Equals(Change.SetCurrent);

    /// <summary>Whether it counts down (it neither lasts until its owner's death nor is instant).</summary>
    public bool CountsDown => EndsOnDeath is false && IsInstant is false;

    public bool HasDuration() => IsInstant is false;

    public string GetText(bool current = true, bool capitalizeFirstLetter = false, bool cooldownPhrasing = true)
    {
        var text = string.Empty;

        if (TriggersOn is Timing.Start) text += "start of ";
        else text += "end of ";

        if (current) text += Counter;
        else text += MaxCounter;

        if (Phase is null) text += " actions";
        else
        {
            if (Phase.Equals(TurnPhase.Action)) text += " action phases";
            if (Phase.Equals(TurnPhase.Planning)) text += " planning phases";
        }

        if (EndsOnDeath) text = cooldownPhrasing ? "until death" : "death";

        return capitalizeFirstLetter
            ? string.Concat(text[0].ToString().ToUpper(), text.AsSpan(1))
            : text;
    }

    public string GetCounterOrEmpty(bool current = true)
    {
        if (HasCompleted())
            return string.Empty;

        if (EndsOnDeath)
            return "D";

        return current
            ? Counter.ToString()
            : MaxCounter.ToString();
    }

    private GameNotifications? _notifications;
    private Entity? _owner;
    private Entity? _actionsOf;

    /// <summary>
    /// Counts down with the game's phases and the actions of its owner (or of whom its owner's actions are counted
    /// for, see <see cref="Entity.ActionsCountedFor"/>), and ends on its owner's destruction.
    /// </summary>
    public void Attach(GameNotifications notifications, Entity owner)
    {
        _notifications = notifications;
        _owner = owner;
        _actionsOf = owner.ActionsCountedFor;
        notifications.Turns.WhenPhaseStarted += OnTurnWhenPhaseStarted;
        notifications.Turns.WhenPhaseEnded += OnTurnWhenPhaseEnded;
        notifications.Turns.WhenActionStarted += OnTurnWhenActionStarted;
        notifications.Turns.WhenActionEnded += OnTurnWhenActionEnded;
        notifications.Entities.EntityDestroyed += OnEntityDestroyed;
    }

    /// <summary>Stops listening to the game.</summary>
    public void Detach()
    {
        if (_notifications is null)
            return;

        _notifications.Turns.WhenPhaseStarted -= OnTurnWhenPhaseStarted;
        _notifications.Turns.WhenPhaseEnded -= OnTurnWhenPhaseEnded;
        _notifications.Turns.WhenActionStarted -= OnTurnWhenActionStarted;
        _notifications.Turns.WhenActionEnded -= OnTurnWhenActionEnded;
        _notifications.Entities.EntityDestroyed -= OnEntityDestroyed;
        _notifications = null;
    }

    private void OnTurnWhenPhaseStarted(int turn, TurnPhase phase) => OnPhaseStarted(phase);

    private void OnTurnWhenPhaseEnded(int turn, TurnPhase phase) => OnPhaseEnded(phase);

    private void OnTurnWhenActionStarted(Actor actor)
    {
        if (actor.Equals(_actionsOf))
            OnOwnerActionStarted();
    }

    private void OnTurnWhenActionEnded(Actor actor)
    {
        if (actor.Equals(_actionsOf))
            OnOwnerActionEnded();
    }

    private void OnEntityDestroyed(Entity entity, Entity? source, bool triggersOnDeathBehaviours)
    {
        if (entity.Equals(_owner))
            OnOwnerDestroyed();
    }

    public void OnPhaseStarted(TurnPhase turnPhase)
    {
        if (CountsDownOnPhase(Timing.Start, turnPhase))
            ReduceCounter();
    }

    public void OnPhaseEnded(TurnPhase turnPhase)
    {
        if (CountsDownOnPhase(Timing.End, turnPhase))
            ReduceCounter();
    }

    public void OnOwnerActionStarted()
    {
        if (CountsDownOnOwnerAction(Timing.Start))
            ReduceCounter();
    }

    public void OnOwnerActionEnded()
    {
        if (CountsDownOnOwnerAction(Timing.End))
            ReduceCounter();
    }

    public void OnOwnerDestroyed()
    {
        if (EndsOnDeath is false || IsInstant)
            return;

        Updated(this);
        Completed(this);
    }

    public int CompareTo(EndsAt? other)
    {
        if (ReferenceEquals(this, other)) return 0;
        if (other is null) return 1;
        return Counter.CompareTo(other.Counter);
    }

    private bool CountsDownOnPhase(Timing timing, TurnPhase turnPhase) => EndsOnDeath is false
                                                                          && IsInstant is false
                                                                          && TriggersOn == timing
                                                                          && Phase is not null
                                                                          && turnPhase.Equals(Phase)
                                                                          && Counter > 0;

    private bool CountsDownOnOwnerAction(Timing timing) => EndsOnDeath is false
                                                          && IsInstant is false
                                                          && TriggersOn == timing
                                                          && Phase is null
                                                          && Counter > 0;

    private void ReduceCounter()
    {
        Counter--;

        Updated(this);

        if (Counter > 0)
            return;

        Completed(this);
    }

    private enum Timing
    {
        Start,
        End
    }
}
