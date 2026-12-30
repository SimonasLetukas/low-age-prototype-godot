using FluentAssertions;
using LowAgeCommon;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Doodad = LowAgeCore.Doodad;
using Entity = LowAgeCore.Entity;
using Target = LowAgeCore.Target;
using Tile = LowAgeCore.Tile;
using Unit = LowAgeCore.Unit;

/// <summary>
/// A doodad standing in as the unit it was made of, on a tile chosen by an ability's second aim (B's conjurer makes images
/// of A's units, like the Omen's Rendition): where it can be, as whom it counts, what hurting it does and how it goes.
/// </summary>
public class StandingInScenarios
{
    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    private const string Field = """
        ................
        ................
        ..000...........
        ..000......1....
        ..000...........
        ................
        ................
        ................
        ................
        ................
        """;

    private static ScenarioBuilder Conjuring(params EntityId[] of) => Scenario(of, [Conjurer]).WithMap(Field);

    private static Target ConjureOf(Peer peer) => (Target)Play.Own(peer, Conjurer).GetAbility(Conjure)!;

    private static T Seen<T>(Peer peer, T entity) where T : Entity => (T)peer.Game.Entities.GetById(entity.InstanceId)!;

    private static List<Doodad> Images(Peer peer) => peer.Game.Entities.All.OfType<Doodad>()
        .Where(doodad => doodad.Blueprint.Id.Equals(Image)).ToList();

    /// <summary>What the entity lost of its health and shields.</summary>
    private static int Lost(Entity entity) => new[] { entity.Stats!.Health, entity.Stats.Shields }
        .Sum(vitals => vitals is null ? 0 : (int)(vitals.MaxAmount - vitals.CurrentAmount));

    /// <summary>The tiles an image of the unit fits on, of those the second aim can select.</summary>
    private static List<Tile> FreeTiles(Peer peer, Unit of) => ConjureOf(peer).GetSecondTargetPositions(of)
        .OrderBy(at => at.X).ThenBy(at => at.Y)
        .Select(at => peer.Game.Map!.Grid.GetHighestTile(at)!)
        .Where(tile => ConjureOf(peer).ValidateActivation(new TargetRequest { Tile = tile, Entity = of }).IsValid)
        .ToList();

