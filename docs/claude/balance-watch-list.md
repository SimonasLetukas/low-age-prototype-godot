# Balance watch list and measurements

Working notes for balancing: what is suspected, what was measured, what to look at next. Changes that were made go to
[the log](../balance/README.md) instead. How it works: [balance.md](balance.md), "The loop". A number holds only for the
version and content it names.

## Watch list

Claims, each of which can turn out wrong. "Level" is the highest level of evidence so far (balance.md, "Evidence"); B1
to B13 are the measurements below. **Nothing in the content is calculated yet**: costs, stats and abilities are intuition
(the user, 2026-12-30). So a claim marked *price* only says that strength and price don't fit, not which of them is
wrong.

**How far to trust the numbers:** the bot behind B1 to B3 doesn't understand abilities, so what they say about units that
live by them is about the bot as much as the unit. From B6 on the arena's bot tries things out. It counts for a unit once
it finds the designer's tricks for it by itself (`puzzles`): it does for Camou, Shaman, Big Bad Bull, Mummy, Surfer and
Omen, and for the Gorger half of the time. It does **not** yet for the Pyre (it wins by shooting and never leads the
Horrior through its flames), the Mortar (it hardly reloads) and the Vessel (it doesn't fortify): those are probably
stronger than it says.

**Whole games by bots prove nothing yet** (decided by the user, 2026-12-31): the bots don't play well enough to say
anything about the factions, so B10 to B13 and W22 to W24 are about the bots. No balance is concluded or changed from them
until the bots have learned from the user's recorded games. Until then they play on TwisterSmall only.

**Match-ups neither** (the user, 2027-01-01): who should beat whom is in the [counter
target](../balance/counter-target.md); what the arena says about single match-ups below is most likely off where abilities
and positioning matter, and never a reason to change the target.

| # | Claim | Evidence | Level | Next |
|---|---|---|---|---|
| W1 | Ranged units aren't worth building in the open (*price*) | 0% ranged in the best mix of both factions (B1); in fights, shooters are worth up to 38% less than they cost, melee fighters about twice what they cost (B3) | 2 | Shooting after a move doesn't mend it (B10). So prices |
| W2 | "Move, then shoot" alone doesn't fix W1 | helps at 56 Scraps, not at 110 (B1) | 2 | Again with more armies and a field that grows with them |
| W3 | The Horrior carries its strength alone (*price*) | strongest against bots that stood and fought (B2, B3). Against players who hit and run a marching Horrior is no more than even with 2 Quickdraws and dies to one Pyre (B6). In mixed fights 2 Horriors still lose 2 Scraps for 13 | 2 | One step slower hurts it clearly (−0.16 ±0.12); less alone and more together hardly changes anything (−0.03 ±0.06), so that lever needs larger numbers. Prices first (step 8): in B6 Camou is the better bargain |
| W4 | The UEE has no meta unit yet (*price*) | the same: a Vessel, a Hawk, Marksmen or Mortars make the army worse (B2) | 2 | The same mixes at equal worth, with a bot that uses supporters well |
| W5 | Only Camou rewards the Revelators for splitting up | together or apart: Camou +0.30, Big Bad Bull −0.22 to 0 (B2) | 2 | What should make a Bull want to be alone? |
| W6 | The UEE has too little to do with more Celestium | the third structure makes 4 of its 32 builds faster and nothing else; the Revelators' weapon buildings gain 7% each, which is fine (the user) (B2) | 3 | Something that runs on Celestium all the time: shields (the plan, "Experiments to try") |
| W7 | A Big Bad Bull can walk up and push, but a push is hardly better than a strike | allowed after any move now ([log](../balance/log/2026-12-30-bull-walks-up-and-pushes.md)): it also pushes 2 tiles: 3.8 pushes a fight instead of 2.5, strength +0.02 ±0.12; its gain over the best other thing is about 0 (B8) | 2 | In a playtest: does it feel right? If the push should be a reason to build it, 1 or 2 more damage against a wall |
| W8 | The Shaman is the answer to shooters | its goo grows to 5×5 now ([log](../balance/log/2026-12-30-goo-grows-twice.md)): +0.17 ±0.14 over 40 pairs of fights, most of it beside other units (B8) | 2 | In a playtest: does it take a place away from Marksmen, or just a turn? |
| W9 | Counters fade as armies grow | Quickdraw against Horrior: +0.20 with 2 against 1, −0.41 with 7 against 4 (B1) | 2 | Matters for the UEE's ball; Revelators shouldn't fight that way |
| W10 | The Revelators expand faster | in the user's own games, yes: they take most of the map. Bots with a plan: no, W22 | 4 | W22 |
| W23 | An army costs the Revelators more than its price | bots only: by turn 25 on TwisterSmall 247 Scraps on Shacks, Smiths and Depots for 100 Scraps of fighters, the UEE 103 on Military Bases for 341 (B13) | – | The same count in the user's recorded games past turn 20 |
| W24 | A Hut on the Scraps next to the Citadel closes its door to Bulls | on TwisterSmall the Slaves working there and a Bull or two at home leave no 3×3 free (B12). Blocking the Citadel is meant to be the UEE's way to win, not the Revelators' own doing | – | The user's recorded games: does it happen to a person? Otherwise it is the bot's |
| W12 | The Mummy can besiege | UEE structures are Mechanical and Armoured now ([log](../balance/log/2026-12-30-roaches-besiege-omen-and-mortar-dearer.md)): 7 bites for a Power Pole, 12 for a Battery Core, 3 bites a Roach (B5) | 1 | In a playtest: can the UEE answer several Mummies, or does the core fall too fast? |
| W13 | The Omen doesn't pay in small skirmishes | costs 35 Scraps and 110 Celestium now, before 30 and 90 | 1 | Is it still built, and for the ball? |
| W14 | Mortars are hard to mass | take 100 Celestium now, a Marksman 60 | 1 | How many are there in a playtest's late ball? |
| W16 | Two Gorgers for a group of Marksmen is a fair trade | yes when the group is caught together: 13 to 14 Scraps for 18 to 24; no when it stands apart: 13 for 9 (B6). Against Horriors they die for nothing: 12 to 23 for 0 | 2 | Keep the numbers. Whether Revelators lack an answer to Horriors: a Pyre beats a marching one; for the same price Camous are only even ([counters](../balance/counters.md)). Not the Gorger's job either way |
| W18 | The UEE can't bring an answer to a Big Bad Bull along | of what moves, a Horrior holds it (−0.02) and a Surfer comes closest (−0.14); the rest loses clearly. A Ballista on its tower stops it: thinking Bulls stay away, charging ones die. The Bull is there in turn 13, the first Ballista in turn 31 ([counters](../balance/counters.md)) | 2 | Decided (the user, 2027-01-01): the Mortar should pay against it, in small numbers, too. What makes it do so is open (plan, step 13) |
| W19 | No Revelator clearly beats a Surfer | same table: at best even (Parasite, Quickdraw, Slave) | 2 | Fine if a Surfer has to be ignored and its Horrior kited; otherwise the Quickdraw is the one meant to |
| W20 | Infiltration pays on a Bastion, not on a Watchtower | Leader and 2 Camous against a Ballista: on a Bastion −0.51 without, +0.86 with; on a Watchtower +0.82 and +0.78 (B9). The tower has one tile, the Ballista's; Silent Assassin tears it down (95 Health) but not a Bastion (550) | 2 | As meant |
| W21 | A Ballista alone doesn't hold a fortification | with a Gate beside it, 53 to 68 Scraps, it loses to every attacker of about 53 but Bulls (B9) | 2 | What does it take: a Horrior on the Gate, two Ballistas on a Bastion? |
| W22 | Among bots on a small map the Revelators lead early, are even until turn 15, then the UEE runs away; on Twister it is even until turn 30 | bots with a plan at today's incomes, TwisterSmall: ahead +0.18 in turn 5, even in turns 10 to 15, then the UEE wins all 36 games around turn 32; one lead change a game. On Twister it won 2 of 9, the rest undecided (B12). In the designer's own game the same: Revelators ahead in turns 5 and 6, the UEE from turn 12 | – | The user's recorded games past turn 20, then bots that learned from them (plan, step 7) |

To watch: whether the Citadel is too easy to block. If so, the Leader may bring units out where he stands (the user's
second choice for the Revelators' dilemma).

Answered or dropped:

- *A Quickdraw can't circle a lone Horrior, unless it may shoot after moving:* it can't, and that alone doesn't change it.
  Seeing 6 tiles instead of 5 would (+0.25 ±0.14), as the Horrior strikes from 5. The user keeps both as they are (B10).
- *Everyone seeing 6 helps shooters:* against slow enemies only (+0.13 ±0.10, nearly all of it Quickdraws against a
  Horrior; B6). Stays at 5.
- *Camou is the best bargain everywhere:* only in small fights, as the user wants it. For each Scrap it loses it kills 2
  with two or four Camous, and 0.6 with eight (B7).
- *The testing start favours the UEE:* no longer a balance question; that start is for the bug hunt.
- *The Revelators' early edge is their Leader:* intended. He holds off a Marksman early, runs from a Horrior and hides
  between hubs later.
- *The opening isn't a choice, economy first always wins:* **not shown.** The economy search leaves both sides in peace,
  and the sketch bots can't settle it either: 16 of 18 games were undecided after 40 turns.
- *The UEE outgrows the Revelators between turns 12 and 16:* the same search, fought head-on. That is the UEE's kind of
  fight, so it says little about a game.
- *Nobody can circle a lone Horrior:* wrong. A Pyre does it with its flames alone (B3).
- *Nothing on the map is worth meeting for:* to be looked at with the map checks (plan, step 16).

## Baselines

### B13. What the Revelators' army costs the bots (2026-12-31, v0.6.8, data 56f8992ef24e)

Bots as in B12, who build Depots in time, leave the Citadel's door free (a Bull stood in the middle of it, so only one
came out a turn) and use the 4 weapons of the start. TwisterSmall, spent by turn 25 in Scraps:

| | Fighters | What they need | Income |
|---|---|---|---|
| Revelators | 100 | 247: Shacks 115, Smiths and Depots 132 | 50, and 22 on Slaves |
| UEE | 341 | 103: Military Bases | 55 |

The same games with one thing changed (`weapon-storage.json`, 9 games each; `revelator-army.json`, 18 each), change of the
lead (+ Revelators) in turn 20, 25 and 30:

| | 20 | 25 | 30 |
|---|---|---|---|
| Room for 8 weapons at the start, not 4 | 0.00 | 0.00 | +0.01 ±0.01 |
| A Depot gives 6, not 4 | 0.00 | 0.00 | +0.01 ±0.01 |
| 9 Population at the start, not 7 | 0.00 ±0.02 | +0.01 ±0.04 | +0.03 ±0.05 |
| A Smith's weapon for 15 Celestium, not 20 | +0.02 ±0.02 | 0.00 ±0.02 | −0.03 ±0.03 |
| Shack 11 Scraps (15), Smith 8 (11) | −0.02 ±0.02 | −0.03 ±0.02 | −0.04 ±0.02 |
| Shack 30 Celestium (40), Smith 38 (50) | +0.03 ±0.02 | 0.00 ±0.03 | 0.00 ±0.04 |
| Military Base 18 Scraps (14) | +0.01 ±0.01 | +0.01 ±0.03 | +0.01 ±0.02 |

So more room for weapons doesn't help these bots on this map: a Depot in time is enough. Something cheaper can't make a side worse, so the bot's
fixed plans don't use it; read the table as "no small step turns it", no more. The Revelators have the larger army once,
around turn 15 (42 against 24), and the UEE's bases, paid until then, bring 85 Scraps of army in the next five turns.
Attacking with the first Bull didn't change that: it arrives in turn 16 or 17.

**On Twister** (9 games of 50 turns, the same seeds as B12) the bot was the reason for much of it: with the door free and Depots in time it
trains 1.4 fighters a turn in turns 25 to 45 instead of 1.0, and has 256 Scraps left over in turn 45 instead of 749. The
result stays: the UEE won 2, 7 undecided, 0.9 lead changes a game.

| Twister, turn | 10 | 20 | 25 | 30 | 40 | 45 |
|---|---|---|---|---|---|---|
| Revelators' Scraps a turn | 18 | 30 | 33 | 45 | 53 | 57 |
| UEE's Scraps a turn | 15 | 30 | 36 | 36 | 39 | 39 |
| Revelators' army | 24 | 66 | 118 | 156 | 188 | 196 |
| UEE's army | 24 | 59 | 172 | 293 | 542 | 650 |
| Scraps the Revelators have left over | 39 | 56 | 68 | 75 | 151 | 256 |

By turn 40 the Revelators spent 432 Scraps on fighters and 481 on what they need, the UEE 805 and 107.

More room there (the same 9 games; change of the lead in turn 30, 40 and 45): 8 weapons at the start +0.01 ±0.01,
+0.02 ±0.02, +0.01 ±0.02; a Depot of 6 the same. In turn 45 the larger room is as full as today's (0.1 left), with as
many Scraps unspent (273), so the limit then is probably how fast weapons are used: 1.4 fighters a turn.

### B12. Bots that open as the designer does (2026-12-31, v0.6.8, data 56f8992ef24e)

After the start with 6 Slaves and the new incomes ([log](../balance/log/2026-12-31-revelators-start-stronger.md)). The bots
learned from the designer's own game (`early-game-expansion-uee-vs-revs.save`, 18 turns, both sides): two Huts on the
nearest Scraps in turn 1, two Slaves on each; nobody walks to a site before it can be paid; whoever is idle works a Hut
(Manual Labour); the UEE's first units scout where the core could build next.

| TwisterSmall, turn (gained at its end) | 5 | 10 | 15 | 18 | 20 | 25 | 30 |
|---|---|---|---|---|---|---|---|
| Revelators' Scraps a turn: the designer | 18 | 23 | 27 | 31 | | | |
| the bots | 22 | 18 | 23 | 24 | 26 | 23 | 21 |
| UEE's Scraps a turn: the designer | 3 | 27 | 49 | 49 | | | |
| the bots | 3 | 21 | 26 | 29 | 29 | 34 | 39 |
| Bots' army: Revelators | 24 | 24 | 32 | 46 | 56 | 66 | 52 |
| UEE | 24 | 24 | 24 | 65 | 108 | 218 | 324 |
| Bots' lead (+ Revelators) | +0.18 | +0.03 | +0.02 | | −0.13 | −0.23 | −0.34 |

(The designer played with the old incomes and hardly any Manual Labour.) The UEE won all 36 games on TwisterSmall, on turn 32 on average, with one lead change a game.

**On Twister it is another game** (9 games of 50 turns, one for each pair of plans): the UEE won 2, the other 7 were
undecided, and it is even until turn 30. The Revelators take the map there, as in the designer's games.

| Twister, turn | 10 | 20 | 25 | 30 | 40 | 50 |
|---|---|---|---|---|---|---|
| Revelators' Scraps a turn | 13 | 30 | 38 | 52 | 71 | 61 |
| UEE's Scraps a turn | 14 | 30 | 34 | 37 | 41 | 40 |
| Revelators' army | 24 | 65 | 109 | 161 | 162 | 146 |
| UEE's army | 24 | 59 | 175 | 314 | 587 | 797 |
| Lead (+ Revelators) | +0.03 | +0.05 | −0.02 | −0.04 | −0.12 | −0.17 |

So with nearly twice the income in turn 40 they still have a quarter of the army (W23).

**How far to believe it:** the opening is a person's now. The UEE's bot still gains only 60% of what the designer does from
turn 12 on, so a person's UEE is stronger yet. The Revelators' doesn't raid, uses hardly any abilities, and waits at home
for an army of 80 it never gets.

### B11. Whole games by bots with a plan (2026-12-31, v0.6.8, data a0adb7b32cb0)

The real start, research played, three plans a side (attack, grow, turtle), every one against every other. **The UEE won
34 of 36 games on TwisterSmall**, on turn 33 on average, whichever the plans; two were undecided after 40 turns.
On Twister (18 games of 50 turns) it won 13 and 5 were undecided. There both are even until turn 15; then an army of 69
against 44 and 34 Scraps a turn against 19 at turn 20, 676 against 147 at turn 40. No lead changed hands on either map.

| TwisterSmall, turn | 5 | 10 | 15 | 20 | 25 | 30 |
|---|---|---|---|---|---|---|
| Revelators' army, the Leader (24) included | 24 | 24 | 29 | 42 | 48 | 32 |
| UEE's army | 24 | 24 | 24 | 115 | 203 | 314 |
| Revelators' Scraps a turn | 3 | 13 | 16 | 21 | 24 | 21 |
| UEE's Scraps a turn | 3 | 19 | 24 | 27 | 29 | 34 |
| Lead (+ Revelators) | 0.00 | −0.03 | −0.07 | −0.20 | −0.24 | −0.35 |

**How far to believe it:** at turn 20 the UEE's bot has two thirds of what the economy search finds possible (115 of 176,
B1), the Revelators' a quarter (18 of 77, without the Leader), and it trains 22 Slaves a game, most of them to die. They
don't raid, hardly use abilities and fight head-on. So it shows that the UEE wins if left to grow, not that Revelators
can't stop it. But they have to: what is possible is 77 against 176 at turn 20 and 154 against 350 at turn 26.

