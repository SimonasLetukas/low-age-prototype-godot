using FluentAssertions;
using LowAgeCommon;
using LowAgeCommon.Extensions;
using LowAgeRunner;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Structure = LowAgeCore.Structure;
using Unit = LowAgeCore.Unit;

/// <summary>
/// Steps for scenarios with fortifications on the gameplay test blueprint: A's yard raises them on chosen tiles, a unit
/// walks onto them.
/// </summary>
public static class Fortifications
{
    /// <summary>
    /// A field for fortifications in its middle: A's start area at the top left, B's at the bottom right.
    /// </summary>
    public const string FortField = """
        ..............
        .00...........
        .00...........
        ..............
        ..............
        ..............
        ..............
        ..............
        ...........11.
        ...........11.
        """;

    /// <summary>
    /// A's yard raises the structure on exactly these tiles (turned as they need), placed when the planning phase
    /// ends.
    /// </summary>
    public static void RaiseOn(Peer peer, EntityId structure, params Vector2Int[] tiles)
        => RaiseTurned(peer, structure, null, tiles);

    /// <summary>A's yard raises steps from the low step up to the top step (see <see cref="RaiseOn(Peer, EntityId,
    /// Vector2Int[])"/>).</summary>
    public static void RaiseSteps(Peer peer, Vector2Int low, Vector2Int top) => RaiseTurned(peer, Steps, top, low, top);

    private static void RaiseTurned(Peer peer, EntityId structure, Vector2Int? topStep, params Vector2Int[] tiles)
    {
        var raise = (LowAgeCore.Build)Play.Own(peer, Yard).GetAbility(Raise)!;
        var preview = peer.LocalPlayer.BeginPlacement(raise, structure);
        var wanted = tiles.ToHashSet();
        var candidates = tiles.SelectMany(tile => IterateVector2Int.Positions(3, 3).Select(offset => tile - Vector2Int.One + offset)).Distinct().ToList();
        for (var rotation = 0; rotation < 4; rotation++)
        {
            foreach (var at in candidates)
                if (preview.MoveTo(at) && preview.Entity.OccupyingPositions.ToHashSet().SetEquals(wanted)
                    && (topStep is null || TopStepOf((Structure)preview.Entity).Equals(topStep)))
                {
                    peer.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
                    return;
                }

            preview.Rotate();
        }

        throw new InvalidOperationException($"{structure} can't be raised on {string.Join(", ", tiles)}.");
    }

    /// <summary>Where the steps' top step lies, turned as the structure is (as its ascendable's levels turn).</summary>
    private static Vector2Int TopStepOf(Structure steps)
    {
        var turns = IsometricRotation.BottomRight.CountTo(steps.Rotation);
        var unturned = steps.Rotation is IsometricRotation.BottomLeft or IsometricRotation.TopRight
            ? new Vector2Int(steps.Size.Y, steps.Size.X)
            : steps.Size;
        return StepsPath.RotateClockwiseInside(unturned, turns)[0].Start + steps.PrimaryPosition;
    }

    /// <summary>
    /// The unit walks to the point (over its turns' actions), ending its action there: each action onto it if it can,
    /// otherwise onto the closest point of the point's level, if any.
    /// </summary>
    public static void WalkTo(Session session, Unit unit, Vector2Int to, bool highGround)
    {
        var peer = session.Peer(unit.Player);
        for (var turn = 0; turn < 6 && IsAt(unit) is false; turn++)
        {
            Play.UntilInAction(session, unit);
            var targets = peer.Game.Movement.GetMoveTargets(unit).ToList();
            var target = targets.FirstOrDefault(point => point.Position.Equals(to) && point.IsHighGround == highGround)
                         ?? targets.OrderBy(point => point.IsHighGround != highGround)
                             .ThenBy(point => MathF.Sqrt(MathF.Pow(point.Position.X - to.X, 2) + MathF.Pow(point.Position.Y - to.Y, 2))).First();
            peer.LocalPlayer.RequestMove(unit, target).Message.Should().BeNullOrEmpty();
            session.Run();
            Play.EndTurnOf(session, unit);
        }

        IsAt(unit).Should().BeTrue($"it walked to {to}{(highGround ? " on high ground" : "")}");
        return;

        bool IsAt(Unit walker) => walker.PrimaryPosition.Equals(to) && walker.IsPointOnHighGround == highGround;
    }

    public static int CountOf(Unit unit, BehaviourId behaviour)
        => unit.Behaviours.Count(each => each.Blueprint.Id.Equals(behaviour));
}
