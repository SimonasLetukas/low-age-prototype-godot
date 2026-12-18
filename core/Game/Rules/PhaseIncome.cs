namespace LowAgeCore;

/// <summary>
/// Each phase's income (<see cref="ResourceLedger.StartPlanningPhase"/>, <see cref="ResourceLedger.StartActionPhase"/>)
/// and the income effects it triggers.
/// </summary>
public sealed class PhaseIncome
{
    private readonly GameWorld _world;

    public PhaseIncome(GameWorld world)
    {
        _world = world;
        world.Turns.WhenPhaseStarted += OnWhenPhaseStarted;
        world.Resources.IncomeEffectTriggered += OnIncomeEffectTriggered;
    }

    private void OnWhenPhaseStarted(int turn, TurnPhase phase)
    {
        if (phase.Equals(TurnPhase.Planning))
            _world.Resources.StartPlanningPhase(turn);
        if (phase.Equals(TurnPhase.Action))
            _world.Resources.StartActionPhase();
    }

    private void OnIncomeEffectTriggered(Player player, EffectId effectId)
    {
        var chain = new EffectChain(_world.GetEffects(), effectId, [], player, null);
        if (chain.ValidateLast().IsValid)
            chain.ExecuteLast();
    }
}
