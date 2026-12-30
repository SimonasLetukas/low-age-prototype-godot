# Counters

Who beats whom, and what it takes. **[counters.html](counters.html) is the page to look things up in**: pick the unit you
face and see its answers with the fight, the full cost, the turns until they are there and what else they are good against.
(GitHub shows only its source: open the file in a browser.) This page has the findings and the plain tables.

Measured 2026-12-30 (v0.6.8, data 1c24318090cb, before any costs were calculated). To make it anew after changes, about
25 minutes, then the page from the `fights.json` next to the report it names:

```bash
dotnet run -c Release --project runner/LowAgeBalance -- run counters.json
```

```bash
dotnet run -c Release --project runner/LowAgeBalance -- page <path to fights.json>
```

## Where an answer is missing

1. **Big Bad Bull:** nothing the UEE can bring along beats it for the same price; a Horrior holds it off, a Surfer comes
   closest. A **Ballista** on its tower does: thinking Bulls stayed away from it in every fight, and two made to charge died
   without hurting it. The Bull needs a Smith only and is there in 13 turns; the first Ballista takes 31.
2. **Camou:** nothing of the UEE clearly beats it in a small fight, not even the Ballista. In large battles it stops paying
   ([watch list](../claude/balance-watch-list.md), B7), as intended.
3. **Surfer:** no Revelator clearly beats it. The Quickdraw is strong against Light, but the Horrior that drops off stays.
4. **Horrior standing its ground:** nobody clearly gets it out of the way. When it marches, a Pyre beats it
   ([watch list](../claude/balance-watch-list.md), B6), for about twice its Celestium.
5. **UEE units with few prey:** the Marksman clearly beats only the Pyre, the Vessel only the Gorger, the Hawk nobody. They
   are meant to work in company, but the UEE decides turns ahead, so a unit good against one thing is a bigger risk there
   than for Revelators.

**What stands out besides**

- **The Ballista** loses to shooters (Shaman, Quickdraw, Pyre) and to Camous that keep apart: Silent Assassin tears the
  tower down faster with every strike, and the Ballista falls with it. As a clump they lose. Infiltration doesn't help
  there: it needs an unoccupied high ground tile, and a Watchtower has only the one the Ballista stands on.
- **The Cannon** beats Gorger, Parasite and the Leader, and loses to whatever thinks before it comes.
- **The Engineer**, with his bonus against Mechanical, beats Pyres for the same price: five of him cost as much as two.
- **The Leader** is strong against shooters (Marksman, Mortar), about even with everything else that moves, and should stay
  away from Cannon and Ballista.

**An army of Pyres** loses to everything the UEE can bring for the same price: 3 Pyres against 2 Surfers (they lose 30
Scraps for 9), a Horrior and 3 Marksmen (23 for 7), 4 Marksmen (13 for 8), 3 Horriors (13 for 9).

## How fights end

Above 0 the row's unit wins: +1 is winning unhurt, 0 is even or nobody dared. In brackets how many of each: the smallest
armies whose Scraps are within 15% of each other, Engineers and a Ballista's tower included. Bold: clearly not even. Four
fights each, no research. Whoever faces a Cannon or a
Ballista may think first, and is made to charge if they stay away. There is only one Leader and he has no price: he
fights about 28 Scraps of each. 217 of the 400 fights were undecided, mostly the ones near 0.

