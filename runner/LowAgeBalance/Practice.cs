using Newtonsoft.Json.Linq;

namespace LowAgeBalance;

/// <summary>Something that has to stand or be researched before a unit can be made.</summary>
/// <param name="After">What it needs itself, by name.</param>
public sealed record Need(string Name, int Scraps, int Celestium, IReadOnlyList<string> After);

/// <summary>Something made beforehand for the unit: a weapon, whoever operates it, what it stands on.</summary>
/// <param name="ScrapsEach">What one costs where it is made, as <paramref name="CelestiumEach"/>.</param>
/// <param name="From">What makes it.</param>
public sealed record Ingredient(string Name, int Amount, int ScrapsEach, int CelestiumEach, string From);

/// <summary>What it takes to have a unit in a game, which no fight shows.</summary>
/// <param name="Celestium">What it is paid with over time where it is made, without its ingredients.</param>
/// <param name="From">Where it is made.</param>
/// <param name="Needs">Everything needed before the first one, in the order it can be had; none of what a game starts with.</param>
public sealed record Practice(string Unit, string Faction, int Scraps, int Celestium, int Movement, string From,
    IReadOnlyList<Ingredient> Ingredients, IReadOnlyList<Need> Needs)
{
    /// <summary>It moves a step at most, so whoever wants something of it has to come.</summary>
    public bool HoldsAPlace => Movement <= new ActionEconomy.Configuration().MinimumAllowedMovement;
}

/// <summary>
/// Finds out what every unit takes from the content alone, by following it: who has the ability that makes it, which
/// research that needs, what gives that research, which structure makes its ingredients. Nothing here knows any of them.
/// </summary>
public sealed class Practices
{
    private const string Scraps = "resource-scraps";
    private const string Celestium = "resource-celestium";

    private readonly JObject _content;
    private readonly Dictionary<string, JToken> _byId;
    private readonly List<JToken> _actors;
    private readonly HashSet<string> _atStart;

    public Practices(string dataJson)
    {
        _content = JObject.Parse(dataJson);
        _byId = new[] { "abilities", "effects", "behaviours", "researches" }.SelectMany(kind => _content[kind]!)
            .Concat(_content["entities"]!["units"]!).Concat(_content["entities"]!["structures"]!)
            .GroupBy(each => (string)each["id"]!).ToDictionary(each => each.Key, each => each.First());
        _actors = _content["entities"]!["units"]!.Concat(_content["entities"]!["structures"]!).ToList();
        _atStart = _content["factions"]!.SelectMany(faction => faction["startingSetups"]![0]!["entities"]!)
            .Select(id => (string)id!).ToHashSet();
    }

    /// <summary>
    /// What one of each unit costs in Scraps, with who operates it and what it is fought with, or what it counts for when
    /// nobody can buy it (<see cref="Matchups.Single"/>).
    /// </summary>
    public IReadOnlyDictionary<string, int> ScrapsOf(Matchups matchups) => All(matchups.With)
        .Select(unit => (unit.Unit, Scraps: unit.Scraps + unit.Ingredients.Sum(ingredient => ingredient.Amount * ingredient.ScrapsEach)))
        .Concat(matchups.Single.Select(unit => (Unit: unit.Key, Scraps: unit.Value))).ToDictionary(unit => unit.Unit, unit => unit.Scraps);

    /// <summary>The units that hold a place (<see cref="Practice.HoldsAPlace"/>).</summary>
    public IReadOnlySet<string> Holding() => All().Where(unit => unit.HoldsAPlace).Select(unit => unit.Unit).ToHashSet();

    /// <summary>The units somebody makes for a price.</summary>
    /// <param name="with">What a unit can't do without, by whole ids (<see cref="Matchups.With"/>), made for it, too.</param>
    public IReadOnlyList<Practice> All(IReadOnlyDictionary<string, IReadOnlyList<string>>? with = null) => _content["entities"]!["units"]!
        .Select(unit => Of(unit, with?.GetValueOrDefault(((string)unit["id"]!)["unit-".Length..]) ?? [])).OfType<Practice>().ToList();

