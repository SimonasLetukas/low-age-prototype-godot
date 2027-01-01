# Plan: the tools for balancing

Status: **steps 1 to 3, 5, 6, 9 and 10 done**, 7 waits for the user's saves; **next: step 11**, the counter target. 4 and 8 go
on through it (the user, 2027-01-01).

## Goal

Everything [balance.md](balance.md) needs to work: strength measured in the real engine, rules that can be tried side by
side, every playtest kept and readable, and a dashboard over them. Balance changes aren't steps here: they go through
the loop and into [the log](../balance/README.md), between the steps. Everything but this plan stays when it is done.

A prototype (not in the repository) played about 8,000 fights and 200 games to find out what works; its results are in
the [watch list](balance-watch-list.md).

## Where things stand

| Have | Missing |
|---|---|
| Content is data | The action economy's rules are defaults in C# (`ActionEconomy.Configuration`) |
| A headless runner playing the real rules | Nothing compares strength; the random bot is the only player |
| Bot games that find bugs | They have no plan: no expansion, no production, workers walking into the enemy. They can't say anything about balance |
| A runner that plays unattended, and copies a running game to try something out | |
| Metrics of every game, both players, on their disk | Collected in one place |
| A save is a whole game | It stays on the players' computers; the server gets every event and drops them when the game ends |

## Decisions (the user, 2026-12-30 and later)

- **Two simulations**: one hunts bugs (everything of a faction from the start, all researched, random bots), one
  measures balance (the real start, research played, bots with plans, an arena and a real map). balance.md, "Two
  simulations".
- **The real start** is the original one: Citadel, Leader and 3 Slaves against Battery Core, Marksman and Horrior.
  Better ones may be explored.
- **The goal for the rhythm** is a lead that changes hands as often as possible, not an early and a late side.
- **The UEE's lever**: less strength in the unit, more in what connects units.
- **No number in the content is calculated yet**, neither costs nor stats nor abilities. Arriving at numbers that can be
  trusted, and calculated with, is part of this work (step 8).
- **Identities** (`docs/balance/identities.md`): head-on the UEE has the edge, but good play can turn it; Revelators can
  fight side by side, with a higher chance of mistakes; a lone Horrior has no chance against a unit that can run circles
  around it; the UEE wins by taking the hubs, hunting the Leader and standing around the Citadel, and the starved player
  resigns.
- **The log** and the identities are for people, outside this folder: `docs/balance/`.
- **The Revelators' dilemma** is to spend the weapons now or keep the answer open.
- **The third faction** comes after these two are balanced against each other; what is reserved for it: [the third
  faction](../balance/new-faction-brief.md).
- **Twister** is the playtest map; what a change of the map can balance is tried there first. A game takes 2 to 8 hours.
- **Kept games** go into a storage bucket.
- **No balance conclusions from bot games** until the bots learned from the user's recorded games, which the user is
  playing; until then bots play on TwisterSmall only, and the plan goes on with what needs neither (2026-12-31).
- **The counter target** ([counter-target.md](../balance/counter-target.md), 2027-01-01) says who should beat whom. It is a
  target and the reference for every balance decision; its assumptions are in the file. The arena and the bots can't play
  these fights properly, so what they measured about match-ups may be, and most likely is, wrong: a difference to the
  target is no reason to change the target. Attributes and bonus damage may differ from `data.json`, which follows in
  time; first the target itself must have no gaps.
- **One thing at a time** (2027-01-01): keeping games on the server waits until the counters are settled.

## Steps (one PR each)

### Before the first playtest

1. **Two starts.** *Done.* A faction has starting setups (`Faction.StartingSetups`: entities and resources), chosen as a
   session option. "Standard", the original start, is played by default; "Everything" has every unit and structure but
   the Barricade and the Ballista, and is what the random bots play, on a new 30×30 map (testing.md, "Bot games"). Its
   first games found a desync: areas hurt an entity on its player's peer before the server had confirmed it (fixed: it
   is off the map while an event applies).
