# Gaps in the counter target

The question to the [counter target](counter-target.md): is there an army without an answer? First asked of the designer's
spreadsheet, then of the diagram the designer made of it, both on 2027-01-01. To tick changes and see what stays open:
[counter-target.html](counter-target.html).

*No answer* means: every unit that beats one of them loses to another of them.

## In numbers

| | The spreadsheet | The diagram | With [changes](counter-target.md#proposed-changes) 10 and 11 |
|---|---|---|---|
| Revelator armies without an answer, of 175 (1 to 3 kinds of unit) | 12 | 4 | 0 |
| UEE armies without one, of 175 | 1 | 0 | 0 |
| The same in small fights, Revelators | 12 | 12 | 3 |
| Fewest kinds without an answer, Revelators | 2, in turn 13 | 3, in turn 15 | 4, in turn 17 |
| Fewest kinds, UEE | 6, in turn 37, besides the Cannon alone | 4, in turn 31, or 5, in turn 19 | the same |
| Ahead, all fights alike | Revelators 0.07 | Revelators 0.05 | nobody |
| Ahead in large fights | nobody | Revelators 0.03 | UEE 0.02 |
| Ahead in small fights | Revelators 0.07 | Revelators 0.08 | Revelators 0.06 |

*Ahead* is how much the better side wins by when both bring their best mix: 0 is even, 1 would be winning every pair. For the
spreadsheet it is counted with change 1, as an army of Cannons alone is otherwise always even. Large and small fights are
counted with the conditions of change 9. Turns are the first possible ones, as in [counters.md](counters.md).

With both changes, large fights lean to the UEE and small ones to the Revelators, as the [identities](identities.md) want it.

## The first nine changes

| Change | In the diagram | Still needed |
|---|---|---|
| 1. Every Revelator beats the Cannon | Quickdraw, Camou, Shaman, Pyre and Bull do, besides the Leader | no, they are enough |
| 2. Horrior beats the Leader | even | no: with 10 and 11 beating him closes nothing more. Nothing beats him before turn 14, but the first Horrior holds him |
| 3. Horrior beats the Gorger | yes | no |
| 4. Surfer even with the Bull | yes | no |
| 5. Mummy beats the Vessel | yes, without the condition | no, the condition is in 9 |
| 6. Quickdraw even with the Mortar | yes | no |
| 7. Pairs nobody decided | all decided; the Engineer beats the Ballista | no |
| 8. Camou beats the Shaman | not changed | yes, between Revelators: nothing beats Shaman with Camou, or Shaman with Parasite |
| 9. Conditions in brackets | not changed | yes: without them large and small fights can't be told apart |

## What is left

Four Revelator armies: Shaman, Bull and Parasite; Shaman, Pyre and Parasite; Camou, Pyre and Parasite; Leader, Shaman and Pyre.

- The Hawk is the only answer to the Parasite and one of two to the Leader. In the diagram a Pyre and a Bull beat it, before
  only the Quickdraw did.
- **10, Pyre even with the Hawk,** leaves one of the four. Nothing closes all four without it: of 9,969 pairs of changes six
  do, and it is in each of them.
- **11, Parasite even with the Surfer,** closes the last one. It is what is left of the Surfer's old "countered by all".
  Afterwards only the Pyre beats a Surfer.
- Instead of 11: Shaman even with the Ballista, which shoots 9 tiles to its 4. The Surfer keeps two answers, but the Revelators
  stay ahead by 0.03, by 0.02 in large fights.
- That the Bull beats the Hawk should stay: otherwise Surfer, Hawk and Omen have no answer.

**What stays open with both:**

- In small fights Leader, Quickdraw and Pyre; Leader, Pyre and Bull; Pyre, Bull and Parasite. All of it because a lone Mortar
  beats neither the Bull nor the Leader.
- One answer only: Camou (Horrior), Parasite (Hawk, 4 turns after it), Surfer (Pyre, 7 turns after it), Mortar (Shaman).
- Between Revelators, the Leader with Quickdraws; both sides have it. Between UEE nothing.

## What holds

- **No contradictions:** wherever two rows name each other, they agree.
- **The core is one wheel**, each beaten by the next, the factions taking turns: Horrior, Pyre, Omen, Parasite, Hawk, Quickdraw,
  Marksman, Gorger, Vessel, Camou, and back to the Horrior. It is the same in the spreadsheet and in the diagram.

## Counters that lack something to work

Eight so far. Strikes to kill against strikes to die, with the spreadsheet's traits and bonuses and today's amounts.

| Counter | Now | What would do |
|---|---|---|
| Hawk, Leader | 17 against 2 | a bonus of 12, not 3: 5 |
| Hawk, Omen | 5 against 1 | the same: 2, and the Hawk strikes first |
| Camou, Big Bad Bull | 3 against 2, alone | a bonus of 12, not 4: 2 |
| Camou, Leader | 6 against 2, alone | its bonus went from Armoured to Giant. If he is Giant (he stands on 2×2): 4 |
| Mortar, Leader | 50 against 2 | he is no longer Armoured. With Piercing Blast: 9. Armoured again: 5 |
| Quickdraw, Camou | 5 against 3 | its bonus went from Light to Armoured. With Light: 3 |
| Shaman, Cannon | 38 against 1 | the Cannon is no longer Ranged. Ranged again: 5 |
| Cannon, Vessel | 4 blasts, each shown a turn ahead | it walks away. Leave it out: three others beat the Vessel |

**Rare traits make counters, common ones don't.** Celestial are 3 of the 20 units and Giant 2, so a large bonus against them
hits nobody else. Biological are 13 and Light 10: a bonus against them is strength against everybody, also against those who
should win. The Vessel's hits Camou, Mummy, Mortar and Engineer; the Omen's hits Hawk and Slave.

## Upgrades

By the designer's rule (beaten before, no longer after) two units would get a second row: the Mortar for the Leader and,
between UEE, the Vessel for the Engineer. As it is one match-up each, a condition in brackets says the same with less to
keep up. Two more are to decide.

| Upgrade | What it does to the target |
|---|---|
| Piercing Blast (Mortar) | He beats it before, it beats him after: 50 shells, then 9. *Condition* |
| Corrosive Spit (Roach) | Lets it beat the Vessel: 15 bites, then 5 spits. *Condition* |
| Fortify (Vessel) | Engineers beat it before, not after: 15 strikes, then 60. Mortars need 10 shells, then 20, with Piercing Blast 8. *Condition* |
| Phantom Menace (Pyre) | *To decide:* the flames come to whoever stands still, 4 of an Engineer's 12 a turn. Does the Engineer still beat it? |
| Cripple (Quickdraw) | *To decide:* a Horrior moves 2, not 4, and takes twice the shots. From even to beaten? |
| Health Kit (Hawk) | Nothing: three Quickdraws do 18 of a Hawk's 14 in one turn, before anything heals. Cripple counts for what the Hawks keep alive |
| Disease (Gorger) | Nothing: 3 and then 1 a turn of a Horrior's 37, and the Vessel can't catch it |
| Infiltration (Camou), Leap of Hunger (Mummy) | Nothing in the open; they reach walls |
| Mount (Horrior) | Has its row: the Surfer |

## Who catches whom

Of the UEE's 17 counters to Revelators in the list below 9 are slower than what they beat, of the Revelators' 14 only 3. So the
UEE holds places and the Revelators choose the fight, as the identities want it. It also means that nothing that beats a
Camou, Bull, Parasite or Gorger can catch one that raids: its answer has to stand there already.

## Not in the target

- **Walls.** On high ground melee needs a way up. The Gorger's blast, everything ranged and Camou with Infiltration still
  reach a unit there, but both answers to the Omen (Slave, Parasite) don't.
- **Structures** have no row, though hubs and supply lines decide games; only the bonuses of Mummy and Cannon say anything.
- **Who stands in front.** To Marksmen behind Horriors, Gorger and Bull have to get through first. That is for the single
  scenarios.
- The Surfer's note says that the Horrior it leaves doesn't count. In the diagram it seems to: of the Revelators only those
  beat a Surfer who beat a Horrior, too.

## How much to write down

The target stays as it is: who beats whom. One addition pays off: a condition in brackets where a counter holds only *alone*,
only *in numbers* or only with an upgrade (change 9). It is the only detail that decides whether an army has an answer. How a
counter works stays out, in the list below, so that abilities can change freely.

## What makes each counter work

Today's abilities and numbers, with the spreadsheet's traits and bonuses. *Kills in / dies in*: actions, both unhurt and alone;
what isn't a strike (flames, the grasp, areas) isn't in it. Left out: what the Leader beats (bonus against Biological, 50 Health,
Ranged Armour 5), and whoever else beats Slave, Engineer, Cannon and Ballista, who are soft, or can hardly move.

**Between the factions**

| | beats | by | kills in / dies in | only |
|---|---|---|---|---|
| Slave | Omen | bonus (Celestial); 9 Slaves for its price; Movement 14 against 10 | 7 / 1 |  |
| Quickdraw | Hawk | range: the Hawk only has a knife; Cripple stops what it heals | 3 / 7 |  |
| Gorger | Marksman | bonus (Biological); the blast hits everyone next to it | 2 / 2 | in numbers |
| Camou | Vessel | bonus (Giant); Silent Assassin | 8 / 2 | alone |
| Shaman | Mortar | bonus (Ranged); goo takes 4 of its range | 2 / 3 |  |
| Shaman | Cannon | **nothing yet** | 38 / 1 |  |
| Pyre | Horrior | bonus (Armoured); Movement 11 against 4; flames | 3 / 3 |  |
| Pyre | Surfer | one shot kills the hoverboard, flames and range the Horrior left | 1 / 6 |  |
| Pyre | Hawk | range 5 against a knife | 3 / 11 |  |
| Big Bad Bull | Marksman | bonus (Light); 40 Health against shots of 4 | 1 / 10 |  |
| Big Bad Bull | Hawk | bonus (Light): one strike | 1 / 20 |  |
| Mummy | Vessel | Corrosive Spit: 12 of its 60 | 60 / 4 | in numbers, with Corrosive Spit |
| Parasite | Horrior | Paralysing Grasp: too slow to get away, it strikes its neighbours | 37 / 5 | in numbers |
| Parasite | Surfer | hardly: the first hit kills the hoverboard and hurts the Parasite, too | 4 / 9 |  |
| Parasite | Omen | Paralysing Grasp: its 20 damage hits its own side | 25 / 4 |  |
| Horrior | Gorger | bonus (Light): one strike; armour: a blast does 3 of its 37 | 1 / 13 |  |
| Horrior | Camou | bonus (Light); Melee Armour 3 against claws of 6 | 2 / 13 |  |
| Horrior | Shaman | bonus (Light); armour: a grenade does 1 to it | 2 / 37 |  |
| Surfer | Slave | bonus (Light): one strike; Initiative 30 against 20 | 1 / 4 |  |
| Surfer | Quickdraw | bonus (Light); Initiative 30 against 18; Movement 11 against 8; leaves a Horrior | 2 / 1 |  |
| Surfer | Shaman | bonus (Light); Initiative 30 against 19; leaves a Horrior, to whom it does 1 | 3 / 2 |  |
| Surfer | Mummy | Movement 11 gets it past the Roaches; leaves a Horrior, to whom a Mummy does 1 | 8 / 2 |  |
| Marksman | Quickdraw | bonus (Ranged); range 7 against 6 | 2 / 3 |  |
| Mortar | Leader | **nothing yet** | 50 / 2 | in numbers, with Piercing Blast |
| Mortar | Big Bad Bull | a shell hits every Bull next to its target | 5 / 3 | in numbers |
| Mortar | Mummy | bonus (Armoured); range 5; a shell kills the Roaches around it, too | 3 / 10 |  |
| Hawk | Leader | **too little yet**: bonus (Celestial) | 17 / 2 |  |
| Hawk | Parasite | bonus (Celestial), which hardly hurts the friend under the Parasite | 8 / 14 |  |
| Engineer | Pyre | bonus (Mechanical); 2 Engineers for its price | 5 / 3 |  |
| Vessel | Gorger | bonus (Biological); armour: a blast does 1 of its 60, and half to its friends | 1 / 60 |  |
| Ballista | Big Bad Bull | bonus (Giant); range 9, out of its reach on the tower | 3 / 2 |  |
| Omen | Shaman | bonus (Biological): one strike up close; a grenade does 1 to it | 1 / 25 |  |
| Omen | Pyre | Rendition: hurts it from 7 away, wherever it runs | 3 / 5 |  |

**Between Revelators**

| | beats | by | kills in / dies in | only |
|---|---|---|---|---|
| Slave | Leader | bonus (Celestial); 12 Slaves fit around him | 25 / 1 |  |
| Slave | Parasite | bonus (Celestial); 5 Slaves for its price | 9 / 6 |  |
| Quickdraw | Camou | **hardly anything yet**: range 6, and Silent Assassin is off in a group | 5 / 3 | in numbers |
| Quickdraw | Pyre | bonus (Armoured); range 6 against 5 | 3 / 3 |  |
| Gorger | Quickdraw | bonus (Biological); the blast | 3 / 2 | in numbers |
| Camou | Leader | **nothing yet** | 17 / 2 | alone |
| Camou | Big Bad Bull | **too little yet**: bonus (Giant); Silent Assassin | 5 / 2 | alone |
| Shaman | Quickdraw | bonus (Ranged); goo; Ranged Armour 1 against shots of 3 | 2 / 5 |  |
| Shaman | Pyre | bonus (Ranged); goo | 2 / 4 |  |
| Pyre | Gorger | flames: 3 of its 7 Health a tile; Movement 11 against 9 | 2 / 11 |  |
| Pyre | Mummy | bonus (Armoured); Movement 11 against 4; one flame kills a Roach | 3 / 11 |  |
| Big Bad Bull | Shaman | bonus (Light); 40 Health against 2 damage | 2 / 20 |  |
| Parasite | Big Bad Bull | Paralysing Grasp | 40 / 6 | in numbers |

**Between UEE**

| | beats | by | kills in / dies in | only |
|---|---|---|---|---|
| Horrior | Marksman | bonus (Light); armour: a shot does 3 to it, 1 in formation | 1 / 13 |  |
| Surfer | Marksman | bonus (Light); Initiative 30 against 17; leaves a Horrior | 2 / 1 |  |
| Surfer | Hawk | bonus (Light); leaves a Horrior | 2 / 2 |  |
| Marksman | Mortar | bonus (Ranged); range 7 against 5 | 3 / 2 |  |
| Mortar | Horrior | bonus (Armoured); range 5 against Movement 4 | 3 / 3 |  |
| Mortar | Surfer | one shell for the hoverboard, and bonus (Armoured) against the Horrior left | 1 / 5 |  |
| Mortar | Vessel | a shell hits several in its field, and it takes half of each hit; Piercing Blast | 10 / 3 |  |
| Hawk | Omen | **too little yet**: bonus (Celestial); Initiative 45 against 13 | 5 / 1 |  |
| Engineer | Vessel | bonus (Mechanical); 6 Engineers for its price | 15 / 2 | until it fortifies |
| Engineer | Ballista | bonus (Mechanical); has to get up to it | 4 / 2 |  |
| Cannon | Vessel | **nothing yet** | 4 / 38 |  |
| Cannon | Ballista | it can't walk away from the blast | 2 / 7 |  |
| Ballista | Horrior | range 9 against Movement 4, out of its reach on the tower | 5 / 2 |  |
| Ballista | Vessel | bonus (Giant); range 9 | 5 / 12 |  |
| Ballista | Omen | range 9 against 4, Rendition 7 | 4 / 3 |  |
| Omen | Surfer | bonus (Biological): one strike | 1 / 7 |  |
| Omen | Marksman | bonus (Biological) | 1 / 9 |  |
| Omen | Mortar | bonus (Biological) | 2 / 4 |  |

## How it was checked

Each pair counts 1, 0 or −1, nothing else. All 175 armies of 1 to 3 kinds a side; the best mixes solved exactly as a matrix game.
Counters aren't all equally strong: with a strength drawn between half and one and a half for each, 400 times, the diagram
leans to the Revelators in 95%, with changes 10 and 11 in 45%. The strikes are the game's own damage rules. The Leader never
counts as an answer, since there is only one.
