using System;
using System.Collections.Generic;
using System.Linq;

namespace LowAgeCore;

/// <summary>
/// Runtime state of a <see cref="Data.Behaviour"/> on an entity: its duration and its stack. A stackable behaviour
/// stacks with all behaviours of the same blueprint on the same entity; a non-stackable one stays alone, and a
/// behaviour of the same blueprint added later has to end right away. Either way, adding one may reset durations
/// (<see cref="Data.Behaviour.CanResetDuration"/>).
/// </summary>
public class Behaviour : IClassFromBlueprint<Data.Behaviour>
{
    public event Action<Behaviour> Destroyed = delegate { };

    /// <summary>
    /// The behaviour's own rules ended it (e.g. its last interception); the owner ends it, with or without on-death
    /// effects.
    /// </summary>
    public event Action<Behaviour, bool> EndRequested = delegate { };

    public Data.Behaviour Blueprint { get; }
    public EndsAt Duration { get; }
    public IReadOnlyCollection<Behaviour> Stack => _stack;
    public bool IsBeingDestroyed { get; private set; }

    /// <summary>
    /// Effect chain that applied the behaviour (none for behaviours added on build).
    /// </summary>
    public EffectChain? History { get; set; }

    private HashSet<Behaviour> _stack = [];

    public Behaviour(Data.Behaviour blueprint)
    {
        Blueprint = blueprint;
        Duration = new EndsAt(blueprint.EndsAt);
    }

    /// <summary>
    /// A non-stackable behaviour is its own stack; a stackable one collects all behaviours of the same blueprint on
    /// the entity (including itself) and keeps track of their removal.
    /// </summary>
    public void InitializeStack(IEnumerable<Behaviour> behavioursOnEntity)
    {
        if (Blueprint.CanStack is false)
        {
            _stack = [this];
            return;
        }

        foreach (var behaviour in behavioursOnEntity)
        {
            if (behaviour.Blueprint.Id.Equals(Blueprint.Id) is false)
                continue;

            _stack.Add(behaviour);

            if (ReferenceEquals(behaviour, this))
                continue;

            behaviour.Destroyed += OnStackedBehaviourDestroyed;
        }
    }

    /// <summary>
    /// Called on every behaviour of the entity when another one was added to it. When the outcome is not
    /// <see cref="AddedOutcome.Ignored"/>, the caller ends the added behaviour if needed
    /// (<see cref="AddedOutcome.AddedMustEnd"/>) and then calls <see cref="ResetDurationsAfterAdded"/>.
    /// </summary>
    public AddedOutcome OnBehaviourAdded(Behaviour added)
    {
        if (IsBeingDestroyed)
            return AddedOutcome.Ignored;

        if (ReferenceEquals(added, this) || added.Blueprint.Id.Equals(Blueprint.Id) is false)
            return AddedOutcome.Ignored;

        if (Blueprint.CanStack is false)
            return AddedOutcome.AddedMustEnd;

        _stack.Add(added);
        added.Destroyed += OnStackedBehaviourDestroyed;
        return AddedOutcome.Stacked;
    }

    /// <summary>
    /// When the blueprint allows it, adding a behaviour of the same blueprint resets the duration: of every stacked
    /// behaviour that is not fully reset, or of this one when it does not stack.
    /// </summary>
    public void ResetDurationsAfterAdded()
    {
        if (Blueprint.CanResetDuration is false)
            return;

        if (Blueprint.CanStack)
        {
            foreach (var behaviour in _stack
                         .Where(behaviour => behaviour.Duration.DurationIsFullyReset() is false))
            {
                behaviour.Duration.ResetDuration();
            }
        }
        else
        {
            Duration.ResetDuration();
        }
    }

    /// <summary>
    /// Stops tracking the stack and notifies the other stacked behaviours, which drop this one from their stacks.
    /// </summary>
    public void MarkDestroyed()
    {
        foreach (var stackedBehaviour in _stack)
        {
            stackedBehaviour.Destroyed -= OnStackedBehaviourDestroyed;
        }

        IsBeingDestroyed = true;
        Destroyed(this);
    }

    protected void RequestEnd(bool triggersOnDeathBehaviours) => EndRequested(this, triggersOnDeathBehaviours);

    private void OnStackedBehaviourDestroyed(Behaviour stackedBehaviour)
    {
        _stack.Remove(stackedBehaviour);
        stackedBehaviour.Destroyed -= OnStackedBehaviourDestroyed;
    }

    public enum AddedOutcome
    {
        Ignored,
        Stacked,
        AddedMustEnd,
    }
}
