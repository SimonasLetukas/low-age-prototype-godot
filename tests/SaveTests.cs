using FluentAssertions;
using LowAgeData;
using LowAgeData.Domain.Factions;
using Newtonsoft.Json;

namespace LowAgeTests;

public class SaveTests
{
    private const string SaveWithoutVersionInfo = """
        {
          "GameId": "5e18ba14-0000-0000-0000-000000000000",
          "MapLocation": "res://assets/maps/test.png",
          "SavedAtUtc": "2026-04-18T10:00:00+00:00",
          "Players": { "1": { "FactionId": "faction-revelators", "Team": 1, "OriginalName": "A" } },
          "Events": [ "{}" ]
        }
        """;

    [Fact]
    public void Deserialize_ShouldLoadSaveCreatedBeforeVersionInfo_WithNullVersionFields()
    {
        var save = JsonConvert.DeserializeObject<Save>(SaveWithoutVersionInfo)!;

        save.GameId.Should().Be(Guid.Parse("5e18ba14-0000-0000-0000-000000000000"));
        save.Players[1].FactionId.Should().Be(FactionId.Revelators);
        save.Events.Should().HaveCount(1);
        save.GameVersion.Should().BeNull();
        save.DataHash.Should().BeNull();
    }

    [Fact]
    public void SerializeAndDeserialize_ShouldKeepVersionInfo_WhenRoundTripped()
    {
        var save = JsonConvert.DeserializeObject<Save>(SaveWithoutVersionInfo)! with
        {
            GameVersion = "v9.9.9",
            DataHash = "0123456789ab"
        };

        var roundTripped = JsonConvert.DeserializeObject<Save>(JsonConvert.SerializeObject(save))!;

        roundTripped.GameVersion.Should().Be("v9.9.9");
        roundTripped.DataHash.Should().Be("0123456789ab");
    }

    [Fact]
    public void ComputeHash_ShouldIgnoreLineEndings_AndDetectContentChanges()
    {
        var lf = "{\n  \"a\": 1\n}";
        var crlf = "{\r\n  \"a\": 1\r\n}";
        var changed = "{\n  \"a\": 2\n}";

        Blueprint.ComputeHash(lf).Should().Be(Blueprint.ComputeHash(crlf));
        Blueprint.ComputeHash(lf).Should().NotBe(Blueprint.ComputeHash(changed));
        Blueprint.ComputeHash(lf).Should().HaveLength(12);
    }
}
