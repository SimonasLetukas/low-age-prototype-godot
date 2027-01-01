using System.Runtime.CompilerServices;
using FluentAssertions;
using LowAgeCommon;
using LowAgeData;
using Newtonsoft.Json;

namespace LowAgeTests.Core;

using Game = LowAgeCore.Game;

/// <summary>
/// The real content (the committed data/data.json) works with the core: it loads, its references exist and every
/// definition creates its core object. The only tests that read the real content; all others build their own
/// (<see cref="TestContent"/>).
/// </summary>
public class RealContentTests
{
    private static Blueprint Content => RealContent.Blueprint;

    private static IEnumerable<Data.Actor> Actors => Content.Entities.Units.Cast<Data.Actor>()
        .Concat(Content.Entities.Structures);

    [Fact]
    public void Content_ShouldLoad_WithEveryKindOfDefinition()
    {
        Content.Factions.Should().NotBeEmpty();
        Content.Resources.Should().NotBeEmpty();
        Content.Tiles.Should().NotBeEmpty();
        Content.Entities.Units.Should().NotBeEmpty();
        Content.Entities.Structures.Should().NotBeEmpty();
        Content.Abilities.Should().NotBeEmpty();
        Content.Behaviours.Should().NotBeEmpty();
        Content.Effects.Should().NotBeEmpty();
    }

    [Fact]
    public void ContentWithoutResearchNeeds_ShouldBeTheRealContent_WithoutAnyAbilityNeedingResearch()
    {
        var sut = RealContent.BlueprintWithoutResearchNeeds;

        Content.Abilities.Should().Contain(ability => ability.ResearchNeeded.Count > 0, "otherwise nothing is removed");
        sut.Abilities.Select(ability => ability.Id).Should().Equal(Content.Abilities.Select(ability => ability.Id));
        sut.Abilities.Should().OnlyContain(ability => ability.ResearchNeeded.Count == 0);
        sut.Entities.Units.Count.Should().Be(Content.Entities.Units.Count);
        sut.Effects.Count.Should().Be(Content.Effects.Count);
        sut.Behaviours.Count.Should().Be(Content.Behaviours.Count);
    }

    [Fact]
    public void References_ShouldExist()
    {
        var abilityIds = Content.Abilities.Select(a => a.Id).ToHashSet();
        var entityIds = Content.Entities.Units.Select(u => (EntityId)u.Id)
            .Concat(Content.Entities.Structures.Select(s => (EntityId)s.Id))
            .ToHashSet();
        var resourceIds = Content.Resources.Select(r => r.Id).ToHashSet();

        foreach (var actor in Actors)
            actor.Abilities.Where(id => abilityIds.Contains(id) is false).Should()
                .BeEmpty($"{actor.Id}'s abilities exist");

        foreach (var faction in Content.Factions)
        {
            foreach (var setup in faction.StartingSetups)
            {
                setup.Entities.Where(id => entityIds.Contains(id) is false).Should()
                    .BeEmpty($"{faction.Id}'s {setup.Id} entities exist");
                setup.BonusResources.Select(payment => payment.Resource).Should()
                    .BeSubsetOf(faction.AvailableResources, $"{faction.Id} can hold what {setup.Id} gives");
            }

            faction.AvailableResources.Where(id => resourceIds.Contains(id) is false).Should()
                .BeEmpty($"{faction.Id}'s resources exist");
        }
    }

    [Fact]
    public void EveryDamageASearchOrAPushRuns_ShouldBeMarkedAsAnAreas()
    {
        var damages = Content.Effects.OfType<Data.Damage>().ToDictionary(damage => damage.Id);
        var runByAreas = Content.Effects.OfType<Data.Search>().SelectMany(search => search.Effects)
            .Concat(Content.Effects.OfType<Data.Force>().SelectMany(force => force.OnCollisionEffects));

        runByAreas.Where(id => damages.TryGetValue(id, out var damage) && damage.AreaOfEffect is false).Should()
            .BeEmpty("damage an area deals is marked so (Damage.AreaOfEffect), so that it isn't shared as a single hit");
    }

