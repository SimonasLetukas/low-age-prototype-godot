namespace LowAgeBalance;

/// <summary>
/// Who plays one side of a fight. It gives its commands through its peer's <see cref="LocalPlayer"/> and lets the session
/// run after each, so it can go on from any point of a game (as a try in a copy does).
/// </summary>
public interface IFighter
{
    /// <summary>Its planning phase; ending it is the caller's.</summary>
    void Plan(Session session, Peer me);

    /// <summary>Its actor's action; ending it is the caller's.</summary>
    void Act(Session session, Peer me, Actor actor);
}

/// <summary>It does nothing.</summary>
public sealed class IdleFighter : IFighter
{
    public void Plan(Session session, Peer me)
    {
    }

    public void Act(Session session, Peer me, Actor actor)
    {
    }
}

/// <summary>Plays a session on, from wherever it is, with someone deciding for each peer.</summary>
public static class Fighting
{
    /// <param name="fighters">One for each peer, in the peers' order.</param>
    /// <param name="untilTurn">It stops when this turn's planning phase starts, or when the game is over.</param>
    /// <param name="afterAction">Whether to go on, asked after every action.</param>
    public static void PlayOn(Session session, IReadOnlyList<IFighter> fighters, int untilTurn,
        Func<bool>? afterAction = null)
    {
        var game = session.Peers[0].Game;
        while (game.Defeat.IsGameOver is false)
        {
            if (game.Turns.CurrentPhase.Equals(Data.TurnPhase.Planning))
            {
                if (game.Turns.CurrentTurn >= untilTurn)
                    return;

                for (var i = 0; i < fighters.Count; i++)
                {
                    fighters[i].Plan(session, session.Peers[i]);
                    EndTurn(session.Peers[i]);
                }

                session.Run();
                continue;
            }

            if (game.Turns.ActorInAction is not { } acting)
                throw new InvalidOperationException("Nobody acts in the action phase.");

            FinishAction(session, fighters, acting);
            if (afterAction?.Invoke() is false)
                return;
        }
    }

    /// <summary>The actor in action acts (as far as it can still) and its action ends.</summary>
    public static void FinishAction(Session session, IReadOnlyList<IFighter> fighters, Actor acting, bool acts = true)
    {
        var index = session.Peers.ToList().FindIndex(peer => peer.Player.Equals(acting.Player));
        var owner = session.Peers[index];
        if (acts && owner.Game.Entities.GetById(acting.InstanceId) is Actor own)
            fighters[index].Act(session, owner, own);
        if (IsInAction(owner, acting.InstanceId) && EndTurn(owner).IsValid is false)
        {
            // It must attack and still can: the simplest legal attack
            var (target, type) = owner.LocalPlayer.LegalAttacks(owner.Game.Turns.ActorInAction!)[0];
            owner.LocalPlayer.RequestAttack(owner.Game.Turns.ActorInAction!, target, type);
            session.Run();
            if (IsInAction(owner, acting.InstanceId))
                EndTurn(owner);
        }

        session.Run();
    }

    /// <summary>Whether the peer's actor with the id is in action, and nobody asked to end its action.</summary>
    public static bool IsInAction(Peer peer, Guid actor)
        => peer.Game.Defeat.IsGameOver is false
           && peer.Game.Turns.CurrentPhase.Equals(Data.TurnPhase.Action)
           && peer.Game.Turns.IsEndRequested is false
           && peer.Game.Turns.ActorInAction?.InstanceId == actor;

    private static ValidationResult EndTurn(Peer peer)
        => peer.Game.Turns.IsEndRequested ? ValidationResult.Valid : peer.LocalPlayer.EndTurn();
}
