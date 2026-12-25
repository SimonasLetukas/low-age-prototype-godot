using LowAgeRunner;
using Actor = LowAgeCore.Actor;
using Entity = LowAgeCore.Entity;

namespace LowAgeTests.Runner;

/// <summary>Steps scenarios use to play a session.</summary>
public static class Play
{
    /// <summary>Every player ends the planning phase.</summary>
    public static void EndPlanningPhase(Session session)
    {
        foreach (var peer in session.Peers)
            peer.LocalPlayer.EndTurn();
        session.Run();
    }

    /// <summary>Each actor in action's owner ends its action until the next planning phase.</summary>
    public static void PlayActionPhase(Session session)
    {
        for (var actions = 0; actions < 100; actions++)
        {
            var peer = session.Peers[0];
            if (peer.Game.Turns.CurrentPhase.Equals(TurnPhase.Planning))
                return;

            var actor = peer.Game.Turns.ActorInAction!;
            session.Peer(actor.Player).LocalPlayer.EndTurn();
            session.Run();
        }

        throw new InvalidOperationException("The action phase didn't end.");
    }

    /// <summary>
    /// The action phase is played until the actor is in action (each actor before it ends its action), within this
    /// turn and the next ones.
    /// </summary>
    public static void UntilInAction(Session session, Actor actor)
    {
        for (var actions = 0; actions < 100; actions++)
        {
            var game = session.Peers[0].Game;
            if (game.Turns.CurrentPhase.Equals(TurnPhase.Planning))
            {
                EndPlanningPhase(session);
                continue;
            }

            if (game.Turns.ActorInAction is { } inAction && inAction.Equals(actor))
                return;

            EndAction(session, game.Turns.ActorInAction!);
        }

        throw new InvalidOperationException($"{actor.Blueprint.Id} never got in action.");
    }

    /// <summary>The actor's owner ends its action (see <see cref="EndAction"/>).</summary>
    public static void EndTurnOf(Session session, Actor actor) => EndAction(session, actor);

    /// <summary>
    /// The actor's owner ends its action; an actor that must attack makes its first legal attack first, as its player
    /// would have to (<see cref="LocalPlayer.LegalAttacks"/>), its action then ending at once or by the request.
    /// </summary>
    private static void EndAction(Session session, Actor actor)
    {
        var player = session.Peer(actor.Player).LocalPlayer;
        if (LocalPlayer.MustAttack(actor) && player.LegalAttacks(actor).FirstOrDefault() is ({ } target, var type))
        {
            player.RequestAttack(actor, target, type);
            session.Run();
        }

        player.EndTurn();
        session.Run();
    }

    /// <summary>The planning phase ends and the action phase is played out (the next planning phase starts).</summary>
    public static void Turn(Session session)
    {
        EndPlanningPhase(session);
        PlayActionPhase(session);
    }

    /// <summary>The player's (single) entity of the blueprint, as the peer sees it.</summary>
    public static T EntityOf<T>(Peer peer, Player owner, EntityId blueprint) where T : Entity
        => peer.Game.Entities.All.OfType<T>().Single(entity => entity.Player.Equals(owner)
                                                               && entity.Blueprint.Id.Equals(blueprint));

    /// <summary>The player's entity of the blueprint at the position (when it has several), as the peer sees it.</summary>
    public static T EntityOf<T>(Peer peer, Player owner, EntityId blueprint, LowAgeCommon.Vector2Int at) where T : Entity
        => peer.Game.Entities.All.OfType<T>().Single(entity => entity.Player.Equals(owner)
                                                               && entity.Blueprint.Id.Equals(blueprint)
                                                               && entity.PrimaryPosition.Equals(at));

    /// <summary>How much of the resource the player has stockpiled, as the peer sees it.</summary>
    public static int Stockpile(Peer peer, Player player, ResourceId resource)
        => peer.Game.Resources.GetCurrentPlayerStockpile(player)
            .Where(payment => payment.Resource.Equals(resource))
            .Sum(payment => payment.Amount);

    /// <summary>The player's maximum income of the resource per planning phase, as the peer sees it.</summary>
    public static int MaximumIncome(Peer peer, Player player, ResourceId resource)
        => peer.Game.Resources.GetMaximumPlayerIncome(player)
            .Where(payment => payment.Resource.Equals(resource))
            .Sum(payment => payment.Amount);

    /// <summary>The peer's own entity of the blueprint.</summary>
    public static Actor Own(Peer peer, EntityId blueprint) => EntityOf<Actor>(peer, peer.Player, blueprint);
}