    [Fact]
    public void EveryTethersChoices_ShouldBeOnesItActsOn()
    {
        foreach (var tether in Content.Behaviours.OfType<Data.Tether>())
        {
            (tether.Joining.Equals(Location.Self) || tether.CalculatedForSourcePathfinding).Should().BeTrue(
                $"{tether.Id} names who joins, which only a tether calculated for its source's pathfinding does");
            (tether.SharesAreaOfEffect.Equals(AreaOfEffectSharing.Never) || tether.SharedDamage).Should().BeTrue(
                $"{tether.Id} says how it shares an area's damage, which only a tether sharing damage does");
        }
    }

    [Fact]
    public void EveryAmmunitionAndReload_ShouldBeOnesThatWork()
    {
        var ammunitions = Content.Behaviours.OfType<Data.Ammunition>().ToList();
        foreach (var ammunition in ammunitions)
        {
            ammunition.AmmunitionAmountLostOnHit.Should().BeInRange(1, ammunition.MaxAmmunitionAmount,
                $"{ammunition.Id} uses on a hit at least 1 and at most what it holds");
            ammunition.AmmunitionAttackTypes.Should().NotBeEmpty($"{ammunition.Id} is for some attack type");
        }

        foreach (var reload in Content.Effects.OfType<Data.Reload>())
            ammunitions.Select(ammunition => ammunition.Id).Should().Contain(reload.AmmunitionToTarget,
                $"{reload.Id} reloads an ammunition");
    }

    [Fact]
    public void EveryChangeToACurrentAmount_ShouldNameAStatWithOne()
    {
        var currentChanges = new[]
            { Change.AddCurrent, Change.SubtractCurrent, Change.SetCurrent, Change.MultiplyCurrent };
        var statsWithCurrent = Actors.SelectMany(actor => actor.Statistics).OfType<Data.CombatStat>()
            .Where(stat => stat.HasCurrent).Select(stat => stat.CombatType).ToHashSet();

        var changes = Content.Behaviours.OfType<Data.Buff>()
            .SelectMany(buff => buff.InitialModifications.Concat(buff.FinalModifications)
                .OfType<StatModification>().Select(modification => (buff.Id, modification)))
            .Where(change => currentChanges.Contains(change.modification.Change))
            .ToList();

        changes.Should().NotBeEmpty("otherwise nothing is checked");
        changes.Where(change => statsWithCurrent.Contains(change.modification.StatType) is false)
            .Select(change => $"{change.Id}: {change.modification.Change} {change.modification.StatType}")
            .Should().BeEmpty("a change to a current amount does nothing on a stat without one (its maximum is read)");
    }

    [Fact]
    public void EveryToggle_ShouldReadBothDescriptionsFromTheContent()
    {
        var raw = Newtonsoft.Json.Linq.JObject.Parse(RealContent.Json)["abilities"]!
            .Where(ability => (string?)ability["$type"] == nameof(Data.Toggle))
            .ToDictionary(ability => (string)ability["id"]!);

        raw.Should().NotBeEmpty("otherwise nothing is checked");
        foreach (var toggle in Content.Abilities.OfType<Data.Toggle>())
        {
            toggle.Description.Should().Be((string?)raw[toggle.Id.ToString()]["description"], $"{toggle.Id} switching on");
            toggle.DeactivationDescription.Should()
                .Be((string?)raw[toggle.Id.ToString()]["deactivationDescription"], $"{toggle.Id} switching off");
        }
    }

    [Fact]
    public void EveryAttackOverride_ShouldBeTheOnlyOneForAnAttackItsActorHas()
        => LowAgeCore.ContentChecks.AttackOverrideProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryAbilityAllowedAfterMoving_ShouldTakeTheAbilityActionOfAnActionPhase()
        => LowAgeCore.ContentChecks.AllowedAfterMovingProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryCreationAndResearchGiven_ShouldBeOneTheRulesPlay()
        => LowAgeCore.ContentChecks.CreationProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryInterceptionSharingDamage_ShouldBeOneTheRulesPlay()
        => LowAgeCore.ContentChecks.InterceptionProblems(Content).Should().BeEmpty();

    [Fact]
    public void WhatEveryLastingAreaDoes_ShouldBeASearchTheRulesPlay()
        => LowAgeCore.ContentChecks.LastingAreaProblems(Content).Should().BeEmpty();

    [Fact]
    public void NoBehaviour_ShouldApplyItselfAsItStarts()
        => LowAgeCore.ContentChecks.EndlessStarts(Content).Should().BeEmpty();

