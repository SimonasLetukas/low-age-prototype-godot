# The counter target

Who should beat whom once the balance is where the designer wants it, and how: the reference for every balance decision.
It says nothing about today's numbers; what the data gives today is another matter: [counters.md](counters.md).

[counter-target.html](counter-target.html) (open it in a browser) is the page to look at it and to change it: tap a pair
to see who wins and how, or try another winner and see at once which armies have no answer any more. After a change here,
make it anew:

```bash
dotnet run -c Release --project runner/LowAgeBalance -- target
```

- **Counter** means that either mass vs mass fight is won, or a fight one vs one is cost-efficient. Winning one against
  one isn't what counts, and neutralising a unit is as good as killing it.
- What is listed nowhere as a counter can be an even fight, or swing unpredictably (have a high spread) because of
  positioning, luck and other factors.
- Countered by ***all***: no favourable match-up except the ones it counters. Counters ***all***: every match-up is
  favourable except the ones it is countered by.
- It is a target. Attributes and bonus damage here can differ from `data.json`, which follows later; no number of today is
  an argument for or against it. The arena and the bots don't play these fights well enough to say whether a match-up is
  there already.
- Upgraded units count, too. A condition in brackets says when a counter holds, if it doesn't always.
- Engineers counter everything Mechanical, whatever it is.

| Unit | Counters, Revelators | Countered by, Revelators | Counters, UEE | Countered by, UEE | Attributes | Attack bonus | Notes |
|---|---|---|---|---|---|---|---|
| Leader | *all* | Slave, Camou (alone) | Marksman, Engineer, Vessel, Cannon, Omen | Mortar, Hawk | Celestial | Biological | Single |
| Slave | Leader, Parasite | *all* | Omen | Horrior, Surfer, Marksman, Mortar, Hawk, Vessel | Biological, Light | Celestial |  |
| Quickdraw | Camou, Pyre | Gorger (in numbers), Shaman | Hawk, Engineer, Cannon, Ballista | Surfer, Marksman | Biological, Light, Ranged | Armoured |  |
| Gorger | Quickdraw (in numbers) | Pyre | Marksman (in numbers), Engineer | Horrior, Vessel | Biological, Light | Biological |  |
| Camou | Leader (alone), Big Bad Bull | Quickdraw | Engineer, Vessel, Cannon, Ballista | Horrior | Biological, Light | Giant |  |
| Shaman | Quickdraw, Pyre | Big Bad Bull | Mortar, Engineer, Cannon, Ballista | Horrior, Surfer, Omen | Biological, Light, Ranged | Ranged |  |
| Pyre | Gorger, Mummy (until the Mummy is upgraded) | Quickdraw, Shaman | Horrior, Surfer, Hawk, Cannon, Ballista | Engineer, Omen | Mechanical, Armoured, Ranged | Armoured |  |
| Big Bad Bull | Shaman | Camou, Parasite | Marksman, Hawk, Engineer, Cannon | Mortar, Ballista | Biological, Giant | Light |  |
| Mummy |  | Pyre (until the Mummy is upgraded) | Engineer, Vessel (once the Mummy is upgraded), Ballista (once the Mummy is upgraded) | Surfer, Mortar, Cannon (until the Mummy is upgraded) | Biological, Armoured | Structure | Siege; includes Roach |
| Parasite | Big Bad Bull | Slave | Horrior, Omen | Hawk | Celestial |  |  |
| Horrior | Slave, Gorger, Camou, Shaman | Pyre, Parasite | Marksman | Mortar, Ballista | Biological, Armoured | Light |  |
| Surfer | Slave, Quickdraw, Shaman, Mummy | Pyre | Marksman, Hawk | Mortar, Omen | Biological, Light | Light | Resulting Horrior is not considered in "countered by" |
| Marksman | Slave, Quickdraw | Leader, Gorger (in numbers), Big Bad Bull | Mortar, Ballista | Horrior, Surfer, Omen | Biological, Light, Ranged | Ranged |  |
| Mortar | Leader, Slave, Big Bad Bull, Mummy | Shaman | Horrior, Surfer, Vessel | Marksman, Omen | Biological, Armoured, Ranged | Armoured |  |
| Hawk | Leader, Slave, Parasite | Quickdraw, Pyre, Big Bad Bull | Omen | Surfer | Biological, Light | Celestial |  |
| Engineer | Pyre | Leader, Quickdraw, Gorger, Camou, Shaman, Big Bad Bull, Mummy | Vessel, Cannon, Ballista | *all* | Biological, Light | Mechanical |  |
| Vessel | Slave, Gorger | Leader, Camou, Mummy (once the Mummy is upgraded) |  | Mortar, Engineer, Cannon, Ballista | Mechanical, Giant | Biological |  |
| Cannon | Mummy (until the Mummy is upgraded) | Leader, Quickdraw, Camou, Shaman, Pyre, Big Bad Bull | Vessel, Ballista | *all* | Mechanical, Armoured | Structure | Siege |
| Ballista | Big Bad Bull | Quickdraw, Camou, Shaman, Pyre, Mummy (once the Mummy is upgraded) | Horrior, Vessel, Omen | Marksman, Engineer, Cannon | Mechanical, Light, Ranged | Giant | Immobile |
| Omen | Shaman, Pyre | Leader, Slave, Parasite | Surfer, Marksman, Mortar | Hawk, Ballista | Celestial | Biological |  |

