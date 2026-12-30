# Balance

How the game is balanced: what balanced means here, how it is measured, how a change is decided and how playtests are
run and read. What was measured and changed, and why: [balance-log.md](balance-log.md). The tools still to be built:
[balance-plan.md](balance-plan.md).

Everything marked *proposed* waits for the user's word.

## The loop

1. **Suspect.** Something looks off (a measurement, a playtest, a feeling). Write it into the log's watch list as a
   claim that can turn out wrong: "no army wants a Quickdraw", not "Quickdraws feel weak".
2. **Measure** it at the cheapest level that can answer it ("Evidence").
3. **Change one thing**, and write down which number should move, and how far, before looking.
4. **Measure again** the same way, then the whole standard suite, for what the change did elsewhere.
5. **Log it**: what, why, expected, result, kept or reverted. When the expectation fails, the change is explained or
   reverted, also when the outcome looks good: otherwise nobody knows why it works.

## Evidence

| Level | Answers | Takes | Can't see |
|---|---|---|---|
| 1. Sheet: maths on `data.json` | Is a number out of line with its peers? | seconds | movement, abilities, large fights |
| 2. Arena: fights in the real engine | Who wins at equal cost, and why? | about a minute | economy, time, the map |
| 3. Economy: a search over build orders | What can a side have by turn T? Are there real choices? | under a minute | the enemy |
| 4. Bot games: whole games | Does it hold over a game? What breaks? | minutes to a night | what people do and feel |
| 5. Playtests | Is it fair, understood, fun? | weeks | small differences |

- A claim is as strong as the highest level that confirms it; the lower ones choose what is worth testing higher.
- A result without its noise isn't a result: play every fight with several seeds and both sides swapped, compare
  variants on the same seeds, and give the range.
- How far off a win rate can be (95%): 20 games ±22 points, 50 ±14, 100 ±10, 400 ±5, 1000 ±3.

## Measures

### Unit strength on paper (level 1)

```
hit(a, b)       = max(damage + bonus against b - b's armour, 1) x attacks per action
actions to kill = ceil(b's Health and Shields / hit(a, b))
threat          = melee: Movement + reach;  ranged: steps it may take before shooting + min(range, sight)
time to front   = the path's cost / Movement, for the unit's size
matchup(a, b)   = ln( hit(a, b) x vitals(a) x n(a)^2  /  (hit(b, a) x vitals(b) x n(b)^2) ),  n = budget / cost
```