### B10. Shooting after a move, and sight (2026-12-31, v0.6.8, data ba4b53409728 and 2992335c6aef)

Who may shoot after any move, over 9 fights of 6 seeds each: Quickdraw only −0.01 ±0.08, every Revelator −0.01 ±0.11,
everyone −0.11 ±0.12 (for the Revelators). For Quickdraws against somebody marching at them (6 fights each):

| | Shoots after any move | Sees 6 | Both |
|---|---|---|---|
| 1 against a Horrior | +0.25 ±0.53 | +0.26 ±0.28 | +0.54 ±0.15 |
| 2 against a Horrior | −0.27 ±0.26 | +0.37 ±0.30 | +0.47 ±0.25 |
| 3 against 2 Horriors | −0.15 ±0.41 | +0.39 ±0.23 | −0.04 ±0.31 |
| 2 against a Surfer | −0.08 ±0.31 | +0.27 ±0.45 | +0.38 ±0.63 |
| 2 against a Camou | −0.11 ±0.25 | −0.07 ±0.17 | −0.06 ±0.11 |
| all | −0.07 ±0.17 | **+0.25 ±0.14** | +0.26 ±0.17 |

An extra option made two Quickdraws worse, so the bot plays it badly. The switch in the data was taken out again.

### B9. A Ballista on fortifications (2026-12-30, v0.6.8, data f45aaef0fb21)

