using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

/// <summary>
/// The core entity registry and the initiative order over core actors.
/// </summary>
public class EntityRegistryTests
{
    private static Data.Unit UnitWithInitiative() => TestBlueprints.Unit(initiative: 5);

    private static LowAgeCore.Unit CompletedUnit(Player player, int creationToken)
    {
        var unit = new LowAgeCore.Unit(UnitWithInitiative(), player, Guid.NewGuid()) { CreationToken = creationToken };
        unit.Lifecycle.ForceCandidate();
        unit.Lifecycle.MarkPlaced();
        unit.Lifecycle.MarkCompleted();
        return unit;
    }

    [Fact]
    public void Registry_ShouldKeepAdditionOrder_AndReuseFreedSlots_LikeADictionary()
    {
        var sut = new EntityRegistry();
        var reference = new Dictionary<Guid, LowAgeCore.Entity>();
        var units = Enumerable.Range(0, 4).Select(i => CompletedUnit(CoreTestData.Uee, i)).ToList();

        foreach (var unit in units.Take(3)) { sut.Add(unit); reference[unit.InstanceId] = unit; }
        sut.Remove(units[1]); reference.Remove(units[1].InstanceId);
        sut.Add(units[3]); reference[units[3].InstanceId] = units[3];

        sut.All.Should().Equal(reference.Values);
        sut.GetById(units[1].InstanceId).Should().BeNull();
        sut.GetById(units[3].InstanceId).Should().BeSameAs(units[3]);
    }

    [Fact]
    public void Registry_ShouldRaiseAddedAndRemoved_AndListCandidates()
    {
        var sut = new EntityRegistry();
        var log = new List<string>();
        sut.Added += e => log.Add($"added {e.CreationToken}");
        sut.Removed += e => log.Add($"removed {e.CreationToken}");
        var candidate = new LowAgeCore.Unit(UnitWithInitiative(), CoreTestData.Uee, Guid.NewGuid()) { CreationToken = 7 };
        candidate.Lifecycle.ForceCandidate();
        var completed = CompletedUnit(CoreTestData.Uee, 8);

        sut.Add(candidate);
        sut.Add(completed);
        sut.Remove(completed);
        sut.Remove(completed);

        sut.GetCandidates().Should().Equal(candidate);
        log.Should().Equal("added 7", "added 8", "removed 8");
    }

    [Fact]
    public void InitiativeOrder_ShouldAlternatePlayers_ForEqualInitiative_WithRotatingPriority()
    {
        var sut = new InitiativeOrder([CoreTestData.Uee, CoreTestData.Revelators], new SharedRandom(1));
        var revelators1 = CompletedUnit(CoreTestData.Revelators, 1);
        var revelators2 = CompletedUnit(CoreTestData.Revelators, 2);
        var uee3 = CompletedUnit(CoreTestData.Uee, 3);
        var uee4 = CompletedUnit(CoreTestData.Uee, 4);
        IList<LowAgeCore.Actor> actors = [revelators1, revelators2, uee3, uee4];

        var first = sut.Sort(actors, a => a, _ => false, deterministic: true);
        var second = sut.Sort(actors, a => a, _ => false, deterministic: true);

        first.Should().Equal(revelators1, uee3, uee4, revelators2);
        second.Should().Equal(new LowAgeCore.Actor[] { revelators1, uee3, uee4, revelators2 },
            "the priority rotated twice in the first round, back to the start");
    }

    [Fact]
    public void InitiativeOrder_ShouldBreakEqualCreationTokens_ByInstanceId_WhateverOrderTheActorsComeIn()
    {
        // A unit an effect created may share its token with a later placement, and the registry's order may differ
        // between peers (a placing peer adds its candidate earlier)
        var units = Enumerable.Range(1, 4).Select(_ => CompletedUnit(CoreTestData.Uee, 3)).ToList();
        IList<LowAgeCore.Actor> Sorted(IEnumerable<LowAgeCore.Unit> order) =>
            new InitiativeOrder([CoreTestData.Uee], new SharedRandom(7)).Sort<LowAgeCore.Actor>(order.ToList(), a => a,
                _ => false, deterministic: false);

        Sorted(units).Should().Equal(Sorted(Enumerable.Reverse(units)));
    }

