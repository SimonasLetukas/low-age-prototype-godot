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

    /// <summary>The peer's own entity of the blueprint.</summary>
    public static Actor Own(Peer peer, EntityId blueprint) => EntityOf<Actor>(peer, peer.Player, blueprint);
}
