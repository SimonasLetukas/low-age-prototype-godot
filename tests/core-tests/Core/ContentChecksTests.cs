using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

/// <summary>Content the rules can't play as written is found (<see cref="LowAgeCore.ContentChecks"/>).</summary>
public class ContentChecksTests
{
    private static readonly Data.AttackReach MeleeReach = new(AttackType.Melee);

    [Fact]
    public void AnAttacksReach_ShouldBeFound_WhereThereIsNoOwnersAttackToFollow_OrOnAnOwnerWithoutThatAttack()
    {
        var search = new Data.Search(new EffectId("test-reach-search"), MeleeReach, SearchHeight.HighestPossible, [], [],
            [], Location.Self);
        var mask = new Data.MaskProvider(new BehaviourId("test-reach-mask"), "", "", new MaskId("test-mask"), MeleeReach);
        var leashed = new Data.Target(new AbilityId("test-reach-leash"), TurnPhase.Action, "", "", new Data.Circle(2),
            [], leashArea: MeleeReach);
        var intoItself = new Data.Build(new AbilityId("test-reach-into-itself"), "", "", MeleeReach, true, []);
        var reaching = new Data.Build(new AbilityId("test-reach-build"), "", "", MeleeReach, false, []);
        var withMelee = TestBlueprints.Unit("test-with-melee", meleeAttack: 1, abilities: [reaching.Id]);
        var withoutMelee = TestBlueprints.Unit("test-without-melee", rangedAttack: 1, abilities: [reaching.Id]);
        var content = new TestContent()
            .With(withMelee, withoutMelee)
            .With(search)
            .With(mask)
            .With(leashed, intoItself, reaching)
            .Build();

        var problems = LowAgeCore.ContentChecks.AttackReachProblems(content).ToList();

        problems.Should().HaveCount(5);
        problems.Should().Contain(problem => problem.StartsWith("test-reach-search"));
        problems.Should().Contain(problem => problem.StartsWith("test-reach-mask"));
        problems.Should().Contain(problem => problem.StartsWith("test-reach-leash"));
        problems.Should().Contain(problem => problem.StartsWith("test-reach-into-itself"));
        problems.Should().Contain(problem => problem.StartsWith("test-without-melee"), "it has no melee attack");
    }

    [Fact]
    public void ACreationOrResearchChangeTheRulesCantPlay_ShouldBeFound()
    {
        var (unit, structure, doodad) = (TestBlueprints.Unit("test-a-unit"), TestBlueprints.Structure("test-a-structure"),
            new Data.Doodad(new DoodadId("test-a-doodad"), "", ""));
        static Data.CreateEntity Create(string id, EntityId entity, bool replaces, bool takesOver = false,
            Location? at = null) => new(new EffectId(id), entity, target: at, replaces: replaces, takesOverWork: takesOver);
        var research = new ResearchId("test-research");
        var content = new TestContent().With(unit).With(structure).With(doodad)
            .With(Create("test-unit-created", unit.Id, false), Create("test-unit-replacing", unit.Id, true),
                Create("test-structure-replacing", structure.Id, true, true), Create("test-doodad-created", doodad.Id, false),
                Create("test-structure-from-nothing", structure.Id, false),
                Create("test-doodad-replacing", doodad.Id, true),
                Create("test-replacing-a-tile", unit.Id, true, at: Location.Point),
                Create("test-taking-over-nothing", unit.Id, false, true),
                new Data.ModifyResearch(new EffectId("test-research-given"), [research]),
                new Data.ModifyResearch(new EffectId("test-research-taken"), researchToRemove: [research]))
            .Build();

        LowAgeCore.ContentChecks.CreationProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo(["test-structure-from-nothing", "test-doodad-replacing", "test-replacing-a-tile",
                "test-taking-over-nothing", "test-research-taken"]);
    }