    [Fact]
    public void EverySecondAim_ShouldBeOneTheRulesPlay()
        => LowAgeCore.ContentChecks.SecondAimProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryDoodadThatCanBeAttacked_ShouldHaveWhomThatHurts()
        => LowAgeCore.ContentChecks.AttackableDoodadProblems(Content).Should().BeEmpty();

    [Fact]
    public void AnAttacksReach_ShouldBeUsedOnlyWhereItCanBe()
        => LowAgeCore.ContentChecks.AttackReachProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryCounter_ShouldBeCountedAsItCanBe()
        => LowAgeCore.ContentChecks.CounterProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryEntityNamed_ShouldBeOneOfItsChain()
        => LowAgeCore.ContentChecks.NamedEntityProblems(Content).Should().BeEmpty();

    [Fact]
    public void EveryDoodadWithABuffNeedingStats_ShouldCopyThem()
        => LowAgeCore.ContentChecks.DoodadStatsProblems(Content).Should().BeEmpty();

    /// <summary>
    /// A machine its operators build ("can be built and operated by") is assembled by as many at once as operate it, and
    /// a machine's descriptions name the number it needs. Nothing else ties these numbers of the data together.
    /// </summary>
    [Fact]
    public void EveryMachine_ShouldBeAssembledByAsManyAsOperateIt_AndSaySo()
    {
        var counters = Content.Behaviours.OfType<Data.Counter>().ToDictionary(counter => counter.Id);
        var machines = Content.Entities.Units
            .Select(unit => (Unit: unit, Passives: Content.Abilities.OfType<Data.Passive>()
                .Where(passive => unit.Abilities.Contains(passive.Id)).ToList()))
            .Select(each => (each.Unit, each.Passives, Counter: each.Passives
                .SelectMany(passive => passive.OnBirthEffects)
                .Join(Content.Effects.OfType<Data.ApplyBehaviour>(), id => id, effect => effect.Id, (_, effect) => effect)
                .SelectMany(effect => effect.BehavioursToApply)
                .Where(counters.ContainsKey).Select(id => counters[id]).SingleOrDefault()))
            .Where(each => each.Counter is not null)
            .ToList();
        machines.Select(machine => machine.Unit.Id).Should().Contain([UnitId.Cannon, UnitId.Ballista, UnitId.Radar]);

        foreach (var (unit, passives, counter) in machines)
        {
            var operators = counter!.TriggerAmount;
            counter.MaxAmount.Should().Be(operators, $"{unit.Id} takes no more than it needs");
            counter.Description.Should().Contain($" {operators} Engineer", $"{unit.Id}");
            Content.Effects.OfType<Data.ModifyCounter>().Should().Contain(
                modify => modify.CountersToModify.Contains(counter.Id), $"operating {unit.Id} is counted");
            passives.Should().Contain(passive => passive.Description.Contains($"number of {operators} Engineer"),
                $"{unit.Id}");
            if (passives.Any(passive => passive.Description.Contains("built and operated by")) is false)
                continue;

            foreach (var buildable in Content.Behaviours.OfType<Data.Buildable>()
                         .Where(buildable => passives.Any(passive => buildable.Id.Equals(passive.OnBuildBehaviour))
                                             && buildable.MaximumHelpers > 0))
            {
                buildable.MaximumHelpers.Should().Be(operators, $"{unit.Id} is assembled by those who operate it");
                buildable.Description.Should().Contain($"{operators} Engineer", $"{unit.Id}");
            }
        }
    }

    [Fact]
    public void EveryMask_ShouldBeOneTheRulesPlay_CreatedBySomeProvider()
        => LowAgeCore.ContentChecks.MaskProblems(Content).Should().BeEmpty();

    [Fact]
    public void WhatAPlayerCanRead_ShouldNotBeBlank()
        => LowAgeCore.ContentChecks.BlankDescriptions(Content).Should().BeEmpty();

