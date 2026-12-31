namespace LowAgeBalance;

/// <summary>
/// What an actor is told to do, in a way that holds in any copy of the game: steps one after the other, each a move, an
/// attack or an ability with its aim.
/// </summary>
public sealed record Order(string Name, IReadOnlyList<Order.Step> Steps)
{
    /// <summary>One command; what it is about is named by ids and positions, not by objects of one game.</summary>
    public abstract record Step;

    public sealed record MoveTo(Vector2Int Position, bool IsOnHighGround) : Step;

    public sealed record Attack(Guid Target, Data.AttackType Type) : Step;

    /// <summary>An attack at a tile, where an ability standing in for it aims at one.</summary>
    public sealed record AttackTile(Vector2Int At, Data.AttackType Type) : Step;

    /// <param name="Tile">The tile aimed at, or the second aim after the target.</param>
    public sealed record Use(Data.AbilityId Ability, Guid? Target = null, Vector2Int? Tile = null) : Step;

    /// <summary>The ability it uses, if any (what is measured by ability goes by it).</summary>
    public Data.AbilityId? Ability => Steps.OfType<Use>().FirstOrDefault()?.Ability;

    public static Order Nothing { get; } = new("nothing", []);

    public static Order Of(params Step[] steps) => new(string.Join(", then ", steps.Select(NameOf)), steps);

    private static string NameOf(Step step) => step switch
    {
        MoveTo => "move",
        Attack attack => attack.Type.Equals(Data.AttackType.Melee) ? "strike" : "shoot",
        AttackTile => "shoot at a tile",
        Use use => use.Ability.ToString(),
        _ => throw new ArgumentOutOfRangeException(nameof(step))
    };

    /// <summary>Gives the commands, the session running after each.</summary>
    /// <returns>Whether every one was accepted (none is given after one that wasn't, or once the actor is gone).</returns>
    public bool Give(Session session, Peer peer, Guid actorId)
    {
        foreach (var step in Steps)
        {
            if (peer.Game.Entities.GetById(actorId) is not Actor actor || Give(step, peer, actor).IsValid is false)
                return false;

            session.Run();
        }

        return true;
    }

    /// <summary>Gives one command; its outcome is there once the session ran.</summary>
    public static ValidationResult Give(Step step, Peer peer, Actor actor)
    {
        var game = peer.Game;
        var player = peer.LocalPlayer;
        switch (step)
        {
            case MoveTo move when actor is Unit unit:
                return player.GetMoveTargets(unit).FirstOrDefault(point => point.Position.Equals(move.Position)
                                                                          && point.IsHighGround == move.IsOnHighGround)
                    is { } to
                    ? player.RequestMove(unit, to)
                    : ValidationResult.Invalid("It can't go there.");
            case AttackTile shot:
                return game.Map!.Grid.GetHighestTile(shot.At) is { } tile
                    ? player.RequestAttack(actor, tile, shot.Type)
                    : ValidationResult.Invalid("There is no such tile.");
            case Attack attack when game.Entities.GetById(attack.Target) is { } target:
                return player.RequestAttack(actor, target, attack.Type);
            case Use use when actor.Abilities.FirstOrDefault(each => each.Blueprint.Id.Equals(use.Ability)) is { } ability:
                return ability switch
                {
                    Instant instant => player.UseInstant(instant),
                    Toggle toggle => player.UseToggle(toggle),
                    Target aimed => player.UseTarget(aimed,
                        use.Tile is { } at ? game.Map!.Grid.GetHighestTile(at) : null,
                        use.Target is { } id ? game.Entities.GetById(id) : null),
                    _ => ValidationResult.Invalid("It is used by itself.")
                };
            default:
                return ValidationResult.Invalid("What it is about is gone.");
        }
    }
}