    [Fact]
    public void ASharingInterceptionTheRulesCantPlay_ShouldBeFound()
    {
        static Data.InterceptDamage Intercept(string id, Location? with = null, Data.Amount? amount = null,
            bool reduces = false, bool once = false, bool owned = false, bool same = false) => new(new BehaviourId(id), "", "",
            Data.EndsAt.Death, shareWith: with, amountShared: amount, reduceByTheSharedAmount: reduces,
            reduceOnceForAllOwners: once, ownerAllowed: owned, hasSameInstanceForAllOwners: same);
        var half = new Data.Amount(0, 0.5f);
        var content = new TestContent().With(
            Intercept("test-plain"), Intercept("test-origin", Location.Origin, half, true, true, true),
            Intercept("test-source", Location.Source, half),
            Intercept("test-entity", Location.Entity, half), Intercept("test-with-nobody", null, half),
            Intercept("test-nothing", Location.Origin), Intercept("test-reduced-by-nothing", reduces: true),
            Intercept("test-no-owner", Location.Origin, half, once: true),
            Intercept("test-same-for-all", Location.Origin, half, once: true, owned: true, same: true),
            new Data.InterceptDamage(new BehaviourId("test-only-type"), "", "", Data.EndsAt.Death,
                damageTypeDealtInstead: DamageType.Pure)).Build();

        LowAgeCore.ContentChecks.InterceptionProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo(["test-entity", "test-with-nobody", "test-nothing", "test-reduced-by-nothing", "test-no-owner",
                "test-same-for-all", "test-only-type"]);
    }