    [Fact]
    public void EveryCoreOfTheUee_ShouldProvidePower_AndLoseTheGameOnceDestroyed()
    {
        foreach (var id in new[] { StructureId.BatteryCore, StructureId.FusionCore, StructureId.CelestiumCore })
        {
            var abilities = Actors.Single(actor => actor.Id.Equals(id)).Abilities;
            var born = Content.Abilities.OfType<Data.Passive>().Where(passive => abilities.Contains(passive.Id))
                .SelectMany(passive => passive.OnBirthEffects)
                .Select(effectId => Content.Effects.Single(effect => effect.Id.Equals(effectId)))
                .OfType<Data.ApplyBehaviour>().SelectMany(apply => apply.BehavioursToApply)
                .Select(behaviourId => Content.Behaviours.Single(behaviour => behaviour.Id.Equals(behaviourId)))
                .ToList();

            born.OfType<Data.MaskProvider>().Should().ContainSingle($"{id}").Which.Relays.Should().BeFalse();
            born.OfType<Data.Buff>().SelectMany(buff => buff.FinalEffects)
                .Select(effectId => Content.Effects.Single(effect => effect.Id.Equals(effectId)))
                .OfType<Data.ModifyPlayer>().SelectMany(modify => modify.ModifyFlags)
                .Should().Contain(PlayerModificationFlag.GameLost, $"{id}");
        }
    }

    [Fact]
    public void EveryDurationModification_ShouldChangeADurationThatCountsDown()
        => LowAgeCore.ContentChecks.DurationModificationProblems(Content).Should().BeEmpty();

    [Fact]
    public void ABehaviourWaitingForTheOnesAppliedWithIt_ShouldNameEachOfThem()
    {
        // A behaviour that ends once some behaviours are gone from its owner (when any of its behaviours ends, its
        // validators finding none of them there) must name every behaviour applied with it: one it doesn't name, still
        // there, wouldn't keep it (e.g. the Shack's exchanges' shared buff, waiting for each exchange's income)
        var behaviours = Content.Behaviours.GroupBy(behaviour => behaviour.Id).ToDictionary(group => group.Key,
            group => group.First());
        var missing = new List<string>();
        foreach (var apply in Content.Effects.OfType<Data.ApplyBehaviour>())
        foreach (var waiting in apply.BehavioursToApply.Select(id => behaviours[id]))
        {
            var awaited = waiting.Triggers.Where(trigger => trigger.Event.Equals(Event.EntityBehaviourEnded))
                .SelectMany(trigger => trigger.Validators).SelectMany(validator => validator.Conditions)
                .OfType<Data.BehaviourCondition>()
                .Where(condition => condition.ConditionFlag.Equals(ConditionFlag.DoesNotExist))
                .Select(condition => condition.ConditionedBehaviour).ToHashSet();
            if (awaited.Count == 0)
                continue;

            missing.AddRange(apply.BehavioursToApply
                .Where(id => id.Equals(waiting.Id) is false && awaited.Contains(id) is false)
                .Select(id => $"{waiting.Id} doesn't wait for {id} ({apply.Id})"));
        }

        missing.Should().BeEmpty();
    }

    [Fact]
    public void EveryPassiveThatOnlyGivesSomethingAtBirth_ShouldBeImpossibleToDisable_UnlessItNeedsPower()
        => Content.Abilities.OfType<Data.Passive>()
            .Where(passive => passive.OnBirthEffects.Count > 0 && passive.OnHitEffects.Count == 0
                              && passive.PeriodicSearchEffect is null
                              && passive.Description.Replace("if not connected", "").Contains("connected to Power") is false)
            .Should().NotBeEmpty().And.OnlyContain(passive => passive.CannotBeDisabled);

    [Fact]
    public void EveryVision_ShouldStayAtLeastOne_HoweverMuchIsSubtracted()
        => Actors.SelectMany(actor => actor.Statistics).OfType<Data.CombatStat>()
            .Where(stat => stat.CombatType.Equals(StatType.Vision))
            .Should().NotBeEmpty().And.OnlyContain(stat => stat.MinAmount == 1);