| | Horrior | Surfer | Marksman | Mortar | Hawk | Engineer | Vessel | Cannon | Ballista | Omen |
|---|---|---|---|---|---|---|---|---|---|---|
| **Leader** | −0.14 (1:2) | −0.03 (1:1) | **+0.57** (1:3) | **+0.46** (1:2) | +0.48 (1:1) | +0.31 (1:5) | +0.08 (1:1) | **−0.16** (1:1) | **−0.78** (1:1) | +0.08 (1:1) |
| **Slave** | **−0.61** (4:1) | −0.08 (5:1) | −0.24 (5:2) | −0.25 (4:1) | **+0.75** (5:1) | 0.00 (3:2) | **+0.67** (9:1) | **+1.00** (8:1) | +0.25 (7:1) | +0.22 (8:1) |
| **Quickdraw** | +0.07 (3:2) | −0.06 (2:1) | −0.23 (1:1) | **−0.36** (2:1) | +0.27 (2:1) | **+0.39** (2:3) | **+0.35** (4:1) | −0.09 (4:1) | **+1.00** (3:1) | −0.18 (4:1) |
| **Gorger** | **−0.73** (2:1) | **−0.78** (3:1) | −0.02 (3:2) | −0.38 (2:1) | −0.01 (3:1) | **−0.33** (3:4) | **−0.76** (5:1) | **−0.76** (5:1) | **−0.56** (4:1) | −0.19 (5:1) |
| **Camou** | −0.12 (4:3) | −0.16 (2:1) | **+0.78** (1:1) | **+0.89** (3:2) | **+0.67** (2:1) | **+0.64** (1:2) | **+0.91** (4:1) | **+1.00** (3:1) | **+0.74** (5:2) | 0.00 (3:1) |
| **Shaman** | **−0.25** (3:2) | −0.24 (2:1) | +0.02 (1:1) | **+0.18** (3:2) | 0.00 (2:1) | −0.14 (2:3) | **+0.61** (4:1) | **+1.00** (4:1) | **+1.00** (3:1) | **−0.30** (4:1) |
| **Pyre** | 0.00 (1:1) | **−0.53** (3:2) | **−0.23** (2:3) | +0.15 (1:1) | **+0.51** (3:2) | **−0.80** (2:5) | −0.35 (3:1) | **+0.95** (2:1) | **+0.58** (2:1) | **−0.48** (2:1) |
| **Big Bad Bull** | −0.02 (1:1) | −0.14 (3:2) | **+0.79** (2:3) | **+0.59** (1:1) | **+0.72** (3:2) | **+0.82** (2:5) | **+0.99** (3:1) | **+1.00** (3:1) | **−1.00** (2:1) | **+0.75** (3:1) |
| **Mummy** | **−0.66** (1:2) | **−0.75** (2:3) | **+0.71** (1:3) | **−0.34** (1:2) | **+0.92** (2:3) | **+0.85** (1:5) | **+0.88** (1:1) | +0.28 (1:1) | −0.07 (1:1) | +0.02 (1:1) |
| **Parasite** | +0.07 (2:3) | 0.00 (1:1) | +0.25 (1:2) | **+0.34** (2:3) | +0.01 (1:1) | +0.07 (1:4) | +0.01 (2:1) | **−0.43** (2:1) | **−1.00** (1:1) | +0.03 (2:1) |

How far to trust it: the bot doesn't play the Pyre's flames, the Mortar's reload and the Vessel's Fortify as they are
meant ([watch list](../claude/balance-watch-list.md)), so those are probably better than here. A Hawk and a Vessel are
measured alone, which is not what they are for. The Radar has no attack and isn't in it.

## What it takes

With 12 Celestium a turn. **Full cost** counts weapons at the Celestium they take to make, the Engineers a machine needs
and the tower under a Ballista. **In the fight** is from the decision, with everything it needs standing, to 25 tiles away
(Cannon and Ballista: until they stand); in brackets with the weapons, Engineers or tower already there. **First** is the
turn of the first one when nothing stands yet.