    [Fact]
    public void NextCreationToken_ShouldFollowEveryPlacedEntitysToken_NotCandidates()
    {
        var sut = new EntityRegistry();
        sut.Add(CompletedUnit(CoreTestData.Uee, 4));
        sut.Add(CompletedUnit(CoreTestData.Revelators, 9));
        var candidate = new LowAgeCore.Unit(UnitWithInitiative(), CoreTestData.Uee, Guid.NewGuid())
        {
            CreationToken = 20
        };
        candidate.Lifecycle.ForceCandidate();
        sut.Add(candidate);

        sut.NextCreationToken().Should().Be(10);
    }

    [Fact]
    public void InitiativeOrder_ShouldSkipActorsThatAreNotCompletedOrSkipped()
    {
        var sut = new InitiativeOrder([CoreTestData.Uee], new SharedRandom(1));
        var completed = CompletedUnit(CoreTestData.Uee, 1);
        var skipped = CompletedUnit(CoreTestData.Uee, 2);
        var notCompleted = new LowAgeCore.Unit(UnitWithInitiative(), CoreTestData.Uee, Guid.NewGuid());

        sut.Sort<LowAgeCore.Actor>([completed, skipped, notCompleted], a => a, a => a == skipped, deterministic: true)
            .Should().Equal(completed);
    }

    [Fact]
    public void InitiativeOrder_ShouldRollTheCurrentInitiative_Deterministically_ForTheSameSeed()
    {
        IList<int> Roll(SharedRandom random)
        {
            var units = Enumerable.Range(1, 5).Select(i => CompletedUnit(CoreTestData.Uee, i)).ToList();
            new InitiativeOrder([CoreTestData.Uee], random).Sort<LowAgeCore.Actor>(units, a => a, _ => false,
                deterministic: false);
            return units.Select(u => (int)(u.Stats.Initiative!.CurrentAmount * 10)).ToList();
        }

        Roll(new SharedRandom(42)).Should().Equal(Roll(new SharedRandom(42)));
    }

    [Fact]
    public void InitiativeOrders_OfDifferentGames_ShouldNotShareTheirRandomStream()
    {
        var first = new SharedRandom(42);
        var second = new SharedRandom(42);
        IList<int> Roll(SharedRandom random)
        {
            var units = Enumerable.Range(1, 5).Select(i => CompletedUnit(CoreTestData.Uee, i)).ToList();
            new InitiativeOrder([CoreTestData.Uee], random).Sort<LowAgeCore.Actor>(units, a => a, _ => false,
                deterministic: false);
            return units.Select(u => (int)(u.Stats.Initiative!.CurrentAmount * 10)).ToList();
        }

        var firstGameRolls = Roll(first);
        Roll(second).Should().Equal(firstGameRolls, "rolling in one game doesn't advance another game's stream");
    }

    [Fact]
    public void Registry_ShouldRelayDamageAndHealingOfItsActors_UntilTheyAreRemoved()
    {
        var sut = new EntityRegistry();
        var target = CompletedUnit(CoreTestData.Uee, 1);
        var source = CompletedUnit(CoreTestData.Revelators, 2);
        var log = new List<string>();
        sut.RawDamageDone += (to, from, amount, _) => log.Add($"raw {amount} to {to.Player.StableId} from {from.Player.StableId}");
        sut.EntityHealed += (actor, amount) => log.Add($"healed {amount}");
        sut.Add(target);

        target.Vitals.ReceiveDamage(source, 2, DamageType.Pure, true, true, false);
        target.Vitals.Heal(1, false);
        sut.Remove(target);
        target.Vitals.ReceiveDamage(source, 1, DamageType.Pure, true, true, false);

        log.Should().Equal(
            $"raw 2 to {CoreTestData.Uee.StableId} from {CoreTestData.Revelators.StableId}",
            "healed 1");
    }

    [Fact]
    public void Registry_ShouldRelayPlacementAndDestructionOfItsEntities()
    {
        var sut = new EntityRegistry();
        var unit = (LowAgeCore.Unit)sut.Create(UnitWithInitiative(), CoreTestData.Uee, Guid.NewGuid());
        var log = new List<string>();
        sut.EntityPlaced += _ => log.Add("placed");
        sut.EntityDestroyed += (_, source, triggers) => log.Add($"destroyed by {source is null} {triggers}");

        unit.ForceCandidate(Vector2Int.Zero, 1);
        unit.TryPlace();
        unit.Destroy(null, false);

        log.Should().Equal("placed", "destroyed by True False");
    }
}
