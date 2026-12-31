using FluentAssertions;
using LowAgeCommon;

namespace LowAgeTests.Core;

using EffectChain = LowAgeCore.EffectChain;
using Game = LowAgeCore.Game;
using Unit = LowAgeCore.Unit;

/// <summary>
/// An entity destroyed by an effect ignoring death leaves the game without dying (<see cref="LowAgeCore.Entity.Depart"/>):
/// its on-death behaviours don't run and nobody is credited with a kill, unlike one destroyed; what lasts as long as it
/// is there ends either way.
/// </summary>
public class DepartureTests
{
    private static readonly Data.Buff Mourned = new(new BehaviourId("test-mourned"), "", "",
        endsAt: Data.EndsAt.Death);
    private static readonly Data.Buff Testament = new(new BehaviourId("test-testament"), "", "",
        finalEffects: [new EffectId("test-mourn")], endsAt: Data.EndsAt.Death);
    private static readonly Data.Buff Held = new(new BehaviourId("test-held"), "", "", endsAt: Data.EndsAt.Death,
        triggers: [new Trigger(Event.OriginIsDestroyed)], removeOnConditionsMet: true);

    private static readonly Data.Unit Plain = TestBlueprints.Unit("test-plain", health: 20);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void OnlyADeath_ShouldRunOnDeathBehaviours_AndBeAKill(bool ignoreOnDeath)
    {
        var game = GameWith(ignoreOnDeath);
        var published = new List<MetricsRow>();
        game.Metrics.Published += published.Add;
        var host = new Host();
        game.Apply(new ActionPhaseStartedEvent { Turn = 0 }, host); // turn 0 ends right away: planning phase 1
        var destroyer = Placed(game, new Vector2Int(1, 1), 1);
        var gone = Placed(game, new Vector2Int(3, 1), 2);
        var heldByIt = Placed(game, new Vector2Int(5, 1), 3);
        Run(game, gone, "test-testament-apply", gone);
        Run(game, gone, "test-held-apply", heldByIt);
        heldByIt.Behaviours.Should().ContainSingle();

        Run(game, destroyer, "test-destroy-through-search", gone);

        game.Entities.GetById(gone.InstanceId).Should().BeNull("it left the game either way");
        (gone.Departure is not null).Should().Be(ignoreOnDeath);
        heldByIt.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(Held.Id)).Should()
            .BeFalse("what lasts as long as it is there ends");
        heldByIt.Behaviours.Any(behaviour => behaviour.Blueprint.Id.Equals(Mourned.Id)).Should()
            .Be(ignoreOnDeath is false, "its final effect reaches everyone only when it died");

        game.Apply(new ActionPhaseStartedEvent { Turn = 1 }, host);
        published.Should().ContainSingle(row => row.PlayerStableId == destroyer.Player.StableId).Which.KilledAmount.Should().Be(ignoreOnDeath ? 0 : 1);
    }

    private static Game GameWith(bool ignoreOnDeath)
    {
        var game = new Game(new TestContent().With(Plain).With(Mourned, Testament, Held)
            .With(
                new Data.Search(new EffectId("test-mourn"), new Data.Circle(8), SearchHeight.All,
                    [new SpecificFlag(FilterFlag.Unit)], [], [new EffectId("test-mourned-apply")], Location.Self),
                new Data.ApplyBehaviour(new EffectId("test-mourned-apply"), [Mourned.Id], target: Location.Entity),
                new Data.ApplyBehaviour(new EffectId("test-testament-apply"), [Testament.Id], target: Location.Entity),
                new Data.ApplyBehaviour(new EffectId("test-held-apply"), [Held.Id], target: Location.Entity),
                // The destroyer is the chain's source only before the destroy itself
                new Data.Search(new EffectId("test-destroy-through-search"), new Data.Circle(2), SearchHeight.All,
                    [new SpecificFlag(FilterFlag.Unit), new FilterGroup(Policy.Exclude, Quantifier.Any,
                        [new SpecificFlag(FilterFlag.Self)])], [], [new EffectId("test-destroy")], Location.Self),
                new Data.Destroy(new EffectId("test-destroy"), target: Location.Entity, ignoreOnDeath: ignoreOnDeath))
            .Build(), [CoreTestData.Uee, CoreTestData.Revelators], CoreTestData.Uee);
        game.CreateMap(new Vector2Int(8, 8), new FakeMapView()).Initialize(IterateVector2Int
            .Positions(new Vector2Int(8, 8)).Select(position => (position, TileId.Grass)).ToList());
        return game;
    }

    private static Unit Placed(Game game, Vector2Int at, int token)
    {
        var unit = (Unit)game.Entities.Create(Plain, CoreTestData.Uee, Guid.NewGuid());
        unit.ForceCandidate(at, token);
        unit.TryPlace();
        return unit;
    }

    private static void Run(Game game, Unit initiator, string effect, Unit target)
    {
        var chain = new EffectChain(game.Effects, new EffectId(effect), [target], initiator.Player, initiator);
        chain.ValidateLast().IsValid.Should().BeTrue();
        chain.ExecuteLast();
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
}
