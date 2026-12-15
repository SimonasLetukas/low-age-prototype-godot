using Newtonsoft.Json.Linq;

namespace LowAgeRunner;

/// <summary>
/// The differences between two game snapshots (<see cref="GameSnapshot"/>) as fields of the things they belong to:
/// e.g. <c>unit-marksman f58b1a2c / ActionEconomy.Ability: -1 ≠ 0</c>. Entities are matched by id and players by
/// stable id; list items that have a type or an id (stats, behaviours, abilities) by it.
/// </summary>
public static class SnapshotDiff
{
    /// <summary>The differences, in snapshot order (at most <paramref name="maximum"/>).</summary>
    public static IList<string> Differences(string first, string second, int maximum = 5)
    {
        var a = JObject.Parse(first);
        var b = JObject.Parse(second);
        var found = new List<string>();

        foreach (var name in Names(a, b).Where(name => name is not ("Players" or "Entities")))
            Compare(a[name], b[name], name, found);

        CompareById(a["Players"], b["Players"], "StableId", player => $"player {player["StableId"]}", found);
        CompareById(a["Entities"], b["Entities"], "Id", entity =>
            $"{entity["Blueprint"]} {entity["Id"]?.ToString()[..8]}", found);

        return found.Take(maximum).ToList();
    }

    private static void CompareById(JToken? first, JToken? second, string key, Func<JToken, string> name,
        List<string> found)
    {
        var a = (first as JArray ?? []).ToDictionary(item => item[key]!.ToString());
        var b = (second as JArray ?? []).ToDictionary(item => item[key]!.ToString());
        foreach (var id in a.Keys.Union(b.Keys))
        {
            if (b.ContainsKey(id) is false)
                found.Add($"{name(a[id])}: only in the first");
            else if (a.ContainsKey(id) is false)
                found.Add($"{name(b[id])}: only in the second");
            else
                Compare(a[id], b[id], name(a[id]) + " /", found);
        }
    }

    private static void Compare(JToken? first, JToken? second, string path, List<string> found)
    {
        switch (first, second)
        {
            case (JObject a, JObject b):
                foreach (var name in Names(a, b))
                    Compare(a[name], b[name], path.EndsWith('/') ? $"{path} {name}" : $"{path}.{name}", found);
                return;
            case (JArray a, JArray b) when Keyed(a) is { } key && Keyed(b) == key:
                var byKeyA = a.GroupBy(item => item[key]!.ToString()).ToDictionary(g => g.Key, g => g.ToList());
                var byKeyB = b.GroupBy(item => item[key]!.ToString()).ToDictionary(g => g.Key, g => g.ToList());
                foreach (var id in byKeyA.Keys.Union(byKeyB.Keys))
                {
                    var itemsA = byKeyA.GetValueOrDefault(id) ?? [];
                    var itemsB = byKeyB.GetValueOrDefault(id) ?? [];
                    for (var i = 0; i < Math.Max(itemsA.Count, itemsB.Count); i++)
                        Compare(itemsA.ElementAtOrDefault(i), itemsB.ElementAtOrDefault(i), $"{path}[{id}]", found);
                }
                return;
            case (JArray a, JArray b):
                for (var i = 0; i < Math.Max(a.Count, b.Count); i++)
                    Compare(a.ElementAtOrDefault(i), b.ElementAtOrDefault(i), $"{path}[{i}]", found);
                return;
        }

        var left = Text(first);
        var right = Text(second);
        if (left != right)
            found.Add($"{path}: {left} ≠ {right}");
    }

    /// <summary>The key list items are told apart by: their type or id, when every item has one.</summary>
    private static string? Keyed(JArray items) => new[] { "Type", "Id" }
        .FirstOrDefault(key => items.Count > 0 && items.All(item => item is JObject { } o && o[key] is JValue));

    private static IEnumerable<string> Names(JObject a, JObject b)
        => a.Properties().Select(p => p.Name).Union(b.Properties().Select(p => p.Name));

    private static string Text(JToken? token) => token switch
    {
        null => "(none)",
        { Type: JTokenType.Null } => "null",
        JValue value => value.ToString(Newtonsoft.Json.Formatting.None),
        _ => token.ToString(Newtonsoft.Json.Formatting.None)
    };
}