## Armies without an answer

An army has an answer when some unit of the other side beats one of it and loses to none of it. All armies of up to three
kinds of unit have one, except these, with which the designer is fine:

| Army | No answer from | Why it is fine |
|---|---|---|
| Camou, Pyre, Parasite | UEE | The Hawk beats the Parasite, and acts long before the Pyre that beats the Hawk |
| Shaman, Pyre, Parasite | UEE | The Hawk beats the Parasite, and acts long before the Pyre that beats the Hawk |
| Leader, Shaman, Pyre | UEE | The Hawk beats the Leader, and acts long before the Pyre that beats the Hawk |
| Camou, Shaman | Revelators | Quickdraw and Big Bad Bull against it is a matter of skill |
| Shaman, Parasite | Revelators | Slaves club the Parasite down |
| Mummy | Revelators | Once upgraded only the Leader beats it, but it is easy to kill and hard to have many of |

Between Revelators the Leader with Quickdraws has none either; both sides have it.

## How each counter works

**First draft**, for the designer to correct. *By* is what makes the counter: the attack **bonus**, **armour**,
**Health**, **range**, **Movement**, **Initiative**, the **price**, or an ability by its name. It is what the unit is
meant to do it with, whether the data gives that today or not. *Open:* nothing does it yet. ***all***: whoever isn't
named.