    [Fact]
    public void EveryEntityAnAbilityInPlayCreates_ShouldExist_AsADoodadWithAnImplementedCollisionEffectOrAUnit()
    {
        var inPlay = Actors.SelectMany(actor => actor.Abilities).ToHashSet();
        var effects = Content.Effects.ToDictionary(effect => effect.Id);
        var behaviours = Content.Behaviours.Select(behaviour => behaviour.Id).ToHashSet();
        var created = Content.Abilities.OfType<Data.Target>().Where(ability => inPlay.Contains(ability.Id))
            .SelectMany(ability => ability.Effects)
            .Select(id => effects[id])
            .OfType<Data.CreateEntity>()
            .ToList();

        created.Should().NotBeEmpty();
        foreach (var effect in created)
        {
            effect.InitialEntityBehaviours.Where(id => behaviours.Contains(id) is false).Should().BeEmpty();
            if (Content.Entities.Units.Any(unit => unit.Id.Equals(effect.EntityToCreate)))
                continue;

            var doodad = Content.Entities.Doodads.Single(doodad => doodad.Id.Equals(effect.EntityToCreate));
            if (doodad.OnCollisionEffect is { } collision)
                effects[collision].Should().BeOfType<Data.Search>("only searches collide so far");
        }
    }

    [Fact]
    public void EveryAbility_ShouldCreateItsCoreAbility()
    {
        var resources = new ResourceLedger(Content, [CoreTestData.Uee, CoreTestData.Revelators]);

        foreach (var blueprint in Content.Abilities)
            LowAgeCore.Ability.Create(blueprint, resources).Blueprint.Should().BeSameAs(blueprint);
    }

    [Fact]
    public void EveryBehaviourTheContentApplies_ShouldBeOfAnImplementedType()
    {
        Content.Effects.OfType<Data.ApplyBehaviour>()
            .SelectMany(effect => effect.BehavioursToApply, (effect, id) => (Effect: effect.Id,
                Blueprint: Content.Behaviours.First(behaviour => behaviour.Id.Equals(id))))
            .Where(each => LowAgeCore.Behaviour.Create(each.Blueprint) is null)
            .Select(each => $"{each.Effect}: {each.Blueprint.Id}")
            .Should().BeEmpty("a behaviour of a type that isn't implemented would do nothing");
    }

    [Fact]
    public void EveryBehaviour_ShouldCreateItsCoreBehaviour_WhenItsTypeIsImplemented()
    {
        foreach (var blueprint in Content.Behaviours)
        {
            var behaviour = LowAgeCore.Behaviour.Create(blueprint);
            if (behaviour is not null)
                behaviour.Blueprint.Should().BeSameAs(blueprint);
        }
    }

    [Fact]
    public void EveryFaction_ShouldHaveTheSameStartingSetups_SoAGameCanChooseOneForAll()
    {
        var setups = Content.Factions[0].StartingSetups.Select(setup => setup.Id).ToList();

        setups.Should().NotBeEmpty().And.OnlyHaveUniqueItems();
        foreach (var faction in Content.Factions)
            faction.StartingSetups.Select(setup => setup.Id).Should().Equal(setups, $"{faction.Id} has them too");
        setups[0].Should().Be(StartingSetupId.Standard, "a game that chooses none starts as it is meant to");
    }

    public static IEnumerable<object[]> StartingSetups()
        => from seed in new[] { 1, 2 }
            from setup in new[] { StartingSetupId.Standard, StartingSetupId.Everything }
            select new object[] { setup.ToString(), seed };

    [Theory]
    [MemberData(nameof(StartingSetups))]
    public void EveryStartingEntity_ShouldBePlaced_WhicheverAreaItsPlayerGets(string setupId, int seed)
    {
        var setup = new StartingSetupId(setupId);
        var session = new LowAgeRunner.ScenarioBuilder(Content).WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
            .WithMap(LowAgeRunner.StandardMaps.ThirtyByThirty)
            .WithOptions(new GameOptions(StartingSetup: setup))
            .WithSeed(seed).Start();

        foreach (var peer in session.Peers)
        foreach (var player in new[] { CoreTestData.Revelators, CoreTestData.Uee })
        {
            var started = peer.Game.Entities.All.Where(entity => entity.Player.Equals(player) && entity.CreatedBy is null)
                .ToList();
            started.Select(entity => entity.Blueprint.Id).Should().BeEquivalentTo(
                Content.Factions.Single(faction => faction.Id.Equals(player.Faction)).GetStartingSetup(setup).Entities);
            started.Should().OnlyContain(entity => entity.Lifecycle.IsCompleted);
        }

        var uee = session.Peers[0].Game;
        foreach (var structure in uee.Entities.All.OfType<LowAgeCore.Structure>().Where(structure =>
                     structure.Blueprint.Abilities.Contains(AbilityId.Shared.Uee.PowerDependency)))
            structure.OccupyingPositions.Should().Contain(at => uee.Map!.Grid.HasMask(MaskId.Power,
                CoreTestData.Uee.Team, at), $"{structure.Blueprint.Id} is on the core's Power");
    }