2. **Copies of a running game, and faster ones.** *Done.* What the arena (step 3) stands on. Its player judges an
   ability by trying it: it copies the game, uses the ability, plays on for a few turns and compares that with its other
   options. A unit has about 25 options per action and a small fight about 45 actions, and measuring units takes
   thousands of fights. At a second for each try, as it was, one fight took nearly 20 minutes. Now, for a fight of
   twelve units and tries of two turns: 16 to 18 tries a second on one core, 106 on twelve, so about 11 seconds a fight.
   Fights with fewer units left are faster (up to 50 on one core), the whole game with everything on the map slower (6).
   - A running session is copied in 2 ms (5 ms with everything on the map) instead of replayed (architecture.md, "Copies
     of a running game").
   - Applying a move takes 1 ms instead of 9.6, starting a game 22 ms instead of 206: the pathfinding's storage is new,
     with the same ways found as before, and what a unit sees from a spot is remembered until the high ground changes.
   - A copy knows the dice to come: whoever tries things out gives it other ones first (`SharedRandom.Set`).
3. **The arena, with a player that tries things out.** *Done* (how to use it: balance.md, "Arena"; first results: watch
   list, B6). Left for later rounds: the Pyre, Mortar and Vessel puzzles it doesn't solve yet, the best mixes and the
   meta unit, which need many more fights of larger armies. `runner/LowAgeBalance`, a console tool and library. Its player
   understands abilities by trying them in copies (balance.md, "When is an ability good?"), checked by puzzles from the
   user's own tricks, one line each. With it: what each unit is worth and what it counters without assuming prices, army
   sizes and mixes, together or apart, the meta unit, mirrors, with ranges and the health checks, and for each ability
   how often it was the best thing to do and what it gained. What it plays is a file, not code.
4. **The intent into the data, for every unit and structure.** *Goes on in steps 11 and 12:* the three changes below are made; the table
   ([intent.md](../balance/intent.md)) has the user's answers on the first units, and lacks Parasite,
   Hawk, Vessel, Engineer, the machines and the structures. One table, unit by unit: what it is for and its traps
   ([tricks.md](../balance/tricks.md)), its traits, whom it should beat and who should beat it, how costly and how slow
   to build it should be, how strong alone and in company; next to it what the data says. The user decides each
   difference. The table needs no tools, so it can be filled in at any time before; the data changes land here, so that
   the arena shows them before and after, each with a log entry. Decided and done (the user, 2026-12-30;
   [log](../balance/log/2026-12-30-roaches-besiege-omen-and-mortar-dearer.md)):
   - *UEE structures are Mechanical and Armoured*, so that Roaches can besiege. Before, none was Mechanical, and the
     Collector and the Power Pole were Light. Bites to destroy a Power Pole: 11 to 7, a Military Base: 19 to 11, a Wall:
     55 to 19. It also saves a lone Camou an action on a Power Pole or a Collector, and in UEE mirror games Vessels and
     Engineers hit structures harder.
   - *The Omen costs much more* (35 Scraps and 110 Celestium, before 30 and 90), so that building it for fights
     one against one doesn't pay.
   - *The Mortar is slow to build* (100 Celestium, before 60, as a Marksman).
5. **What may follow a move.** *Done.* Seven abilities may follow any move, decided one by one (below). Shooting stays as it
   was, after a step at most (the user, 2026-12-31).
6. **A tool for the log.** *Done* (the user, 2026-12-31): a page to write an entry in, without asking Claude: a title and
   why; what changed in the content it finds itself ([the log](../balance/README.md)).
7. **Bots with a plan.** *Under way.* Done: growing, attacking and turtling for both factions as files
   (`runner/LowAgeBalance/plans`), whole games from the real start with research played, on Twister and TwisterSmall, plan
   against plan as a table (balance.md, "Whole games"); the opening learned from the designer's own game (watch list, B12).
   Changed content is tried in the same games, each variant next to today's (`games <map> --with <file>`; watch list, B13).
   Left: Revelators who raid from several sides and take the map, a UEE that expands as a person does (Power Poles,
   research, later units), abilities by quick scores fitted to the arena's tries. More recorded games help most: of raids,
   and of a game past turn 20. Until then the table says who grows faster, not who should win.
8. **Numbers to trust.** balance.md, "Numbers to trust", unit by unit: first in fights once the arena stands, then with
   time and everything else once whole games are played by bots with a plan. The new costs go through the log. After it,
   leads are drawn in Scraps.
9. **Metrics and the dashboard.** *Done* (the user, 2026-12-31: grow the game's metrics and build a dashboard on them,
   nothing beside them). The metrics record both players on every client, and what happened; the dashboard over them has
   the swing chart, fights, purchases and units of each game, and all games together, people's and bots'. A plan can be
   read out of a game. Left: turns without a decision.
10. **Resigning.** *Done.* In the menu that Escape opens and closes in a game (`GameMenu`), which asks once more, at any
   time of the game (`LocalPlayer.Resign`, `PlayerResignedEvent`): a loss like any other, told apart in the
   notifications, the metrics and the dashboard, which shows the lead it ended with. The bug-hunting bots resign now and
   then; an AI opponent doesn't.
   The menu also has the settings that take effect at once, and no others: no gameplay options, nothing that needs the
   game to load again (the user, 2027-01-01).
11. **The counter target, without gaps** (the user, 2027-01-01). The target ([counter-target.md](../balance/counter-target.md))
   is read as a theory, before any number: is there a situation without an answer? Each finding goes to the user, who
   changes the target or says why it is fine. What to look for:
   - *Contradictions:* the rows agree wherever both name each other. Undefined are the 9 pairs of two units that are both
     countered by all: Slave with Surfer, Engineer and Ballista; Surfer, Engineer, Cannon and Ballista among themselves.
   - *One answer only:* Hawk (Quickdraw), Cannon (Leader), Gorger (Vessel), Camou (Horrior), Mummy (Mortar) and Parasite
     (Hawk) have one counter on the other side. What if that one is late, dear, dead, or can't get there?
   - *Mixed armies:* two or three units that cover each other's counters, so that the answer to each loses to its
     companion. For every pair and trio of a side: does the other side have a mix that beats it?
   - *Massed armies:* one unit in numbers, areas and range growing with numbers, and room to stand on the map; a counter
     that works one against one but not ten against ten, or the other way round ("counter" means either).
   - *Time:* which answers exist when the unit first appears (what it costs, what has to be built and researched before).
   - *Units that can't be counters by themselves:* machines that need operators or don't move, the only Leader, the
     Surfer that leaves a Horrior, and structures, which the target has no rows for (only the bonuses against them).
   - *Attributes:* whether attributes and bonuses can carry the target at all: who is hit by which bonus, where a counter
     has none (16 of the 52 named) and has to come from stats or abilities, and where a bonus also hits units it shouldn't.
12. **From today to the target.** Once the target is settled: single scenarios fleshed out (what the fight looks like, what
   each side does, what decides it), then what today's data gives next to it and the way there in small steps, attributes
   and bonuses in the data first, each with its log entry. The open questions wait for it: the intents of step 4 (Parasite,
   Hawk, Vessel, Engineer, the machines, the structures), the guesses in [tricks.md](../balance/tricks.md), and whether
   a mobile unit should beat the Big Bad Bull. What can't be measured until a bot plays it properly is settled by reasoning
   and playtests.
13. **Every game kept** (waits, see "Decisions"). When a game ends or breaks off, its save and its metrics go to the
    server and into the storage bucket, with `data.json` once per hash, and the dashboard reads them from there (the
    user). Any client has all of it, so one is enough to send it. A save is written when a planning phase starts, so it
    lacks how the game ended (only the metrics tell): it has to be written then too, without taking away the save from
    before the loss. Games on a local server land in a folder to send. Players are told.

**Playtest A** starts here. The questionnaire is a form with the game's id; the report fills its last column.

### While people play

14. **The dashboard over many games.** What step 9's lacks once there are many: seats, ranges by map and setup, the watch
    list's numbers over versions.
15. **Maps.** The map measures as a check on every map, and the arena on a map's own ground.
16. **The lead by playing on.** A saved game played on from any turn many times by bots, to check the cheap lead and to
    look closely at people's games.

**Playtest B**, then:

17. **Review** of the whole change for hard-coded solutions.
18. **Clean-up**: what lasts into balance.md and testing.md, this plan deleted.

## Experiments to try

Ideas for the loop, once the arena stands. Each one that needs a new kind of data is shown with its definitions before
and after first.

### Shields paid with Celestium (the user)

The Revelators turn all their Celestium into weapons; the UEE has nothing that runs on it all the time, so its third
structure buys nothing. A Power Pole would heal the Shields around it whenever enough Celestium is paid, what is left
over carried on, as weapon buildings do. It would need a periodic effect with a cost, as an income has one for
resources.

Shields healed per turn, by the number of Celestium structures (and the rate they give):

| | none (7) | 1 (12) | 2 (15) | 3 (16) | 4 (17) |
|---|---|---|---|---|---|
| Today, 1 every turn | 1 | 1 | 1 | 1 | 1 |
| 1 for every 10 Celestium, as often as paid | 0.70 | 1.20 | 1.50 | 1.60 | 1.70 |

So it starts lower than today and passes it with the first Extractor, and every further point counts; at a rate of 20 it
would heal 2 each turn. It has to happen as often as it is paid for: a weapon building gives one weapon a turn at most,
which makes no difference there while the highest rate (17) is below its price.

## What may follow a move

A melee attack may follow any move; a ranged attack or an ability only a single step; after an attack or an ability
nothing follows, not even a move. *Decided and done (the user, 2026-12-30):* an ability can say that it may follow any
move (`Data.Ability.AllowedAfterMoving`), and the Big Bad Bull's push does. The player sees the
movement icon on the ability's button, and an ability greys out once its unit moved too far for it. The rules themselves
are told where the available actions are: hovering an action's icon says when it can still be taken (`ActionHints`, from
the action economy).

