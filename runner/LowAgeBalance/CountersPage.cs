using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace LowAgeBalance;

/// <summary>One fight of a run as kept for later (fights.json next to the report).</summary>
public sealed record Fought(IReadOnlyDictionary<string, int> First, IReadOnlyDictionary<string, int> Second, string Variant,
    int Seed, double Value, int Turns, bool IsDecided, double LostFirst, double LostSecond, bool WasMadeToCome = false);

/// <summary>
/// The counters as a page to look things up in (docs/balance/counters.html, one file that works on its own): every matchup
/// fought, with the strikes to kill and what it takes to have each unit. The template (counters.html next to this file)
/// holds how it looks and works; this fills in its data.
/// </summary>
public static class CountersPage
{
    private const string DataMark = "/*DATA*/null";

    public static string Of(string template, Experiment experiment, IReadOnlyList<Fought> fights, string dataJson, string visualJson,
        Func<string, byte[]> readAsset, string about)
    {
        var matchups = experiment.Matchups ?? throw new ArgumentException("The experiment has no matchups.");
        var units = matchups.First.Concat(matchups.Second).ToList();
        var practices = new Practices(dataJson).All(matchups.With).ToDictionary(practice => practice.Unit);
        var content = JObject.Parse(dataJson)["entities"]!["units"]!.ToDictionary(unit => (string)unit["id"]!);
        var looks = JObject.Parse(visualJson)["entities"]!.ToDictionary(visual => (string)visual["id"]!, visual => visual["look"]!);
        var strikes = Strikes.Between(experiment, dataJson, matchups.First, matchups.Second);

        var data = new
        {
            about,
            first = matchups.First,
            second = matchups.Second,
            holding = matchups.Stormed.Keys,
            units = units.ToDictionary(unit => unit, unit => new
            {
                name = (string)content[$"unit-{unit}"]["displayName"]!,
                text = (string)content[$"unit-{unit}"]["description"]!,
                traits = content[$"unit-{unit}"]["actorAttributes"]!.Select(trait => ((string)trait!)["ActorAttribute.".Length..]),
                sprite = "data:image/png;base64," + Convert.ToBase64String(readAsset(((string)looks[$"unit-{unit}"]["image"]!)["res://".Length..])),
                practice = practices.GetValueOrDefault(unit), countedAs = matchups.Single.GetValueOrDefault(unit)
            }),
            fights = (from first in matchups.First
                from second in matchups.Second
                let all = fights.Where(fight => fight.First.ContainsKey(first) && fight.Second.ContainsKey(second)).ToList()
                where all.Count > 0
                let mean = Report.Mean(all.Select(fight => fight.Value).ToList())
                select new
                {
                    first, second, firstCount = all[0].First[first], secondCount = all[0].Second[second],
                    value = Math.Round(mean.Mean, 2), off = Math.Round(mean.Off, 2), times = all.Count,
                    undecided = all.Count(fight => fight.IsDecided is false),
                    lostFirst = Math.Round(all.Average(fight => fight.LostFirst)), lostSecond = Math.Round(all.Average(fight => fight.LostSecond)),
                    strikes = strikes[(first, second)], madeToCome = all.Count(fight => fight.WasMadeToCome)
                }).ToList()
        };
        var json = JsonConvert.SerializeObject(data, new JsonSerializerSettings
        {
            ContractResolver = new Newtonsoft.Json.Serialization.CamelCasePropertyNamesContractResolver
                { NamingStrategy = new Newtonsoft.Json.Serialization.CamelCaseNamingStrategy { ProcessDictionaryKeys = false } }
        });
        return template.Contains(DataMark)
            ? template.Replace(DataMark, json.Replace("</", "<\\/"))
            : throw new ArgumentException($"The template has no {DataMark}.");
    }
}
