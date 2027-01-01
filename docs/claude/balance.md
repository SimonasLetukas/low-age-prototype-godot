# Balance

How the game is balanced: how strength is measured, how a change is decided and how playtests are run and read. What each
faction should be: [identities](../balance/identities.md). Who should beat whom, and how: the [counter
target](../balance/counter-target.md), the reference for every balance decision. What was changed, and why: [the
log](../balance/README.md) (all three for people, not only for Claude). What is suspected and measured so far:
[balance-watch-list.md](balance-watch-list.md). The tools still to be built: [balance-plan.md](balance-plan.md).

## The loop

1. **Suspect.** Something looks off (a measurement, a playtest, a feeling). Write it into the watch list as a claim that
   can turn out wrong: "no army wants a Quickdraw", not "Quickdraws feel weak".
2. **Measure** it at the cheapest level that can answer it ("Evidence"), and note whether the answer depends on today's
   prices.
3. **Change one thing**, and write down which number should move, and how far, before looking.
4. **Measure again** the same way, then the whole standard suite, for what the change did elsewhere.
5. **Log it** ([one file per change](../balance/README.md)): what changed, and why. When the expectation fails, the change
   is explained or reverted, also when the outcome looks good: otherwise nobody knows why it works.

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

## Two simulations (decided 2026-12-30)

| | Bug hunt | Balance |
|---|---|---|
| Question | What breaks? | Who is ahead, and why? |
| Start | every unit and structure of both factions | the real starting units |
| Research | everything unlocked | has to be researched |
| Players | random bots, trying everything | bots with a plan: growing, attacking, turtling |
| Map | a small one, large enough for the start | the arena for fights, Twister for whole games |

A win rate from the bug hunt is never used for balance. The starts are the factions' setups "Everything" and "Standard"
(`Factions.cs`); a start to try is one more setup there, for both factions.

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

Use it for a first look at new content, no more: it has no idea of abilities, speed or room to strike. Corrections for
speed, initiative and size made it worse on units it hadn't seen, so there are none.

### Arena (level 2)

`runner/LowAgeBalance` fights small battles in the real rules on open ground, both sides played by a bot that is told
nothing about units or abilities:

```powershell
dotnet run -c Release --project runner/LowAgeBalance -- run <file> [--times <n>] [--minutes <m>] [--only <text>]
dotnet run -c Release --project runner/LowAgeBalance -- puzzles [--only <text>]
dotnet run -c Release --project runner/LowAgeBalance -- watch <file> <part of a fight's title> [--seed <n>]
dotnet run -c Release --project runner/LowAgeBalance -- strikes
dotnet run -c Release --project runner/LowAgeBalance -- page <fights.json of a run of counters.json>
```

- **A question is a file** in `runner/LowAgeBalance/fights`: the fights (armies, how far apart they start, `together` or
  `apart` from three sides, or a fort: `secondFort`), how often, and *variants* of the content to fight them with. A
  variant changes `data.json` by JSON path (`set`, `add`, `without`), so a new number or a removed ability can be tried
  without touching the content.
  `arena.json` holds what every fight leaves out (what needs a base). The fields are explained in `Experiment.cs`.
- **The report** (Markdown, its path is printed) has each fight's value with its range, what each side lost in Scraps,
  the difference each variant makes in the same fights, the uses and gains of abilities, worths and counters if asked
  for (`worth`), and what says whether to believe it: undecided fights, swapped places, mirrors.
- **How the bot decides** (`TryingFighter`): it lists what the rules allow (`Options`), does each in copies of the game,
  lets simple fighters play both sides on for some turns, and takes what ended best: what the enemy lost minus what it
  lost, in one measure for all units (`Side.WeightOf`, no prices). The simple fighters go on in several manners (charge;
  strike when it pays; hit and run), and the best of the own ones counts.
- **Its limits**: it looks as far ahead as its tries go (`Thoroughness`), decides for one unit at a time, sees through
  fog, and wants only a good trade: nothing makes it attack, so careful sides may end undecided. One fight takes 5 to
  60 seconds a core, by the units in it.

What the numbers mean:

- **Value** of a matchup, −1 to +1: the share of its vitals a side has left, minus the enemy's. It says who won the
  fight. Whether a *trade* was good is what each side lost in Scraps: a Gorger's side loses all of it by design.
- **No number is a reference yet.** Costs, stats, abilities, everything in the content is intuition so far (the user).
  Until they are calculated ("Numbers to trust"), a change is measured against what the unit is meant to do
  ([identities](../balance/identities.md)), not against the number it had.
- **Prices come last.** "Equal cost" says how strong a unit is for its price, never whether the unit or the price is
  off. What doesn't depend on prices: the same armies before and after a change, together or apart, how a matchup
  changes with size, worth and counters.
- **Worth**: one number per unit, fitted so that the sums of worth explain the results of all fights played (`value =
  tanh(b x ln(worth of a / worth of b))`). Measured from the rules, so a rule change only means playing and fitting
  again. Check it on fights left out of the fit.
- **Counters** are what worth can't explain: a matchup's value minus what the two worths predict. They stay whatever the
  prices are.
- **A bot can only measure what it can play.** Before believing that a unit is weak, watch one of its fights: does the
  bot use what the unit is for? (A Pyre judged by its shots alone looked weak; its flames kill a Horrior without one.)
- **A price** follows from worth, then from what a fight doesn't show: production time, the time to the front, what the
  unit does besides fighting. First the behaviour, then the worth, the price at the end.
- **Ability value**: the arena's value minus the paper's. A large one means the unit lives by its ability: price it by
  the arena, never by its stats.
- **A counter is three numbers**: its *power* (value at equal cost), its *access* (strikes per action: how often it gets
  to attack at all) and its *scale* (value in large armies minus value in small ones). A counter can fail by any of
  them.
- **Efficiency** (`Efficiency.cs`): what one Scrap of a unit is worth in Scraps of its enemy, 2.4 meaning that it breaks
  even against an enemy who spent 2.4 times as much. A fight at equal price can't show it, since most clear winners lose
  nothing there; so the winner fights enemies about 2 and 4 times as dear (`scales`), and where the value crosses 0 is the
  number. The same in Celestium, which is production time rather than money: everything in production gets all of it.
- **A counter has to be had, too.** Winning the fight isn't enough: its *full cost* (weapons and operators included), what
  it *needs first*, how soon it is *in the fight* after deciding, and how many other things it is *good against*, which is
  its opportunity cost (`Practice.cs` traces them from the content). Read them by faction: Revelators bank weapons and
  decide late, so a specialist is fine; the UEE decides turns ahead, so a unit good against one thing is a warning. What a
  purchase kept from being bought needs whole games (bots with a plan); whether a player sees it coming, playtests.
- **The counters page** ([counters.md](../balance/counters.md), to look things up: counters.html next to it) has all of it for
  every Revelator fighter against every UEE unit. Made anew after a round of changes (`run counters.json`, then `page`).
- **Army mix**: every army of equal cost against every other, solved for the mix nobody can beat. A unit in no such mix
  at any budget is too weak, one in all of them too strong. Shares jump when two armies are nearly equal, so resample
  the fights and give the range.

- **When is an ability good?** Nobody writes that down per ability. The bot tries it in a copy of the running game:
  every strike, move and ability the rules allow on a few targets, and doing nothing; both sides play on for some turns;
  what ended best is done. An activation's *gain* is how much better it ended than the best thing without it (1: as
  much as a side has left on average). It works for any ability and after any change, since only the rules are played.
- **From gains to quick scores**: trying everything is too slow for whole games, so the tries are kept (the ability, the
  situation, the gain) and a quick score per ability is fitted to them. Fitted again whenever a rule or a number
  changes, never written by hand.
- **Puzzles** check that the bot understands an ability: a small position in which the designer knows the trick (a Pyre
  leads a chasing Horrior through its flames; [the list](../balance/tricks.md)). The bot has to find it unaided. A
  unit's numbers count only once its puzzles are solved (`fights/puzzles.json`; what is solved: the
  [watch list](balance-watch-list.md)).
- **Together or apart**: an army's value as one group minus its value as three groups coming from three sides. The
  identities want it well above 0 for the UEE and at or below 0 for the Revelators.