**All of them (decided by the user, 2026-12-30):**

| Ability | After any move? | Why |
|---|---|---|
| Bull, Unleash the Rage | yes | it is for arriving |
| Hawk, Leadership | yes | it has to stand next to a friend; the ball holds together better |
| Engineer, Operate | yes | walking to a machine and then waiting a turn is only a wait |
| Camou, Infiltration | yes | walk to the wall and climb it: raiding is what it is for |
| Gorger, Fanatic Detonation | yes | its strike does the same after any move, so the old rule was only a trap |
| Omen, Rendition | yes | the user |
| Roach, Corrosive Spit | yes | the user; it now reaches 14 tiles, 14 damage to anything Mechanical |
| Vessel, Fortify | not yet | to be measured: the ball could keep moving, but the UEE's push gets stronger |
| Shaman, Wondrous Goo | no | it lasts longer and grows larger instead |
| Mortar, Reload | no | the moment in which it needs protection |
| Cannon, Ballista, Radar | – | they hardly move |

### Abilities after a move: a field of the ability

Some abilities are meant for arriving (a push), others are meant to cost the walk (a reload, a siege gun). So the
ability says it:

```csharp
// Before
new Target(
    id: AbilityId.BigBadBull.UnleashTheRage,
    turnPhase: TurnPhase.Action,
    description: "Select one of Big Bad Bull's four sides. ...",
    targetArea: new SideLines(length: 1, ignoreLength: 0),
    ...

// After
new Target(
    id: AbilityId.BigBadBull.UnleashTheRage,
    turnPhase: TurnPhase.Action,
    description: "Select one of Big Bad Bull's four sides. ... Can be used after moving.",
    allowedAfterMoving: true,
    targetArea: new SideLines(length: 1, ignoreLength: 0),
    ...
```

