using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core.Rules;

using Game = LowAgeCore.Game;
using Unit = LowAgeCore.Unit;

/// <summary>
/// An ability standing in for an attack (<see cref="LowAgeCore.AttackOverride"/>): its area, the attack's action it takes,
/// when it is refused, falling back to the attack; and the content it needs (<see cref="LowAgeCore.ContentChecks"/>).
/// </summary>
public class AttackOverrideTests
{
    private static readonly Data.Damage Strike = new(new EffectId("test-strike"), DamageType.Pure, new Data.Amount(1));

    private static readonly Data.Damage NeverValid = new(new EffectId("test-never-valid"), DamageType.Pure,
        new Data.Amount(1), validators: [new Validator([new Condition(ConditionFlag.TargetIsHighGround)])]);

    private static readonly Data.CreateEntity Mark = new(new EffectId("test-mark"), new DoodadId("test-marker"),
        target: Location.Point);

    private static Data.AttackOverride Override(string id, IShape? area = null, bool fallback = false,
        AttackType? type = null, params EffectId[] effects)
        => new(new AbilityId(id), "", "", type ?? AttackType.Melee, area ?? new Data.AttackReach(type ?? AttackType.Melee),
            effects.Length > 0 ? effects : [Strike.Id], fallbackToAttack: fallback);

    private sealed record Scene(Game Game, Unit Attacker, Unit Enemy, List<IGameEvent> Requested)
    {
        public LocalPlayer Player => Game.LocalPlayer!;

        public ValidationResult Attack() => Player.RequestAttack(Attacker, Enemy, AttackType.Melee);

        public bool Reaches(IEnumerable<LowAgeCore.Tile> tiles)
            => tiles.Contains(Game.Map!.Grid.GetTile(Enemy.PrimaryPosition, false)!);
    }