    private Practice? Of(JToken unit, IReadOnlyList<string> with)
    {
        var id = (string)unit["id"]!;
        if (MakersOf(id).FirstOrDefault() is not { } maker || maker.Cost.Count == 0)
            return null;

        var needs = new List<Need>();
        AddActor(maker.Actor, needs);
        foreach (var research in maker.Research)
            AddResearch(research, needs);

        var ingredients = new List<Ingredient>();
        foreach (var (resource, amount) in maker.Cost.Where(payment => payment.Key is not (Scraps or Celestium)))
        {
            if (ProducerOf(resource) is not { } producer)
                continue; // nothing is made of it beforehand (e.g. population)

            AddActor(producer.Actor, needs);
            ingredients.Add(new Ingredient(NameOf("resource", resource), amount, 0, producer.Celestium, NameOf(producer.Actor)));
        }

        foreach (var (operatedBy, amount) in OperatorsOf(unit))
        {
            AddActor(operatedBy.Actor, needs);
            ingredients.Add(new Ingredient(operatedBy.Name, amount, operatedBy.Cost.GetValueOrDefault(Scraps),
                operatedBy.Cost.GetValueOrDefault(Celestium), NameOf(operatedBy.Actor)));
        }

        foreach (var made in with.Select(company => MakersOf(company).First()))
        {
            AddActor(made.Actor, needs);
            ingredients.Add(new Ingredient(made.Name, 1, made.Cost.GetValueOrDefault(Scraps), made.Cost.GetValueOrDefault(Celestium),
                NameOf(made.Actor)));
        }

        var movement = unit["statistics"]!.Where(stat => (string?)stat["combatType"] == "StatType.Movement")
            .Select(stat => (int)stat["maxAmount"]!).FirstOrDefault();
        return new Practice(id["unit-".Length..], ((string)unit["originalFaction"]!)["faction-".Length..],
            maker.Cost.GetValueOrDefault(Scraps), maker.Cost.GetValueOrDefault(Celestium), movement, NameOf(maker.Actor),
            ingredients, needs);
    }

    private string NameOf(string id) => (string?)_byId.GetValueOrDefault(id)?["displayName"] ?? id;

    private static string NameOf(string kind, string id) => string.Join(" ", id[(kind.Length + 1)..].Split('-')
        .Select(word => char.ToUpperInvariant(word[0]) + word[1..]));

    /// <summary>A way to make or get something: who does it, for what, and what it is called in the list of needs.</summary>
    private sealed record Way(string Actor, string Name, Dictionary<string, int> Cost, List<string> Research);

    /// <summary>An actor that has to stand, and all it needs; nothing for one the game starts with.</summary>
    private string? AddActor(string actor, List<Need> needs) => _atStart.Contains(actor)
        ? null
        : Add(MakersOf(actor).Concat(CreatorsOf(actor)).FirstOrDefault(), needs);

    private string? AddResearch(string research, List<Need> needs) => Add(MakersOf(research).Concat(WaysOf(ability
        => Reaches(ability, effect => effect["researchToAdd"]?.Any(id => (string)id! == research) is true))).FirstOrDefault(), needs);

    /// <summary>One use of an ability may give several of them (an upgrade, its structure and its research): it is one need.
    /// </summary>
    /// <returns>Its name, if it is one.</returns>
    private string? Add(Way? way, List<Need> needs)
    {
        if (way is null || needs.Any(need => need.Name == way.Name))
            return way?.Name;

        var after = way.Research.Select(research => AddResearch(research, needs)).Append(AddActor(way.Actor, needs))
            .OfType<string>().Distinct().ToList();
        needs.Add(new Need(way.Name, way.Cost.GetValueOrDefault(Scraps), way.Cost.GetValueOrDefault(Celestium), after));
        return way.Name;
    }

    private IEnumerable<JToken> Abilities(Func<JToken, bool> which) => _content["abilities"]!.Where(which);

    private IEnumerable<Way> WaysOf(Func<JToken, bool> which) => Abilities(ability => CostOf(ability).Count > 0 && which(ability))
        .SelectMany(ability => OwnersOf(ability)
            .Select(owner => new Way(owner, NameOf((string)ability["id"]!), CostOf(ability), ResearchOf(ability))));

    private static JToken? Selected(JToken ability, string id) => ability["selection"]?.FirstOrDefault(item => (string?)item["name"] == id);

