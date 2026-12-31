using Newtonsoft.Json;

namespace LowAgeBalance;

/// <summary>
/// How a player means to win: a file in <c>plans</c>, the only place that names units and structures. What each of them
/// takes, who makes it and where it can stand is read from the content (<see cref="Economy"/>).
/// </summary>
public sealed record Plan
{
    public required string Name { get; init; }

    /// <summary>The faction that plays it, by id.</summary>
    public required string Faction { get; init; }

    /// <summary>
    /// What it wants, the most important first: always the first thing missing is bought. "structure-hut 4": so many of
    /// it; "army 40": units of <see cref="Army"/> worth so many Scraps; an ability's or a research's id: once used or
    /// known. What can't be had yet (nobody makes it, no place for it) is passed over until it can.
    /// </summary>
    public required IReadOnlyList<string> Steps { get; init; }

    /// <summary>The units it fights with, by id; which one is trained depends on what the enemy was seen with.</summary>
    public required IReadOnlyList<string> Army { get; init; }

    /// <summary>Units that stay home and out of harm, by id.</summary>
    public IReadOnlyList<string> KeepsHome { get; init; } = [];

    /// <summary>What an attack goes for before anything else, once it is seen, by id.</summary>
    public IReadOnlyList<string> Hunts { get; init; } = [];

    /// <summary>It attacks with an army worth so many Scraps ...</summary>
    public int AttacksWith { get; init; }

    /// <summary>... which is worth so many times what it knows of the enemy's ...</summary>
    public double AttacksWhenAhead { get; init; } = 1;

    /// <summary>... or from this turn on in any case.</summary>
    public int AttacksFrom { get; init; } = int.MaxValue;

    /// <summary>The army marches as one; otherwise everyone goes for what is near and badly guarded.</summary>
    public bool Together { get; init; }

    /// <summary>How many of the army look for the next resources instead, so that something can be built there.</summary>
    public int Scouts { get; init; }

    /// <summary>How it fights when it isn't far stronger.</summary>
    public Manner Manner { get; init; } = Manner.Careful;

    public static Plan Read(string json) => JsonConvert.DeserializeObject<Plan>(json, new JsonSerializerSettings
        { MissingMemberHandling = MissingMemberHandling.Error })!;
}
