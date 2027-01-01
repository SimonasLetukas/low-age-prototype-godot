# The counter target

Who should beat whom once the balance is where the designer wants it: the reference for every balance decision. **Draft:** it
was [checked for gaps](counter-target-review.md), and the [proposed changes](#proposed-changes) below are waiting for the
designer. This is a copy of the designer's spreadsheet, for reading next to the data. What the data gives today is another
matter: [counters.md](counters.md).

To try changes and see at once which gaps they close or open: [counter-target.html](counter-target.html) (open it in a
browser). After a change here, make it anew:

```bash
dotnet run -c Release --project runner/LowAgeBalance -- target
```

- **Counter** means that either mass vs mass fight is won, or a fight one vs one is cost-efficient.
- What is listed nowhere as a counter can be an even fight, or swing unpredictably (have a high spread) because of positioning, luck and other factors.
- Countered by ***all***: no favourable match-up except the ones it counters. Counters ***all***: every match-up is
  favourable except the ones it is countered by.
- It is a target. Attributes and bonus damage here can differ from `data.json`, which follows later.
- The arena and the bots don't play these fights well enough to say whether a match-up is there already.
- What makes a counter stays out of it, so that it may change freely: a bonus, an ability, armour with low or high Health,
  range, Movement, Initiative, an upgrade ([today's](counter-target-review.md#what-makes-each-counter-work)).
- Upgraded units count, too. Where an upgrade turns a counter around, the unit gets a second row.

| Unit | Counters, Revelators | Countered by, Revelators | Counters, UEE | Countered by, UEE | Attributes | Attack bonus | Notes |
|---|---|---|---|---|---|---|---|
| Leader | *all* | Slave, Camou | *all* | Mortar, Hawk | Celestial | Biological | Single |
| Slave | Leader, Parasite | *all* | Omen | *all* | Biological, Light | Celestial |  |
| Quickdraw | Camou, Pyre | Gorger, Shaman | Mortar, Hawk | Surfer, Marksman | Biological, Light, Ranged | Armoured |  |
| Gorger | Quickdraw | Pyre | Marksman | Vessel | Biological, Light | Biological |  |
| Camou | Leader, Big Bad Bull | Quickdraw | Vessel | Horrior | Biological, Light | Giant |  |
| Shaman | Pyre, Quickdraw | Big Bad Bull | Mortar | Horrior, Marksman | Biological, Light, Ranged | Ranged |  |
| Pyre | Gorger, Mummy | Quickdraw, Shaman | Horrior | Engineer, Omen | Mechanical, Armoured, Ranged | Armoured |  |
| Big Bad Bull | Shaman | Parasite, Camou | Marksman | Mortar, Ballista | Biological, Giant | Light |  |
| Mummy |  | Pyre |  | Mortar | Biological, Armoured | Structure | Siege; includes Roach |
| Parasite | Big Bad Bull | Slave | Horrior, Omen | Hawk | Celestial |  |  |
| Horrior | Camou, Shaman | Pyre, Parasite | Marksman | Mortar, Ballista | Biological, Armoured | Light |  |
| Surfer | Quickdraw | *all* | Marksman | *all* | Biological, Light | Light | Resulting Horrior is not considered in "countered by" |
| Marksman | Quickdraw, Shaman | Gorger, Big Bad Bull | Mortar, Hawk | Horrior, Surfer, Omen | Biological, Light, Ranged | Ranged |  |
| Mortar | Leader, Big Bad Bull, Mummy | Quickdraw, Shaman | Vessel, Horrior | Marksman, Omen | Biological, Armoured, Ranged | Armoured |  |
| Hawk | Leader, Parasite | Quickdraw | Omen | Marksman | Biological, Light | Celestial |  |
| Engineer | Pyre | *all* | Vessel | *all* | Biological, Light | Mechanical |  |
| Vessel | Gorger | Camou | Omen | Mortar, Engineer, Cannon, Ballista | Mechanical, Giant | Biological |  |
| Cannon |  |  | Vessel | *all* | Mechanical, Armoured | Structure | Siege |
| Ballista | Big Bad Bull | *all* | Horrior, Vessel, Omen | *all* | Mechanical, Light, Ranged | Giant | Immobile |
| Omen | Pyre | Slave, Parasite | Marksman, Mortar | Hawk, Vessel, Ballista | Celestial | Biological |  |

## Proposed changes

Not decided yet. Each number can be taken or left on its own; what they close is in [the review](counter-target-review.md).

| # | Unit | Against | Should be | Why |
|---|---|---|---|---|
| 1 | Cannon | *all* Revelators | countered | Nobody but the Leader beats it, though alone it should have no chance |
| 2 | Horrior | Leader | counters | Nothing beats him before turn 14, though the first Horrior should make him run |
| 3 | Horrior | Gorger | counters | Its only answer, the Vessel, comes 27 turns after it. Its blast does 3 of a Horrior's 37 |
| 4 | Surfer | Big Bad Bull | even | Quickdraw and Bull together have no answer. The Horrior a Surfer leaves holds the Bull |
| 5 | Mummy | Vessel | counters (in numbers, with Corrosive Spit) | In large fights nobody beats the Vessel: Camou is good alone only. A spit does 12 of its 60 |
| 6 | Quickdraw | Mortar | even | Every Revelator army that still has no answer has a Quickdraw in it. The Mortar keeps the Shaman as its answer |
| 7 | Surfer | Slave, Engineer, Cannon | counters | Both are countered by all: nobody says who wins. Its bonus hits Light, and it outruns a Cannon |
| 7 | Engineer | Cannon | counters | Its bonus hits Mechanical |
| 7 | Cannon | Ballista | counters | A Ballista can't walk away from the blast |
| 7 | Slave | Engineer, Ballista | even | |
| 7 | Ballista | Surfer, Engineer | even | |
| 8 | Camou | Shaman | counters | Between Revelators, Shaman with Camou or Parasite has no answer. A Shaman does 1 to it |
| 9 | Camou | Leader, Big Bad Bull, Vessel | counters (alone) | Silent Assassin needs no friend within 4 |
| 9 | Gorger | Quickdraw, Marksman | counters (in numbers) | A blast pays when it hits two or more |
| 9 | Mortar | Big Bad Bull | counters (in numbers) | A shell hits every Bull next to its target; alone it lands two before the Bull is there |
| 9 | Mortar | Leader | counters (in numbers, with Piercing Blast) | 50 shells without it, 9 with it |
| 9 | Parasite | Big Bad Bull, Horrior | counters (in numbers) | Whom it possesses needs friends next to it to hit |
| 9 | Quickdraw | Camou | counters (in numbers) | Alone a Camou wins, 3 strikes against 5 actions |
| 9 | Engineer | Vessel | counters (until it fortifies) | 15 strikes before, 60 after |
