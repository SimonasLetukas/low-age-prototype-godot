# Counters

Who beats whom, and what it takes. **[counters.html](counters.html) is the page to look things up in**: pick the unit you
face and see its answers with the fight, the full cost, the turns until they are there and what else they are good against.
(GitHub shows only its source: open the file in a browser.) This page has the findings and the plain tables.

Measured 2026-12-30 (v0.6.8, data f45aaef0fb21), the Big Bad Bull on 2026-12-31 at its new price of 16 Scraps, all of it
before any costs were calculated. To make it anew after changes, about 65 minutes, then the page from the `fights.json`
next to the report it names:

```bash
dotnet run -c Release --project runner/LowAgeBalance -- run counters.json
```

```bash
dotnet run -c Release --project runner/LowAgeBalance -- page <path to fights.json>
```

## Efficiency

What one Scrap of the row's unit is worth in Scraps of the column's: at 2.4 it breaks even against an enemy who spent 2.4
times as much. **Bold**: 2 and more, or 0.5 and less. `>` at least and `<` at most (no cheaper or dearer enemy was tried),
`~` no clear winner, `–` nobody dared. For the UEE unit read it the other way around (0.39 is 1 / 0.39 = 2.6 for the
Ballista).

| | Horrior | Surfer | Marksman | Mortar | Hawk | Engineer | Vessel | Cannon | Ballista | Omen |
|---|---|---|---|---|---|---|---|---|---|---|
| **Leader** | ~1.0 | ~1.0 | **>3.2** | **2.6** | ~1.0 | ~1.0 | ~1.0 | <1.3 | <1.0 | ~1.0 |
| **Slave** | **<0.35** | ~1.0 | ~1.0 | ~1.0 | **2.3** | ~1.0 | 1.8 | **3.3** | ~1.0 | 1.5 |
| **Quickdraw** | ~1.0 | ~1.0 | ~1.0 | 0.70 | ~1.0 | 1.9 | **>2.2** | ~1.0 | **3.3** | ~1.0 |
| **Gorger** | **<0.29** | **<0.29** | ~1.0 | **0.40** | ~1.0 | **<0.43** | <0.57 | <0.51 | **<0.40** | **<0.50** |
| **Camou** | ~1.0 | ~1.0 | >1.8 | **>2.2** | ~1.0 | >1.6 | **>3.6** | **>3.3** | **>3.8** | – |
| **Shaman** | **<0.47** | ~1.0 | ~1.0 | 1.2 | – | ~1.0 | **>4.0** | **2.6** | **2.8** | ~1.0 |
| **Pyre** | – | 0.62 | 0.80 | ~1.0 | ~1.0 | **<0.40** | ~1.0 | **3.4** | 1.4 | 0.70 |
| **Big Bad Bull** | ~1.0 | ~1.0 | **3.0** | 1.8 | **>2.5** | **2.7** | **>5.0** | **4.1** | **0.39** | **2.2** |
| **Mummy** | **<0.48** | **0.33** | 1.4 | 0.88 | **>2.1** | 1.5 | **3.0** | ~1.0 | ~1.0 | ~1.0 |
| **Parasite** | ~1.0 | – | ~1.0 | **>2.3** | – | ~1.0 | – | 0.61 | **<0.27** | ~1.0 |

**What stands out**

| | Scraps × | |
|---|---|---|
| Big Bad Bull | 1.8 to 5.0 and more against 7 of 10 | ~1 against Horrior and Surfer, 0.39 against a Ballista |
| Camou | 1.6 to 3.8 and more against 6 of 10 | loses clearly to nobody; in large battles 0.6 (watch list, B7) |
| Shaman | 2.6 to 4.0 and more against machines | under 0.47 against a Horrior |
| Horrior | 2 to 3.5 and more against Slave, Gorger, Shaman, Mummy | nobody is clearly better than ~1 against it |
| Surfer | 1.6 to 3.5 and more against Pyre, Gorger, Mummy | nobody is clearly better than ~1 against it |
| Gorger | under 0.6 against 8 of 10 | meant for enemies standing together, which nobody does here (watch list, W16) |
| Marksman, Hawk, Vessel, Engineer | each clearly better than 1 against 2 at most | supporters, measured alone |