    /// <summary>
    /// A unit with the override and a melee attack of 3 a tile away, in its action, an enemy so many tiles away from it.
    /// </summary>
    private static Scene Of(Data.AttackOverride ability, int away = 1)
    {
        var attacking = TestBlueprints.Unit("test-attacking", vision: 8, meleeAttack: 3, abilities: [ability.Id]);
        var plain = TestBlueprints.Unit("test-plain");
        var game = new Game(new TestContent().With(attacking, plain).With(ability).With(Strike)
            .With(NeverValid).With(Mark).With(new Data.Doodad(new DoodadId("test-marker"), "", "")).Build(), [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        var view = new FakeMapView();
        game.CreateMap(new Vector2Int(8, 8), view).Initialize(IterateVector2Int
            .Positions(new Vector2Int(8, 8)).Select(position => (position, TileId.Grass)).ToList());
        var attacker = Placed(attacking, CoreTestData.Uee, 1);
        var enemy = Placed(plain, CoreTestData.Revelators, 1 + away);
        game.Map!.UpdateVision([attacker, enemy], view);
        var requested = new List<IGameEvent>();
        game.EventRequested += requested.Add;
        game.SetInitiativeOrder(() => [attacker]);
        game.Apply(new ActionPhaseStartedEvent { Turn = 1 }, new Host());
        return new Scene(game, attacker, enemy, requested);

        Unit Placed(Data.Unit blueprint, Player player, int x)
        {
            var unit = (Unit)game.CreateEntity(blueprint, player, Guid.NewGuid(), []);
            unit.ForceCandidate(new Vector2Int(x, 1), x);
            unit.TryPlace();
            return unit;
        }
    }

    private sealed class Host : IGameHost
    {
        public IMapView MapView { get; } = new FakeMapView();
        public void OnMapCreated(MapCreatedEvent @event) { }
        public void OnInitializationCompleted(InitializationCompletedEvent @event) { }
        public void OnUnitMoving(Unit unit) { }
        public void OnEntityPlaced(LowAgeCore.Entity entity, bool shown) { }
        public void OnGameLost(GameLostEvent @event) { }
    }

    [Fact]
    public void ItsAreaIsTheDatas_AnAttacksReach_OrAnotherShape()
    {
        var reaching = Of(Override("test-reaching"));
        var circling = Of(Override("test-circling", new Circle(3, 0)), away: 3);

        reaching.Attacker.GetAttackableTiles(AttackType.Melee, reaching.Game.Map!).Should()
            .BeEquivalentTo(reaching.Attacker.GetAttackTargetTiles(AttackType.Melee, reaching.Game.Map!));
        circling.Reaches(circling.Attacker.GetAttackableTiles(AttackType.Melee, circling.Game.Map!)).Should().BeTrue();
        circling.Reaches(circling.Attacker.GetAttackTargetTiles(AttackType.Melee, circling.Game.Map!)).Should()
            .BeFalse("the attack itself reaches a tile");
        circling.Attack().Message.Should().BeNullOrEmpty();
        Of(Override("test-reaching"), away: 2).Attack().Message.Should()
            .Be("Target must be within the allowed range.");
    }

    [Fact]
    public void ATile_CanBeAttacked_OnlyWithAnOverrideAimedAtTiles()
    {
        var at = new Vector2Int(2, 2);
        var (onEntities, onTiles) = (Of(Override("test-override")),
            Of(Override("test-marking", new Circle(3, 0), effects: [Mark.Id])));

        AttackTile(onEntities).Message.Should().Be("There is nothing to attack there.");
        AttackTile(onTiles).Message.Should().BeNullOrEmpty("an empty tile is a target too");

        onTiles.Attacker.ActionEconomy.CanMeleeAttack.Should().BeFalse("spent as the attack");
        return;

        ValidationResult AttackTile(Scene scene) => scene.Player.RequestAttack(scene.Attacker,
            scene.Game.Map!.Grid.GetTile(at, false)!, AttackType.Melee);
    }

    [Fact]
    public void ItTakesTheAttacksAction_NotTheAbilityAction()
    {
        var scene = Of(Override("test-override"));
        scene.Attacker.ActionEconomy.AbilityActions.Should().Be(0, "it has no ability taking the ability action");

        scene.Attack().Message.Should().BeNullOrEmpty();

        scene.Attacker.ActionEconomy.CanMeleeAttack.Should().BeFalse("spent as the attack");
        scene.Requested.OfType<EntityAttackedEvent>().Should().BeEmpty();
        scene.Player.ValidateAttack(scene.Attacker, scene.Enemy, AttackType.Melee).IsValid.Should().BeFalse();
    }

    [Fact]
    public void ItGivesTheAttackBack_WhenItIsCancelledBeforeItExecutes()
    {
        var scene = Of(Override("test-override"));
        scene.Attack().Message.Should().BeNullOrEmpty();
        var ability = scene.Attacker.OverrideOf(AttackType.Melee)!;

        ability.CancelActivation(ability.ToActivationRequest(ability.FocusQueue.Single(), false));

        scene.Attacker.ActionEconomy.CanMeleeAttack.Should().BeTrue();
        ability.IsActivated.Should().BeFalse();
    }

    [Fact]
    public void ItIsMissing_WhileAttacksAreDisabled()
    {
        var scene = Of(Override("test-override"));
        scene.Attacker.ActionEconomy.AttacksDisabled = true;

        scene.Attack().IsValid.Should().BeFalse();
        scene.Player.LegalAttacks(scene.Attacker).Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WhereItCantBeUsed_TheAttackIsMade_OnlyIfItFallsBack(bool fallsBack)
    {
        var scene = Of(Override("test-override", fallback: fallsBack, effects: NeverValid.Id));

        scene.Player.LegalAttacks(scene.Attacker).Should().HaveCount(fallsBack ? 1 : 0);
        scene.Attack().IsValid.Should().Be(fallsBack);

        scene.Requested.OfType<EntityAttackedEvent>().Should().HaveCount(fallsBack ? 1 : 0);
    }

    [Fact]
    public void WhereOnlyTheAttackReaches_ItIsMade_IfItFallsBack()
    {
        var scene = Of(Override("test-override", new Circle(0, 0), fallback: true));

        scene.Attack().Message.Should().BeNullOrEmpty();

        scene.Requested.OfType<EntityAttackedEvent>().Should().ContainSingle();
    }

    [Fact]
    public void OneValidEffectIsEnough_WhereATargetedAbilityNeedsAll()
    {
        var scene = Of(Override("test-override", effects: [NeverValid.Id, Strike.Id]));

        scene.Attacker.OverrideOf(AttackType.Melee)!.PreviewDamageTo(scene.Enemy)[scene.Enemy].Damage.Should()
            .Be(1, "only the valid one's");
        scene.Attack().Message.Should().BeNullOrEmpty();
    }

    [Fact]
    public void TheContentCheck_ShouldFindTwoForOneAttack_AndOneForAnAttackItsActorLacks()
    {
        var (first, second) = (Override("test-first"), Override("test-second"));
        var ranged = Override("test-ranged", type: AttackType.Ranged);
        var content = new TestContent()
            .With(TestBlueprints.Unit("test-fine", meleeAttack: 1, rangedAttack: 1, abilities: [first.Id, ranged.Id]),
                TestBlueprints.Unit("test-twice", meleeAttack: 1, abilities: [first.Id, second.Id]),
                TestBlueprints.Unit("test-lacking", meleeAttack: 1, abilities: [ranged.Id]))
            .With(first, second, ranged)
            .Build();

        LowAgeCore.ContentChecks.AttackOverrideProblems(content).Select(problem => problem.Split(':')[0]).Should()
            .BeEquivalentTo("test-twice", "test-lacking");
    }
}
