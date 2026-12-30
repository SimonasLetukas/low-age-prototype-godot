using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LowAgeBalance;

/// <summary>The content fights are fought with: the real one (data.json), changed as an experiment says.</summary>
public static class ArenaContent
{
    private static readonly JsonSerializerSettings Settings = new()
    {
        SerializationBinder = new Data.KnownTypesBinder(),
        TypeNameHandling = TypeNameHandling.Auto
    };

    /// <param name="armies">What each player's faction starts with (entity ids), instead of its setups.</param>
    public static Data.Blueprint Of(string json, IEnumerable<ContentChange> changes,
        IReadOnlyDictionary<Data.FactionId, IReadOnlyList<string>> armies)
    {
        var content = JObject.Parse(json);
        foreach (var change in changes)
            Apply(content, change);

        foreach (var (faction, army) in armies)
            content["factions"]!.Single(each => (string)each["id"]! == faction.ToString())["startingSetups"] = new JArray(
                new JObject
                {
                    ["id"] = "starting-setup-arena", ["displayName"] = "Arena", ["description"] = "",
                    ["entities"] = new JArray(army), ["bonusResources"] = new JArray()
                });

        return JsonConvert.DeserializeObject<Data.Blueprint>(content.ToString(Formatting.None), Settings)!;
    }

    private static void Apply(JObject content, ContentChange change)
    {
        var places = content.SelectTokens(change.Path).ToList();
        if (places.Count == 0)
            throw new ArgumentException($"Nothing in the content is at {change.Path}.");

        foreach (var place in places)
        {
            if (change.Set is { } value)
                place.Replace(value.DeepClone());
            else if (change.Add is { } amount)
                place.Replace(place.Type is JTokenType.Integer ? new JValue((long)(place.Value<long>() + amount))
                    : new JValue(place.Value<double>() + amount));
            else if (place is JArray list)
                foreach (var item in list.Where(item => change.Without.Contains((string?)item)).ToList())
                    item.Remove();
            else
                throw new ArgumentException($"{change.Path}: set a value, add to a number, or take items out of a list.");
        }
    }

    /// <summary>
    /// What each unit costs in Scraps, wherever something is built (what it is paid with besides them is left out); none
    /// for a unit nobody builds.
    /// </summary>
    public static IReadOnlyDictionary<string, int> Scraps(string json) => JObject.Parse(json)["abilities"]!
        .SelectMany(ability => ability["selection"] ?? new JArray())
        .Where(item => ((string?)item["name"])?.StartsWith("unit-") is true)
        .GroupBy(item => ((string)item["name"]!)["unit-".Length..])
        .ToDictionary(unit => unit.Key, unit => unit.First()["cost"]!
            .Where(payment => (string)payment["resource"]! == Data.ResourceId.Scraps.ToString())
            .Sum(payment => (int)payment["amount"]!));
}
