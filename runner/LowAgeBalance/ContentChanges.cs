using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

namespace LowAgeBalance;

/// <summary>
/// What changed between two versions of the content, in lines for people, e.g. "**Big Bad Bull** (unit): Movement 10,
/// before 9". It compares the JSON and knows none of the content: definitions are the same when their ids are, anything
/// else in a list when it is alike.
/// </summary>
public sealed class ContentChanges
{
    private const int LongText = 60;

    /// <summary>More definitions than this with the same change are told in one line, naming no more of them.</summary>
    private const int ToldOnTheirOwn = 5;

    private readonly Dictionary<string, string> _names;
    private readonly List<(string Definition, string What)> _changes = [];

    private ContentChanges(params JObject[] versions) => _names = versions.SelectMany(version => version.Descendants().OfType<JObject>())
        .Where(each => each["id"] is JValue && (string?)each["displayName"] is { Length: > 0 })
        .GroupBy(each => (string)each["id"]!).ToDictionary(each => each.Key, each => (string)each.Last()["displayName"]!);

    public static IReadOnlyList<string> Between(string before, string after)
    {
        var (old, current) = (JObject.Parse(before), JObject.Parse(after));
        var changes = new ContentChanges(old, current);
        changes.Compare(old, current, []);
        return changes._changes.GroupBy(each => each.What).SelectMany(same => same.Count() <= ToldOnTheirOwn
                ? same.Select(each => (each.Definition, same.Key))
                : [($"{string.Join(", ", same.Take(ToldOnTheirOwn).Select(each => each.Definition))} and {same.Count() - ToldOnTheirOwn} more", same.Key)])
            .Select(each => $"{each.Item1}: {each.Key}").ToList();
    }

    private void Compare(JToken? before, JToken? after, IReadOnlyList<string> path)
    {
        if (JToken.DeepEquals(before, after))
            return;

        switch (before, after)
        {
            case (JObject old, JObject current):
                foreach (var name in current.Properties().Concat(old.Properties()).Select(each => each.Name).Distinct())
                    Compare(old[name], current[name], [.. path, WordsOf(name)]);
                return;
            case (JArray old, JArray current) when old.Concat(current).All(each => each is JObject):
                CompareLists(old, current, path);
                return;
            case (JArray old, JArray current):
                var (added, removed) = (Without(current, old), Without(old, current));
                Add(path, string.Join("; ", new[] { ("added", added), ("removed", removed) }.Where(each => each.Item2.Count > 0)
                    .Select(each => $"{each.Item1} {string.Join(", ", each.Item2.Select(NameOf))}").DefaultIfEmpty("in another order")));
                return;
            default:
                Add(path, TextOf(before, after));
                return;
        }
    }

    private void CompareLists(JArray before, JArray after, IReadOnlyList<string> path)
    {
        var (old, current) = (before.Cast<JObject>().ToList(), after.Cast<JObject>().ToList());
        var pairs = new List<(JObject? Before, JObject? After)>();
        foreach (var each in current.ToList().Where(each => old.Any(other => JToken.DeepEquals(each, other))))
        {
            if (old.FirstOrDefault(other => JToken.DeepEquals(each, other)) is not { } same)
                continue;
            old.Remove(same);
            current.Remove(each);
        }

        foreach (var each in current)
        {
            var like = old.Where(other => CanBeTheSame(other, each)).MaxBy(other => Likeness(other, each));
            if (like is not null)
                old.Remove(like);
            pairs.Add((like, each));
        }
        pairs.AddRange(old.Select(each => ((JObject?)each, (JObject?)null)));

        // The list's own name says nothing that its element's doesn't say better
        foreach (var (was, now) in pairs)
        {
            IReadOnlyList<string> its = [.. path.SkipLast(1), LabelOf(now ?? was!)];
            if (was is null || now is null)
                Add(its, was is null ? "new" : "removed");
            else
                Compare(was, now, its);
        }
    }

    private static bool CanBeTheSame(JObject one, JObject other) => one["id"] is not null || other["id"] is not null
        ? JToken.DeepEquals(one["id"], other["id"])
        : JToken.DeepEquals(one["$type"], other["$type"]);

    /// <summary>How many of their own values are equal; texts count most, as they say what something is.</summary>
    private static int Likeness(JObject one, JObject other) => one.Properties()
        .Where(each => each.Value is JValue && JToken.DeepEquals(each.Value, other[each.Name]))
        .Sum(each => each.Value.Type is JTokenType.String ? 10 : 1);

    private string LabelOf(JObject each)
    {
        if ((string?)each["id"] is { } id)
            return $"**{NameOf(each["id"]!)}** ({id.Split('-')[0]})";
        var named = each["displayName"] ?? each["name"] ?? each.Properties()
            .FirstOrDefault(property => property.Name != "$type" && property.Value.Type is JTokenType.String)?.Value ?? each["$type"];
        return named is null ? "entry" : NameOf(named);
    }

    private string NameOf(JToken value)
    {
        if (value is not JValue { Value: string text })
            return value is JValue ? value.ToString() : "entry";
        if (_names.TryGetValue(text, out var name))
            return name;
        if (Regex.IsMatch(text, "^[a-z0-9]+(-[a-z0-9]+)+$"))
            return string.Join(" ", text.Split('-').Skip(1).Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
        return Regex.IsMatch(text, @"^\w+\.\w+$") ? WordsOf(text[(text.IndexOf('.') + 1)..], true) : text;
    }

    private string TextOf(JToken? before, JToken? after)
    {
        if (before is JObject or JArray || after is null or JObject or JArray)
            return before is null ? "added" : after is null ? "removed" : "changed";
        if (before is null)
            return ValueOf(after) is { Length: <= LongText } value ? $"{value} (new)" : "added";
        var (was, now) = (ValueOf(before), ValueOf(after));
        return was.Length > LongText || now.Length > LongText ? "reworded" : $"{now}, before {was}";
    }

    private string ValueOf(JToken value) => value.Type switch
    {
        JTokenType.Boolean => (bool)value ? "yes" : "no",
        JTokenType.Null => "none",
        JTokenType.String when (string)value! == "" => "nothing",
        _ => NameOf(value)
    };

    private void Add(IReadOnlyList<string> path, string what)
    {
        // What a definition is in doesn't matter, and "Scraps, amount 16" is no clearer than "Scraps 16"
        var words = path.Skip(Math.Max(0, path.ToList().FindIndex(each => each.StartsWith("**")))).Where((each, i) => each is not ("amount" or "max amount") || i == 1).ToList();
        _changes.Add((words[0], $"{string.Join(", ", words.Skip(1))} {what}".TrimStart()));
    }

    private static List<JToken> Without(JArray list, JArray other)
    {
        var rest = other.ToList();
        return list.Where(each =>
        {
            var found = rest.FindIndex(one => JToken.DeepEquals(one, each));
            if (found >= 0)
                rest.RemoveAt(found);
            return found < 0;
        }).ToList();
    }

    private static string WordsOf(string camelCase, bool asName = false) => Regex.Replace(camelCase, "(?<=[a-z0-9])(?=[A-Z])", " ") is var words
        && asName ? words : words.ToLowerInvariant();
}
