# Game design context

Summary of the design concept doc (owner: the user). Source:
https://docs.google.com/document/d/1sNrKg9Xq2k9ceoa-orReVu9UkngwSHJStL2cEDq06HI (publicly viewable; tabs: High-Level
Concept Design, Product Design, Game System Design). Progress history & future ideas: Trello board
https://trello.com/b/2fvhCkRV/low-age-prototype (requires sign-in; the built-in browser pane has the user's session). When rules text, data descriptions and the doc
disagree, the **implemented data/code is the current truth**; flag the discrepancy to the user.

## Pitch

Working title **The Low Age** — "A fallen world. A rising conflict." Competitive, asymmetric, turn-based war game in a
post-apocalyptic world shaped by the volatile resource NX-11 ("Glow"). Macro strategy (economy, base building,
expansion) and micro tactics (contextual unit abilities) happen **on one continuous map** — no separate combat screen
or base mode.

## Pillars that matter for implementation

- **True asymmetry**: factions differ in lose conditions, rhythm, power spikes and skill expression ("imbalanced in
  feel, balanced in win probability"). Don't homogenize mechanics across factions.
- **Creative, contextual abilities** over plain numbers: isolation bonuses, synergy triggers, position-dependent
  effects, environmental interactions (e.g. Camou's Silent Assassin: bonus only if no friendly units nearby).
  This is why the effect/behaviour/validator/filter system is so compositional.
- **Hybrid turns**: simultaneous **Planning phase** (production, building, research, placement) + initiative-ordered
  **Action phase** (sequential unit activations: move, attack, abilities). Reduces downtime, enables mind games.
- **Large maps** (50x50+ target; currently smaller for testing), square tiles, multi-level (high ground), multi-size
  pathfinding, fog of war.
- **Moddability / data-driven** definitions are a core principle (fast iteration during development).
- Lose conditions are visible (factions lose by specific conditions rather than hidden win conditions).
- Long matches (2–8h possible), possible async play; competitive ladder first, campaigns vs AI later.
- Platform: PC first (Windows; Linux/macOS ports), Godot 4 + .NET/C#.

## Factions

| Design doc | Code (`FactionId`) | Fantasy |
|---|---|---|
| The Directorate ("Bunker Humans") | `Uee` (displayed "UEE") | Precision, engine-building, supply lines, tech superiority. Resources incl. Faith |
| Revelators ("Mutant War Chiefs") | `Revelators` | Adaptability, skirmishing, counterattacks, aggression. Resources incl. Population and weapon stock (Melee/Ranged/Special weapons, Weapon storage) |
| Voids (future) | — | Subterfuge, agility, manipulation |

`Uee` in code **is** the Directorate (confirmed by the user).

Revelator units: Slave, Leader, Quickdraw, Gorger, Camou, Shaman, Pyre, Big Bad Bull, Mummy, Roach, Parasite.
UEE units: Horrior, Surfer, Marksman, Mortar, Hawk, Engineer, Cannon, Ballista, Radar, Vessel, Omen.

## Roadmap (Trello snapshot, 2026-12-06)

Board lists: Ability Ideas → To Do → Doing → Testing → Done. Re-check the board for current state; this is a summary.

- **Doing**: Content — Camou abilities (Silent Assassin done; Infiltration pending, see `camou-infiltration` branch).
- **Testing** (implemented, awaiting playtesting): Gorger, Quickdraw, Leader, Slave abilities; disease ability; save/load;
  vision & fog of war; resources (Scraps, Celestium, special effects); turns & phases; combat; performance metrics.
- **Next milestones**: *All content for Revelators*, then *All content for UEE*. Also "exchange one resource to another".
- **To Do (polish/bugs)**: rendering overlap & high-ground draw priority, map generation from non-square files, accurate
  actor "reach", icons in UI text, multiple server game instances + client auto-reconnect, server not resetting after a
  player leaves, smart melee attack movement, path selection across the whole map, focused-tile colour/size by target,
  outline shader coverage, log size (drop `Point.Configuration` from JSON), simulated damage overlay fixes, use Godot's
  `Vector2I` (note: conflicts with the core-decoupling goal — prefer `Vector2Int` in core code).
- **Ability ideas** (future data/mechanics): Collector, Overwatch, Backstab, Taunt, Attack of opportunity, units with
  shared health, line-of-sight blockers, stasis, PvE side objectives, consumable buffs, shared cooldowns, farms,
  maintenance hub, quick travel, per-faction mobility, teleport-around-target unit, orders, bloodthirst, 3rd faction.

## Glossary

- **Scraps** — main consumable currency (units, structures, research). **Celestium** — second shared resource.
- **Population**, **Faith**, **weapons** — faction-specific resources; some are non-consumable (capacity-like).
- **Actor** — unit or structure (has stats/abilities); **Doodad** — scenery entity.
- **Focus** — one queued use of an ability (target, item to build/research, ...). **Requeue** — carrying a focus over
  to the next phase/turn. **Helpers** — actors assisting a build/research.
- **Initiative** — stat ordering actors in the action phase. **Action economy** — per-actor move/attack/ability budget.
- **Candidate entity** — entity placed during planning, confirmed by the server at planning end (overlaps cancelled).
- **Origin / Source / Initiator** — positions in an effect chain (see gameplay-systems.md).
- **Mask** — map overlay concept (e.g. contaminated areas) used by `MaskProvider`/`MaskCondition`.