`forts.json`, 4 fights each: a Gate across the way, a Watchtower or a Bastion at its end with one Ballista on it (53 and
68 Scraps with the Engineer); the attackers cost 45 to 56. Value for the attackers, without and with Infiltration.

| Attackers | Watchtower | with Infiltration | Bastion | with Infiltration |
|---|---|---|---|---|
| 6 Quickdraws | +1.00 | +1.00 | +0.94 | +0.94 |
| 5 Shamans | +0.95 | +0.95 | +0.93 | +0.93 |
| 5 Camous | +0.93 | +0.88 | +0.79 | +0.92 |
| 3 Camous, 2 Shamans | +0.90 | +0.90 | +0.96 | +0.96 |
| 3 Pyres | +0.83 | +0.83 | +0.72 | +0.72 |
| Leader, 2 Camous | +0.82 | +0.78 | **−0.51** | **+0.86** |
| 2 Bulls, 2 Pyres | +0.85 | +0.85 | +0.46 ±0.74 | +0.46 ±0.74 |
| 4 Bulls | +0.31 ±0.84 | +0.31 ±0.84 | **−0.89** | **−0.89** |

### B8. Push, goo and Pyres (2026-12-30, v0.6.8, data 1c24318090cb)

`push.json`, `goo.json` (10 pairs of fights each), `mass-pyre.json` (6 fights each, data 0deaf4120994). The counters
table: [counters.md](../balance/counters.md).