- **For any content:** an ability of the action phase with it may be used however far its owner moved in that action.
  Without it (the default) after a single step, as today. It is a field of every ability; a content check refuses it
  where it means nothing (planning abilities, passives) and on one standing in for an attack, which follows the attack's
  rule.
- **It can't:** allow only part of the movement, or let the unit move on afterwards.

### The same for shots: no (decided by the user, 2026-12-31)

A ranged attack stays possible after a single step only, and the Quickdraw keeps 5 Vision. Measured (watch list, B10):
shooting after any move changed nothing for either side, as a Quickdraw then still has to come within 5 tiles to see a
Horrior, which strikes from 5. Seeing 6 helped it; the user keeps it as it is.

### Alternatives

- **One switch for all abilities**: no new data, but a Mortar could walk away and reload in one action, which takes away
  the moment it needs protection.
- **The whole action economy as data on each unit**: covers everything at once, but with a dozen switches a unit, most
  of them never used, and nobody reading a unit could tell what it may do.
- **Moving on after a strike** (hit and run in one action): tried in the arena, no difference: a raider has spent its
  movement on arriving. What stops the answer (a push, a silence, a slow) may do more for hit and run.

### What still works when only the data changes (rule 6)

- Any number of setups, units, factions and rule variants: tools list what the content has and take armies from the
  suite file; groups such as "ranged" come from the units' attributes.
- The prototype had three shortcuts the tool mustn't have: a Surfer counted with its second life (count vitals against
  the most a side ever fielded, so whatever appears counts by itself), machines freed of their operators (put the
  operators in the army), a fixed worth for the Shaman's goo (tried out instead of guessed).

### Considered and not chosen

- **Sending statistics instead of games:** they answer only what was thought of beforehand, and every new number would
  start from zero. A whole game is 0.1 to 2 MB.
- **A heuristic written for each ability:** has to be invented for each one, is wrong as soon as a rule or a number
  changes, and fails silently, as with the Pyre's flames. Trying things out found that trick by itself.
- **A formula as the measure of strength:** it can't see abilities, needs refitting with every rule change, and picked
  69% of the winners of equal-cost fights. It stays for first prices.
- **Judging balance by today's bot win rates:** one habit changes them, and with the original start the games don't end.
- **An economy model instead of whole games:** it matched the engine turn by turn and searches openings over a hundred
  thousand times faster, but it can't see an enemy. It may still find openings for the bots.