- **Meta unit**: the best mix's value minus that of the best single kind of unit at the same cost. The UEE's should be
  well above 0; the Revelators' needn't be.
- Head-on fights are the UEE's kind of fight. Judge Revelator units split up and raiding too, or the numbers only say
  that they lose the fight they are built to avoid.

### Economy (level 3)

- **Celestium is a rate**, and every production line gets all of it: `turns = ceil(cost / rate)`. So it is worth more
  with more lines, and rounding makes steps that buy nothing: check costs at the rates players really have.
- **Power curve**: the best army each side can have by turn T, fought in the arena for each T. An attack also has to
  arrive, so compare the attacker's army of turn T with the defender's of T plus the time to the front.
- The search grows undisturbed: it says how fast a side *can* grow, not whether growing first *wins*. That is for whole
  games.
- **Payback**: cost / income gained per turn, plus the build time. Below a few turns, expanding isn't a decision.

### Whole games (level 4)

**Not evidence yet** (decided by the user, 2026-12-31): the bots play too badly for a conclusion about the factions, or a
change, until they have learned from the user's recorded games. Until then, only on TwisterSmall.

Two plans play from the real start, with research, on one of the game's maps:

```powershell
dotnet run -c Release --project runner/LowAgeBalance -- games <map> [--times <n>] [--turns <n>]   # every plan against every other
dotnet run -c Release --project runner/LowAgeBalance -- games <map> --with <file>                 # the same games with each variant of the content
dotnet run -c Release --project runner/LowAgeBalance -- game <map> <plan> <plan> [--seed <n>]     # one, turn by turn
```

- **A plan is a file** in `runner/LowAgeBalance/plans`: what to buy in which order, what to fight with, when to attack
  (`Plan.cs`). Only it names units and structures. Who makes them, what they take and where they can stand the bot finds
  in the content, so a changed cost, a new structure or another map needs no code.
- **The report** has the table, swings, growth of both sides by turn and the units they had; the games' metrics and a
  dashboard over them are next to it. 36 games take about a minute on TwisterSmall.
- **A changed number is tried** as in the arena: a file in `fights` with `variants`; the report has each next to the first
  one, the same games compared pair by pair (`revelator-army.json`). When something cheaper makes a side worse, the bot
  can't use it: its plan holds it back, not the price.
- **Its limits**: it knows only what it saw, but in a fight also who stands near in the fog; it uses hardly any abilities;
  it doesn't raid from several sides. So a side that lives by those is stronger than it says.
- **Before believing it**, compare its growth with what is possible (the power curve) and with a person's game
  (`metrics <save>`, then the same turns side by side): a gap there is the bot's, not the faction's.

### The counter target (before any number)

```powershell
dotnet run -c Release --project runner/LowAgeBalance -- target   # its page, after every change of counter-target.md
```

The page ([counter-target.html](../balance/counter-target.html)) tells for every pair who should win and how, and lets
anybody try another winner: it lists the armies of 1 to 3 kinds of unit without an answer (every unit that beats one of
them loses to another of them), the units with only one answer, and the counters nothing makes work yet. Armies the
designer is fine with stand apart, with the reason. Changes proposed under the target (a table with the columns #, Unit,
Against, Should be, Why) can be ticked. A test fails when the page is older than the target, and when a counter lacks its
how.

It knows only who should beat whom: no number of today belongs into it, and nothing about strength is calculated from it
(the user). Who stands in front, walls, and what units do for each other are for the arena and playtests.

### The dashboard (levels 4 and 5)

```powershell
dotnet run -c Release --project runner/LowAgeBalance -- dashboard [--of <folder>]          # all games there are metrics of
dotnet run -c Release --project runner/LowAgeBalance -- metrics <save>... [--of <folder>]  # an old save's metrics, by replaying it
dotnet run -c Release --project runner/LowAgeBalance -- plan <game's id> [--of <folder>]   # each side's plan, read out of a game
```

