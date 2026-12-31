using LowAgeAI;

namespace LowAgeBalance;

/// <summary>Gives a command and tells whether it was accepted.</summary>
public delegate bool GiveCommand(AiCommand command, Func<ValidationResult> give);

/// <summary>
/// Plays whole games with a <see cref="LowAgeBalance.Plan"/>: its <see cref="Economy"/> buys what the plan wants, its
/// <see cref="Army"/> defends and attacks. It uses no abilities but those a <see cref="SimpleFighter"/> can read from
/// the rules, and in a fight it knows who is near even in the fog.
/// </summary>
public sealed class PlannedBot : IAiDecisions
{
    private readonly Knowledge _knowledge;
    private readonly Economy _economy;
    private readonly Army _army;

    public Dictionary<string, int> Accepted { get; } = [];
    public Dictionary<string, Dictionary<string, int>> Refused { get; } = [];
    public event Action<AiCommand> Issuing = delegate { };
    public event Action<AiCommand, ValidationResult> Issued = delegate { };

    public PlannedBot(Peer me, Plan plan, IReadOnlyDictionary<string, int> prices,
        IReadOnlyDictionary<(string Unit, string Foe), double> values, Random random)
    {
        _knowledge = new Knowledge(me, prices);
        _economy = new Economy(plan, _knowledge, Give, values);
        _army = new Army(plan, _knowledge, _economy, Give, random);
    }

    /// <summary>What it is about, for whoever looks into a game.</summary>
    public string Told => _economy.Told;

    public IEnumerable<AiStep> PlanPlanningPhase()
    {
        _knowledge.Look();
        var walk = new Walk(_knowledge.Game);
        foreach (var step in _economy.Run(walk))
            yield return step;
        _army.Plan(walk);
        _knowledge.Player.EndTurn();
    }

    public IEnumerable<AiStep> Act(Actor actor)
    {
        _knowledge.Look();
        foreach (var step in _army.Act(actor))
            yield return step;

        // It must attack and still can: the simplest legal attack
        while (Fighting.IsInAction(_knowledge.Peer, actor.InstanceId) && _knowledge.Player.EndTurn().IsValid is false)
        {
            var (target, type) = _knowledge.Player.LegalAttacks(actor)[0];
            if (Give(new AiCommand("forced attack") { Actor = actor, Target = target, AttackType = type },
                    () => _knowledge.Player.RequestAttack(actor, target, type)) is false)
                yield break;
            yield return AiStep.Wait;
        }
    }

    private bool Give(AiCommand command, Func<ValidationResult> give)
    {
        Issuing(command);
        var result = give();
        Issued(command, result);
        if (result.IsValid)
            Accepted[command.Kind] = Accepted.GetValueOrDefault(command.Kind) + 1;
        else
        {
            var messages = Refused.TryGetValue(command.Kind, out var known) ? known : Refused[command.Kind] = [];
            messages[result.Message] = messages.GetValueOrDefault(result.Message) + 1;
        }

        return result.IsValid;
    }
}