**The Bull's push**, all fights together, against one tile after a step only: one tile after any move −0.01 ±0.10 (3.6
uses a fight instead of 2.5), two tiles after any move +0.02 ±0.12 (3.8).

| **The goo** grows to 5×5 | Before | Now | Change |
|---|---|---|---|
| 2 Shamans, 3 Marksmen | +0.02 | +0.14 | +0.12 ±0.33 |
| 3 Shamans, 4 Marksmen | +0.05 | +0.13 | +0.08 ±0.41 |
| Shaman, Camou, Quickdraw, 3 Marksmen | +0.48 | +0.71 | +0.23 ±0.15 |
| 2 Shamans, Camou, Horrior and 2 Marksmen | −0.27 | −0.03 | +0.24 ±0.18 |
| all | | | **+0.17 ±0.14** |

| **3 Pyres** (45 Scraps) against | Value | Lost by them / the UEE |
|---|---|---|
| 2 Surfers | −0.53 ±0.34 | 30 / 9 |
| Horrior and 3 Marksmen | −0.48 ±0.22 | 23 / 7 |
| 2 Horriors and 2 Marksmen | −0.33 ±0.20 | 10 / 0 |
| 2 Vessels | −0.33 ±0.20 | 0 / 0 |
| 4 Marksmen | −0.23 ±0.22 | 13 / 8 |
| 3 Horriors | −0.18 ±0.34 | 13 / 9 |
| 3 Mortars | −0.12 ±0.15 | 8 / 8 |

