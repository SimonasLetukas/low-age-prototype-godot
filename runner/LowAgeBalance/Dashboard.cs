using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace LowAgeBalance;

/// <summary>
/// The dashboard: a page over the metrics of games (<see cref="GameRecord"/>), with all of them together and each on its
/// own. The page counts and draws; what a number means is decided there and in <see cref="GameRecord"/>.
/// </summary>
public static class Dashboard
{
    private static readonly JsonSerializerSettings Json = new()
    {
        // Names of things are keys here, too, and stay as they are
        ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy { ProcessDictionaryKeys = false } }
    };

    /// <param name="template">dashboard.html.</param>
    /// <param name="content">What things are called, and what a faction could have.</param>
    /// <param name="leftOut">How many games there are metrics of that don't tell enough.</param>
    public static string Of(string template, IEnumerable<GameRecord> games, Data.Blueprint content, int leftOut)
    {
        var names = NamesIn(content);
        string Name(string id) => names.GetValueOrDefault(id) ?? id;
        var sold = content.Abilities.OfType<Data.Build>().SelectMany(build => build.Selection).Select(item => item.Name.ToString()).ToHashSet();
        var data = new
        {
            Games = games.OrderByDescending(game => game.About(0).PlayedAtUtc).Select(game => One(game, Name)),
            LeftOut = leftOut,
            Sold = content.Factions.ToDictionary(faction => Name(faction.Id.ToString()), faction => content.Entities.Structures.Cast<Data.Actor>()
                .Concat(content.Entities.Units).Where(each => each.OriginalFaction.Equals(faction.Id) && sold.Contains(each.Id.ToString()))
                .Select(each => Name(each.Id.ToString())))
        };
        return template.Replace("null/*DATA*/", JsonConvert.SerializeObject(data, Json).Replace("</", "<\\/"));
    }

    private static object One(GameRecord game, Func<string, string> name) => new
    {
        game.Id,
        game.About(0).Map,
        Played = game.About(0).PlayedAtUtc.ToString("yyyy-MM-dd HH:mm"),
        Version = game.About(0).GameVersion,
        Data = game.About(0).DataHash,
        Players = new[] { 0, 1 }.Select(side => game.About(side))
            .Select(row => new { Name = row.PlayerName, Faction = name(row.FactionId), row.IsAi }),
        game.Winner,
        game.IsResigned,
        game.Swings,
        Turns = Enumerable.Range(1, game.LastTurn).Select(turn => new
        {
            Lead = Math.Round(game.LeadAt(turn), 3),
            Sides = new[] { 0, 1 }.Select(side => (row: game.At(side, turn), gained: game.GainedAt(side, turn))).Select(each => new
            {
                Army = each.row.ArmyScraps, Income = each.gained.ResourcesScrapsGained, Celestium = each.gained.ResourcesCelestiumGained, Spent = each.row.ResourcesScrapsSpent,
                Unspent = each.row.ResourcesScrapsUnspent, Structures = each.row.NumberOfStructures, Units = each.row.NumberOfUnits, Seen = each.row.TilesVisibleStartOfTurn,
                Damage = each.row.FinalMeleeDamageDone + each.row.FinalRangedDamageDone + each.row.FinalPureDamageDone, Kills = each.row.KilledAmount,
                Moved = Math.Round(each.row.MovedAmount)
            })
        }),
        Fights = game.Fights.Select(fight => new
        {
            fight.From, fight.To, Place = fight.Place is { } place ? new { Name = name(place.Id), place.Side } : null,
            Came = new[] { Counted(fight.First, name), Counted(fight.Second, name) }, Lost = new[] { fight.LostFirst, fight.LostSecond }
        }),
        Bought = game.Happenings.Where(each => each.Turn > 0
                && each.Kind is (MetricsHappeningKind.Placed or MetricsHappeningKind.Upgraded or MetricsHappeningKind.Researched))
            .GroupBy(each => each.Turn)
            .Select(each => new { Turn = each.Key, Sides = new[] { 0, 1 }.Select(side => Counted(each.Where(one => game.SideOf(one) == side).Select(one => one.Id), name)) }),
        Had = new[] { 0, 1 }.Select(side => game.Of(side, MetricsHappeningKind.Placed).Where(each => each.Turn > 0).GroupBy(each => name(each.Id))
            .ToDictionary(each => each.Key, each => each.Count())),
        Units = new[] { 0, 1 }.Select(side => UnitsOf(game, side, name)),
        Unseen = new[] { 0, 1 }.Select(side => game.Of(side, MetricsHappeningKind.Lost).Count(loss => loss is { IsAgainstEnemy: true, SawOther: false }))
    };

    private static IEnumerable<object> UnitsOf(GameRecord game, int side, Func<string, string> name)
    {
        var placed = game.Of(side, MetricsHappeningKind.Placed).ToLookup(each => each.Id);
        var hits = game.Of(side, MetricsHappeningKind.Hit).Where(each => each.IsAgainstEnemy).ToLookup(each => each.Id);
        return placed.Select(each => each.Key).Concat(hits.Select(each => each.Key)).Distinct().Where(id => GameRecord.IsStructure(id) is false)
            .Select(id =>
            {
                var actions = hits[id].Select(hit => (hit.InstanceId, hit.Turn)).Distinct().Count();
                var damage = hits[id].Sum(hit => hit.Amount);
                return new
                {
                    Name = name(id), Had = placed[id].Count(), Lost = game.Of(side, MetricsHappeningKind.Lost).Count(each => each.Id == id),
                    Killed = game.Of(1 - side, MetricsHappeningKind.Lost).Count(each => each.OtherId == id), Damage = damage, Actions = actions,
                    Each = actions == 0 ? 0 : Math.Round((double)damage / actions, 1)
                };
            }).OrderByDescending(each => each.Damage).ThenByDescending(each => each.Had);
    }

    private static string Counted(IEnumerable<string> ids, Func<string, string> name) => string.Join(", ", ids.GroupBy(id => id)
        .Select(each => each.Count() == 1 ? name(each.Key) : $"{each.Count()} {name(each.Key)}"));

    private static Dictionary<string, string> NamesIn(Data.Blueprint content)
        => content.Entities.Units.Select(each => (Id: each.Id.ToString(), each.DisplayName))
            .Concat(content.Entities.Structures.Select(each => (each.Id.ToString(), each.DisplayName)))
            .Concat(content.Entities.Doodads.Select(each => (each.Id.ToString(), each.DisplayName)))
            .Concat(content.Abilities.Select(each => (each.Id.ToString(), each.DisplayName)))
            .Concat(content.Researches.Select(each => (each.Id.ToString(), each.DisplayName)))
            .Concat(content.Factions.Select(each => (each.Id.ToString(), each.DisplayName)))
            .GroupBy(each => each.Item1).ToDictionary(each => each.Key, each => each.First().Item2);
}