    [Fact]
    public void ABehaviourApplyingItselfAsItStarts_ShouldBeFound_ThroughOthersToo()
    {
        static EffectId Apply(string id) => new($"{id}-apply");
        static Data.Buff Starting(string id, params string[] applying) => new(new BehaviourId(id), "", "",
            initialEffects: applying.Select(Apply).ToList(), endsAt: Data.EndsAt.Death, canStack: false,
            canResetDuration: false, alignment: Alignment.Neutral);
        var buffs = new[]
        {
            Starting("test-one", "test-two"), Starting("test-two", "test-three"), Starting("test-three", "test-two"),
            Starting("test-itself", "test-itself"), Starting("test-fine", "test-plain"), Starting("test-plain")
        };
        var content = new TestContent().With([.. buffs]).With(buffs.Select(Data.Effect (buff)
            => new Data.ApplyBehaviour(Apply(buff.Id.ToString()!), [buff.Id])).ToArray()).Build();

        LowAgeCore.ContentChecks.EndlessStarts(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo(["test-two", "test-three", "test-itself"]);
    }

    [Fact]
    public void ALastingAreaTheRulesCantPlay_ShouldBeFound()
    {
        static Data.Search Looking(string id, Location target, params SearchTriggerFlag[] flags)
            => new(new EffectId(id), new Circle(1), SearchHeight.All, [], flags, target: target);
        static Data.Doodad Area(string id, string effect)
            => new(new DoodadId(id), "", "", periodicEffect: new EffectId(effect));
        var content = new TestContent()
            .With(Looking("test-fine", Location.Self, SearchTriggerFlag.AppliedOnEnter, SearchTriggerFlag.RemovedOnExit),
                Looking("test-elsewhere", Location.Point, SearchTriggerFlag.AppliedOnEnter),
                Looking("test-each-turn", Location.Self, SearchTriggerFlag.AppliedOnPlanningPhaseStart),
                new Data.Destroy(new EffectId("test-no-search")))
            .With(Area("test-a", "test-fine")).With(Area("test-b", "test-elsewhere")).With(Area("test-c", "test-each-turn"))
            .With(Area("test-d", "test-no-search")).With(new Data.HighGround(new BehaviourId("test-e"), "", "",
                [new Area(Vector2Int.Zero, Vector2Int.One)], [new EffectId("test-each-turn")])).Build();

        LowAgeCore.ContentChecks.LastingAreaProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo(["test-b", "test-c", "test-d", "test-e"]);
    }

    [Fact]
    public void ASecondAimTheRulesCantPlay_ShouldBeFound()
    {
        var onEntity = new Data.Destroy(new EffectId("test-on-entity"), target: Location.Entity);
        var onTile = new Data.Destroy(new EffectId("test-on-tile"), target: Location.Point);
        static Data.Target Aimed(string id, Data.Effect first, IShape? then) => new(new AbilityId(id), TurnPhase.Action, "", "",
            new Circle(3), [first.Id], pointAreaAfterTarget: then);
        var content = new TestContent().With(onEntity, onTile)
            .With(Aimed("test-once", onTile, null), Aimed("test-twice", onEntity, new Circle(2)),
                Aimed("test-tile-first", onTile, new Circle(2)),
                Aimed("test-reach", onEntity, new AttackReach(AttackType.Melee))).Build();

        LowAgeCore.ContentChecks.SecondAimProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo(["test-tile-first", "test-reach"]);
    }

    [Fact]
    public void ADoodadToBeAttackedWithNobodyThatHurts_ShouldBeFound()
    {
        static Data.Doodad Attacked(string id, bool stats = false) => new(new DoodadId(id), "", "", canBeAttacked: true,
            statsCopiedFromSource: stats);
        var bond = new Data.Tether(new BehaviourId("test-bond"), "", "", source: Location.Inherited, sharedDamage: true,
            maximumLeashRange: 1, calculatedForSourcePathfinding: false);
        var content = new TestContent().With(bond).With(Attacked("test-standing-in", stats: true))
            .With(Attacked("test-tethered")).With(Attacked("test-hurting-nobody"))
            .With(new Data.CreateEntity(new EffectId("test-a"), new DoodadId("test-tethered"), [bond.Id]),
                new Data.CreateEntity(new EffectId("test-b"), new DoodadId("test-hurting-nobody"))).Build();

        LowAgeCore.ContentChecks.AttackableDoodadProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .Equal("test-hurting-nobody");
    }

    [Fact]
    public void AMaskTheRulesCantPlay_ShouldBeFound()
    {
        var (created, relayed) = (new MaskId("test-created"), new MaskId("test-relayed"));
        static Data.MaskProvider Provider(string id, MaskId mask, bool relays)
            => new(new BehaviourId(id), "", "", mask, new Circle(1), relays);
        static Data.Buildable On(string id, MaskId mask) => new(new BehaviourId(id), "", "",
            [new Data.Validator([new MaskCondition(ConditionFlag.Exists, mask)])]);
        var content = new TestContent()
            .With(new Mask(created), new Mask(relayed), new Mask(new MaskId("test-behaving"), [new EffectId("test")]))
            .With(Provider("test-source", created, false), Provider("test-relay", created, true),
                Provider("test-lone-relay", relayed, true), On("test-on-created", created),
                On("test-on-relayed", relayed), On("test-on-unknown", new MaskId("test-unknown")))
            .Build();

        LowAgeCore.ContentChecks.MaskProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo(["test-behaving", "test-lone-relay", "test-on-relayed", "test-on-unknown"]);
    }

    [Fact]
    public void ABlankDescription_ShouldBeFound_WhereAPlayerCouldReadIt()
    {
        static Data.Structure Described(string id, string description) => new(new StructureId(id), id, description, [],
            FactionId.Uee, [], [], size: Vector2Int.One);
        var content = new TestContent()
            .With(Described("test-in-a-menu", ""), Described("test-nowhere", ""), Described("test-described", "It is."))
            .With(new Data.Build(new AbilityId("test-build"), "", "It builds.", new Circle(1), false,
                    [new Selection<EntityId>(new StructureId("test-in-a-menu"), cost: []),
                        new Selection<EntityId>(new StructureId("test-described"), cost: [])]),
                new Data.Passive(new AbilityId("test-hidden"), "", "", hasButton: false),
                new Data.Passive(new AbilityId("test-shown"), "", " ", hasButton: true))
            .With(new Data.Buff(new BehaviourId("test-logged"), "", ""))
            .With(new Resource(ResourceId.Scraps, "", "Scrap.", false, true, true),
                new Resource(ResourceId.Celestium, "", "Celestium.", false, false, false))
            .Build();

        LowAgeCore.ContentChecks.BlankDescriptions(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo(["test-in-a-menu", "test-shown", "test-logged"]);
    }

    [Fact]
    public void WhatAnAbilityIsTurnedInto_ShouldBeCheckedToo_AsTheOneItReplaces()
    {
        static Data.AttackOverride Override(string id, AttackType type)
            => new(new AbilityId(id), "", "", type, new Data.AttackReach(type), []);
        var plain = new Data.Passive(new AbilityId("test-plain"), "", "");
        var (melee, otherMelee) = (Override("test-melee", AttackType.Melee), Override("test-other", AttackType.Melee));
        var ranged = Override("test-ranged", AttackType.Ranged);
        static Data.ModifyAbility Turning(Data.Ability from, Data.Ability into)
            => new(new EffectId($"{from.Id}-into-{into.Id}"), from.Id, into.Id);
        var content = new TestContent()
            .With(TestBlueprints.Unit("test-replacing", meleeAttack: 1, abilities: [melee.Id]),
                TestBlueprints.Unit("test-twice", meleeAttack: 1, rangedAttack: 1, abilities: [plain.Id, melee.Id]),
                TestBlueprints.Unit("test-lacking", meleeAttack: 1, abilities: [plain.Id]))
            .With(plain, melee, otherMelee, ranged)
            .With(Turning(melee, otherMelee), Turning(plain, ranged), Turning(ranged, otherMelee),
                Turning(otherMelee, melee))
            .Build();

        LowAgeCore.ContentChecks.AttackOverrideProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo(["test-twice", "test-lacking"], "one turned into another of its kind replaces it");
        LowAgeCore.ContentChecks.AttackReachProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo(["test-lacking"], "only it could get a reach of an attack it doesn't have");
    }

    [Fact]
    public void AnOwnerOrAttackerNamedOutsideTheChain_ShouldBeFound()
    {
        var mark = new Data.Buff(new BehaviourId("test-mark"), "", "", ownerAllowed: true);
        static Data.Validator On(Data.Condition condition) => new([condition]);
        var content = new TestContent()
            .With(mark, new Data.Buff(new BehaviourId("test-triggered"), "", "", triggers:
            [
                new Trigger(Event.EntityStartedAction,
                    [On(new AttackDistanceCondition(ConditionFlag.Exists, AttackType.Melee, Location.Point))])
            ]))
            .With(new Data.ApplyBehaviour(new EffectId("test-fine"), [mark.Id], behaviourOwner: Location.Origin),
                new Data.ApplyBehaviour(new EffectId("test-unnamed"), [mark.Id]),
                new Data.ApplyBehaviour(new EffectId("test-target"), [mark.Id], behaviourOwner: Location.Entity),
                new Data.Destroy(new EffectId("test-condition"), validators:
                    [On(new BehaviourCondition(ConditionFlag.Exists, mark.Id, behaviourOwner: Location.Inherited))]))
            .Build();

        LowAgeCore.ContentChecks.NamedEntityProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo("test-target", "test-condition", "test-triggered");
    }

    [Fact]
    public void ADoodadWithoutStats_BornWithABuffNeedingThem_ShouldBeFound()
    {
        var (blind, copying) = (new Data.Doodad(new DoodadId("test-blind"), "", ""),
            new Data.Doodad(new DoodadId("test-copying"), "", "", statsCopiedFromSource: true));
        var plain = new Data.Buff(new BehaviourId("test-plain"), "", "");
        var seeing = new Data.Buff(new BehaviourId("test-seeing"), "", "",
            modificationFlags: [EntityModificationFlag.ProvidesVisionToOriginPlayer]);
        var showing = new Data.Buff(new BehaviourId("test-showing"), "", "",
            modificationFlags: [EntityModificationFlag.ProvidesVisionToOriginAllies]);
        var far = new Data.Buff(new BehaviourId("test-far"), "", "",
            initialModifications: [new StatModification(Change.SetMax, 3, StatType.Vision)]);
        var content = new TestContent().With(blind, copying).With(plain, seeing, showing, far)
            .With(new Data.CreateEntity(new EffectId("test-fine"), copying.Id, [seeing.Id, far.Id]),
                new Data.CreateEntity(new EffectId("test-bare"), blind.Id, [plain.Id]),
                new Data.CreateEntity(new EffectId("test-sees-nothing"), blind.Id, [plain.Id, seeing.Id]),
                new Data.CreateEntity(new EffectId("test-shows-nothing"), blind.Id, [showing.Id]),
                new Data.CreateEntity(new EffectId("test-changes-nothing"), blind.Id, [far.Id]))
            .Build();

        LowAgeCore.ContentChecks.DoodadStatsProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo("test-sees-nothing", "test-shows-nothing", "test-changes-nothing");
    }

    [Fact]
    public void ACounter_ShouldBeFound_WhenItCantBePlayedAsWritten_AndAModificationOfWhatIsNoCounterOrOfItsMaximum()
    {
        static Data.Counter Counting(string id, int max, int trigger, bool separateDurations = false)
            => new(new BehaviourId(id), "", "", max, trigger, [], separateDurations: separateDurations);
        var fine = Counting("test-fine", 3, 3);
        var buff = new Data.Buff(new BehaviourId("test-buff"), "", "");
        var content = new TestContent()
            .With(fine, Counting("test-unreachable", 3, 4), Counting("test-never", 3, 0),
                Counting("test-separate", 3, 1, separateDurations: true), buff)
            .With(
                new Data.ModifyCounter(new EffectId("test-add"), [fine.Id], Change.AddCurrent, 1),
                new Data.ModifyCounter(new EffectId("test-add-max"), [fine.Id], Change.AddMax, 1),
                new Data.ModifyCounter(new EffectId("test-add-to-buff"), [buff.Id], Change.AddCurrent, 1))
            .Build();

        var problems = LowAgeCore.ContentChecks.CounterProblems(content).ToList();

        problems.Select(problem => problem.Split(':')[0]).Should().BeEquivalentTo("test-unreachable", "test-never",
            "test-separate", "test-add-max", "test-add-to-buff");
    }

    [Fact]
    public void ADurationModification_ShouldBeFound_WhenItChangesNoCountdown_OrNotByWholeCountsAddedTakenOrSet()
    {
        static Data.Buff Modifying(string id, Change change, float amount, string modified)
            => new(new BehaviourId(id), "", "",
                finalModifications: [new DurationModification(change, amount, new BehaviourId(modified))]);
        var content = new TestContent()
            .With(new Data.Wait(new BehaviourId("test-wait"), "", "", Data.EndsAt.StartOf.Next.Planning),
                new Data.Buff(new BehaviourId("test-lasting"), "", "", endsAt: Data.EndsAt.Death),
                Modifying("test-fine", Change.SubtractCurrent, 1, "test-wait"),
                Modifying("test-multiplied", Change.MultiplyCurrent, 2, "test-wait"),
                Modifying("test-of-maximum", Change.AddMax, 1, "test-wait"),
                Modifying("test-by-half", Change.AddCurrent, 0.5f, "test-wait"),
                Modifying("test-of-lasting", Change.AddCurrent, 1, "test-lasting"),
                Modifying("test-of-nothing", Change.AddCurrent, 1, "test-missing"))
            .Build();

        var problems = LowAgeCore.ContentChecks.DurationModificationProblems(content).ToList();

        problems.Select(problem => problem.Split(':')[0]).Should().BeEquivalentTo("test-multiplied", "test-of-maximum",
            "test-by-half", "test-of-lasting", "test-of-nothing");
    }
}