A page over the games' metrics (architecture.md, "Metrics"), by default those played on this computer: win rates with
their ranges, length, swings, what is never built, filters by who played, map, version and content; each game opens with
its lead turn by turn, both sides' army, income, unspent Scraps, sight and damage, its fights, units and purchases.

- It reads metrics only and works on people's and bots' games alike. Games from before both players were recorded are left
  out, until their save is replayed (`metrics`).
- A save is replayed right only with the version and content it was played with; the content is looked up in the git
  history by its hash, otherwise it says so.
- What somebody thought isn't in a game: ask, turn by turn, next to the page. A plan read from one is a start to work on.

### Swings (level 4)

The goal is a lead that changes hands as often as possible, so it is drawn for every game: one line over the turns,
above 0 while the Revelators lead and below while the UEE does, with lanes under it for what it comes from (army,
income, resource spots, danger to the Leader and the core) and marks for what turned it.

- **Lead**, for every game: the mean of the lanes' differences, each `(R - U) / (R + U)`; today army, Scraps and Celestium
  gained (`GameRecord.LeadAt`). Cheap, and only as good as its lanes.
- **Lead by playing on**, for games worth a closer look: a save is a whole game, so bots play it on from a turn many
  times, and the share each side wins is the lead. It needs no formula, works on people's games and tells whether the
  cheap lead is right.
- **Swings**: how often the lead crosses to the other side by at least 0.1. **Decided at**: when it crossed for the last
  time, as a share of the game. Closer to the goal means more swings, decided later. A comeback is a swing like any
  other, so it has no number of its own.
- **Openings**: bots play every plan against every other. A plan is a real choice when the best mix of plans includes
  it, and the best shape is rock, paper, scissors: each beats one and loses to another.

### The rest of a game

- **Lose condition**: its vitals / the damage per turn of an army that just won its fight. High: won fights don't end
  games; low: games end without a fight.
- **Map**: symmetry; turns between the starts for a slow, a normal and a fast unit; resource spots by turns from each
  start; spots neither side is nearer to; the arena's results on the map's own ground against those in the open.
- **Skill**: how often a better bot beats a weaker one with the same faction. Low means the faction plays itself.
- **Seat**: the same army in both seats wins half its games. That is this game's first-player question: planning is
  simultaneous, so only who acts first in a tie, and the side of the map, could favour one.

## Targets (2026-12-30)

| Goal | Number | Target |
|---|---|---|
| Even in win probability | win rate per faction, equal skill | 45 to 55% |
| The lead keeps changing | swings per game; decided at | *5 or more*; *in the last third* |
| No dominant army | army mix, by identity | UEE: the best army is a mix; Revelators: every fighter is the best answer to something |
| Openings are a choice | plans in the best mix, per faction | *3 or more, none in more than half* |
| Mastery | better bot against weaker, same faction | 70% or more |
| No seat advantage | mirror games | 50% within the noise |
| Length | real time on Twister, two people | 2 to 8 hours |

The goals are agreed; numbers in *italic* are proposals for them.

## What a turn is worth

Reference points for "is six turns long?". Celestium pays what is built over time: 7 a turn at first, 12 with one
Extractor or Obelisk, 15 with two, 17 with four.

| In | with 7 | with 12 | with 15 |
|---|---|---|---|
| 38 to 40: Power Pole, Collector, Hut | 6 turns | 4 | 3 |
| 50 to 60: Horrior, Marksman, Military Base, Smith | 8 to 9 | 5 | 4 |
| 100 to 110: Mortar, Vessel, Omen, Alchemy | 15 to 16 | 9 to 10 | 7 to 8 |

- **Walking** from one start to the other on TwisterSmall (55 Movement): Horrior and Mummy 14 turns, Pyre, Surfer,
  Marksman and Camou 5 to 6, Slave 4. Twister is twice as wide.
- **One Mummy's siege** (a Roach every second turn, each biting in 3): a Power Pole falls in turn 5, a Collector or a
  Military Base's 11 bites in turns 6 and 8, a Battery Core in turn 9. Two Mummies: turns 3, 3, 5 and 5.
- So in the time one Mummy takes for a Power Pole, a UEE with 12 Celestium trains one more unit, its Marksmen come from
  anywhere on the small map and its Horriors from 20 tiles away, and it needs 4 turns to build the pole again.

