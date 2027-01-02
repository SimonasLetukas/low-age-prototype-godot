using LowAgeAI;

namespace LowAgeRunner;

/// <summary>
/// Plays a player by replaying recorded commands (<see cref="CommandScript"/>) instead of deciding: in each planning
/// phase it gives that turn's planning commands, in each action of an actor the commands recorded for that actor in
/// that turn, each through the game's <see cref="LocalPlayer"/> like the random bot (and reported the same way), then
/// ends the phase or action. A command whose entity, ability or tile isn't there anymore (e.g. because an earlier
/// command was left out) is skipped.
/// </summary>
public sealed class ScriptedBot(Game game, IReadOnlyList<ScriptedCommand> commands) : IAiDecisions
{
    private LocalPlayer Player => game.LocalPlayer!;

    /// <summary>The entity each placement command of the script placed in this replay.</summary>
    private readonly Dictionary<int, Guid> _placed = [];

    public Dictionary<string, int> Accepted { get; } = [];
    public Dictionary<string, Dictionary<string, int>> Refused { get; } = [];

    /// <summary>Commands that couldn't be given (what they name isn't there), by kind.</summary>
    public Dictionary<string, int> Skipped { get; } = [];

    /// <summary>What became of each command of the script in this replay (by its index).</summary>
    public Dictionary<int, string> Outcomes { get; } = [];

    private int _giving;

    public event Action<AiCommand> Issuing = delegate { };
    public event Action<AiCommand, ValidationResult> Issued = delegate { };

    public IEnumerable<AiStep> PlanPlanningPhase()
    {
        foreach (var command in commands.Where(command => command.Turn == game.Turns.CurrentTurn
                                                          && command.InAction is false).ToList())
        {
            Give(command);
            yield return AiStep.Wait;
        }

        Player.EndTurn();
    }

    public IEnumerable<AiStep> Act(Actor actor)
    {
        var turn = game.Turns.CurrentTurn;
        foreach (var command in commands.Where(command => command.Turn == turn && command.InAction).ToList())
        {
            if (Resolve(command.Actor) is not { } commanded || commanded.Equals(actor) is false)
                continue;

            Give(command);
            yield return AiStep.Wait;
        }

        Player.EndTurn();
    }