**On fortifications** one Ballista loses to everyone but Bulls; Infiltration decides on a Bastion
([watch list](../claude/balance-watch-list.md), B9). **An army of Pyres** loses to everything the UEE can bring for the same
price (B8).

## How fights end

Above 0 the row's unit wins: +1 is winning unhurt, 0 is even or nobody dared. In brackets how many of each: the smallest
armies whose Scraps are within 15% of each other, Engineers and a Ballista's tower included. Bold: clearly not even. Four
fights each, no research. Whoever faces a Cannon or a
Ballista may think first, and is made to charge if they stay away. There is only one Leader and he has no price: he
fights about 28 Scraps of each. 208 of the 400 fights were undecided, mostly the ones near 0.

| | Horrior | Surfer | Marksman | Mortar | Hawk | Engineer | Vessel | Cannon | Ballista | Omen |
|---|---|---|---|---|---|---|---|---|---|---|
| **Leader** | −0.14 (1:2) | −0.03 (1:1) | **+0.57** (1:3) | **+0.46** (1:2) | +0.48 (1:1) | +0.22 (1:5) | +0.08 (1:1) | **−0.16** (1:1) | **−0.78** (1:1) | +0.08 (1:1) |
| **Slave** | **−0.61** (4:1) | −0.08 (5:1) | −0.24 (5:2) | −0.25 (4:1) | **+0.75** (5:1) | +0.05 (3:2) | **+0.67** (9:1) | **+1.00** (8:1) | +0.25 (7:1) | **+0.26** (8:1) |
| **Quickdraw** | +0.07 (3:2) | −0.06 (2:1) | −0.23 (1:1) | **−0.36** (2:1) | +0.27 (2:1) | **+0.30** (2:3) | **+0.35** (4:1) | −0.09 (4:1) | **+1.00** (3:1) | −0.06 (4:1) |
| **Gorger** | **−0.73** (2:1) | **−0.80** (3:1) | −0.18 (3:2) | **−0.57** (2:1) | −0.10 (3:1) | **−0.63** (3:4) | **−0.93** (5:1) | **−0.76** (5:1) | **−0.56** (4:1) | **−0.42** (5:1) |
| **Camou** | +0.06 (4:3) | −0.15 (2:1) | **+0.62** (1:1) | **+0.75** (3:2) | +0.50 (2:1) | **+0.59** (1:2) | **+0.91** (4:1) | **+1.00** (3:1) | **+0.79** (5:2) | 0.00 (3:1) |
| **Shaman** | **−0.25** (3:2) | −0.24 (2:1) | +0.02 (1:1) | **+0.18** (3:2) | 0.00 (2:1) | −0.04 (2:3) | **+0.61** (4:1) | **+1.00** (4:1) | **+1.00** (3:1) | +0.42 (4:1) |
| **Pyre** | 0.00 (1:1) | **−0.53** (3:2) | **−0.23** (2:3) | +0.15 (1:1) | +0.31 (3:2) | **−0.77** (2:5) | −0.35 (3:1) | **+0.95** (2:1) | **+0.58** (2:1) | **−0.59** (2:1) |
| **Big Bad Bull** | −0.02 (1:1) | −0.10 (3:2) | **+0.91** (2:3) | **+0.60** (1:1) | **+0.98** (3:2) | **+0.64** (1:3) | **+0.98** (3:1) | **+0.96** (2:1) | **−1.00** (2:1) | **+0.72** (2:1) |
| **Mummy** | **−0.66** (1:2) | **−0.70** (2:3) | **+0.70** (1:3) | **−0.34** (1:2) | **+0.89** (2:3) | **+0.74** (1:5) | **+0.88** (1:1) | +0.28 (1:1) | −0.07 (1:1) | −0.04 (1:1) |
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
| Big Bad Bull | 16 | 81 | Smith | 11 (4) | 13 |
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