## Numbers to trust

The aim is numbers one can calculate with again, so that "20 Scraps ahead" means something. They are earned in this
order:

1. **The unit does its job.** Its behaviour is settled and the bot solves its puzzles. Pricing a unit that still changes
   is wasted work.
2. **Its stats** follow from how many actions it should need to kill whom, which the designer can say with one number
   per pair.
3. **Its worth in fights**, averaged over the situations it is meant for: Revelators split up and raiding, the UEE in
   its ball; small and large; on open ground and on Twister.
4. **Its time.** What fights ten turns later is worth less: `worth / (1 + g)^turns`, with g how fast that side's economy
   grows per turn and turns its production and its way to the front.
5. **What a fight doesn't show** (sight, building, healing, holding a place): swap it for the same Scraps of something
   else in whole games and see how the result moves.
6. **Set the cost, play again**, until the costs stop moving.

A cost is trusted when costs pick at least 85% of the winners of fights they weren't fitted to (today 61%), two
different bots agree on it within 15%, and swapping units of equal cost in whole games doesn't move the win rate. From
then on the lead can be drawn in Scraps. A trusted number names the version it holds for; a changed rule or stat takes
the trust from what it touches until that is measured again.

## When a rule changes

Rules such as "no shooting after a move" may still change, so no measure knows them: the arena plays the engine, and the
paper maths reads the action economy. A rule idea is a named variant of the rules, played by the same suite next to
today's; nothing else has to be adjusted. What may follow a move is a question for each ability, not one rule for all:
some are meant to be used on arrival (a push), some to cost the walk (a siege gun). After any rule or content change,
check the measures before believing them:

- **More options can't hurt.** A side given an extra option must not do worse. If it does, the bot misplays the new
  rule: fix the bot first.
- **Repeats agree**: two runs with other seeds correlate at 0.95 or more.
- **Mirrors are even**: 50% within the noise.
- **Paper against arena**: the share of winners the matchup strength picks. Under 65%, stop using it.

## Changing numbers

**Small steps (decided by the user):** a number moves by a little, about 10 to 25%, unless a measurement shows that much
more is needed, which should be rare. Then the entry in the log says which one.

| What is off | Look first at |
|---|---|
| Where and when the sides meet, who gets which resources | the map |
| One matchup | bonus damage, an attribute |
| One unit against everyone | what it is meant to do; then its worth; its price last |
| A whole kind (ranged, melee, machines) | a rule: action economy, sight, high ground |
| Right in fights, wrong in games | time: Celestium cost, Movement, what it needs first |
| Right in small fights, wrong in large ones | what grows with numbers: areas, auras, formations, room to strike |
| A faction, only at some turns | income, first purchases, the starting setup |
| Nothing in the numbers, but players are unhappy | what they see, how long they wait, what they can decide |

**Counters are made with traits** (the user) where a bonus makes them: who is strong against whom should follow from traits
(Light, Armoured, Biological, Mechanical, Giant, Celestial, Ranged, Structure), not from a rule about one unit. Abilities,
armour with low or high Health, range, Movement, Initiative and upgrades make counters as well. A trait most units have
can't tell them apart: a bonus against it is strength against everybody, one against a rare trait may be large. So a unit
meant to answer something needs a bonus against a trait its prey has, and a new unit is checked for who is strong against
its traits. A trait nobody on one side is strong against is a gap or a choice, never an accident.

**The UEE's lever (decided):** less strength in the unit, more in what connects units
([identities](../balance/identities.md)). So a UEE change is checked twice: the lone unit should get weaker, the ball
not.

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
| When did you have two good options? | real choices | what playing on from there says of both |
| Which unit did you never want? Why? | dead content | what was never built |
| What could you not answer? | counters | what killed them most, and whether they could afford its counter |
| What surprised you? | clarity | losses to enemies out of sight, refused commands |
| When were you waiting, or overwhelmed? | pacing | turns without a decision, unspent Scraps, time per turn |
| Did your side feel like its identity (one sentence each, identities.md)? (1 to 5, why) | identity | how often its signature actions were used |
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