### B7. Camou, small and large (2026-12-30, v0.6.8, data 67286fa8cca8 and cca63c109787)

`camou.json`: the same mix at one, two and four times the size, for 12 turns at most; Revelators from three sides,
unless "together". No fight has anything in it that changed between the two contents.

| | Value | Lost by the first and the second (Scraps) | Killed for each Scrap lost | Fights |
|---|---|---|---|---|
| 1 Camou, 1 Marksman | +0.70 ±0.11 | 0 / 9 | | 24 |
| 2 Camous, Horrior and Marksman | −0.03 ±0.17 | 6 / 14 | 2.3 | 24 |
| the same, Camous together | +0.15 ±0.18 | 8 / 17 | 2.1 | 24 |
| 4 Camous, twice that | +0.03 ±0.19 | 18 / 37 | 2.1 | 6 |
| 8 Camous, four times that | −0.28 ±0.20 | 70 / 45 | 0.6 | 6 |
| Bull and Gorger, Horrior and Marksman | −0.16 ±0.07 | 3 / 2 | 0.7 | 24 |
| 2 and 2, twice that | −0.38 ±0.12 | 25 / 10 | 0.4 | 6 |
| 4 and 4, four times that | −0.44 ±0.09 | 51 / 27 | 0.5 | 6 |

The larger battles were mostly undecided after 12 turns. So the ratio is about the exchange until then, and six fights
say little about how far beyond four Camous it turns.

### B6. The arena, with a bot that tries things out (2026-12-30, v0.6.8, data 67286fa8cca8)

Values from −1 to +1 with their 95% range; "lost" in Scraps. Files: `gorger.json` (10 fights each), `horrior.json` and
`vision.json` (6 each; the melee side marches at the other), `worth.json` (2 each). No research, no population.

**Gorgers** (2, 14 Scraps) against Marksmen (10 each):

| Marksmen | Gorgers lost | Marksmen lost | Undecided |
|---|---|---|---|
| 3 together, Gorgers from two sides | 14 | 24 | 0 of 10 |
| 3 found together | 13 | 18 | 2 |
| 4 found together | 12 | 17 | 2 |
| 2 found together | 3 | 4 | 8 |
| 3 who saw them coming | 5 | 5 | 7 |
| 3 spread out | 13 | 9 | 1 |
| 1 Horrior instead | 12 | 0 | 3 |
| 2 Horriors against 4 Gorgers | 23 | 0 | 7 |

A Gorger walks and strikes 10 tiles far, a Marksman steps and shoots 8, so whoever comes too close first loses.

**A marching Horrior** (positive: the Horriors do better), and what changes with the levers: Movement 3 instead of 4;
Shields 6 instead of 12 with +3 instead of +2 Ranged Armour in formation.

