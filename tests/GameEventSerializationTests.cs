using FluentAssertions;
using Newtonsoft.Json;

namespace LowAgeTests;

public class GameEventSerializationTests
{
    private static readonly GameEventSerializer Serializer = GameNode.EventSerializer;

    // Real event strings from a save created before GameEventTypeBinder (types named "X, LowAge").
    private const string LegacyAbilityExecutionRequested = """
        {"$type":"AbilityExecutionRequestedEvent, LowAge","Id":"47ede123-287e-4302-9248-0e3fbb0e22b3","SourceActorId":"63e2f475-3417-4964-ae81-019ca8ea24d2","AbilityId":"ability-slave-build","Focus":{"$type":"BuildNode+Focus, LowAge","Requeued":false,"Reservation":{"PlayerStableId":1,"ActionWasReserved":true,"ReservedConsumableResources":[{"Resource":"resource-scraps","Amount":5}]},"NonConsumableResourcesPaidSoFar":[],"EfficiencyFactor":1.0,"EntityToBuildId":"546c71d4-71ec-458c-8f44-79ddd9a82b9c"}}
        """;
    private const string LegacyUnitMovedAlongPath = """
        {"$type":"UnitMovedAlongPathEvent, LowAge","Id":"3f9948a5-cbf6-46d5-a5c2-216bb94428ff","EntityInstanceId":"e2ebb464-e05d-4d38-b55a-9ec5ab001cb2","Path":{"$type":"System.Int32[], System.Private.CoreLib","$values":[206,207,208,259,309,359,409,459]}}
        """;
    private const string LegacyEntityPlacedResponse = """
        {"$type":"EntityPlacedResponseEvent, LowAge","Id":"a00ed3ec-0841-4f89-ab4e-fb4b0aa38d3c","BlueprintId":"structure-citadel","MapPosition":{"X":6,"Y":6},"Cost":[],"InstanceId":"909c504e-81e8-4751-ba2d-6f726c4b321b","ActorRotation":1,"PlayerStableId":0,"CreationToken":1}
        """;

    [Fact]
    public void Deserialize_ShouldLoadLegacyEventWithNestedFocus_WhenSavedWithAssemblyQualifiedNames()
    {
        var gameEvent = Serializer.Deserialize(LegacyAbilityExecutionRequested);

        var requested = gameEvent.Should().BeOfType<AbilityExecutionRequestedEvent>().Subject;
        requested.Id.Should().Be(Guid.Parse("47ede123-287e-4302-9248-0e3fbb0e22b3"));
        requested.AbilityId.Should().Be(new AbilityId("ability-slave-build"));
        requested.Focus.Should().BeOfType<BuildFocus>()
            .Which.EntityToBuildId.Should().Be(Guid.Parse("546c71d4-71ec-458c-8f44-79ddd9a82b9c"));
    }

    [Theory]
    [InlineData("BuildNode+Focus", typeof(BuildFocus))]
    [InlineData("InstantNode+Focus", typeof(InstantFocus))]
    [InlineData("PassiveNode+Focus", typeof(PassiveFocus))]
    [InlineData("ResearchNode+Focus", typeof(ResearchFocus))]
    [InlineData("TargetNode+Focus", typeof(TargetFocus))]
    [InlineData("ToggleNode+Focus", typeof(ToggleFocus))]
    public void Binder_ShouldResolveTheFocusNamesOfOlderSaves_ToTheCoreFocuses(string legacyName, Type expected)
    {
        Serializer.Binder.BindToType("LowAge", legacyName).Should().Be(expected);
        Serializer.Binder.BindToType(null, legacyName).Should().Be(expected);

        Serializer.Binder.BindToName(expected, out var assemblyName, out var typeName);
        assemblyName.Should().BeNull();
        typeName.Should().Be(expected.Name, "new saves use the core name");
    }