    /// <summary>Where it is one of the things to choose from, first who the game starts with.</summary>
    private IEnumerable<Way> MakersOf(string id) => Abilities(ability => Selected(ability, id) is not null)
        .SelectMany(ability => OwnersOf(ability)
            .Select(owner => new Way(owner, NameOf(id), CostOf(Selected(ability, id)!), ResearchOf(Selected(ability, id)!))))
        .OrderByDescending(way => _atStart.Contains(way.Actor));

    private IEnumerable<Way> CreatorsOf(string id)
        => WaysOf(ability => Reaches(ability, effect => (string?)effect["entityToCreate"] == id));

    private IEnumerable<string> OwnersOf(JToken ability) => _actors
        .Where(actor => actor["abilities"]!.Any(id => (string)id! == (string)ability["id"]!)).Select(actor => (string)actor["id"]!);

    private static Dictionary<string, int> CostOf(JToken from) => (from["cost"] ?? new JArray())
        .ToDictionary(payment => (string)payment["resource"]!, payment => (int)payment["amount"]!);

    private static List<string> ResearchOf(JToken from) => (from["researchNeeded"] ?? new JArray()).Select(id => (string)id!).ToList();

    /// <summary>
    /// Whoever has to leave the game for the unit to work, and how many: a counter of the unit that others fill with an
    /// ability destroying themselves (a counter its own ability fills is another's).
    /// </summary>
    private IEnumerable<(Way By, int Amount)> OperatorsOf(JToken unit)
    {
        var counters = new Dictionary<string, int>();
        foreach (var ability in unit["abilities"]!.Select(id => _byId[(string)id!]))
            Reaches(ability, each =>
            {
                if ((string?)each["$type"] == nameof(Data.Counter))
                    counters[(string)each["id"]!] = (int)each["maxAmount"]!;
                return false;
            });

        foreach (var (counter, amount) in counters)
        foreach (var by in Abilities(ability => Reaches(ability, effect => effect["countersToModify"]?.Any(id => (string)id! == counter) is true)
                                                && Reaches(ability, effect => (string?)effect["$type"] == nameof(Data.Destroy)
                                                                              && (string?)effect["target"] == "Location.Origin"))
                     .SelectMany(OwnersOf).Where(filler => filler != (string)unit["id"]!).SelectMany(MakersOf).Take(1))
            yield return (by, amount);
    }

    /// <summary>Who makes the resource for Celestium, by an income of theirs, and what one costs there.</summary>
    private (string Actor, int Celestium)? ProducerOf(string resource)
    {
        foreach (var actor in _actors)
        foreach (var ability in actor["abilities"]!.Select(id => _byId[(string)id!]))
        {
            JToken? income = null;
            Reaches(ability, each =>
            {
                if (each["resources"]?.Any(gain => (string?)gain["resource"] == resource && (double)gain["amount"]! > 0) is true
                    && CostOf(each).ContainsKey(Celestium))
                    income = each;
                return income is not null;
            });
            if (income is null)
                continue;

            var gained = (double)income["resources"]!.First(gain => (string?)gain["resource"] == resource)["amount"]!;
            return ((string)actor["id"]!, (int)Math.Ceiling(CostOf(income)[Celestium] / gained));
        }

        return null;
    }

    /// <summary>Whether something the ability leads to (effects and behaviours, by the ids they name) is like that.</summary>
    private bool Reaches(JToken ability, Func<JToken, bool> isLike)
    {
        var (seen, next) = (new HashSet<string>(), new Queue<JToken>([ability]));
        while (next.TryDequeue(out var current))
        {
            if (isLike(current))
                return true;
            foreach (var id in current.DescendantsAndSelfOf().Where(id => id.StartsWith("effect-") || id.StartsWith("behaviour-")))
                if (seen.Add(id) && _byId.TryGetValue(id, out var named))
                    next.Enqueue(named);
        }

        return false;
    }
}

file static class Tokens
{
    /// <summary>Every text within the token.</summary>
    public static IEnumerable<string> DescendantsAndSelfOf(this JToken token) => token is JContainer container
        ? container.Descendants().OfType<JValue>().Where(value => value.Type is JTokenType.String).Select(value => (string)value!)
        : [];
}