| | Today | Slower | Less alone, more together |
|---|---|---|---|
| against Quickdraw | −0.11 ±0.10 | −0.21 ±0.44 | −0.02 ±0.02 |
| against 2 Quickdraws | −0.21 ±0.18 | −0.24 ±0.33 | −0.14 ±0.23 |
| against Pyre | −0.27 ±0.00 | −0.36 ±0.19 | −0.06 ±0.12 |
| against Camou | +0.31 ±0.21 | −0.07 ±0.33 | −0.03 ±0.03 |
| 2 against 3 Quickdraws | +0.01 ±0.07 | −0.11 ±0.21 | 0.00 ±0.03 |
| 2 against Quickdraw, Camou, Gorger | +0.28 ±0.16 | +0.01 ±0.17 | +0.08 ±0.25 |
| all | 0.00 ±0.09 | −0.16 ±0.12 | −0.03 ±0.06 |

**Worth in small fights**, whatever it costs (the average unit is 1; it named the winner of 63 of 75 fights it hadn't
seen): Surfer 2.6 (1.9 to 4.5), Omen 2.4, Big Bad Bull 2.1, Camou 1.7 (1.5 to 2.3), Horrior 1.6 (1.4 to 2.2), Vessel 1.3,
Mortar 1.2, Pyre 1.0, Shaman 0.9, Marksman 0.7, Hawk 0.6, Quickdraw 0.6, Gorger 0.4, Slave 0.2. A Surfer includes the
Horrior it drops. 132 of these 198 fights were undecided: careful sides avoid a bad fight, so read it as an order, not
as a price list.

### B5. The designer's notes against the content (2026-12-30, v0.6.7, data 2b3e53f98a5b)

| Meant (tricks.md) | In the content |
|---|---|
| The Mummy besieges | A Roach's bite: 6, +4 against Mechanical, less armour; it withers after 3 actions. No structure is Mechanical. Power Pole 66 vitals, Collector 70, Military Base 95 |
| The Omen has little use in small skirmishes | One against one it beats Quickdraw and Shaman (+1.00), Gorger (+0.92), Camou (+0.80), Pyre (+0.60), Mummy (+0.55), Parasite (+0.24) and Big Bad Bull (+0.16); only the Leader holds (−0.02). It costs more than most of them (30 Scraps) |
| Mortars are expensive and slow to build | 16 Scraps, 60 Celestium; a Marksman 10 and 60 |
| Camou breaks supply lines | Alone and undisturbed: 5 actions for a Power Pole, 5 for an Extractor, 6 for a Collector |
| A lone Horrior is picked off | By a Pyre's flames, yes; a Quickdraw only draws (B3) |

Who is strong against which trait:

| Trait | Revelators | UEE |
|---|---|---|
| Light | Quickdraw | Surfer |
| Biological | Leader, Gorger | Omen |
| Armoured | Camou, Pyre | Horrior, Mortar |
| Ranged | Shaman | Marksman |
| Mechanical | Roach | Engineer, Vessel |
| Giant | Big Bad Bull | Ballista |
| Celestial | nobody | Hawk |
| Structure | nobody | Cannon |

### B4. A bot that tries things out (2026-12-30, v0.6.7, data 2b3e53f98a5b)

First sketch: each option of the acting unit played in a copy of the game, both sides played on by the simple bot for
two turns, the best one done. It is told nothing about any ability. One fight each, except the first.

| | The old bot | Trying out |
|---|---|---|
| Pyre against a chasing Horrior | 0.00 | **+1.00**: finds the flames by itself, on turn 6 |
| Pyre against 2 Marksmen | −0.55 | +0.23 |
| Shaman against 2 Marksmen | 0.00 | +0.67: finds the goo |
| Omen against a Big Bad Bull | +0.44 | +0.44 |
| 2 Gorgers against 2 Marksmen | −0.23 | −0.23 |
| Mortar against 2 Quickdraws | −0.40 | −0.46 |
| Pyre against a waiting Horrior | 0.00 | −0.36 |
| Big Bad Bull against 2 Horriors | −0.40 | −0.80 |

So the principle works, this version doesn't yet: two turns are too short (it backs off instead of trading), it samples
too few tiles next to the enemy, and it looks at each option once. A try costs about a second of one core, nearly all of
it for copying the game by replaying its events and for applying moves.

### B3. Worth and counters, without prices (2026-12-30, v0.6.7, data 2b3e53f98a5b)

One worth per unit, fitted to 227 matchups of B1 and B2 (balance.md, "Worth"). On fights left out of the fit it picks
88% of the winners; today's prices pick 61%. Scaled so that the fighters' average stays today's. **In fights only**: a
Horrior's 52 Celestium and 4 Movement aren't in it, and the prototype plays supporters and Gorgers badly, and a Pyre by
its shots alone, so their worth is too low here.

| | Price | Worth in fights (range) | |
|---|---|---|---|
| Horrior | 14 | 36 (31 to 41) | +157% |
| Camou | 11 | 24 (22 to 29) | +118% |
| Big Bad Bull | 14 | 28 (25 to 32) | +101% |
| Surfer, with the Horrior it leaves | 20 | 37 (31 to 45) | +84% |
| Omen | 30 | 32 (29 to 39) | +5% |
| Shaman | 10 | 10 (9 to 12) | −2% |
| Quickdraw | 9 | 8 (8 to 9) | −6% |
| Mummy | 29 | 25 (22 to 28) | −12% |
| Mortar | 16 | 14 (13 to 15) | −14% |
| Marksman | 10 | 8 (7 to 9) | −24% |
| Pyre | 15 | 9 (9 to 12) | −38% |
| Vessel, with 3 Engineers | 40 | 16 (14 to 18) | −61% |
| Gorger | 7 | 3 (2 to 3) | −64% |