Threat is how far a unit can hurt someone from where its action starts: the steps come from the action economy's rules,
the sight is its own unless a friend sees for it. The matchup strength (Lanchester's square law) is above 0 when a
should win at equal cost.

Use it for the first price of new content and to spot outliers, no more: it has no idea of abilities, speed or room to
strike. Corrections for speed, initiative and size made it worse on units it hadn't seen, so there are none.

### Arena (level 2)

- **Value** of a matchup, −1 to +1: the share of its vitals a side has left, minus the enemy's. Both sides choose
  between two tactics (melee charges or waits, shooters charge or kite) and the value is that of the best play on both
  sides, so a unit isn't judged by one way of playing it.
- **Equal cost** is equal Scraps, which both factions pay in. Production time isn't in it: that is level 3's.
- **Ability value**: the arena's value minus the paper's. A large one means the unit lives by its ability: price it by
  the arena, never by its stats.
- **A counter is three numbers**: its *power* (value at equal cost), its *access* (strikes per action: how often it gets
  to attack at all) and its *scale* (value in large armies minus value in small ones). A counter can fail by any of
  them.
- **Army mix**: every army of equal cost against every other, solved for the mix nobody can beat. A unit in no such mix
  at any budget is too weak, one in all of them too strong. Shares jump when two armies are nearly equal, so resample
  the fights and give the range.

### Economy (level 3)

- **Celestium is a rate**, and every production line gets all of it: `turns = ceil(cost / rate)`. So it is worth more
  with more lines, and rounding makes steps that buy nothing: check costs at the rates players really have.
- **Power curve**: the best army each side can have by turn T, fought in the arena for each T. An attack also has to
  arrive, so compare the attacker's army of turn T with the defender's of T plus the time to the front.
- **Real choices**: how many openings that differ in kind (economy, army, tech) come within 10% of the best one.
- **Payback**: cost / income gained per turn, plus the build time. Below a few turns, expanding isn't a decision.

### The rest of a game

- **Lose condition**: its vitals / the damage per turn of an army that just won its fight. High: won fights don't end
  games; low: games end without a fight.
- **Map**: symmetry; turns between the starts for a slow, a normal and a fast unit; resource spots by turns from each
  start; spots neither side is nearer to; the arena's results on the map's own ground against those in the open.
- **Skill**: how often a better bot beats a weaker one with the same faction. Low means the faction plays itself.
- **Seat**: the same army in both seats wins half its games.

## Targets (proposed)

| Goal (design doc) | Number | Target |
|---|---|---|
| Even in win probability | win rate per faction, equal skill, each map | 45 to 55% |
| Different in rhythm | power curve | each faction leads for some turns, neither throughout |
| No dominant skill or army | army mix | every fighter in some mix; ranged 25 to 60% of it; no army over 60% |
| Build optimisation is a skill | openings within 10% of the best | at least 3 that differ in kind |
| Momentum swings | games won by who was behind halfway | 20 to 35% |
| Mastery | better bot against weaker, same faction | 70% or more |
| No seat advantage | mirror games | 50% within the noise |
| 2 to 8 hours on large maps | turns, and real time per turn | to be set for the playtest map |

## Faction identities (draft)

The first two rows are given (design doc, data); the *italic* ones are read from the data and are the user's to correct.
Balance changes strengthen a row, they never blur two columns.

| | Revelators | UEE |
|---|---|---|
| Fantasy | adaptability, skirmishing, counterattacks, aggression | precision, engine-building, supply lines, technology |
| Loses with | the Leader: 50 Health, walks with the army | the core: 100 Health, stays at home |
| Makes units by | *banking weapons and promoting at once: answers what it sees* | *long production on every line: decides turns ahead* |
| Strong | *early, on the move, against the isolated* | *late, near its Power, in formation* |
| Weak | *once the UEE's lines run; when the Leader can't be risked* | *before its first trained units; away from its Power* |
| Wins by | *denying expansion and trading well, turn after turn* | *holding, out-producing, then a slow push* |
| May be bad at | *sieges, holding ground* | *reacting, being in two places* |
| Ranged units | *few: to soften and to punish shooters* | *many: the damage behind a slow front line* |

## When a rule changes

Rules such as "no shooting after a move" may still change, so no measure knows them: the arena plays the engine, and the
paper maths reads the action economy. A rule idea is a named variant of the rules, played by the same suite next to
today's; nothing else has to be adjusted. After any rule or content change, check the measures before believing them:

- **More options can't hurt.** A side given an extra option must not do worse. If it does, the bot misplays the new
  rule: fix the bot first.
- **Repeats agree**: two runs with other seeds correlate at 0.95 or more.
- **Mirrors are even**: 50% within the noise.
- **Paper against arena**: the share of winners the matchup strength picks. Under 65%, stop using it.

## Changing numbers

| What is off | Look first at |
|---|---|
| One matchup | bonus damage, an attribute |
| One unit against everyone | its cost, then its vitals |
| A whole kind (ranged, melee, machines) | a rule: action economy, sight, high ground |
| Right in fights, wrong in games | time: Celestium cost, Movement, what it needs first |
| Right in small fights, wrong in large ones | what grows with numbers: areas, auras, formations, room to strike |
| A faction, only at some turns | income, first purchases, the starting setup |
| Nothing in the numbers, but players are unhappy | what they see, how long they wait, what they can decide |

Stats are small whole numbers and armour is subtracted, so one point is a lot: 3 damage to 4 against 1 armour is +50%.
Prefer what has finer steps (cost, vitals, Movement) to damage and armour, and check who gets killed in one action
fewer.

## Playtests

| Stage | Who | Finds out | Games | Starts when |
|---|---|---|---|---|
| A. Can it be played? | 2 to 4 people, watched | where they get stuck or misread the game | 3 to 5 | a night of bot games without crashes or desyncs; the real start; every game kept |
| B. Do choices matter? | 6 to 10 strategy players, the same ones repeatedly | what they decide, and why | 15 to 30 | nothing on the watch list decides games by itself |
| C. Does it hold? | anyone | win rates, maps, matchups | 100 and more | games arrive by themselves, with a dashboard |

**A session (A and B):** the same two people play twice and swap factions; say nothing about balance beforehand; watch
without helping and note the turn of every "huh?"; the questions right after each game, before any discussion; replay
the game the same day and fill in the last column.

| Ask right after the game | About | Check in the replay |
|---|---|---|
| When did you know who would win? | momentum | the turn the lead last changed hands |
| Which decision decided it? | agency | the largest swing, and the orders just before it |
| When did you have two good options? | real choices | what the economy search says of both |
| Which unit did you never want? Why? | dead content | what was never built |
| What could you not answer? | counters | what killed them most, and whether they could afford its counter |
| What surprised you? | clarity | losses to enemies out of sight, refused commands |
| When were you waiting, or overwhelmed? | pacing | turns without a decision, unspent Scraps, time per turn |
| Did your side feel like its fantasy (the table above)? (1 to 5, why) | identity | how often its signature actions were used |
| What would you do differently? | mastery | "nothing" from a loser means no agency |
| Was it fair? Would you play again? (1 to 5, why) | overall | the result, and who had which faction |

**Reading it:**

| | The replay shows it too | The replay doesn't |
|---|---|---|
| Players feel it | fix it first | fix what they see and know, not the numbers |
| Nobody mentions it | watch it; fix it if it decides games | leave it |

**Decisions:** under 100 games, never change a number for a win rate. Change it when several people describe the same
cause and the replays show it. A win rate decides only when its whole range is off the target.

## What to keep of every game

- **The game, not its statistics.** A save is every event with the content's hash and the game's version, and the relay
  server sees all of them. Kept, it answers questions nobody has thought of yet: replay it headlessly and count anew.
- A replay is only true to the version it was played with, so its statistics are computed when it ends, by that version,
  and `data.json` is kept for every hash.
- With it: map, options, starting setup, who was human, how it ended, real time. Random player ids, no names; players
  are told that games are recorded.

## Bots

- Random bots test that the game doesn't break. Their win rate says nothing about balance until bots that play in other
  ways agree with it.
- A balance claim needs two different bots to agree.
- The measures make better bots: the arena's values choose targets and units, the economy search chooses openings. Each
  better bot then measures skill, and makes the next measurement more believable.
