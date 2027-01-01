# The counter target

Who should beat whom once the balance is where the designer wants it. **Draft** (the designer, 2027-01-01): it is checked
for gaps first ([the plan](../claude/balance-plan.md), step 11), then it becomes the reference for every balance decision.
This is a copy of the designer's spreadsheet, for reading next to the data. What the data gives today is another matter:
[counters.md](counters.md).

- **Counter** means that either mass vs mass fight is won, or a fight one vs one is cost-efficient.
- What is listed nowhere as a counter can be an even fight, or swing unpredictably (have a high spread) because of positioning, luck and other factors.
- Countered by ***all***: no favourable match-up except the ones it counters. Counters ***all***: every match-up is
  favourable except the ones it is countered by.
- It is a target. Attributes and bonus damage here can differ from `data.json`, which follows later.
- The arena and the bots don't play these fights well enough to say whether a match-up is there already.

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
