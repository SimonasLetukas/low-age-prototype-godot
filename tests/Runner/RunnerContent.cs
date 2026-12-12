using LowAgeCommon;
using LowAgeTests.Core;

namespace LowAgeTests.Runner;

/// <summary>
/// The content the runner's first scenarios play with (the start of the gameplay test blueprint, see the headless
/// runner plan): two factions starting with a fighter each; a fighter can rally (a planning instant without effects)
/// and smite (a planning targeted ability that destroys its target).
/// </summary>
public static class RunnerContent
{
    public static readonly Data.Instant Rally = new(new AbilityId("runner-rally"), TurnPhase.Planning, "Rally", "",
        "", []);

    public static readonly EffectId SmiteDamage = new("runner-smite-damage");

    public static readonly Data.Target Smite = new(new AbilityId("runner-smite"), TurnPhase.Planning, "Smite", "", "",
        new Circle(30), [SmiteDamage]);

    public static readonly Data.Unit Fighter = TestBlueprints.Unit("runner-fighter", health: 10, movement: 3,
        initiative: 5, vision: 25, meleeAttack: 3, abilities: [Rally.Id, Smite.Id]);

    /// <summary>Starting entities are placed on unoccupied low ground (like the real starting buildable).</summary>
    public static readonly Data.Buildable StartingBuildable = new(BehaviourId.Shared.StartingEntityBuildable, "", "",
        "", placementValidators:
        [
            new Validator([new Condition(ConditionFlag.TargetIsUnoccupied)]),
            new Validator([new Condition(ConditionFlag.TargetIsLowGround)])
        ]);

    public static readonly Blueprint Content = new TestContent()
        .With(Rally, Smite)
        .With(Fighter)
        .With(StartingBuildable)
        .With(new Data.Damage(SmiteDamage, DamageType.Pure, new Data.Amount(100), target: Location.Entity))
        .With(new Data.Tile(TileId.Scraps, nameof(TileId.Scraps), "", Terrain.Scraps, 1f),
            new Data.Tile(TileId.Celestium, nameof(TileId.Celestium), "", Terrain.Celestium, 1f))
        .With(new Data.Faction(FactionId.Uee, "", "", [ResourceId.Scraps, ResourceId.Celestium], [Fighter.Id]),
            new Data.Faction(FactionId.Revelators, "", "", [ResourceId.Scraps, ResourceId.Celestium], [Fighter.Id]))
        .Build();

    /// <summary>A session of the two test players on the standard map, without line of sight.</summary>
    public static LowAgeRunner.ScenarioBuilder Scenario() => new LowAgeRunner.ScenarioBuilder(Content)
        .WithPlayers(CoreTestData.Revelators, CoreTestData.Uee)
        .WithOptions(new GameOptions(UseLineOfSight: false));
}
