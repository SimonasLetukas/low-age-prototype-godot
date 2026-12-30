# Plan: the tools for balancing

Status: **proposed 2026-12-30**, waiting for the user's decisions ("Open questions").

## Goal

Everything [balance.md](balance.md) needs to work: strength measured in the real engine, rules that can be tried side by
side, every playtest kept and readable, and a dashboard over them. Balance changes aren't steps here: they go through
the loop and into [balance-log.md](balance-log.md), between the steps. The method and the log stay when this plan is
deleted.

A prototype (not in the repository) played about 7,000 fights and 200 games to find out what works; its results are the
log's first baseline.

## Where things stand

| Have | Missing |
|---|---|
| Content is data | The action economy's rules are defaults in C# (`ActionEconomy.Configuration`); the starting entities are one of each unit, for testing |
| A headless runner playing the real rules | Nothing compares strength; the random bot is the only player, and never gets to 16 of the 43 things its builders offer |
| Bot games with checks | About 40 seconds of one core per game, 2 to 9 without the checks; 72% of a fight goes into applying moves (9 ms each) |
| Metrics: a row per turn, of the local player, on their disk | Who won and why, anything per unit, the other player |
| A save is a whole game | It stays on the players' computers; the server gets every event and drops them when the game ends |

## Steps (one PR each)

### Before the first playtest

1. **The real start.** A faction has named starting setups instead of one list: the standard one, played by default, and
   today's for testing, chosen by a session option like research. Bot games play both. Depends on the fix of units in
   training using abilities, which the original start brought up.
2. **The arena.** `runner/LowAgeBalance`, a console tool and library: the sheet, matchups at equal cost, counters by
   army size, army mixes, mirrors, with ranges and the health checks of balance.md, as a report and CSV. The tactical
   bot becomes a second decision maker in `ai/`. What it plays (budgets, armies, groups of units) is a file, not code;
   the standard suite takes about a minute.
3. **Rule variants.** The action economy's configuration comes with the session: named variants in the content, played
   by the arena side by side and by people through a session option. First ones: move then shoot, abilities after
   moving, both. Then settle W1 (ranged units) through the loop: it changes how every later game is played.
4. **Every game kept.** The server writes each game as a save when it ends or breaks off, with the map, options, setup,
   result and real times, and `data.json` once per hash. Games on a local server land in a folder to send. Players are
   told.
5. **Game reports.** One report per save, by replaying it: who won and why, the lead by turn, the largest swings with
   the orders before them, per unit built, lost, damage and strikes per action, unspent Scraps, turns without a
   decision, losses to unseen enemies. The same rows for people and bots; `Metrics` grows into it instead of a second
   system.

**Playtest A** starts here. The questionnaire is a form with the game's id; the report fills its last column.

### While people play

6. **The economy search.** The model reads the types (incomes, costs, helpers, storage, population), no content ids; a
   test replays its best orders in the engine and compares every turn. Reports the power curve, fought in the arena, and
   the openings.
7. **Faster fights.** The cost of applying a move, first of all in the pathfinding's occupation; bot games without
   checks as a mode. Goal: three times as many fights a minute.
8. **The dashboard.** One static page made from the report rows: win rates with their ranges by faction, map, version,
   setup, people or bots; game length; seats; what is never built; the watch list's numbers over versions.
9. **Maps.** The map measures as a check on every map, and the arena on a map's own ground. With it, a map with
   resources worth meeting for (W10).

**Playtest B**, then:

10. **A bot worth measuring.** Openings from the economy search, targets and units by the arena's values. Gives the
    skill measure and difficulty levels, and becomes the second opinion every claim needs.
11. **Review** of the whole change for hard-coded solutions.
12. **Clean-up**: what lasts into balance.md and testing.md, this plan deleted.

### What still works when only the data changes (rule 6)

- Any number of setups, units, factions and rule variants: tools list what the content has and take armies from the
  suite file; groups such as "ranged" come from the units' attributes.
- The prototype had three shortcuts the tool mustn't have: a Surfer counted with its second life (count vitals against
  the most a side ever fielded, so whatever appears counts by itself), machines freed of their operators (put the
  operators in the army), a fixed worth for the Shaman's goo (play the fight on instead of guessing).

### Considered and not chosen

- **Sending statistics instead of games:** they answer only what was thought of beforehand, and every new number would
  start from zero. A whole game is 0.1 to 2 MB.
- **A formula as the measure of strength:** it can't see abilities, needs refitting with every rule change, and picked
  69% of the winners of equal-cost fights. It stays for first prices.
- **Judging balance by today's bot win rates:** one habit changes them, and with the original start the games don't end.
- **A search in the engine instead of an economy model:** no second set of rules to keep in step, but over a hundred
  thousand times slower. The engine check covers the risk.

## Open questions

1. **The real start:** the one from before the testing setups? Citadel, Leader, 3 Slaves, 17 Scraps and 4 Melee Weapons
   against Battery Core, Marksman, Horrior and 17 Scraps.
2. **Identities:** the italic rows of balance.md's table, above all when each faction is strong and how much each relies
   on ranged units. Is the Leader meant to fight (W4)?
3. **Targets:** the proposed table in balance.md.
4. **The playtest:** which map, and how long should a game take?
5. **Kept games:** on the server's disk (recommended: simple, enough for hundreds of games) or in a storage bucket?
