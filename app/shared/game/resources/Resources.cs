using System.Collections.Generic;
using Godot;
using LowAgeData.Domain.Common;
using LowAgeData.Domain.Effects;

/// <summary>
/// Engine adapter for the game's <see cref="ResourceLedger"/> (core): starts the ledger's per-phase income when
/// phases start, publishes its changes on <see cref="EventBus"/> for the existing listeners, and executes the income
/// effects it triggers (effects are not in the core yet). All resource rules live in <see cref="ResourceLedger"/>.
/// </summary>
public partial class Resources : Node2D
{
    private ResourceLedger _ledger = null!;
    private GameContext _context = null!;

    /// <summary>
    /// Called by <see cref="Game"/> when it creates the game's context (before this node is ready).
    /// </summary>
    public void Initialize(ResourceLedger ledger, GameContext context)
    {
        _ledger = ledger;
        _context = context;

        _ledger.PlayerResourcesUpdated += OnPlayerResourcesUpdated;
        _ledger.ResourcesGained += OnResourcesGained;
        _ledger.ResourcesSpent += OnResourcesSpent;
        _ledger.IncomeProviderPaymentUpdated += OnIncomeProviderPaymentUpdated;
        _ledger.IncomeEffectTriggered += OnIncomeEffectTriggered;
    }

    public override void _Ready()
    {
        base._Ready();

        // Subscribed in _Ready (as before the ledger moved to the core): the order of PhaseStarted handlers matters
        EventBus.Instance.PhaseStarted += OnPhaseStarted;
    }

    public override void _ExitTree()
    {
        EventBus.Instance.PhaseStarted -= OnPhaseStarted;

        _ledger.PlayerResourcesUpdated -= OnPlayerResourcesUpdated;
        _ledger.ResourcesGained -= OnResourcesGained;
        _ledger.ResourcesSpent -= OnResourcesSpent;
        _ledger.IncomeProviderPaymentUpdated -= OnIncomeProviderPaymentUpdated;
        _ledger.IncomeEffectTriggered -= OnIncomeEffectTriggered;

        base._ExitTree();
    }

    private void OnPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Planning))
            _ledger.StartPlanningPhase(turn);

        if (phase.Equals(TurnPhase.Action))
            _ledger.StartActionPhase();
    }

    private void OnIncomeEffectTriggered(Player player, EffectId effectId)
    {
        var chain = new Effects(_context, effectId, [], player, null);
        if (chain.ValidateLast().IsValid)
            chain.ExecuteLast();
    }

    private static void OnPlayerResourcesUpdated(Player player, IList<Payment> stockpile)
        => EventBus.Instance.RaisePlayerResourcesUpdated(player, stockpile);

    private static void OnResourcesGained(Player player, IList<Payment> gained)
        => EventBus.Instance.RaiseResourcesGained(player, gained);

    private static void OnResourcesSpent(Player player, IList<Payment> spent, bool isRefund)
        => EventBus.Instance.RaiseResourcesSpent(player, spent, isRefund);

    private static void OnIncomeProviderPaymentUpdated(IncomeProvider provider, IList<Payment> payment)
        => EventBus.Instance.RaiseIncomeProviderPaymentUpdated(provider, payment);
}
