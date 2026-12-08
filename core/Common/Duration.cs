using System;
using System.Collections.Generic;
using System.Linq;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Common.Durations;

namespace LowAgeCore.Common;

/// <summary>
/// Runtime countdown of an <see cref="EndsAt"/> (a behaviour's duration or an ability's cooldown): counts down at the
/// start or end of planning phases, action phases or the owner's own actions, or lasts until the owner's death, or
/// is instant.
/// </summary>
public class Duration : IClassFromBlueprint<EndsAt>, IComparable<Duration>
{
    public event Action<Duration> Updated = delegate { };
    public event Action<Duration> Completed = delegate { };

    public EndsAt Blueprint { get; }
    public int Counter { get; private set; }

    private bool IsInstant { get; }
    private bool EndsOnDeath { get; }
    private int MaxCounter { get; }
    private Timing TriggersOn { get; }
    private TurnPhase? Phase { get; } // when null, the timing is implicitly understood as the owner's "action"

    private static readonly IReadOnlyList<(EndsAt EndsAt, int MaxCounter, Timing TriggersOn, TurnPhase? Phase)> Countdowns =
    [
        (EndsAt.StartOf.Next.Action, 1, Timing.Start, null),
        (EndsAt.StartOf.Next.Planning, 1, Timing.Start, TurnPhase.Planning),
        (EndsAt.StartOf.Next.ActionPhase, 1, Timing.Start, TurnPhase.Action),
        (EndsAt.StartOf.Second.Action, 2, Timing.Start, null),
        (EndsAt.StartOf.Second.Planning, 2, Timing.Start, TurnPhase.Planning),
        (EndsAt.StartOf.Second.ActionPhase, 2, Timing.Start, TurnPhase.Action),
        (EndsAt.StartOf.Third.Action, 3, Timing.Start, null),
        (EndsAt.StartOf.Third.Planning, 3, Timing.Start, TurnPhase.Planning),
        (EndsAt.StartOf.Third.ActionPhase, 3, Timing.Start, TurnPhase.Action),
        (EndsAt.StartOf.Fourth.Action, 4, Timing.Start, null),
        (EndsAt.StartOf.Fourth.Planning, 4, Timing.Start, TurnPhase.Planning),
        (EndsAt.StartOf.Fourth.ActionPhase, 4, Timing.Start, TurnPhase.Action),
        (EndsAt.StartOf.Tenth.Planning, 10, Timing.Start, TurnPhase.Planning),
        (EndsAt.EndOf.This.Action, 1, Timing.End, null),
        (EndsAt.EndOf.This.Planning, 1, Timing.End, TurnPhase.Planning),
        (EndsAt.EndOf.This.ActionPhase, 1, Timing.End, TurnPhase.Action),
        (EndsAt.EndOf.Next.Action, 2, Timing.End, null),
        (EndsAt.EndOf.Next.Planning, 2, Timing.End, TurnPhase.Planning),
        (EndsAt.EndOf.Next.ActionPhase, 2, Timing.End, TurnPhase.Action),
        (EndsAt.EndOf.Second.Action, 3, Timing.End, null),
        (EndsAt.EndOf.Second.Planning, 3, Timing.End, TurnPhase.Planning),
        (EndsAt.EndOf.Second.ActionPhase, 3, Timing.End, TurnPhase.Action),
        (EndsAt.EndOf.Third.Action, 4, Timing.End, null),
        (EndsAt.EndOf.Third.Planning, 4, Timing.End, TurnPhase.Planning),
        (EndsAt.EndOf.Third.ActionPhase, 4, Timing.End, TurnPhase.Action),
        (EndsAt.EndOf.Fourth.Action, 5, Timing.End, null),
        (EndsAt.EndOf.Fourth.Planning, 5, Timing.End, TurnPhase.Planning),
        (EndsAt.EndOf.Fourth.ActionPhase, 5, Timing.End, TurnPhase.Action),
    ];

    public Duration(EndsAt blueprint)
    {
        Blueprint = blueprint;

        if (blueprint.Equals(EndsAt.Death))
        {
            EndsOnDeath = true;
            MaxCounter = int.MaxValue;
            Counter = int.MaxValue;
        }

        if (blueprint.Equals(EndsAt.Instant))
            IsInstant = true;

        foreach (var countdown in Countdowns.Where(c => c.EndsAt.Equals(blueprint)))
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

        return Counter == MaxCounter;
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

    public int CompareTo(Duration? other)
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
