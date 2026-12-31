using FluentAssertions;
using LowAgeCommon;
using LowAgeRunner;
using LowAgeTests.Core;
using static LowAgeTests.Runner.GameplayTestBlueprint;

namespace LowAgeTests.Runner;

using Actor = LowAgeCore.Actor;
using Build = LowAgeCore.Build;
using Instant = LowAgeCore.Instant;
using Research = LowAgeCore.Research;
using Structure = LowAgeCore.Structure;
using Target = LowAgeCore.Target;

/// <summary>
/// Scenario section D (testing.md, "Scenario sections and names") (resources and research), on the gameplay test blueprint: faction
/// A (material, weapons stored in the leader's stash, essence) and faction B (material, essence, morale).
/// </summary>
public class ResourceAndResearchScenarios
{
    /// <summary>Room for a hall next to faction A's start, faction B in sight.</summary>
    private const string Field = """
        00......
        00......
        ........
        ........
        ........
        ......11
        ......11
        """;

    /// <summary>
    /// Two material tiles in each starting area (for starting mines), the factions within sight and reach of each
    /// other.
    /// </summary>
    private const string MaterialField = """
        0s0...
        0s0...
        ......
        ......
        ...1s1
        ...1s1
        """;

    /// <summary>
    /// Faction A without its stash: its 4 starting weapons fill the market's shelf (on the field, unless another map is
    /// given).
    /// </summary>
    private static ScenarioBuilder ExchangeScenario(IList<EntityId>? startingEntities = null,
        IList<EntityId>? factionBStartingEntities = null)
        => Scenario(startingEntities ?? [Market, Builder], factionBStartingEntities ?? [Builder]).WithMap(Field);

    private static IEnumerable<LowAgeData.BehaviourId> BehavioursOf(Actor actor)
        => actor.Behaviours.Select(behaviour => behaviour.Blueprint.Id);

    private static Player A => CoreTestData.Revelators;
    private static Player B => CoreTestData.Uee;

    [Fact]
    public void D1_EachFaction_ShouldStartWithItsBonusResources_OnEveryPeer()
    {
        var session = Scenario().WithMap(Field).Start();

        foreach (var peer in session.Peers)
        {
            Play.Stockpile(peer, A, Material).Should().Be(17);
            Play.Stockpile(peer, A, Weapons).Should().Be(4, "faction A's bonus");
            Play.Stockpile(peer, A, Storage).Should().Be(20, "the leader's stash stores the weapons");
            Play.Stockpile(peer, A, Essence).Should().Be(30, "the leader's stash");
            Play.Stockpile(peer, B, Material).Should().Be(17);
            Play.Stockpile(peer, B, Weapons).Should().Be(0, "faction B has no weapons");
            Play.Stockpile(peer, B, Essence).Should().Be(30, "the core");
        }
    }

    [Fact]
    public void D2_APayment_ShouldBeRefundedOnCancel_AndRefusedWithoutEnoughResources()
    {
        var session = Scenario([Leader, Builder, Builder]).WithMap(Field).Start();
        var peerA = session.Peer(A);
        var constructs = peerA.Game.Entities.All.OfType<Actor>()
            .Where(actor => actor.Player.Equals(A) && actor.Blueprint.Id.Equals(Builder))
            .Select(builder => (Build)builder.GetAbility(Construct)!)
            .ToList();
        var construct = constructs[0];

        construct.CanAfford(Hall).Should().BeTrue();
        var hall = PlaceHall(peerA, construct);
        Play.Stockpile(peerA, A, Material).Should().Be(7, "the hall's consumable cost is paid when placed");
        construct.CanAfford(Hall).Should().BeFalse("7 material is not enough for another hall");
        construct.IsAffordable.Should().BeTrue("building itself costs nothing");

        var secondHall = peerA.LocalPlayer.BeginPlacement(constructs[1], Hall);
        var refused = TryPlace(peerA, secondHall);
        refused.IsValid.Should().BeFalse("7 material is not enough for another hall");
        refused.Message.Should().Contain("resources");
        peerA.LocalPlayer.CancelPlacement(secondHall);

        peerA.LocalPlayer.CancelCandidate(hall);
        Play.Stockpile(peerA, A, Material).Should().Be(17, "cancelling refunds the payment");
        construct.CanAfford(Hall).Should().BeTrue();

        PlaceHall(peerA, construct);
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            Play.Stockpile(peer, A, Material).Should().Be(7, "the payment is the same on every peer");
    }

    [Fact]
    public void D3_Income_ShouldComeEachPlanningPhase_WithItsCostAndDiminishingReturn_AndStopWithItsProvider()
    {
        var session = Scenario([Mine, Mine, Leader, Fighter]).WithMap(MaterialField).Start();
        MinesOf(session.Peers[0], A).Should().HaveCount(2);
        var weapons = Play.Stockpile(session.Peers[0], A, Weapons);
        var material = Play.Stockpile(session.Peers[0], A, Material);

        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            Play.Stockpile(peer, A, Weapons).Should().Be(weapons + 3, "2 from the first mine, 1 from the second");
            Play.Stockpile(peer, A, Material).Should().Be(material - 4, "each mine costs 2 material");
        }