| | Scraps | Celestium | Needs | In the fight | First |
|---|---|---|---|---|---|
| Slave | 4 | 21 | Smith | 5 (3) | 8 |
| Quickdraw | 9 | 51 | Fletcher | 10 (5) | 13 |
| Gorger | 7 | 41 | Smith | 8 (4) | 10 |
| Camou | 11 | 71 | Smith, Alchemy | 8 (4) | 14 |
| Shaman | 10 | 86 | Fletcher, Alchemy | 10 (5) | 15 |
| Pyre | 15 | 101 | Fletcher | 13 (4) | 17 |
| Big Bad Bull | 14 | 81 | Smith | 11 (4) | 13 |
| Mummy | 29 | 151 | Alchemy | 21 (8) | 23 |
| Parasite | 21 | 151 | Smith, Fletcher, Alchemy | 9 (4) | 15 |
| Horrior | 14 | 52 | Military Base | 12 | 10 |
| Surfer | 20 | 52 | Military Base, Fusion Core Upgrade | 8 | 10 |
| Marksman | 10 | 60 | Military Base | 8 | 10 |
| Mortar | 16 | 100 | Military Base, Fusion Core Upgrade | 13 | 14 |
| Hawk | 20 | 50 | Military Base, Fusion Core Upgrade, Celestium Core Upgrade | 9 | 19 |
| Engineer | 6 | 55 | Fusion Core Upgrade, Factory | 9 | 16 |
| Vessel | 40 | 264 | Fusion Core Upgrade, Factory, Celestium Core Upgrade | 28 (14) | 37 |
| Cannon | 36 | 285 | Fusion Core Upgrade, Factory, Engineer | 24 (10) | 40 |
| Ballista | 28 | 231 | Fusion Core Upgrade, Factory, Engineer | 15 (9) | 31 |
| Omen | 35 | 110 | Fusion Core Upgrade, Celestium Core Upgrade, Laboratory | 13 | 31 |

## Strikes to kill

Strikes the row's unit needs to kill the column's / the column's needs to kill the row's, with the better attack, both
unhurt and alone. It knows armour and bonuses, but no ability, range, speed, numbers or whether a tower is in the way.

| | Horrior | Surfer | Marksman | Mortar | Hawk | Engineer | Vessel | Cannon | Ballista | Omen |
|---|---|---|---|---|---|---|---|---|---|---|
| **Leader** | 5 / 5 | 1 / 13 | 1 / 50 | 2 / 5 | 2 / 10 | 2 / 50 | 20 / 50 | 10 / 4 | 5 / 13 | 7 / 6 |
| **Slave** | 37 / 1 | 4 / 1 | 11 / 2 | 20 / 1 | 14 / 2 | 12 / 6 | 60 / 3 | 38 / 1 | 24 / 1 | 25 / 1 |
| **Quickdraw** | 19 / 2 | 1 / 2 | 3 / 2 | 7 / 2 | 3 / 7 | 3 / 13 | 60 / 13 | 38 / 1 | 6 / 2 | 13 / 1 |
| **Gorger** | 13 / 1 | 1 / 3 | 2 / 2 | 4 / 1 | 3 / 7 | 3 / 7 | 60 / 7 | 19 / 1 | 8 / 1 | 13 / 1 |
| **Camou** | 6 / 3 | 1 / 3 | 2 / 7 | 3 / 3 | 3 / 7 | 3 / 19 | 15 / 10 | 5 / 1 | 4 / 3 | 5 / 1 |
| **Shaman** | 37 / 2 | 2 / 5 | 2 / 3 | 2 / 2 | 7 / 9 | 12 / 18 | 60 / 18 | 5 / 1 | 3 / 3 | 3 / 1 |
| **Pyre** | 3 / 3 | 1 / 3 | 3 / 4 | 2 / 3 | 3 / 11 | 3 / 5 | 15 / 3 | 4 / 2 | 5 / 3 | 5 / 3 |
| **Big Bad Bull** | 8 / 5 | 1 / 10 | 2 / 10 | 3 / 5 | 2 / 20 | 2 / 40 | 5 / 40 | 6 / 2 | 3 / 3 | 4 / 3 |
| **Mummy** | 37 / 5 | 2 / 5 | 4 / 10 | 10 / 5 | 5 / 13 | 6 / 39 | 60 / 20 | 19 / 2 | 8 / 5 | 13 / 2 |
| **Parasite** | 37 / 5 | 4 / 5 | 11 / 12 | 20 / 6 | 14 / 8 | 12 / 36 | 60 / 36 | 38 / 2 | 24 / 5 | 25 / 4 |