    [Fact]
    public void TheEverythingSetup_ShouldHaveEveryUnitAndStructure_ButThoseThatCannotStart()
    {
        // The Barricade's spikes hurt the units next to it before turn 1; the Ballista has to stand on a tower
        EntityId[] left = [StructureId.Barricade, UnitId.Ballista];

        foreach (var faction in Content.Factions)
            Actors.Where(actor => actor.OriginalFaction.Equals(faction.Id)).Select(actor => actor.Id)
                .Except(faction.GetStartingSetup(StartingSetupId.Everything).Entities)
                .Should().BeSubsetOf(left, $"a new entity of {faction.Id} belongs in its setup too");
    }

    [Fact]
    public void WhatEveryActorWouldAddWhilePlaced_ShouldBeShown_AlsoOffTheMap_ChangingNothing()
    {
        var game = new Game(Content, [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        game.CreateMap(new Vector2Int(8, 8), new FakeMapView()).Initialize(IterateVector2Int.Positions(8, 8)
            .Select(position => (position, TileId.Grass)).ToList());
        var adding = new HashSet<string>();

        foreach (var blueprint in Actors)
        {
            var entity = (LowAgeCore.Actor)game.CreateEntity(blueprint, CoreTestData.Uee, Guid.NewGuid(),
                [new Payment(ResourceId.Celestium, 1)]);
            entity.StartPlacement(true);
            foreach (var at in new[] { new Vector2Int(3, 3), new Vector2Int(7, 7), new Vector2Int(-4, 20) })
            {
                entity.PrimaryPosition = at;
                var before = GameSnapshot.Capture(game);
                var born = entity.PreviewBirth();
                if (game.Masks.AreasFor(entity, CoreTestData.Uee).Any(area => area.Added.Count > 0))
                    adding.Add(blueprint.Id.ToString());

                GameSnapshot.Capture(game).Should().Be(before, $"{blueprint.Id} at {at}");
                born.Should().OnlyHaveUniqueItems();
            }

            entity.Destroy(null);
        }

        adding.Should().BeEquivalentTo([StructureId.BatteryCore.ToString(), StructureId.FusionCore.ToString(),
            StructureId.CelestiumCore.ToString()], "a pole adds nothing where no Power comes to it");
    }

    [Fact]
    public void EveryUnitAndStructure_ShouldBeCreatedAndSetUp_ForEveryFaction()
    {
        var players = Content.Factions
            .Select((faction, i) => CoreTestData.CreatePlayer(i, faction.Id))
            .ToList();
        var game = new Game(Content, players, players[0]);

        foreach (var player in players)
        foreach (var blueprint in Actors)
        {
            var entity = game.CreateEntity(blueprint, player, Guid.NewGuid(), []);

            entity.Blueprint.Should().BeSameAs(blueprint);
            if (entity is LowAgeCore.Actor actor)
                actor.Abilities.Select(a => a.Blueprint.Id).Should().BeSubsetOf(blueprint.Abilities);
        }
    }

    /// <summary>What isn't finished is lost with the structure it is wholly inside (<see cref="Destruction"/>).</summary>
    [Fact]
    public void EveryUnitTrainedInsideADestructibleStructure_ShouldFitItsWalkableTiles()
    {
        var content = RealContent.Blueprint;
        var trained = content.Entities.Structures.Where(structure => structure.Destructible)
            .SelectMany(structure => content.Abilities.OfType<Data.Build>()
                .Where(build => structure.Abilities.Contains(build.Id) && build.UseWalkableTilesAsPlacementArea)
                .SelectMany(build => build.Selection)
                .Select(item => (Structure: structure, Unit: content.Entities.Units.Single(unit => unit.Id.Equals(item.Name)))))
            .ToList();

        trained.Select(item => item.Unit.Id).Should().Contain([UnitId.Vessel, UnitId.Omen, UnitId.Horrior]);
        trained.Where(item => item.Structure.WalkableAreas
                .Any(area => area.Size.X >= item.Unit.Size && area.Size.Y >= item.Unit.Size) is false)
            .Select(item => $"{item.Unit.Id} in {item.Structure.Id}").Should().BeEmpty();
    }
}