    [Fact]
    public void Deserialize_ShouldLoadLegacyEventWithFrameworkArray_WhenSavedWithAssemblyQualifiedNames()
    {
        var moved = Serializer.Deserialize(LegacyUnitMovedAlongPath).Should().BeOfType<UnitMovedAlongPathEvent>().Subject;

        moved.Path.Should().Equal(206, 207, 208, 259, 309, 359, 409, 459);
    }

    [Fact]
    public void Deserialize_ShouldLoadLegacyEventWithConstructorAndValueObjects()
    {
        var placed = Serializer.Deserialize(LegacyEntityPlacedResponse).Should().BeOfType<EntityPlacedResponseEvent>().Subject;

        placed.MapPosition.Should().Be(new LowAgeCommon.Vector2Int(6, 6));
        placed.ActorRotation.Should().Be(IsometricRotation.BottomLeft);
        placed.CreationToken.Should().Be(1);
    }

    [Theory]
    [InlineData(LegacyAbilityExecutionRequested)]
    [InlineData(LegacyUnitMovedAlongPath)]
    [InlineData(LegacyEntityPlacedResponse)]
    public void Serialize_ShouldWriteStableNamesWithoutAssembly_AndRoundTripToSameJson(string legacyJson)
    {
        var serialized = Serializer.Serialize(Serializer.Deserialize(legacyJson));

        serialized.Should().NotContain(", LowAge\"");
        serialized.Should().MatchRegex("\"\\$type\":\"[A-Za-z+]+Event\"");
        Serializer.Serialize(Serializer.Deserialize(serialized)).Should().Be(serialized);
    }

    [Theory]
    [InlineData("System.IO.FileInfo, System.IO.FileSystem")]
    [InlineData("System.Diagnostics.Process, System.Diagnostics.Process")]
    [InlineData("Godot.Node, GodotSharp")]
    [InlineData("SomeRemovedEvent, LowAge")]
    public void Deserialize_ShouldRejectType_WhenNotAnAllowedGameEventType(string typeName)
    {
        var json = $$"""{"$type":"{{typeName}}","Id":"3f9948a5-cbf6-46d5-a5c2-216bb94428ff"}""";

        var deserialize = () => Serializer.Deserialize(json);

        // Newtonsoft wraps the binder's rejection in its own "Error resolving type" exception
        deserialize.Should().Throw<JsonSerializationException>()
            .WithInnerException<JsonSerializationException>()
            .WithMessage("*not an allowed game event type*");
    }

    [Fact]
    public void Binder_ShouldAllowEveryGameEventAndAbilityFocusType()
    {
        var gameEventTypes = typeof(IGameEvent).Assembly.GetTypes()
            .Where(t => typeof(IGameEvent).IsAssignableFrom(t) && t is { IsInterface: false, IsAbstract: false });
        var focusTypes = typeof(IAbilityFocus).Assembly.GetTypes()
            .Where(t => typeof(IAbilityFocus).IsAssignableFrom(t) && t is { IsInterface: false, IsAbstract: false });

        Serializer.Binder.AllowedTypes.Should().Contain(gameEventTypes).And.Contain(focusTypes);
        focusTypes.Should().Contain([typeof(BuildFocus), typeof(InstantFocus), typeof(PassiveFocus),
            typeof(ResearchFocus), typeof(TargetFocus), typeof(ToggleFocus)]);
    }

    [Fact]
    public void InitializationCompleted_ShouldCarryTheSessionsOptions_AndLoadOlderEventsWithout()
    {
        var gameEvent = new InitializationCompletedEvent
        {
            RandomSeed = 7, GameId = Guid.NewGuid(), Options = new GameOptions(UseLineOfSight: false, ResearchEnabled: true,
                StartingSetup: StartingSetupId.Everything)
        };

        var roundTripped = (InitializationCompletedEvent)Serializer.Deserialize(Serializer.Serialize(gameEvent));
        var older = (InitializationCompletedEvent)Serializer.Deserialize(
            "{\"$type\":\"InitializationCompletedEvent\",\"RandomSeed\":7,\"GameId\":\"" + Guid.Empty + "\"}");

        roundTripped.Options.Should().Be(gameEvent.Options);
        older.Options.Should().BeNull();
    }
}