        var peerB = session.Peer(B);
        var smite = (Target)Play.Own(peerB, Fighter).GetAbility(Smite)!;
        var mine = MinesOf(peerB, A).First();
        peerB.LocalPlayer.UseTarget(smite, null, mine).IsValid.Should().BeTrue();
        Play.Turn(session);
        weapons = Play.Stockpile(session.Peers[0], A, Weapons);
        material = Play.Stockpile(session.Peers[0], A, Material);

        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            Play.Stockpile(peer, A, Weapons).Should().Be(weapons + 2, "only one mine is left");
            Play.Stockpile(peer, A, Material).Should().Be(material - 2);
        }
    }

    [Fact]
    public void D4_IncomeEffects_AndPlayerModifications_ShouldApply_OnEveryPeer()
    {
        var session = Scenario([Leader, Fighter, Shrine]).WithMap(Field).Start();
        var peerA = session.Peer(A);
        var tithe = (Instant)Play.Own(peerA, Leader).GetAbility(Tithe)!;
        peerA.LocalPlayer.UseInstant(tithe).IsValid.Should().BeTrue();
        var material = Play.Stockpile(peerA, A, Material);
        Play.EndPlanningPhase(session);
        foreach (var peer in session.Peers)
            Play.Stockpile(peer, A, Material).Should().Be(material + 5, "the tithe gives 5 material");
        Play.PlayActionPhase(session); // the shrine's morale comes with the next planning phase
        Play.EndPlanningPhase(session); // the action phase starts: the income effects apply

        foreach (var peer in session.Peers)
        {
            Play.Stockpile(peer, B, Morale).Should().BeGreaterThan(0, "the shrine's morale income");
            var fighterB = Play.EntityOf<Actor>(peer, B, Fighter);
            fighterB.Behaviours.Select(behaviour => behaviour.Blueprint.Id).Should().Contain(MoraleBuff);
            fighterB.Stats.Initiative!.MaxAmount.Should().Be(6, "positive morale gives +1 initiative");
            Play.EntityOf<Actor>(peer, A, Fighter).Stats.Initiative!.MaxAmount
                .Should().Be(5, "faction A has no morale");
        }
    }

    [Fact]
    public void D5_StockpileIncomeAndStorage_ShouldBeTheSame_OnEveryPeer_AndStorageShouldCapTheStockpile()
    {
        var session = Scenario([Mine, Mine, Leader]).WithMap(MaterialField).Start();
        var peerA = session.Peer(A);
        MinesOf(peerA, A).Should().HaveCount(2);

        foreach (var peer in session.Peers)
        {
            Play.MaximumIncome(peer, A, Weapons).Should().Be(4, "the maximum is before the diminishing return");
            Play.MaximumIncome(peer, A, Essence).Should().Be(30, "the stash's essence");
        }

        // 3 weapons a turn: from 4 past 20 within 6 turns; the tithe pays for the mines (4 material a turn)
        for (var turn = 0; turn < 7; turn++)
        {
            peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Leader).GetAbility(Tithe)!).IsValid
                .Should().BeTrue();
            Play.Turn(session);
        }

        foreach (var peer in session.Peers)
            Play.Stockpile(peer, A, Weapons).Should().Be(20, "weapons are stored in the stash, which holds 20");
    }

    [Fact]
    public void D10_AnExchange_ShouldTakeItsInputWhenQueued_RefundOnlyWhenCancelledThen_AndGiveItsOutputOnce()
    {
        var session = ExchangeScenario().Start();
        var peerA = session.Peer(A);
        var barter = (Instant)Play.Own(peerA, Market).GetAbility(Barter)!;
        var material = Play.Stockpile(peerA, A, Material);

        peerA.LocalPlayer.UseInstant(barter).IsValid.Should().BeTrue();
        Play.Stockpile(peerA, A, Weapons).Should().Be(2, "the input is taken when the exchange is queued");
        peerA.LocalPlayer.CancelActivations(barter).IsValid.Should().BeTrue();
        Play.Stockpile(peerA, A, Weapons).Should().Be(4, "cancelled in the planning phase it was queued in");
        peerA.LocalPlayer.UseInstant(barter).IsValid.Should().BeTrue();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            var market = Play.EntityOf<Actor>(peer, A, Market);
            BehavioursOf(market).Should().Contain([BarterIncome, Bartering]);
            market.Disables(market.GetAbility(Haggle)!).Should().BeTrue("one exchange at a time");
            Play.Stockpile(peer, A, Weapons).Should().Be(2, "an executed exchange is paid for good");
            Play.Stockpile(peer, A, Material).Should().Be(material, "the output comes when the action phase ends");
        }

        var save = LowAgeCore.Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        var continued = ExchangeScenario().Continuing(save).Start();
        Play.PlayActionPhase(continued);
        foreach (var peer in continued.Peers)
        {
            var market = Play.EntityOf<Actor>(peer, A, Market);
            Play.Stockpile(peer, A, Material).Should().Be(material + 5, "the output, when the action phase ended");
            Play.Stockpile(peer, A, Weapons).Should().Be(2, "nothing was refunded when the action phase ended");
            BehavioursOf(market).Should().NotContain([BarterIncome, Bartering],
                "the income ends after its one payout, and the exchange's buff with it");
            market.Disables(market.GetAbility(Haggle)!).Should().BeFalse("another exchange can be queued");
        }

        Play.Turn(continued);
        foreach (var peer in continued.Peers)
            Play.Stockpile(peer, A, Material).Should().Be(material + 5, "the output is given once");
    }

    [Fact]
    public void D10_AnExchangesOutput_ShouldWaitForStorage_TheExchangesDisabledUntilItArrives()
    {
        var session = ExchangeScenario([Market, Hall]).Start();
        var peerA = session.Peer(A);
        var material = Play.Stockpile(peerA, A, Material);
        peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Market).GetAbility(Haggle)!).IsValid.Should().BeTrue();
        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var market = Play.EntityOf<Actor>(peer, A, Market);
            Play.Stockpile(peer, A, Material).Should().Be(material - 3);
            Play.Stockpile(peer, A, Weapons).Should().Be(4, "the shelf is full: the output waits");
            BehavioursOf(market).Should().Contain([HaggleIncome, Bartering]);
            market.Disables(market.GetAbility(Barter)!).Should().BeTrue("until the output arrives");
        }

        var train = (Build)Play.Own(peerA, Hall).GetAbility(Train)!;
        var preview = peerA.LocalPlayer.BeginPlacement(train, Fighter);
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();
        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var market = Play.EntityOf<Actor>(peer, A, Market);
            Play.Stockpile(peer, A, Weapons).Should().Be(4, "a weapon went to the fighter, the output took its place");
            BehavioursOf(market).Should().NotContain([HaggleIncome, Bartering]);
            market.Disables(market.GetAbility(Barter)!).Should().BeFalse();
        }
    }

    [Fact]
    public void D10_AnExchangesOutput_ShouldArrive_WhenTheExchangerIsSilencedWhileItWaits()
    {
        var session = ExchangeScenario([Market, Hall], [Leader]).WithMap("""
            00..11
            00..11
            00..11
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Market).GetAbility(Haggle)!).IsValid.Should().BeTrue();
        Play.Turn(session);
        Play.Stockpile(peerA, A, Weapons).Should().Be(4, "the shelf is full: the output waits");

        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Leader).GetAbility(Hex)!, null,
            Play.EntityOf<Actor>(peerB, A, Market)).Message.Should().BeNullOrEmpty();
        var train = (Build)Play.Own(peerA, Hall).GetAbility(Train)!;
        var preview = peerA.LocalPlayer.BeginPlacement(train, Fighter);
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        peerA.LocalPlayer.ConfirmPlacement(preview).IsValid.Should().BeTrue();
        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var market = Play.EntityOf<Actor>(peer, A, Market);
            BehavioursOf(market).Should().Contain(Hexed, "silenced while its output waited");
            Play.Stockpile(peer, A, Weapons).Should().Be(4, "a weapon went to the fighter, the output took its place");
            BehavioursOf(market).Should().NotContain([HaggleIncome, Bartering],
                "silencing stops abilities, not what they started");
        }
    }

    [Fact]
    public void D10_AnExchangesOutput_ShouldNotArrive_WhenTheExchangerIsDestroyedWhileItWaits()
    {
        var session = ExchangeScenario([Market], [Fighter]).WithMap("""
            00..11
            00..11
            """).Start();
        var peerA = session.Peer(A);
        var peerB = session.Peer(B);
        peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Market).GetAbility(Haggle)!).IsValid.Should().BeTrue();
        Play.Turn(session);
        foreach (var peer in session.Peers)
            Play.MaximumIncome(peer, A, Weapons).Should().Be(1, "the output waits for storage, in the coming income");

        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerB, A, Market)).Message.Should().BeNullOrEmpty();
        Play.Turn(session);
        Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Entities.All.OfType<Structure>().Should().NotContain(structure =>
                structure.Blueprint.Id.Equals(Market) && structure.Player.Equals(A));
            Play.MaximumIncome(peer, A, Weapons).Should().Be(0, "the output went with the market");
            Play.Stockpile(peer, A, Weapons).Should().Be(4, "nothing arrived");
        }
    }

    [Fact]
    public void D6_Research_ShouldBeThePlayers_CompleteOnEveryPeer_AndApplyItsEffect()
    {
        var session = Scenario([GameplayTestBlueprint.Core, Archer]).WithMap(Field).Start();
        var peerB = session.Peer(B);
        var study = (Research)Play.Own(peerB, GameplayTestBlueprint.Core).GetAbility(Study)!;
        Play.Own(peerB, Archer).GetAbility(Strike)!.MissingResearch().Should().Equal([Sharpening]);

        peerB.LocalPlayer.Research(study, Sharpening).IsValid.Should().BeTrue();
        Play.Stockpile(peerB, B, Material).Should().Be(12, "the research's consumable cost is paid right away");
        for (var turn = 0; turn < 5 && peerB.Game.Research.GetResearchByPlayer(B).Count == 0; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Research.GetResearchByPlayer(B).Should().Equal([Sharpening]);
            peer.Game.Research.GetResearchByPlayer(A).Should().BeEmpty("research is per player");
            Play.EntityOf<Actor>(peer, B, Archer).GetAbility(Strike)!.MissingResearch().Should().BeEmpty();
            Play.EntityOf<Actor>(peer, A, Archer).GetAbility(Strike)!.MissingResearch().Should().Equal([Sharpening]);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void D7_ASelectionNeedingResearch_ShouldBeLockedWhileResearchIsPlayed_UntilResearched_AndResearchOnlyOnce(
        bool researchEnabled)
    {
        var session = Scenario([GameplayTestBlueprint.Core, Builder])
            .WithOptions(new GameOptions(UseLineOfSight: false, ResearchEnabled: researchEnabled))
            .WithMap(Field).Start();
        var peerB = session.Peer(B);
        var construct = (Build)Play.Own(peerB, Builder).GetAbility(Construct)!;
        var study = (Research)Play.Own(peerB, GameplayTestBlueprint.Core).GetAbility(Study)!;

        construct.IsSelectable(Tower).Should().Be(researchEnabled is false, "the tower needs masonry");
        construct.IsSelectable(Mine).Should().BeTrue();
        study.IsSelectable(Masonry).Should().BeTrue();
        if (researchEnabled)
        {
            var tower = peerB.LocalPlayer.BeginPlacement(construct, Tower);
            TryPlace(peerB, tower).Message.Should().Contain("missing research");
            peerB.LocalPlayer.CancelPlacement(tower);
        }

        peerB.LocalPlayer.Research(study, Masonry).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 5 && peerB.Game.Research.GetResearchByPlayer(B).Count == 0; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Research.GetResearchByPlayer(B).Should().Equal([Masonry]);
            ((Build)Play.EntityOf<Actor>(peer, B, Builder).GetAbility(Construct)!)
                .IsSelectable(Tower).Should().BeTrue("faction B has masonry now");
            ((Build)Play.EntityOf<Actor>(peer, A, Builder).GetAbility(Construct)!)
                .IsSelectable(Tower).Should().Be(researchEnabled is false, "faction A has no masonry");
            ((Research)Play.EntityOf<Actor>(peer, B, GameplayTestBlueprint.Core).GetAbility(Study)!)
                .IsSelectable(Masonry).Should().BeFalse("it greys out once researched");
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void D8_AnAbilityNeedingResearch_ShouldBeLockedWhileResearchIsPlayed_AndAPassivesEffectsComeOnce(
        bool researchEnabled)
    {
        var session = Scenario([GameplayTestBlueprint.Core, Scout])
            .WithOptions(new GameOptions(UseLineOfSight: false, ResearchEnabled: researchEnabled))
            .WithMap(Field).Start();
        var peerB = session.Peer(B);
        var scout = Play.Own(peerB, Scout);
        var study = (Research)Play.Own(peerB, GameplayTestBlueprint.Core).GetAbility(Study)!;

        scout.GetAbility(Vault)!.MissingResearch().Should().Equal(researchEnabled ? [Rope] : []);
        Grappling(scout).Should().Be(researchEnabled ? 0 : 1,
            "without research played, its research-gated passive gives the buff at birth");

        peerB.LocalPlayer.Research(study, Rope).IsValid.Should().BeTrue();
        for (var turn = 0; turn < 5 && peerB.Game.Research.GetResearchByPlayer(B).Count == 0; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var seen = Play.EntityOf<Actor>(peer, B, Scout);
            seen.GetAbility(Vault)!.MissingResearch().Should().BeEmpty();
            Grappling(seen).Should().Be(1, "the research gives it once, also when the scout already had it");
        }

        return;

        static int Grappling(Actor scout) => scout.Behaviours.Count(behaviour =>
            behaviour.Blueprint.Id.Equals(GameplayTestBlueprint.Grappling));
    }

    [Fact]
    public void D12_AResearchPaidOverTurns_ShouldBeTheSame_InEveryPlayersSave()
    {
        var session = Scenario([GameplayTestBlueprint.Core]).WithMap(Field).Start();
        var peerB = session.Peer(B);
        peerB.LocalPlayer.Research((Research)Play.Own(peerB, GameplayTestBlueprint.Core).GetAbility(Study)!, Masonry)
            .IsValid.Should().BeTrue();
        for (var turn = 0; turn < 5 && peerB.Game.Research.GetResearchByPlayer(B).Count == 0; turn++)
            Play.Turn(session);
        peerB.Game.Research.GetResearchByPlayer(B).Should().Equal([Masonry]);
        session.Log.OfType<AbilityExecutionRequestedEvent>().Should().HaveCountGreaterThan(1, "it was paid in steps");

        var relayed = session.Log.Select(SaveReplay.Serializer.Serialize).ToList();
        foreach (var peer in session.Peers)
            peer.Game.Events.Events.Select(SaveReplay.Serializer.Serialize).Should()
                .Equal(relayed, "applying an event doesn't change it, whoever's ability it executes");
    }

    [Fact]
    public void D9_ResearchProgress_ShouldShowThePlayersResearch_InProgressWithTurnsLeft_ThenResearched_OnEveryPeer()
    {
        var session = Scenario([GameplayTestBlueprint.Core]).WithMap(Field).Start();
        var peerB = session.Peer(B);
        var study = (Research)Play.Own(peerB, GameplayTestBlueprint.Core).GetAbility(Study)!;
        var before = peerB.Game.ResearchProgress.Of(B);
        before.Select(status => status.Research.Id).Should()
            .Equal([Sharpening, Masonry, Rope, Smoke, Brood, Piercing, Medicine, Wiring]);
        before.Should().OnlyContain(status => status.Status == ResearchStatus.State.NotResearched);
        peerB.Game.ResearchProgress.Of(A).Should().BeEmpty("faction A has no research of its own");

        peerB.LocalPlayer.Research(study, Masonry).IsValid.Should().BeTrue();
        var started = peerB.Game.ResearchProgress.Of(B).Single(status => status.Research.Id.Equals(Masonry));
        started.Status.Should().Be(ResearchStatus.State.InProgress);
        started.ResearchedBy.Should().Equal([study]);
        started.TurnsLeft.Should().BeInRange(1, 5);

        for (var turn = 0; turn < 5 && peerB.Game.Research.GetResearchByPlayer(B).Count == 0; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            var masonry = peer.Game.ResearchProgress.Of(B).Single(status => status.Research.Id.Equals(Masonry));
            masonry.Status.Should().Be(ResearchStatus.State.Researched);
            masonry.TurnsLeft.Should().BeNull();
        }
    }

    [Fact]
    public void D7_ABuildItemThatGreysOutOnceItExists_ShouldBeLocked_OnlyWhileThePlayerHasOne()
    {
        var session = Scenario([Leader, Builder]).WithMap(Field).Start();
        var peerA = session.Peer(A);
        var construct = (Build)Play.Own(peerA, Builder).GetAbility(Construct)!;
        construct.IsSelectable(Shrine).Should().BeTrue("faction A has no shrine");

        TryPlace(peerA, peerA.LocalPlayer.BeginPlacement(construct, Shrine)).IsValid.Should().BeTrue();
        construct.IsSelectable(Shrine).Should().BeFalse("the shrine is planned");
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            ((Build)Play.EntityOf<Actor>(peer, A, Builder).GetAbility(Construct)!)
                .IsSelectable(Shrine).Should().BeFalse("faction A has a shrine (being built)");
            ((Build)Play.EntityOf<Actor>(peer, B, Builder).GetAbility(Construct)!)
                .IsSelectable(Shrine).Should().BeTrue("faction B has none");
        }
    }

    private static IList<Structure> MinesOf(Peer peer, Player player) => peer.Game.Entities.All.OfType<Structure>()
        .Where(structure => structure.Player.Equals(player) && structure.Blueprint.Id.Equals(Mine))
        .ToList();

    private static Structure PlaceHall(Peer peer, Build construct)
    {
        var preview = peer.LocalPlayer.BeginPlacement(construct, Hall);
        TryPlace(peer, preview).IsValid.Should().BeTrue();
        return (Structure)preview.Entity;
    }

    /// <summary>The preview moves to the first tile where it can be placed (or stays on the last one) and is confirmed.</summary>
    private static ValidationResult TryPlace(Peer peer, PlacementPreview preview)
    {
        _ = preview.PlacementArea.FirstOrDefault(tile => preview.MoveTo(tile.Position));
        return peer.LocalPlayer.ConfirmPlacement(preview);
    }

    [Fact]
    public void D11_AResearchGatedPeriodicHeal_ShouldHealNobodyUntilResearched_ThenFromTheNextPlanningPhase()
    {
        var session = BehaviourScenarios.AidScenario().Start();
        var peerB = session.Peer(B);
        var (_, own, _) = BehaviourScenarios.GatherAroundTheCaptain(session);
        BehaviourScenarios.ShellTheCaptain(session);
        var hurt = BehaviourScenarios.HealthOf(peerB, own);

        Play.PlayActionPhase(session);
        BehaviourScenarios.HealthShouldBe(session, hurt, (own, 0, "without the research, nobody is healed"));

        MovementAndVisionScenarios.GainResearch(session, B, Medicine);
        BehaviourScenarios.HealthShouldBe(session, hurt,
            (own, 1, "researched as a planning phase ends: healed from the next planning phase's start"));
    }

    [Fact]
    public void D13_AResearch_ShouldImproveMastsBuiltBeforeAndAfter_WithTheCurrentNeverGoneInBetween()
    {
        var session = Scenario([Yard, Dynamo, GameplayTestBlueprint.Core], [Fighter]).WithMap(Fortifications.FortField)
            .Start();
        var peerA = session.Peer(A);
        IReadOnlySet<Vector2Int> CurrentOf(Peer peer) => peer.Game.Map!.Grid.MaskedPositions(Current, A.Team);
        IEnumerable<Vector2Int> Free(IEnumerable<Vector2Int> positions) => positions
            .Where(at => peerA.Game.Map!.Grid.GetHighestTile(at) is { } tile && tile.IsOccupied() is false
                                                                            && tile.IsVisibleTo(A));
        var ofTheDynamo = CurrentOf(peerA).ToHashSet();
        var first = Free(ofTheDynamo).OrderByDescending(at => at.X + at.Y).ThenBy(at => at.X).First();
        Fortifications.RaiseOn(peerA, Mast, first);
        Play.Turn(session);
        Fortifications.RaiseOn(peerA, Kiln, Free(CurrentOf(peerA).Except(ofTheDynamo)).First());
        Play.Turn(session);
        var before = CurrentOf(peerA).Count;
        var wentCold = 0;
        Play.EntityOf<Actor>(peerA, A, Kiln).BehaviourStarted += behaviour =>
        {
            if (behaviour.Blueprint.Id.Equals(StokeCold))
                wentCold++;
        };

        MovementAndVisionScenarios.GainResearch(session, A, Wiring);
        session.Run();

        foreach (var peer in session.Peers)
        {
            CurrentOf(peer).Count.Should().BeGreaterThan(before);
            ShouldBeImproved(Play.EntityOf<Actor>(peer, A, Mast));
        }

        wentCold.Should().Be(0, "the new grid came before the old one went");

        var second = Free(CurrentOf(peerA).Except(ofTheDynamo)).OrderByDescending(at => at.X + at.Y).First();
        var preview = peerA.LocalPlayer.BeginPlacement((LowAgeCore.Build)Play.Own(peerA, Yard).GetAbility(Raise)!, Mast);
        preview.MoveTo(second).Should().BeTrue();
        var shown = peerA.Game.Masks.AreasFor(preview.Entity, A).Single();
        peerA.LocalPlayer.ConfirmPlacement(preview).Message.Should().BeNullOrEmpty();
        Play.EndPlanningPhase(session);

        foreach (var peer in session.Peers)
        {
            ShouldBeImproved(Play.EntityOf<Actor>(peer, A, Mast, second));
            CurrentOf(peer).Should().BeEquivalentTo(shown.Covered.Concat(shown.Added), "as shown while placing it");
        }

        return;

        static void ShouldBeImproved(Actor mast)
        {
            mast.Behaviours.OfType<LowAgeCore.MaskProvider>().Select(provider => provider.Blueprint.Id).Should()
                .Equal(ConductingFar);
            mast.Abilities.Select(ability => ability.Blueprint.Id).Should().Contain([ConductFar, RechargeFar])
                .And.NotContain([Conduct, Recharge]);
        }
    }

    [Fact]
    public void D14_AnIncomeNeedingAMask_ShouldGiveItsEffectOncePerProvider_AndNoneWithoutIt()
    {
        var session = Scenario([Dynamo, Chapel, Chapel, Fighter]).WithMap(Fortifications.FortField).Start();
        Play.Turn(session);
        Play.EndPlanningPhase(session);
        InitiativeShouldBe(7, "5 and a point of morale from each chapel");
        Play.PlayActionPhase(session);

        var peerB = session.Peer(B);
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            Play.EntityOf<Actor>(peerB, B, Dynamo)).Message.Should().BeNullOrEmpty();
        Play.Turn(session);
        Play.EndPlanningPhase(session);

        InitiativeShouldBe(5, "no morale without current");
        foreach (var peer in session.Peers)
            Play.Stockpile(peer, B, Morale).Should().Be(0);
        return;

        void InitiativeShouldBe(int amount, string because)
        {
            foreach (var peer in session.Peers)
                Play.EntityOf<Actor>(peer, B, Fighter).Stats.Initiative!.MaxAmount.Should().Be(amount, because);
        }
    }

    [Fact]
    public void D15_ACostOverSeveralTurns_ShouldPayItsConsumablePartOnce_WithTheActivation_OnEveryPeer()
    {
        var session = Scenario([Reactor], [Fighter]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        var material = Play.Stockpile(peerA, A, Material);

        PlacementAndBuildingScenarios.Overhauled(session, turn =>
        {
            Play.Stockpile(peerA, A, Material).Should().Be(material - 4, $"turn {turn}");
            if (turn > 1)
                Play.Stockpile(session.Peer(B), A, Material).Should().Be(material - 4, "B learned of it, and pays once too");
        });

        foreach (var peer in session.Peers)
            Play.Stockpile(peer, A, Material).Should().Be(material - 4);
    }

    [Fact]
    public void D15_ACostOverSeveralTurns_CancelledOnceStarted_ShouldRefundNothing_AndStartAnewWhenUsedAgain()
    {
        var session = Scenario([Reactor], [Fighter]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        var material = Play.Stockpile(peerA, A, Material);
        var overhaul = (Instant)Play.Own(peerA, Reactor).GetAbility(Overhaul)!;
        peerA.LocalPlayer.UseInstant(overhaul).Message.Should().BeNullOrEmpty();
        overhaul.CancelActivations();
        Play.Stockpile(peerA, A, Material).Should().Be(material, "not sent yet: only its player had paid");

        peerA.LocalPlayer.UseInstant(overhaul).Message.Should().BeNullOrEmpty();
        Play.Turn(session);
        overhaul.CancelActivations();
        Play.Turn(session);

        foreach (var peer in session.Peers)
            Play.Stockpile(peer, A, Material).Should().Be(material - 4, "every peer had paid it");
    }

    [Fact]
    public void D20_AResearchGivenByAnAbilityPaidOverTurns_ShouldBeInProgress_CountingDown_WhileTheAbilityIs()
    {
        var session = Scenario([Reactor], [Fighter]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        var overhaul = (Instant)Play.Own(peerA, Reactor).GetAbility(Overhaul)!;
        var turnsNeeded = overhaul.TurnsNeeded!.Value;
        overhaul.Progress.Should().BeNull("not activated");
        StatusOf(peerA, Masonry).Should().BeNull();

        PlacementAndBuildingScenarios.Overhauled(session, turn =>
        {
            var progress = overhaul.Progress!;
            progress.TurnsLeft.Should().Be(turnsNeeded + 1 - turn, $"turn {turn}");
            progress.PaidSoFar.Sum(payment => payment.Amount).Should().Be((turn - 1) * 30, $"turn {turn}");
            var status = StatusOf(peerA, Masonry)!;
            status.Status.Should().Be(ResearchStatus.State.InProgress);
            status.TurnsLeft.Should().Be(progress.TurnsLeft);
            status.ResearchedBy.Should().Equal([overhaul]);
        });

        foreach (var peer in session.Peers)
            StatusOf(peer, Masonry)!.Status.Should().Be(ResearchStatus.State.Researched);
    }

    [Fact]
    public void D16_AResearchGivenByAnEffect_ShouldBeGained_AndRefusedTheSecondTime()
    {
        var session = Scenario([Reactor, Mast], [Fighter]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        PlacementAndBuildingScenarios.Overhauled(session);
        Play.PlayActionPhase(session);
        var insulate = (Instant)Play.Own(peerA, ReactorPrime).GetAbility(Insulate)!;
        peerA.LocalPlayer.UseInstant(insulate).Message.Should().BeNullOrEmpty();

        for (var turn = 0; turn < 8 && peerA.Game.Research.GetResearchByPlayer(A).Contains(Wiring) is false; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Research.GetResearchByPlayer(A).Should().Contain(Wiring);
            Play.EntityOf<Actor>(peer, A, Mast).Behaviours.OfType<LowAgeCore.MaskProvider>().Single().Blueprint.Id
                .Should().Be(ConductingFar, "it improves the masts, as studying it would");
        }

        peerA.LocalPlayer.UseInstant(insulate).Message.Should().StartWith("Found forbidden research");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public void D15_ACostOverSeveralTurns_ShouldGoOnInAContinuedGame_WithoutPayingItsConsumablePartAgain(int turnsBefore)
    {
        ScenarioBuilder Field() => Scenario([Reactor], [Fighter]).WithMap(Fortifications.FortField);
        var session = Field().Start();
        var peerA = session.Peer(A);
        var material = Play.Stockpile(peerA, A, Material);
        peerA.LocalPlayer.UseInstant((Instant)Play.Own(peerA, Reactor).GetAbility(Overhaul)!).Message.Should()
            .BeNullOrEmpty();
        for (var turn = 0; turn < turnsBefore; turn++)
            Play.Turn(session);

        var saves = session.Peers.Select(peer => Save.Of(peer.Game, SaveReplay.Serializer.Serialize, "test",
            DateTimeOffset.UtcNow)).ToList();
        foreach (var going in saves.Select(save => Field().Continuing(save).Start()).Prepend(session))
        {
            var turns = turnsBefore;
            for (; turns < 9 && going.Peer(A).Game.Entities.All.Any(entity => entity.Blueprint.Id.Equals(Reactor)); turns++)
                Play.Turn(going);

            turns.Should().Be(5, "130 essence at 30 a turn, whatever was paid before the save");
            foreach (var peer in going.Peers)
            {
                Play.EntityOf<Actor>(peer, A, ReactorPrime).Should().NotBeNull();
                Play.Stockpile(peer, A, Material).Should().Be(material - 4);
            }
        }
    }

    private static IList<Research> Academies(Peer peer) => peer.Game.Entities.All.OfType<Actor>()
        .Where(actor => actor.Player.Equals(A) && actor.Blueprint.Id.Equals(Academy))
        .Select(actor => (Research)actor.GetAbility(Ponder)!)
        .ToList();

    /// <summary>Null for a research of the other faction that A hasn't started.</summary>
    private static ResearchStatus? StatusOf(Peer peer, ResearchId research)
        => peer.Game.ResearchProgress.Of(A).SingleOrDefault(status => status.Research.Id.Equals(research));

    [Fact]
    public void D17_AResearchInterrupted_ShouldGoOnFromWhereItStood_AtAnyOfItsPlayersStructures_ItsMaterialPaidOnce()
    {
        ScenarioBuilder Field() => Scenario([Dynamo, Academy, Academy], [Fighter]).WithMap(Fortifications.FortField);
        var session = Field().Start();
        var peerA = session.Peer(A);
        var (first, second) = (Academies(peerA)[0], Academies(peerA)[1]);
        var material = Play.Stockpile(peerA, A, Material);
        StatusOf(peerA, Masonry).Should().BeNull();

        peerA.LocalPlayer.Research(first, Masonry).Message.Should().BeNullOrEmpty();
        second.IsSelectable(Masonry).Should().BeFalse("the other works on it");
        peerA.LocalPlayer.Research(second, Masonry).Message.Should().Be("This is already being worked on elsewhere.");
        first.CancelActivations();
        Play.Stockpile(peerA, A, Material).Should().Be(material, "only planned: refunded");
        first.IsStarted(Masonry).Should().BeFalse();

        peerA.LocalPlayer.Research(first, Masonry).Message.Should().BeNullOrEmpty();
        Play.Turn(session);
        Play.Turn(session);
        first.CancelActivations();
        var paused = StatusOf(peerA, Masonry)!;
        paused.Status.Should().Be(ResearchStatus.State.Paused);
        paused.TurnsLeft.Should().Be(2, "100 essence at 30 a turn, 60 paid");
        Play.Turn(session);
        StatusOf(session.Peer(B), Masonry)!.Status.Should().Be(ResearchStatus.State.Paused, "every peer keeps it");
        StatusOf(peerA, Masonry)!.TurnsLeft.Should().Be(2, "nobody works on it");

        var save = Save.Of(peerA.Game, SaveReplay.Serializer.Serialize, "test", DateTimeOffset.UtcNow);
        foreach (var going in new[] { session, Field().Continuing(save).Start() })
        {
            var goingA = going.Peer(A);
            goingA.LocalPlayer.Research(Academies(goingA)[1], Masonry).Message.Should().BeNullOrEmpty();
            StatusOf(goingA, Masonry)!.Status.Should().Be(ResearchStatus.State.InProgress);
            Play.Turn(going);
            goingA.Game.Research.GetResearchByPlayer(A).Should().NotContain(Masonry);
            Play.Turn(going);
            foreach (var peer in going.Peers)
            {
                peer.Game.Research.GetResearchByPlayer(A).Should().Contain(Masonry);
                peer.Game.Research.GetStartedByPlayer(A).Should().BeEmpty();
                Play.Stockpile(peer, A, Material).Should().Be(material - 3, "paid once");
            }
        }
    }

    [Fact]
    public void D18_AResearch_ShouldPause_WhenItsStructureStarves_AndGoOnWithTheCurrentBack()
    {
        var session = Scenario([Yard, Dynamo], [Fighter]).WithMap(BehaviourScenarios.CurrentField).Start();
        var (mast, _) = BehaviourScenarios.RaiseALine(session, Academy);
        Play.PlayActionPhase(session);
        var peerA = session.Peer(A);
        var ponder = Academies(peerA).Single();
        BehaviourScenarios.FellTheMastInAnActionPhase(session);
        Play.PlayActionPhase(session);
        peerA.LocalPlayer.Research(ponder, Masonry).Message.Should().BeNullOrEmpty("it plans once more");
        Play.Turn(session);
        ponder.Disabled.Should().BeTrue();
        var left = StatusOf(peerA, Masonry)!;
        left.Status.Should().Be(ResearchStatus.State.Paused);

        Fortifications.RaiseOn(peerA, Mast, mast);
        var material = Play.Stockpile(peerA, A, Material);
        Play.Turn(session);
        foreach (var peer in session.Peers)
            StatusOf(peer, Masonry).Should().BeEquivalentTo(left, "the paused research waits");

        peerA.LocalPlayer.Research(ponder, Masonry).Message.Should().BeNullOrEmpty();
        for (var turn = 0; turn < left.TurnsLeft; turn++)
            Play.Turn(session);
        foreach (var peer in session.Peers)
        {
            peer.Game.Research.GetResearchByPlayer(A).Should().Contain(Masonry);
            Play.Stockpile(peer, A, Material).Should().Be(material);
        }
    }

    [Fact]
    public void D19_AResearch_ShouldBeWorkedOnAtOneStructureAtATime_AnotherOneMeanwhileAtTheOther()
    {
        var session = Scenario([Dynamo, Academy, Academy], [Fighter]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        var (first, second) = (Academies(peerA)[0], Academies(peerA)[1]);
        var material = Play.Stockpile(peerA, A, Material);
        peerA.LocalPlayer.Research(first, Masonry).Message.Should().BeNullOrEmpty();
        Refused("in the planning phase it starts in");

        peerA.LocalPlayer.Research(second, Rope).Message.Should().BeNullOrEmpty("another one can go on beside it");
        Play.Turn(session);
        second.CancelActivations();
        Refused("still paid over the turns");
        Play.Turn(session);
        Refused("and further");

        for (var turn = 0; turn < 6 && peerA.Game.Research.GetResearchByPlayer(A).Contains(Masonry) is false; turn++)
            Play.Turn(session);
        foreach (var peer in session.Peers)
        {
            peer.Game.Research.GetResearchByPlayer(A).Should().Equal(Masonry);
            Play.Stockpile(peer, A, Material).Should().Be(material - 5, "3 for masonry and 2 for rope, each once");
        }

        peerA.LocalPlayer.Research(second, Masonry).Message.Should().Be("This already exists.");
        return;

        void Refused(string because)
        {
            var before = Play.Stockpile(peerA, A, Material);
            second.IsSelectable(Masonry).Should().BeFalse(because);
            peerA.LocalPlayer.Research(second, Masonry).Message.Should()
                .Be("This is already being worked on elsewhere.", because);
            second.FocusQueue.Select(focus => focus.ResearchId).Should().NotContain(Masonry);
            Play.Stockpile(peerA, A, Material).Should().Be(before);
            first.FocusQueue.Should().ContainSingle(because);
        }
    }

    [Fact]
    public void D19_AResearch_ShouldBeFreeForTheOtherStructure_OnceTheFirstTakesUpAnother()
    {
        var session = Scenario([Dynamo, Academy, Academy], [Fighter]).WithMap(Fortifications.FortField).Start();
        var peerA = session.Peer(A);
        var (first, second) = (Academies(peerA)[0], Academies(peerA)[1]);
        var material = Play.Stockpile(peerA, A, Material);
        peerA.LocalPlayer.Research(first, Masonry).Message.Should().BeNullOrEmpty();
        first.CancelActivations();
        peerA.LocalPlayer.Research(first, Rope).Message.Should().BeNullOrEmpty();
        peerA.LocalPlayer.Research(second, Masonry).Message.Should().BeNullOrEmpty();
        for (var turn = 0; turn < 5; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        {
            peer.Game.Research.GetResearchByPlayer(A).Should().BeEquivalentTo([Masonry, Rope]);
            Play.Stockpile(peer, A, Material).Should().Be(material - 5, "the cancelled one was refunded");
        }
    }

    [Fact]
    public void D19_AResearch_ShouldGoOnAtTheOtherStructure_OnceItsOwnIsDestroyed()
    {
        var session = Scenario([Dynamo, Academy, Academy], [Fighter]).WithMap(Fortifications.FortField).Start();
        var (peerA, peerB) = (session.Peer(A), session.Peer(B));
        var (first, second) = (Academies(peerA)[0], Academies(peerA)[1]);
        Fortifications.WalkTo(session, (LowAgeCore.Unit)Play.Own(peerB, Fighter),
            first.Owner.PrimaryPosition + new LowAgeCommon.Vector2Int(3, 3), false);
        Play.PlayActionPhase(session);
        var material = Play.Stockpile(peerA, A, Material);
        peerA.LocalPlayer.Research(first, Masonry).Message.Should().BeNullOrEmpty();
        Play.Turn(session);
        peerB.LocalPlayer.UseTarget((Target)Play.Own(peerB, Fighter).GetAbility(Smite)!, null,
            peerB.Game.Entities.GetById(first.Owner.InstanceId)).Message.Should().BeNullOrEmpty();
        Play.Turn(session);
        peerA.Game.Entities.GetById(first.Owner.InstanceId).Should().BeNull();

        StatusOf(peerA, Masonry)!.Status.Should().Be(ResearchStatus.State.Paused);
        peerA.LocalPlayer.Research(second, Masonry).Message.Should().BeNullOrEmpty();
        for (var turn = 0; turn < 4; turn++)
            Play.Turn(session);
        foreach (var peer in session.Peers)
        {
            peer.Game.Research.GetResearchByPlayer(A).Should().Contain(Masonry);
            Play.Stockpile(peer, A, Material).Should().Be(material - 3, "paid once");
        }
    }

    [Fact]
    public void D19_TwoPlayers_ShouldResearchTheSameAtOnce()
    {
        var session = Scenario([Dynamo, Academy], [Dynamo, Academy]).WithMap(Fortifications.FortField).Start();
        foreach (var peer in session.Peers)
            peer.LocalPlayer.Research((Research)Play.Own(peer, Academy).GetAbility(Ponder)!, Masonry).Message.Should()
                .BeNullOrEmpty();
        for (var turn = 0; turn < 5; turn++)
            Play.Turn(session);

        foreach (var peer in session.Peers)
        foreach (var player in new[] { A, B })
            peer.Game.Research.GetResearchByPlayer(player).Should().Contain(Masonry);
    }
}