    /// <summary>B's conjurer makes an image of A's unit, on the last tile it fits on: there once its action ended.</summary>
    private static Doodad MakeImage(Session session, EntityId of, Func<Tile, bool>? on = null)
    {
        var peerB = session.Peer(B);
        Play.UntilInAction(session, Play.Own(peerB, Conjurer));
        var unit = Play.EntityOf<Unit>(peerB, A, of);
        var before = Images(peerB).ToHashSet();
        var tile = FreeTiles(peerB, unit).Last(tile => on?.Invoke(tile) is not false);
        peerB.LocalPlayer.UseTarget(ConjureOf(peerB), tile, unit).Message.Should().BeNullOrEmpty();
        Play.EndTurnOf(session, Play.Own(peerB, Conjurer));
        return Images(peerB).Single(image => before.Contains(image) is false);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void H41_AnImage_ShouldStandWhereItWasPreviewed_AsLargeAndAsHurtAsItsUnit_WhosePlayersItIs(int size)
    {
        var of = size switch { 1 => Fighter, 2 => Brute, _ => Ram };
        var session = Conjuring(of).Start();
        var peerB = session.Peer(B);
        foreach (var peer in session.Peers)
            Play.EntityOf<Unit>(peer, A, of).Stats.Health!.Apply(Change.SubtractCurrent, 4);
        Play.UntilInAction(session, Play.Own(peerB, Conjurer));
        var (conjure, unit) = (ConjureOf(peerB), Play.EntityOf<Unit>(peerB, A, of));
        var tile = FreeTiles(peerB, unit).Last();
        var previewed = conjure.PreviewCreations(tile, unit).Should().ContainSingle().Which.Creation;
        previewed.Area.Should().Be(new Area(tile.Position, Vector2Int.One * size));

        peerB.LocalPlayer.UseTarget(conjure, tile, unit).Message.Should().BeNullOrEmpty();
        Images(peerB).Should().BeEmpty("only as its maker's action ends");
        Play.EndTurnOf(session, Play.Own(peerB, Conjurer));

        foreach (var peer in session.Peers)
        {
            var image = Images(peer).Should().ContainSingle().Which;
            image.OccupyingPositions.Should().BeEquivalentTo(previewed.Area.ToList());
            image.Player.Should().Be(A);
            var original = Seen(peer, unit);
            foreach (var stat in original.Stats.Combat)
                image.Stats!.Combat.Single(copied => copied.StatType.Equals(stat.StatType)).CurrentAmount.Should()
                    .Be(stat.CurrentAmount, $"{stat.StatType}");
            Lost(image).Should().Be(4);
            image.Vitals!.Attributes.Should().Equal(original.Attributes);
            (image.CountsAsUnit, image.CountsAsStructure, image.Equals(image.AimedAt)).Should().Be((true, false, true));
            peer.Game.Turns.CurrentInitiativeQueue.Select(actor => actor.InstanceId).Should().NotContain(image.InstanceId);
        }
    }

    [Fact]
    public void H41_TheSecondAim_ShouldNeedATileInItsAreaAroundTheUnit_AndAFreePlaceForTheWholeImage()
    {
        var session = Conjuring(Brute, Fighter).Start();
        var peerB = session.Peer(B);
        Play.UntilInAction(session, Play.Own(peerB, Conjurer));
        var (conjure, brute, fighter) = (ConjureOf(peerB), Play.EntityOf<Unit>(peerB, A, Brute),
            Play.EntityOf<Unit>(peerB, A, Fighter));
        var grid = peerB.Game.Map!.Grid;
        ValidationResult Use(Vector2Int? at, Entity? of)
            => peerB.LocalPlayer.UseTarget(conjure, at is { } position ? grid.GetHighestTile(position) : null, of);

        conjure.HasSecondAim.Should().BeTrue();
        conjure.ValidateFirstAim(brute).IsValid.Should().BeTrue();
        conjure.ValidateFirstAim(Play.Own(peerB, Conjurer)).IsValid.Should().BeFalse("no enemy");
        conjure.ValidateFirstAim(null).IsValid.Should().BeFalse();
        Use(null, brute).Message.Should().Be("Target must be within the allowed range.", "it is aimed twice");
        Use(brute.PrimaryPosition + new Vector2Int(5, 0), brute).Message.Should()
            .Be("Target must be within the allowed range.", "3 from the unit's edge, though the maker reaches it");
        Use(FreeTiles(peerB, brute)[0].Position, null).IsValid.Should().BeFalse();

        // Each tile around the brute: free for the whole 2×2 image or refused, as the tiles themselves say
        var area = conjure.GetSecondTargetPositions(brute);
        area.Should().BeEquivalentTo(new Circle(2, 0).ToPositions(brute, grid.Size));
        var fits = FreeTiles(peerB, brute).Select(tile => tile.Position).ToHashSet();
        fits.Should().NotBeEmpty();
        foreach (var at in area)
            fits.Contains(at).Should().Be(new Area(at, Vector2Int.One * 2).ToList().All(position =>
                grid.GetTile(position, false) is { } tile && tile.GetOccupants().Any() is false), $"at {at}");
        Use(fighter.PrimaryPosition, brute).Message.Should().Be("There is something in the way already.");

        var chosen = FreeTiles(peerB, brute)[0];
        peerB.LocalPlayer.UseTarget(conjure, chosen, brute).Message.Should().BeNullOrEmpty();
        conjure.CancelActivations();
        Play.EndTurnOf(session, Play.Own(peerB, Conjurer));
        foreach (var peer in session.Peers)
            Images(peer).Should().BeEmpty("cancelled in time");
    }

    [Fact]
    public void G14_AHitOnAnImage_ShouldHurtItWhole_AndItsUnitByHalfAsPure_AsPreviewed_ByItsEnemiesOnly()
    {
        var session = Conjuring(Brute, Fighter).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var image = MakeImage(session, Brute);
        var (conjurer, brute) = (Play.EntityOf<Unit>(peerB, B, Conjurer), Play.EntityOf<Unit>(peerB, A, Brute));

        Play.UntilInAction(session, Play.EntityOf<Unit>(peerA, A, Fighter));
        peerA.LocalPlayer.RequestAttack(Play.EntityOf<Unit>(peerA, A, Fighter), Seen(peerA, image), AttackType.Melee)
            .Message.Should().Be("Target cannot be on the same team!");

        Reach(session, conjurer, image, AttackType.Ranged);
        var preview = image.Vitals!.PreviewAttack(conjurer, AttackType.Ranged);
        preview.Select(entry => entry.Entity.InstanceId).Should().Equal(image.InstanceId, brute.InstanceId);
        preview[1].Damage.Should().Be(2, "half of 4, whatever the armour of either");
        peerB.LocalPlayer.RequestAttack(conjurer, image, AttackType.Ranged).Message.Should().BeNullOrEmpty();
        session.Run();

        foreach (var peer in session.Peers)
        {
            Lost(Seen(peer, image)).Should().Be(preview[0].Damage);
            Lost(Seen(peer, brute)).Should().Be(2);
        }
    }

    /// <summary>The unit walks (over turns) until its attack reaches the entity, in its action.</summary>
    private static void Reach(Session session, Unit unit, Entity entity, AttackType attackType)
    {
        var peer = session.Peer(unit.Player);
        for (var turn = 0; turn < 6; turn++)
        {
            Play.UntilInAction(session, unit);
            if (peer.Game.Combat.ValidateAttack(unit, entity, attackType).IsValid)
                return;

            var next = peer.Game.Movement.GetMoveTargets(unit).MinBy(point
                => Math.Abs(point.Position.X - entity.PrimaryPosition.X) + Math.Abs(point.Position.Y - entity.PrimaryPosition.Y));
            if (next is not null)
                peer.LocalPlayer.RequestMove(unit, next);
            session.Run();
            Play.EndTurnOf(session, unit);
        }

        throw new InvalidOperationException($"{unit} never reached {entity}.");
    }

    [Fact]
    public void F45_AnImage_ShouldBeInTheWayOfItsEnemiesOnly_AndSeeForItsPlayer_NotForItsMaker()
    {
        var session = Conjuring(Ram, Fighter).Start();
        var image = MakeImage(session, Ram);
        foreach (var peer in session.Peers)
        {
            var seen = Seen(peer, image);
            foreach (var at in seen.OccupyingPositions)
            {
                var point = peer.Game.Map!.Grid.GetTile(at, false)!.Point!;
                (seen.CanBeMovedThroughAt(point, A.Team), seen.CanBeMovedThroughAt(point, B.Team)).Should()
                    .Be((true, false), $"at {at}");
                peer.Game.Map!.CanStandOn(Play.EntityOf<Unit>(peer, A, Fighter), peer.Game.Map!.Grid.GetTile(at, false)!)
                    .Should().BeFalse("nobody stands on it");
            }

            (seen.GivesVisionTo(A), seen.GivesVisionTo(B)).Should().Be((true, false));
            seen.GetVision()!.Value.Range.Should().Be((int)Play.EntityOf<Unit>(peer, A, Ram).Stats.Vision!.CurrentAmount);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void F45_AnImage_ShouldBePushed_AsAUnitIs(int size)
    {
        var session = Conjuring(size == 1 ? Fighter : Brute).Start();
        var image = MakeImage(session, size == 1 ? Fighter : Brute, on: tile => tile.Position.X < 12);
        LowAgeCore.Force.CanBePushed(image).Should().BeTrue();
        var from = image.PrimaryPosition;
        foreach (var peer in session.Peers)
            peer.Game.Movement.Push(Seen(peer, image), new Vector2Int(0, 1), 1);

        foreach (var peer in session.Peers)
        {
            var pushed = Seen(peer, image);
            pushed.PrimaryPosition.Should().Be(from + new Vector2Int(0, 1));
            pushed.OccupyingPositions.Should().OnlyContain(at
                => peer.Game.Map!.Grid.GetTile(at, false)!.GetOccupants().Contains(pushed));
        }
    }

    [Fact]
    public void H42_AnImageDestroyed_ShouldBurstAroundItsUnit_SparingIt_AndSlowWhomItHits_ForOneAction()
    {
        var session = Conjuring(Brute, Fighter, Builder).Start();
        var peerB = session.Peer(B);
        var image = MakeImage(session, Brute);
        var brute = Play.EntityOf<Unit>(peerB, A, Brute);
        var besides = new[] { Fighter, Builder }.Select(id => Play.EntityOf<Unit>(peerB, A, id)).Where(unit
            => MultipurposePathfinding.Follower.FootprintDistance(unit.PrimaryPosition, 1, brute.PrimaryPosition, 2) == 1).ToList();
        besides.Should().NotBeEmpty();
        foreach (var peer in session.Peers)
        {
            Seen(peer, image).Stats!.Health!.Apply(Change.SetCurrent, 1);
            Seen(peer, image).Stats!.Shields?.Apply(Change.SetCurrent, 0);
        }

        Reach(session, Play.EntityOf<Unit>(peerB, B, Conjurer), image, AttackType.Ranged);
        var movement = besides.ToDictionary(unit => unit, unit => unit.Movement.MaxAmount);

        peerB.LocalPlayer.RequestAttack(Play.EntityOf<Unit>(peerB, B, Conjurer), image, AttackType.Ranged).Message.Should()
            .BeNullOrEmpty();
        session.Run();

        foreach (var peer in session.Peers)
        {
            Images(peer).Should().BeEmpty();
            Lost(Seen(peer, brute)).Should().Be(2, "its share only");
            foreach (var unit in besides)
            {
                Lost(Seen(peer, unit)).Should().Be(3);
                Seen(peer, unit).Movement.MaxAmount.Should().BeLessThan(movement[unit]);
            }
        }

        var slowed = besides[0];
        Play.UntilInAction(session, slowed);
        slowed.Movement.MaxAmount.Should().BeLessThan(movement[slowed], "in its next action");
        Play.EndTurnOf(session, slowed);
        slowed.Movement.MaxAmount.Should().Be(movement[slowed], "and not after it");
    }

    [Fact]
    public void H42_AnImage_ShouldFadeAfterTheSecondActionPhase_WithoutABurst_InAContinuedGameToo()
    {
        var session = Conjuring(Brute, Fighter).Start();
        var image = MakeImage(session, Brute);
        Play.PlayActionPhase(session);
        Images(session.Peer(A)).Should().ContainSingle("through the next planning phase");
        var save = Save.Of(session.Peer(B).Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);

        foreach (var going in new[] { session, Conjuring(Brute, Fighter).Continuing(save).Start() })
        {
            Images(going.Peer(A)).Single().InstanceId.Should().Be(image.InstanceId);
            Play.EndPlanningPhase(going);
            Images(going.Peer(A)).Should().ContainSingle();
            Play.PlayActionPhase(going);
            foreach (var peer in going.Peers)
            {
                Images(peer).Should().BeEmpty();
                Lost(Play.EntityOf<Unit>(peer, A, Fighter)).Should().Be(0, "it only faded");
            }
        }
    }

    [Fact]
    public void H42_AnImage_ShouldGoWithItsUnit_WithoutABurst_AndTwoOfOneUnitShouldEachHurtIt()
    {
        var session = Conjuring(Brute, Fighter).Start();
        var peerB = session.Peer(B);
        var first = MakeImage(session, Brute);
        Play.PlayActionPhase(session);
        var second = MakeImage(session, Brute);
        var brute = Play.EntityOf<Unit>(peerB, A, Brute);
        var conjurer = Play.EntityOf<Unit>(peerB, B, Conjurer);
        Images(peerB).Should().HaveCount(2);
        foreach (var peer in session.Peers)
        foreach (var image in new[] { first, second })
            Seen(peer, image).Vitals!.ReceiveDamage(Seen(peer, conjurer), 4, DamageType.Pure, false, false, false);
        Lost(Seen(session.Peer(A), brute)).Should().Be(4, "2 through each");

        foreach (var peer in session.Peers)
            Seen(peer, brute).Vitals.ReceiveDamage(Seen(peer, conjurer), 100, DamageType.Pure, true, true, false);
        foreach (var peer in session.Peers)
        {
            Images(peer).Should().BeEmpty("with their unit");
            Lost(Play.EntityOf<Unit>(peer, A, Fighter)).Should().Be(0);
        }
    }

    [Fact]
    public void H41_AnImageWhosePlaceIsTakenMeanwhile_ShouldNotBeMade_AndItsMakerShouldBeTold()
    {
        var session = Conjuring(Brute, Fighter).Start();
        var peerB = session.Peer(B);
        Play.UntilInAction(session, Play.Own(peerB, Conjurer));
        var (brute, fighter) = (Play.EntityOf<Unit>(peerB, A, Brute), Play.EntityOf<Unit>(peerB, A, Fighter));
        var told = new List<(Player Player, string Message)>();
        peerB.Game.Effects.RefusalTold += (player, message) => told.Add((player, message));
        var steps = new[] { new Vector2Int(0, 1), new Vector2Int(1, 0), new Vector2Int(0, -1), new Vector2Int(-1, 0) };
        var (tile, step) = FreeTiles(peerB, brute).SelectMany(tile => steps.Select(step => (tile, step)))
            .First(place => new Area(place.tile.Position, Vector2Int.One * 2).ToList()
                .Contains(fighter.PrimaryPosition + place.step));
        peerB.LocalPlayer.UseTarget(ConjureOf(peerB), tile, brute).Message.Should().BeNullOrEmpty();

        foreach (var peer in session.Peers)
            peer.Game.Movement.Push(Seen(peer, fighter), step, 1);
        new Area(tile.Position, Vector2Int.One * 2).ToList().Should().Contain(fighter.PrimaryPosition);
        Play.EndTurnOf(session, Play.Own(peerB, Conjurer));

        foreach (var peer in session.Peers)
            Images(peer).Should().BeEmpty();
        told.Should().Equal((B, "Image couldn't be created: There is something in the way already."));
    }
}
