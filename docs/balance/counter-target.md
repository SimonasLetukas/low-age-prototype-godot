# The counter target

Who should beat whom once the balance is where the designer wants it: the reference for every balance decision. It is the
designer's diagram of 2027-01-01, newer than the spreadsheet it began as. **Draft:** it is [checked for
gaps](counter-target-review.md), and the [proposed changes](#proposed-changes) below are waiting for the designer. What the data
gives today is another matter: [counters.md](counters.md).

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
| Leader | *all* | Slave, Camou | Marksman, Engineer, Vessel, Cannon, Omen | Mortar, Hawk | Celestial | Biological | Single |
| Slave | Leader, Parasite | *all* | Omen | Horrior, Surfer, Marksman, Mortar, Hawk, Vessel | Biological, Light | Celestial |  |
| Quickdraw | Camou, Pyre | Gorger, Shaman | Hawk, Engineer, Cannon, Ballista | Surfer, Marksman | Biological, Light, Ranged | Armoured |  |
| Gorger | Quickdraw | Pyre | Marksman, Engineer | Horrior, Vessel | Biological, Light | Biological |  |
| Camou | Leader, Big Bad Bull | Quickdraw | Engineer, Vessel, Cannon, Ballista | Horrior | Biological, Light | Giant |  |
| Shaman | Quickdraw, Pyre | Big Bad Bull | Mortar, Engineer, Cannon, Ballista | Horrior, Surfer, Omen | Biological, Light, Ranged | Ranged |  |
| Pyre | Gorger, Mummy | Quickdraw, Shaman | Horrior, Surfer, Hawk, Cannon, Ballista | Engineer, Omen | Mechanical, Armoured, Ranged | Armoured |  |
| Big Bad Bull | Shaman | Camou, Parasite | Marksman, Hawk, Engineer, Cannon | Mortar, Ballista | Biological, Giant | Light |  |
| Mummy |  | Pyre | Engineer, Vessel, Ballista | Surfer, Mortar | Biological, Armoured | Structure | Siege; includes Roach |
| Parasite | Big Bad Bull | Slave | Horrior, Surfer, Omen | Hawk | Celestial |  |  |
| Horrior | Slave, Gorger, Camou, Shaman | Pyre, Parasite | Marksman | Mortar, Ballista | Biological, Armoured | Light |  |
| Surfer | Slave, Quickdraw, Shaman, Mummy | Pyre, Parasite | Marksman, Hawk | Mortar, Omen | Biological, Light | Light | Resulting Horrior is not considered in "countered by" |
| Marksman | Slave, Quickdraw | Leader, Gorger, Big Bad Bull | Mortar, Ballista | Horrior, Surfer, Omen | Biological, Light, Ranged | Ranged |  |
| Mortar | Leader, Slave, Big Bad Bull, Mummy | Shaman | Horrior, Surfer, Vessel | Marksman, Omen | Biological, Armoured, Ranged | Armoured |  |
| Hawk | Leader, Slave, Parasite | Quickdraw, Pyre, Big Bad Bull | Omen | Surfer | Biological, Light | Celestial |  |
| Engineer | Pyre | Leader, Quickdraw, Gorger, Camou, Shaman, Big Bad Bull, Mummy | Vessel, Cannon, Ballista | *all* | Biological, Light | Mechanical |  |
| Vessel | Slave, Gorger | Leader, Camou, Mummy |  | Mortar, Engineer, Cannon, Ballista | Mechanical, Giant | Biological |  |
| Cannon |  | Leader, Quickdraw, Camou, Shaman, Pyre, Big Bad Bull | Vessel, Ballista | *all* | Mechanical, Armoured | Structure | Siege |
| Ballista | Big Bad Bull | Quickdraw, Camou, Shaman, Pyre, Mummy | Horrior, Vessel, Omen | Marksman, Engineer, Cannon | Mechanical, Light, Ranged | Giant | Immobile |
| Omen | Shaman, Pyre | Leader, Slave, Parasite | Surfer, Marksman, Mortar | Hawk, Ballista | Celestial | Biological |  |

## Proposed changes

Not decided yet, what matters most first. Each number can be taken or left on its own; what they close is in [the
review](counter-target-review.md). 1 to 7 are settled.

| # | Unit | Against | Should be | Why |
|---|---|---|---|---|
| 10 | Pyre | Hawk | even | The Hawk is the only answer to the Parasite, and next to a Pyre it isn't one any more. Leaves 1 of 4 armies without an answer |
| 11 | Parasite | Surfer | even | Closes the last one: Shaman, Bull and Parasite. The first hit kills the hoverboard and hurts the Parasite as much, and the Horrior is left |
| 8 | Camou | Shaman | counters | Between Revelators, Shaman with Camou or Parasite has no answer. A Shaman does 1 to it |
| 9 | Camou | Leader, Big Bad Bull, Vessel | counters (alone) | Silent Assassin needs no friend within 4 |
| 9 | Gorger | Quickdraw, Marksman | counters (in numbers) | A blast pays when it hits two or more |
| 9 | Mortar | Big Bad Bull | counters (in numbers) | A shell hits every Bull next to its target; alone it lands two before the Bull is there |
| 9 | Mortar | Leader | counters (in numbers, with Piercing Blast) | 50 shells without it, 9 with it |
| 9 | Mummy | Vessel | counters (in numbers, with Corrosive Spit) | 15 bites without it, 5 spits with it |
| 9 | Parasite | Big Bad Bull, Horrior | counters (in numbers) | Whom it possesses needs friends next to it to hit |
| 9 | Quickdraw | Camou | counters (in numbers) | Alone a Camou wins, 3 strikes against 5 actions |
| 9 | Engineer | Vessel | counters (until it fortifies) | 15 strikes before, 60 after |