**The clearest counters** (better than worth says): Pyre against Horrior +0.67, Surfer +0.41 and Omen +0.39; Shaman
against Horrior +0.38; Quickdraw against Horrior +0.34; Omen against Camou +0.41; Marksman against Pyre +0.33; Horrior
against Big Bad Bull +0.25.

**A lone Horrior** against one faster unit (value of the faster one, best play on both sides):

| | Today | If shooters may shoot after moving |
|---|---|---|
| Pyre | 0.00 | +0.27 |
| Quickdraw | 0.00 | +1.00 |
| Camou | −0.30 | −0.30 |

**A Pyre that never attacks**, only dragging its flames just out of reach: a Horrior that chases it is dead after 7 to 9
turns, the Pyre unhurt (4 of 4 fights). A Horrior that stands still isn't touched, and touches nobody. The draw above is
a bot that only shoots.

(A Shaman gets worse with the same freedom, −0.10 to −0.92: more options can't hurt, so the bot misplays it.)

### B2. Identities, abilities after a move, Celestium (2026-12-30, v0.6.7, data 2b3e53f98a5b)

As B1, by the same prototype with one more tactic (raiding: strike only when it is worth more than what comes back).

**Together or apart** (24 fights a row; the same army as one group, or as three from three sides, against an enemy in
the middle):

| | Together | Apart | Splitting up |
|---|---|---|---|
| 3 Camous against 2 Horriors and a Marksman | −0.44 | −0.13 | **+0.30** |
| 3 Big Bad Bulls against 3 Horriors | −0.48 | −0.70 | −0.22 |
| 3 Big Bad Bulls against Horrior, 2 Marksmen, Mortar | −0.56 | −0.55 | +0.01 |
| 3 Horriors against 3 Big Bad Bulls | 0.00 | +0.02 | +0.02 |
| 3 Horriors and 3 Marksmen against 3 Big Bad Bulls, Camou, Quickdraw | −0.43 | −0.18 | +0.25 |
| 3 Marksmen against 2 Camous and a Quickdraw | −0.65 | −0.86 | −0.22 |

Letting Revelators move on after a strike changed nothing (Camou −0.13 to −0.11 apart, Big Bad Bull −0.70 to −0.61): a
raider has spent its movement on arriving.

**The meta unit** (UEE armies of about 98 Scraps, their average against three Revelator armies; the prototype uses
supporters clumsily):

| 7 Horriors | 5 Horriors, Hawk, Marksman | 3 Horriors, 2 Marksmen, 2 Mortars | 4 Horriors, Vessel | 3 Horriors, 3 Marksmen, Hawk | 2 Horriors, Vessel, 3 Marksmen |
|---|---|---|---|---|---|
| +0.46 | +0.21 | +0.01 | −0.17 | −0.40 | −0.52 |

**Abilities after a move** (value today, and when they may follow any move; uses per fight):

| | Today | After a move | Uses |
|---|---|---|---|
| 4 Big Bad Bulls against 2 Horriors, 3 Marksmen | +0.36 | +0.36 | 0.8 to 3.3 |
| 4 Big Bad Bulls against 4 Horriors | −0.51 | −0.48 | 1.3 to 3.5 |
| 3 Shamans against 4 Marksmen | −0.47 | +0.10 | 2.0 to 3.8 |

**What Celestium speeds up**: 48 things paid for over turns (structures, units, machines, core upgrades, researches; the
Citadel's units always take one turn) and the three weapon buildings, whose leftover Celestium carries over, so they
gain from every point:

| Structure | Rate | UEE builds faster | Revelator builds faster | Weapons per building |
|---|---|---|---|---|
| 1st | 7 to 12 | 32 of 32, 3.8 turns each | 16 of 16, 3.1 turns each | +71% |
| 2nd | 12 to 15 | 32 of 32, 1.2 turns each | 15 of 16, 1.1 turns each | +25% |
| 3rd | 15 to 16 | 4 of 32 | 0 of 16 | +7% |
| 4th | 16 to 17 | 10 of 32 | 5 of 16 | +6% |

For its 12 Scraps the third adds 0.05 melee weapons a turn to each Smith; another Smith, for 11, adds 0.75.

**Whole games by sketch bots** (the original start, research played, TwisterSmall, 18 games of 40 turns, three plans a
side): 16 undecided, the UEE won 2; 0.4 swings a game. From equal incomes the Revelators' bots built a tenth of the
UEE's army, less than a sixth of what the economy search shows they could: the bots are too weak to judge balance by.
One game (attack against attack) had 3 swings in 16 turns.

### B1. First measurements (2026-12-30, v0.6.7, data 2b3e53f98a5b)

Fights and games were played in the real engine by a prototype (a tactical bot looking one action ahead), the economy by
a model that matched the engine turn by turn in the four build orders replayed. **Read with care:** open ground, every
research unlocked in fights, simple tactics, 4 to 12 fights per matchup, armies of one to three kinds, a field that
didn't grow with them.

**Paper against arena** (81 matchups at 40 Scraps): Health times damage picks 55% of the winners, the matchup strength
69%. Two arena runs with other seeds and tactics agree at r = 0.99.

**Value at equal cost** (about 40 Scraps a side; + the Revelators' unit wins):

| | Horrior | Marksman | Surfer | Mortar | Hawk | Engineer | Vessel | Omen | Cannon |
|---|---|---|---|---|---|---|---|---|---|
| Slave | −0.82 | +0.16 | −0.63 | −0.16 | +0.85 | −0.28 | +0.80 | +0.70 | +1.00 |
| Quickdraw | 0.00 | +0.37 | −0.57 | +0.40 | +0.90 | +0.66 | +0.80 | −0.04 | +1.00 |
| Gorger | −0.81 | −0.12 | −0.77 | −0.36 | 0.00 | −0.29 | −0.90 | −0.52 | 0.00 |
| Camou | +0.14 | +0.90 | +0.39 | +0.61 | +0.88 | +0.68 | +0.89 | +0.50 | +1.00 |
| Shaman | −0.39 | −0.15 | −0.42 | +0.51 | +0.65 | +0.04 | +0.72 | +0.50 | +0.98 |
| Pyre | −0.34 | −0.58 | −0.43 | −0.51 | +0.82 | −0.87 | −0.16 | +0.47 | +0.94 |
| Big Bad Bull | −0.36 | +0.87 | +0.33 | +0.67 | +0.96 | +0.84 | +0.98 | +0.76 | +1.00 |
| Mummy | −0.96 | +0.49 | −0.98 | −0.36 | +0.54 | −0.63 | +1.00 | −0.52 | +1.00 |
| Parasite | +0.21 | +0.27 | 0.00 | +0.31 | +0.04 | +0.24 | 0.00 | 0.00 | +0.01 |

A Vessel or a Cannon costs its three Engineers too. The support units (Hawk, Engineer, Parasite) aren't meant to fight
alone: their rows and columns say little.

**Ranged units:**

| | Today | Move, then shoot |
|---|---|---|
| Shooters alone against melee alone, 20 Scraps | −0.46 | −0.29 |
| The same, 45 Scraps | −0.49 | −0.23 |
| Ranged share of the best mix, 56 Scraps, Revelators / UEE | 0% / 0% | 53% / 2% (26% with half the seeds) |
| Ranged share of the best mix, 110 Scraps (three armies a side) | 0% / 0% | 0% / 0% |

Why: melee threatens Movement + 1, so 10 to 12 tiles (the Horrior 5); a shooter may take one step before shooting, so 5
to
8. A lone shooter also sees only 5 tiles, less than Quickdraw's and Marksman's ranges.

**Counters by army size** (value at 15, 30 and 60 Scraps):

| | 15 | 30 | 60 |
|---|---|---|---|
| Quickdraw against Horrior | +0.20 | 0.00 | −0.41 |
| Pyre against Mortar | +0.10 | +0.04 | −0.59 |
| Shaman against Marksman | +0.16 | +0.04 | −0.26 |
| Big Bad Bull against Horrior | −0.32 | −0.40 | −0.51 |
| Gorger against Marksman | −0.50 | −0.33 | −0.12 |

**Power curve** (the original start: Citadel, Leader and 3 Slaves against Battery Core, Marksman and Horrior; the best
army found for each turn, in Scraps, undisturbed, on TwisterSmall's resource distances):

| Turn | 8 | 12 | 16 | 20 | 26 |
|---|---|---|---|---|---|
| Revelators, plus the Leader | 14 | 21 | 42 | 77 | 154 |
| UEE, its two starting units included | 24 | 24 | 66 | 176 | 350 |
| Value of the clash (+ Revelators) | +0.55 | +0.51 | −0.54 | −0.68 | |

The first new fighter in the engine: a Big Bad Bull on turn 5, a Horrior on turn 13 with an early Extractor, 16 without.

**Seats:** the same army in both seats won 128 of 249 times from seat 0 (51%): no advantage found.

**Whole games by bots** (the testing start, no research needs): the UEE won all 98 that ended, whether both sides played
at random, at random with the Leader staying home, or with their fights played by the tactical bot. Keeping the Leader
home only moved the end from about turn 10 to 18. With the original start, 133 of 140 games were undecided after 30
turns: these bots can't judge it. Four more broke off when the peers disagreed (a unit in training using an ability: a
bug of its own).

**TwisterSmall** (50×50): symmetric; 55 Movement between the starts, 64 for a 3×3 unit: 14 turns for a Horrior, 8 for a
Big Bad Bull, 4 for a Slave. 6 Scraps and 4 Celestium spots a side, 2 and 1 of them within 7 Movement.