    private void Give(ScriptedCommand command)
    {
        _giving = command.Index;
        var actor = Resolve(command.Actor) as Actor;
        var target = Resolve(command.Target);
        var ability = command.Ability is { } id ? actor?.Abilities.FirstOrDefault(a => a.Blueprint.Id.ToString() == id)
            : null;
        if ((command.Actor is not null && actor is null) || (command.Ability is not null && ability is null)
                                                         || (command.Target is not null && target is null))
        {
            Skip(command);
            return;
        }

        switch (command.Kind)
        {
            case "move":
                var unit = actor as Unit;
                var destination = unit is null ? null : game.Movement.GetMoveTargets(unit).FirstOrDefault(point =>
                    point.Position.Equals(command.Position) && point.IsHighGround == command.HighGround);
                if (destination is null)
                {
                    Skip(command);
                    return;
                }

                Issue(new AiCommand(command.Kind) { Actor = unit, Destination = destination },
                    () => Player.RequestMove(unit!, destination));
                return;
            case "attack" or "attack ally":
                Issue(new AiCommand(command.Kind) { Actor = actor, Target = target, AttackType = command.AttackType },
                    () => Player.RequestAttack(actor!, target!, command.AttackType!));
                return;
            case "attack tile":
                var attacked = game.Map!.Grid.GetTile(command.Position!.Value, command.HighGround);
                if (attacked is null)
                {
                    Skip(command);
                    return;
                }

                Issue(new AiCommand(command.Kind) { Actor = actor, Tile = attacked, AttackType = command.AttackType },
                    () => Player.RequestAttack(actor!, attacked, command.AttackType!));
                return;
            case "research" when ability is Research research:
                Issue(new AiCommand(command.Kind) { Actor = actor, Ability = ability, Research = command.Research },
                    () => Player.Research(research, command.Research!));
                return;
            case "instant" when ability is Instant instant:
                Issue(new AiCommand(command.Kind) { Actor = actor, Ability = ability },
                    () => Player.UseInstant(instant));
                return;
            case "toggle" when ability is Toggle toggle:
                Issue(new AiCommand(command.Kind) { Actor = actor, Ability = ability },
                    () => Player.UseToggle(toggle));
                return;
            case "target" when ability is Target targeted:
                Issue(new AiCommand(command.Kind) { Actor = actor, Ability = ability, Target = target },
                    () => Player.UseTarget(targeted, null, target));
                return;
            case "target tile" when ability is Target targeted:
                var tile = game.Map!.Grid.GetTile(command.Position!.Value, command.HighGround);
                if (tile is null)
                {
                    Skip(command);
                    return;
                }

                Issue(new AiCommand(command.Kind) { Actor = actor, Ability = ability, Tile = tile },
                    () => Player.UseTarget(targeted, tile, null));
                return;
            case "target twice" when ability is Target targeted:
                var second = game.Map!.Grid.GetTile(command.Position!.Value, command.HighGround);
                if (second is null)
                {
                    Skip(command);
                    return;
                }

                Issue(new AiCommand(command.Kind) { Actor = actor, Ability = ability, Target = target, Tile = second },
                    () => Player.UseTarget(targeted, second, target));
                return;
            case "help" or "help abandoned" when ability is Build helping:
                Issue(new AiCommand(command.Kind) { Actor = actor, Ability = ability, Target = target },
                    () => Player.HelpBuild(helping, target));
                return;
            case "build" or "build retried" when ability is Build build:
                Place(command, actor!, build);
                return;
            case "cancel own" when target is not null:
                Issue(new AiCommand(command.Kind) { Actor = actor, Target = target },
                    () => Player.CancelCandidate(target));
                return;
            case "stop building" when ability is not null:
                Issue(new AiCommand(command.Kind) { Actor = actor, Ability = ability },
                    () => Player.CancelActivations(ability));
                return;
            case "sleep" when actor is not null:
                Issue(new AiCommand(command.Kind) { Actor = actor }, () => Player.ChangeSleep(actor));
                return;
            default:
                Skip(command);
                return;
        }
    }

    /// <summary>
    /// Places the entity where and facing as recorded (the preview is dropped when it can't be placed).
    /// </summary>
    private void Place(ScriptedCommand command, Actor actor, Build build)
    {
        var selected = build.Selection.FirstOrDefault(item => item.Name.ToString() == command.Blueprint);
        if (selected is null)
        {
            Skip(command);
            return;
        }

        var preview = Player.BeginPlacement(build, selected.Name);
        for (var turn = 0; turn < 4 && preview.Entity is Actor placed && placed.Rotation != command.Rotation; turn++)
            preview.Rotate();
        preview.MoveTo(command.Position!.Value);

        var result = Issue(new AiCommand(command.Kind) { Actor = actor, Ability = build, Target = preview.Entity },
            () => Player.ConfirmPlacement(preview));
        if (result.IsValid)
            _placed[command.Index] = preview.Entity.InstanceId;
        else if (preview.Entity.Lifecycle.State is EntityLifecycleState.InPlacement)
            Player.CancelPlacement(preview);
    }

    private Entity? Resolve(EntityRef? reference) => CommandScript.Resolve(game, reference, _placed);

    private ValidationResult Issue(AiCommand command, Func<ValidationResult> give)
    {
        Issuing(command);
        var result = give();
        Issued(command, result);
        Outcomes[_giving] = result.IsValid ? "accepted" : $"refused: {result.Message}";
        if (result.IsValid)
            Accepted[command.Kind] = Accepted.GetValueOrDefault(command.Kind) + 1;
        else
        {
            var messages = Refused.TryGetValue(command.Kind, out var existing) ? existing : Refused[command.Kind] = [];
            messages[result.Message] = messages.GetValueOrDefault(result.Message) + 1;
        }

        return result;
    }

    private void Skip(ScriptedCommand command)
    {
        Skipped[command.Kind] = Skipped.GetValueOrDefault(command.Kind) + 1;
        Outcomes[command.Index] = "skipped: what it names isn't there";
    }
}
