# Balance log

What was suspected, measured and changed, and why, the newest first. How it works: [balance.md](balance.md), "The loop".
A number holds only for the version and content it names.

## Watch list

Claims, each of which can turn out wrong. "Level" is the highest level of evidence so far (balance.md, "Evidence").

| # | Claim | Evidence (B1 below) | Level | Next |
|---|---|---|---|---|
| W1 | Ranged units aren't worth building in the open | 0% ranged in the best mix of both factions, at 56 and at 110 Scraps; all five shooters lose to melee at equal cost | 2 | Rule variants side by side: move then shoot, sight at least the range, +1 range, cheaper; on real maps too |
| W2 | "Move, then shoot" alone doesn't fix W1 | 53% ranged for the Revelators at 56 Scraps, the UEE's not settled (2 to 26%), 0% for both at 110 | 2 | Again at 110 with more armies and a larger field |
| W3 | The UEE outgrows the Revelators between turns 12 and 16 | best army by turn 20: 176 Scraps against 77 | 3 | Check with a pressured economy: the model leaves both sides in peace |
| W4 | The Revelators' early edge is their Leader, whom they lose with | turn 12: +0.51 with the Leader, −0.52 without | 3 | Intended? (identity, balance.md) |
| W5 | The opening isn't a choice: economy first, always | in every opening within 10% of the best, at least two of the first three purchases are income | 3 | Decide what an army or tech opening should win |
| W6 | The third Celestium structure buys nothing | rate 15 to 16: 1 of 12 UEE builds a turn faster, 0 of 10 Revelator ones | 3 | Another diminishing step (5, 4, 3, 2), or costs off the breakpoint |
| W7 | The testing start favours the UEE | bots: 98 to 0 in the games that ended, in three ways of playing | 4 | Measure the real start instead (plan, step 1) |
| W8 | Counters fade as armies grow | Quickdraw against Horrior: +0.20 with 2 against 1, −0.41 with 7 against 4 | 2 | Decide which counters should hold in large armies |
| W9 | The Horrior is the best fighter per Scrap | at 40 Scraps only Camou and Parasite beat it, Quickdraw draws | 2 | Is its price in time enough? 52 Celestium, 14 turns to cross the map |
| W10 | No resource is worth meeting for | TwisterSmall: all 12 Scraps and 8 Celestium spots are nearer to one start | 1 | A map with contested spots |

## Changes

None yet. An entry:

```
### C1. <what changed> (<date>, <game version>, data <hash before> to <hash after>)
Why: W<n>, and what it rested on.
Change: <before> to <after>.
Expected: <which number moves, from what to what>.
Result: <what it did, and what else moved in the suite>.
Status: to be played | kept | reverted.
```

## Baselines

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
