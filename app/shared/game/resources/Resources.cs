using System.Collections.Generic;
using Godot;

/// <summary>
/// Engine adapter for the game's <see cref="ResourceLedger"/> (core): starts the ledger's per-phase income when
/// phases start and executes the income effects it triggers. Its changes are notified by the ledger itself
/// (<see cref="IResourceService"/> events). All resource rules live in <see cref="ResourceLedger"/>.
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

        _ledger.IncomeEffectTriggered += OnIncomeEffectTriggered;
    }

    public override void _Ready()
    {
        base._Ready();

        // Subscribed in _Ready (as before the ledger moved to the core): the order of PhaseStarted handlers matters
        _context.TurnFlow.PhaseStarted += OnPhaseStarted;
    }

    public override void _ExitTree()
    {
        _context.TurnFlow.PhaseStarted -= OnPhaseStarted;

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
        var chain = new EffectChain(_context.Effects, effectId, [], player, null);
        if (chain.ValidateLast().IsValid)
            chain.ExecuteLast();
    }
}
