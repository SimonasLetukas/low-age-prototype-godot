using LowAgeAI;
using LowAgeCommon;

namespace LowAgeRunner;

/// <summary>
/// An entity named so that a replay of the game finds it again although entity ids are random: the
/// <see cref="Ordinal"/>-th entity of its owner and blueprint in creation order (by creation token), or the candidate
/// placed by an earlier command of the script (<see cref="PlacedBy"/>, while it is a candidate).
/// </summary>
public sealed record EntityRef(int Owner, string Blueprint, int Ordinal, int? PlacedBy)
{
    public override string ToString() => PlacedBy is { } command
        ? $"{Blueprint} placed by command {command}"
        : $"{Blueprint} #{Ordinal + 1} of player {Owner}";
}

/// <summary>
/// One command a bot gave, recorded so it can be given again in a replay: when (its player, turn and phase; in the
/// action phase, during its actor's action) and what (kind, actor, ability, target, position, …).
/// </summary>
public sealed record ScriptedCommand
{
    public required int Index { get; init; }
    public required int Player { get; init; }
    public required int Turn { get; init; }

    /// <summary>Given during its actor's action (otherwise in the planning phase).</summary>
    public required bool InAction { get; init; }

    public required string Kind { get; init; }
    public EntityRef? Actor { get; init; }
    public string? Ability { get; init; }
    public EntityRef? Target { get; init; }

    /// <summary>Where: the tile targeted, the move's destination or the placed entity's position.</summary>
    public Vector2Int? Position { get; init; }

    public bool HighGround { get; init; }
    public Data.AttackType? AttackType { get; init; }
    public Data.ResearchId? Research { get; init; }

    /// <summary>What a placement builds, and facing where.</summary>
    public string? Blueprint { get; init; }
    public IsometricRotation? Rotation { get; init; }

    /// <summary>Whether the game accepted it when it was recorded (a replay may differ).</summary>
    public bool Accepted { get; init; }

    public override string ToString()
    {
        var parts = new List<string> { $"{Index}: turn {Turn} {(InAction ? "action" : "planning")}, player {Player}:" };
        parts.Add(Kind);
        if (Actor is not null)
            parts.Add(Actor.ToString());
        if (Ability is not null)
            parts.Add($"with {Ability}");
        if (Blueprint is not null)
            parts.Add($"building {Blueprint} facing {Rotation}");
        if (Research is not null)
            parts.Add($"researching {Research}");
        if (Target is not null)
            parts.Add($"on {Target}");
        if (Position is { } position)
            parts.Add($"at {position}{(HighGround ? " (high ground)" : "")}");
        if (AttackType is not null)
            parts.Add($"({AttackType})");
        return string.Join(" ", parts);
    }
}

/// <summary>
/// The commands the bots of a game gave, in order, recorded so that the game can be replayed with some of them (see
/// <see cref="ScriptedBot"/>, <see cref="Shrinker"/>).
/// </summary>
public sealed class CommandScript
{
    public List<ScriptedCommand> Commands { get; } = [];

    /// <summary>Starts recording the commands of the game's bots (before it is played).</summary>
    public static CommandScript Record(BotGame game)
    {
        var script = new CommandScript();
        var placed = new Dictionary<Guid, int>();
        foreach (var (peer, controller) in game.Session.Peers.Zip(game.Controllers))
            controller.Bot.Issued += (command, result) => script.Add(peer.Game, peer.Player.StableId, command,
                result, placed);
        return script;
    }

    private void Add(Game game, int player, AiCommand command, ValidationResult result, Dictionary<Guid, int> placed)
    {
        var index = Commands.Count;
        var building = command.Kind is "build" or "build retried";
        Commands.Add(new ScriptedCommand
        {
            Index = index,
            Player = player,
            Turn = game.Turns.CurrentTurn,
            InAction = game.Turns.CurrentPhase.Equals(Data.TurnPhase.Action),
            Kind = command.Kind,
            Actor = command.Actor is null ? null : Ref(game, command.Actor, placed),
            Ability = command.Ability?.Blueprint.Id.ToString(),
            Target = building || command.Target is null ? null : Ref(game, command.Target, placed),
            Position = building
                ? command.Target!.PrimaryPosition
                : command.Tile?.Position ?? command.Destination?.Position,
            HighGround = command.Tile?.Point?.IsHighGround ?? command.Destination?.IsHighGround ?? false,
            AttackType = command.AttackType,
            Research = command.Research,
            Blueprint = building ? command.Target!.Blueprint.Id.ToString() : null,
            Rotation = building ? (command.Target as Actor)?.Rotation : null,
            Accepted = result.IsValid
        });

        if (building && result.IsValid)
            placed[command.Target!.InstanceId] = index;
    }

    /// <summary>The entity as a reference that a replay can find again.</summary>
    public static EntityRef Ref(Game game, Entity entity, IReadOnlyDictionary<Guid, int> placed)
    {
        if (entity.CreationToken == 0 && placed.TryGetValue(entity.InstanceId, out var command))
            return new EntityRef(entity.Player.StableId, entity.Blueprint.Id.ToString(), -1, command);

        var ordinal = SameKind(game, entity.Player.StableId, entity.Blueprint.Id.ToString())
            .FindIndex(other => other.Equals(entity));
        return new EntityRef(entity.Player.StableId, entity.Blueprint.Id.ToString(), ordinal, null);
    }

    /// <summary>The entity a reference names in this game (none: it isn't there).</summary>
    public static Entity? Resolve(Game game, EntityRef? reference, IReadOnlyDictionary<int, Guid> placedByCommand)
    {
        if (reference is null)
            return null;

        if (reference.PlacedBy is { } command)
            return placedByCommand.TryGetValue(command, out var id) ? game.Entities.GetById(id) : null;

        var sameKind = SameKind(game, reference.Owner, reference.Blueprint);
        return reference.Ordinal >= 0 && reference.Ordinal < sameKind.Count ? sameKind[reference.Ordinal] : null;
    }

    /// <summary>The player's placed entities of the blueprint, in creation order.</summary>
    private static List<Entity> SameKind(Game game, int owner, string blueprint) => game.Entities.All
        .Where(entity => entity.Player.StableId == owner && entity.Blueprint.Id.ToString() == blueprint
                                                         && entity.CreationToken > 0
                                                         && entity.Lifecycle.IsBeingDestroyed is false)
        .OrderBy(entity => entity.CreationToken)
        .ToList();

    /// <summary>A script of some of these commands (in their order).</summary>
    public CommandScript With(IEnumerable<ScriptedCommand> commands)
    {
        var script = new CommandScript();
        script.Commands.AddRange(commands);
        return script;
    }

    public override string ToString() => string.Join("\n", Commands);
}