| Unit | Beats | By | In the game |
|---|---|---|---|
| Leader | Quickdraw, Gorger, Shaman, Mummy, Marksman | Armour, Menacing Presence, Bonus | Small hits do next to nothing near him, and he strikes back hard |
| Leader | Big Bad Bull | Menacing Presence, Bonus, Health | Weakens its blows and outlasts it |
| Leader | Pyre | Armour, Menacing Presence | Its arrows hardly scratch him, and he needn't chase it |
| Leader | Parasite | Open | It can possess him like anybody else |
| Leader | Vessel, Omen | Armour, Menacing Presence | Their bonus doesn't hit him, his presence weakens the rest |
| Slave | Leader | Bonus, Price, Movement | Many swarm him from all sides, and he kills one at a time |
| Slave | Parasite | Bonus, Price | They club it down, and hardly hurt the friend it sits on |
| Slave | Omen | Bonus, Price, Movement | They come from far away and swarm it |
| Quickdraw | Camou | Range, Price | Shoots it on its way in, and is the cheaper one |
| Quickdraw | Pyre | Bonus, Range | Outranges it |
| Quickdraw | Hawk | Range, Cripple | Shoots it from out of reach, and whoever is crippled can't be healed |
| Gorger | Quickdraw, Marksman | Bonus, Fanatic Detonation | Blows up in their midst |
| Camou | Leader | Silent Assassin | Catches him alone, silences his presence, and hits harder the more he is hurt |
| Camou | Big Bad Bull, Vessel | Bonus, Price, Silent Assassin | Cheap claws made for large prey, which hit harder the more it is hurt |
| Camou | Ballista | Infiltration, Movement | Climbs up to it |
| Shaman | Quickdraw, Pyre, Mortar | Bonus, Wondrous Goo | In the goo they neither see nor shoot far |
| Shaman | Cannon | Wondrous Goo | In the goo it can't reach far any more |
| Pyre | Gorger | Movement, Wall Of Flames | Runs in circles, and they burn before they reach it |
| Pyre | Mummy | Bonus, Movement, Wall Of Flames | Burns the Roaches on their way and shoots it from out of reach |
| Pyre | Horrior | Bonus, Movement, Range, Wall Of Flames | Stays out of its reach and leads it through the flames |
| Pyre | Surfer | Range, Wall Of Flames | One arrow for the hoverboard, then as with a Horrior |
| Pyre | Hawk | Range, Movement | Shoots it from out of reach, though the Hawk acts long before |
| Big Bad Bull | Shaman, Marksman, Hawk | Bonus, Health | Takes their shots and ends each with a strike |
| Mummy | Vessel, Ballista | Corrosive Spit | The Roaches eat machines from a distance |
| Parasite | Big Bad Bull | Paralysing Grasp | Takes the strongest one out of the fight |
| Parasite | Horrior | Paralysing Grasp, Movement | It can't get away, and strikes whoever stands beside it |
| Parasite | Omen | Paralysing Grasp, Movement | Its own side gets its strikes |
| Horrior | Gorger | Bonus, Armour | Takes the blasts for everybody behind it |
| Horrior | Camou, Shaman | Bonus, Armour | Hardly feels claws and grenades |
| Horrior | Marksman | Bonus, Armour, Expert Formation | A formation walks through the shots |
| Surfer | Quickdraw, Shaman, Marksman | Bonus, Movement, Initiative, Dismount | Is on them before they act, and leaves a Horrior among them |
| Surfer | Mummy | Movement, Dismount | Rides past the Roaches, and the Horrior it leaves does the rest |
| Surfer | Hawk | Bonus, Movement | Reaches it behind the lines |
| Marksman | Quickdraw, Mortar | Bonus, Range | Outranges them |
| Mortar | Leader | Piercing Blast, Range | Goes through his armour from a distance |
| Mortar | Big Bad Bull | Open | The UEE's only mobile answer to it, so it has to pay in small numbers, too |
| Mortar | Mummy | Bonus, Range, Deadly Ammunition | One shell hits it and the Roaches around it |
| Mortar | Horrior | Bonus, Range, Deadly Ammunition | The shells land before it arrives, and a formation takes them together |
| Mortar | Surfer | Range, Deadly Ammunition | One shell for the hoverboard, the next for the Horrior, whom the bonus hits |
| Mortar | Vessel | Deadly Ammunition, Range | Every friend a shell hits in its field hurts the Vessel, too |
| Hawk | Leader, Omen | Bonus, Initiative | Strikes before they act |
| Hawk | Parasite | Bonus, Initiative | Strikes before anybody else acts, and hardly hurts the friend the Parasite sits on |
| Engineer | Pyre, Vessel, Cannon, Ballista | Bonus, Price | Cheap hands that take every machine apart |
| Vessel | Gorger | Bonus, Armour, Health, Absorbent Field | Swallows the blasts, its own and its friends' |
| Cannon | Mummy, Ballista | Heat Up | Too slow to leave the marked tile |
| Cannon | Vessel | Heat Up | It has to leave its friends or take the blast |
| Ballista | Big Bad Bull, Vessel | Bonus, Range | Hits them all the way in, out of their reach on its tower |
| Ballista | Horrior, Omen | Range | Hits them long before they can hit back |
| Omen | Shaman, Surfer, Marksman, Mortar | Bonus | Strikes hard, while their own bonus doesn't hit it |
| Omen | Pyre | Rendition | Hurts it wherever it runs |
| *all* | Slave | Health | Soft, and hardly armed |
| *all* | Engineer | Health | Soft, and its crowbar is made for machines |
| *all* | Cannon | Movement | It hardly moves and marks its target a turn ahead: come from several sides |
| *all* | Ballista | Movement | It can't move and aims at one at a time: come from several sides, or bring its tower down |
