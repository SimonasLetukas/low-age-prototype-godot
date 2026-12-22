# Plan: Shaman's Wondrous Goo (`AbilityId.Shaman.WondrousGoo`), the first doodad

Status: **steps 1 to 6 and "Planned abilities" done (2026-12-22); next is step 7 (clean-up).**

## Goal

The Revelators' Shaman gets Wondrous Goo as its description says: "Select a tile in 4 Distance, which gets
contaminated. Any unit in the contamination has its Vision and Distance for all attacks reduced by 3 (total minimum of
1) and receives 1 Pure Damage at the start of its action. At the end of this action phase, the contamination area
expands to adjacent tiles and stays until the end of the next action phase." The goo is the game's first doodad (a
scenery entity), so the plan builds the doodad foundation the goo needs, generic enough for the other doodads to
extend later.

Done when a Shaman throws goo on a low ground tile within 4, the goo contaminates units as decided below, grows to 3×3
at the end of the action phase and is gone at the end of the next one, on every peer, in saves and replays, played by
the bots, covered by runner scenarios and drawn after the user's concept art.

## Where things stand

**Playable since step 4, with its own look since step 5 (goo tiles, transitions, the contamination's drips).**

| Piece (data) | State |
|---|---|
| `WondrousGoo` (`Target`, action phase, `Circle(4)`, cooldown `EndOf.Second.ActionPhase`, effect `WondrousGooCreateEntity`) | On the Shaman since step 4, aimed at tiles since its first effect targets `Location.Point` |
| `WondrousGooCreateEntity` (`CreateEntity` of the `ShamanWondrousGoo` doodad, initial behaviour `WondrousGooFeatureWait`, low ground only) | Works since step 2 |
| Doodad `ShamanWondrousGoo` (1×1, `OnCollisionEffect: WondrousGooSearch`, `CollisionFilters: Unit`, `OnlyOneCanExist`) | A core doodad since step 2, with its collision effect since step 3 |
| `WondrousGooFeatureWait` (`Wait` until the end of this action phase, then `WondrousGooFeatureBuff`) | Works (`Wait` came with Camou's Infiltration) |
| `WondrousGooFeatureBuff` (`Buff`: `SizeModification(SetMax, 3)` keeping the centre; final effect `WondrousGooDestroy`; until the end of this action phase) | Works since step 3 (`SizeModification` on doodads) |
| `WondrousGooSearch` (`Search`, radius 0 around the goo, low ground only, units of every player; `AppliedOnEnter`, `AppliedOnEveryAction`; applies `WondrousGooBuff`) | Works since step 3 (`Collisions`) |
| `WondrousGooBuff` (vision, melee and ranged max distance −3 until the end of the unit's next action; `WondrousGooDamage`, 1 Pure, when that starts) | Corrected in step 4 (design 5) |
| `WondrousGooDamage`, `WondrousGooDestroy` | Work; damage from a doodad's chain is dealt by its creator since step 3 |
| `icon_ability_wondrous_goo.png` | Exists |

- **Seven more doodads are in data**, none on a playable unit: Pyre's cargo and flames, the Cannon's danger zone, the
  Radar's sweep and red dot, the Vessel's fortification and the Omen's rendition. They bring what the goo doesn't need:
  occupying space, being attacked, copied stats, periodic effects, tethers, revealing tiles.

## Decisions (the user, 2026-12-17; 9–10: 2026-12-18; 11–13: 2026-12-22)

1. **Contamination lasts through the unit's next action.** A unit is contaminated while in goo (entering it, the goo
   landing or growing on it, standing in it when an action ends) and stays contaminated until the end of its next
   action, taking 1 Pure damage at that action's start. Walking out mid-action doesn't help that action; once the
   action ends the unit is clean, unless it still stands in goo.
2. **Every unit**, own and allied included (the ability says "any unit"); the Shaman's description stays as it is.
3. **Low ground only:** a throw needs a low ground tile (a high ground one is refused); the goo and its growth cover
   low ground; units on high ground are never contaminated.
4. **No throw onto goo, growth overlaps:** a throw at a tile that has a doodad is refused (`OnlyOneCanExist`); a
   growing goo may overlap another; a unit in both is contaminated once (the debuff doesn't stack).
5. **Stats:** the missing Vision −3 is added. The data `CombatStat` gets a minimum (`minAmount`, null in the
   constructor meaning 0), 1 for Vision on every entity in data. An attack's maximum distance never drops below its
   minimum distance (the Shaman's 2–4 grenade becomes 2–2).
6. **Fog of war:** the goo is seen like a unit: by its owner always, by other players while one of its tiles is
   visible to them.
7. **Scope:** what the goo needs, built generic; the other doodads' needs are listed under "Later".
8. **Visuals are data, not code for the goo:** the goo's look is data on the visual data set (patches from tileable
   images, transitions, marks on units, previews). Nothing in the engine is specific to the goo.
9. **A planned ability is its actor's action of the turn** (2026-12-18): it is executed just before the action phase
   starts, and that is where the actor's action starts and ends. So a slave that keeps building is hurt and gets clean
   like any other unit. Passives that trigger on actions trigger on planned ones too. See "Planned abilities".
10. **What the goo will cover is a preview in data** (2026-12-18; data-pipeline.md, "Previews"), while aiming the goo
   and until it lands, not worked out by code that knows the goo's definitions.
11. **The goo's tiles are derived from the concept art's glowing toxic pool** ("goo 3"; 2026-12-22), in palette
   colours and the standard tile layout.
12. **Inspecting doodads** (2026-12-22): the hover panel names what is on the tile as `{tileName}, {doodadNames},
   {actorNames}`, so doodads are in the tile's list of what stands on it, without blocking pathfinding (a doodad may
   block it later, e.g. Pyre's cargo). Doodads are hoverable (outlined) and selectable; selected, they show their
   description, behaviours and preview (if any). Actors come first where their visuals and a doodad's overlap, and the
   focus selection key prefers the (low ground) actors on the tile. Doodads are named without the actor they come
   from ("Wondrous Goo", not "Shaman Wondrous Goo"). In the panel, the tile's name keeps its own field and the next
   line lists the doodads, then the actors.
13. **The contamination is an overlay of goo drips on the unit** (2026-12-22), with a light green tint kept for its
   flavour.

## Design

### 1. Stat minimums

- Data `CombatStat(..., int? minAmount = null)` → `MinAmount` (0 by default). Every Vision stat in `Units.cs` and
  `Structures.cs` gets `minAmount: 1` (49 stats), and so do the gameplay test blueprint's.
- Core `CombatStat`: its modified maximum and its current amount never go below `MinAmount`. Only shields relied on
  negative amounts (what they didn't hold went to health); `ActorStats.AbsorbDamage` works that out directly.
- Found on the way and fixed: a move through an ally cost the second team's units infinite movement (the cost was
  read from the first team's pathfinding point, where that ally blocks), hidden by movement going to −∞.
- Core `AttackStat.MaximumDistance` never drops below `MinimumDistance` (no attack in data has a minimum below 1, so
  every attack stays usable at its minimum distance).

### 2. Doodads in the core

- Core `Doodad : Entity` (`IClassFromBlueprint<Data.Doodad>`), made by `Entity.Create`, for the creating effect's
  player.
- **Created by effects only** (for now): placed and completed at once, without a candidate, the server or a cost.
- **Instance ids from the game's `SharedRandom`** (a new `NextGuid`), drawn while the effect executes (every peer, AI
  seat and replay executes it, so all draw the same id), never while it is validated (only the activating peer
  validates). A rule for architecture.md, "Determinism".
- **On tiles, apart from occupants** (`Tile.Doodads`, kept by `TileGrid`/`GameMap`, never a pathfinding entity): a
  doodad blocks no moving, standing, placing or targeting (`IsOccupied`, `TargetIsUnoccupied`, the placement rules and
  hovering occupants stay as they are). Searches find doodads too (the search's filters decide). A doodad covers the
  low ground tiles at its positions (decision 3). Vision treats it like a unit (decision 6; `Vision.IsVisibleTo`
  already does so for non-structures). A destroyed doodad leaves its tiles (`Destruction`, which today removes every
  destroyed entity from the pathfinding).
- **Stacking at creation** (`OnlyOneCanExist`, `AlliesCanStack`; decision 4): a doodad can't be created where another
  doodad is when either has `OnlyOneCanExist`, nor where an allied one is unless both allow allies to stack. Growth may
  overlap.
- **`CreateEntity`** (core effect, `Location.Point`): validated by its validators and the stacking rule. Executing it
  creates the doodad centred on the target tile (its initial size from data), puts it on its tiles, applies the
  `InitialEntityBehaviours` with the effect chain as their history (step 3 also keeps it on the doodad: its origin is
  the creator). The goo may land on any low ground tile in range: one with a unit (it is contaminated at once) or a
  structure (it reaches the structure's walkable area and, grown, the tiles around). Creating units or structures by
  effects stays unsupported (invalid, "not implemented").
- Players never target a doodad (an attack or an ability aimed at an entity refuses it): the UI offers no way to, and
  filters like "enemies" would let it through, wasting the action.
- Found on the way and fixed: a buff whose final effect destroys its owner ran its final effects and ended twice.
- The view follows the core doodad's events (created, resized, destroyed). Doodads aren't actors: no initiative,
  attacks or abilities; metrics don't count them as units or structures.

### 3. Collision effects

- A doodad with an `OnCollisionEffect` (a `Search` around itself; its `CollisionFilters` decide which entities collide)
  runs it **on every peer, synchronously, while the triggering event applies**, like behaviour triggers and durations
  and unlike passives (whose owner's peer requests each execution through a game event): no new game event, no save
  version bump, nothing more for the server to wait for. Its triggers:
  - created or grown: the entities it newly covers (as entering);
  - `AppliedOnEnter`: a unit ends a move or a teleport on it, passes over it during a move (decided 2026-12-22: "any
    unit in the contamination" includes those walking through; contaminated through the end of that action, no
    damage), or is placed on it (a unit falling from destroyed high ground onto it is caught at the next action's
    end);
  - `AppliedOnEveryAction`: **after** the durations that ended with the action, through a new turn flow notification
    raised right after `WhenActionEnded`'s handlers (`AfterActionEnded`). A unit whose contamination ended
    with its own action and still stands in goo is then contaminated again (decision 1); on `WhenActionEnded` itself the
    goo, subscribed before the contamination, would re-apply first and the ending contamination would win. Passives
    keep `WhenActionEnded`: their executions arrive through later events anyway;
  - `RemovedOnExit` and the phase flags aren't implemented: no doodad in the data has them.
- The core `Collisions` does this for every doodad, by instance id, before vision is seen anew (which moved to
  `AfterActionEnded` with it). It shares nothing with `Passive`, whose tracking is about removing on exit.
- A destroyed doodad stops colliding; what it applied stays (decision 1: contamination outlives the goo by one action).
- The collision chain continues the doodad's creation chain. **Damage from a chain whose source isn't an actor** (a
  doodad) is dealt by the nearest actor before it in the chain: the goo's Shaman, also once it is dead.
- The core `TriggerHandler` handles `Event.EntityStartedAction` (the behaviour's owner starts an action).

### 4. Growth (`SizeModification` on doodads)

- `ModificationApplier` reaches the entity, not only its stats: a `SizeModification` on a doodad sets (or changes) its
  size, keeping its centre when `KeepCentered` (1×1 → 3×3 around it), clipped to the map (at an edge the goo grows to
  2×3, in a corner to 2×2); `RestoreChangesOnEnd` restores it. Units and structures ignore it (their size is a
  pathfinding matter, not needed now).
- Resizing moves the doodad on its tiles, tells its view and collides with the entities it newly covers.

### 5. The goo's data

- `WondrousGooBuff`: Vision −3 added; ends at the end of the unit's action (`EndsAt.EndOf.This.Action`, counted at the
  end of its own action, so contaminated during another actor's action it lasts through its next one); 1 Pure damage
  at its action start through a trigger (`Event.EntityStartedAction` with `WondrousGooDamage` as conditional effect)
  instead of a final effect; still not stackable, no duration reset.
- `WondrousGooCreateEntity`: validator `TargetIsLowGround`.
- A unit without an action in the action phase (a slave that keeps building) has its planned action instead (design
  7): it is hurt when that starts and clean after it, unless it still stands in goo.
- The descriptions of the ability, the buff and the doodad state the same rule (damage at the start of its action,
  contaminated until the end of its next action).
- `WondrousGoo` on the Shaman.

### 6. How the goo looks (step 5; a placeholder in step 4)

Three moments, each showing what the goo does next:
- **Fresh** (the action phase it lands in): a small, thick puddle on its tile and a faint outline of the 3×3 it will
  spread to, so players can move around it before it spreads.
- **Spreading** (the end of that action phase, as the planning phase opens): the goo spills outward from its centre
  over its new tiles, its edges redrawn so the patch reads as one, and the units it reaches show their contamination at
  the same moment. Every goo thrown in the same action phase spreads together, when the planning phase opens.
- **Grown, then gone** (its last action phase): the full patch; at the end of that action phase it drains away
  (shrinking back to its centre, or fading). Contaminated units keep their mark (a tint or an overlay on the unit)
  until their contamination ends (decision 1).

How it is drawn is visual data (decision 8; data-pipeline.md, "Visual data"), which has what the goo needs:
- the look of a patch of tiles from a tileable texture (the concept art made into one), drawn on the tiles a doodad
  covers, above the fog and below the overlays and entities, overlapping like two puddles where goos overlap;
- transitions for appearing, growing (spilling outward from the centre) and disappearing (draining away);
- a mark a behaviour puts on its unit (the contamination);
- previews: where a goo will spread, while aiming it and until it lands.

On the goo plan's side:
- Seen like a unit (decision 6): the whole patch for its owner and, for others, while one of its tiles is visible
  (drawn over the fog then, like structure foundations).
- Where a goo will spread is the goo ability's preview (data-pipeline.md, "Previews"): a placeholder outline while
  aiming the goo and until it lands. A landed goo shows none (too much clutter); once doodads can be selected (step
  6), its waiting behaviour may show it while the goo is selected.
- Step 5 (done): the goo is a `Patch` of its own (`goo.png`), revealed from its centre when it lands and grows and
  draining to its centre when it goes; the contamination is an overlay of drips (`goo drips indexed 1x1.png`, the top
  of its splash breaking up into the ground) and a light tint. Both are drawn at 0.8 opacity (in their images).
  `goo.png` has four blocks of the standard layout: two variants of each edge tile (blocks 3 and 4 repeat 1 and 2) and
  four of the tile alone, plus four centre tiles (the plain one most common). The tiles take their shapes from
  `foundation.png` and goo 3's colours as the palette has them (no bright lime: mint glow over greens, a dark olive
  rim, yellow specks). Only the open sides of an edge tile are splat-like (eroded at random, spilling over the edge, a
  few drops), each side by its quarter of the diamond, so connected sides join without seams; shading follows the
  distance to the rim, details stay off tile borders, and the tile alone gets a few highlights. The generic preview
  look stays the placeholder outline.

### 7. Planned abilities (decision 9; its own PR, done 2026-12-22)

A general turn rule the goo brought up, so it isn't part of the goo's steps; nothing here waits for it. It also fixes
the other effects counted in actions, which get stuck on an actor that plans every turn (Quickdraw's Cripple, the
Leader's Menacing Presence).

Done as designed (gameplay-systems.md "Decided", architecture.md "Turn and phase flow"); learned on the way:

- Whether an execution starts its actor's action is decided from the ability (`Ability.IsPlannedAction`: a
  planning-phase ability whose type takes its caster's action), not from what the actor works on: on the other
  players' peers that is only recorded inside the execution, so it would decide differently there.
- The end resolves with the existing `ActionEndResolvedEvent`; the only new event is the server's
  `PlannedActionsEndedEvent`. `TurnCoordinator` follows its own decisions when they come back, which is what lets a
  save from before the new event continue (its saved `ActionPhaseStartedEvent` ends the wait).
- The action notifications stay the rules' (raised for both kinds); played actions have their own
  (`WhenInitiativeActionStarted`/`Ended`, and their `After...`) for the camera, the turn panel, the map and the AI. Planned actions overlap, so
  none of them is `ActorInAction`, and no player command works during them.
- `RecordedSavesTests` replays the smoke test's saves (all from before the new event) headlessly with today's rules.
- Planned actions happen between the end of the planning phase and the start of the action phase, where a behaviour
  that ends with the planning phase and is renewed when the action phase starts is missing. The population deficit's
  double damage had that gap (a contaminated Slave took normal damage at its planned action's start): it now lasts
  until the population is back. The Barricade's shield has the same gap (not changed yet).

- **Where things stand:** planned abilities are executed after every player ended the planning phase and before the
  action phase starts, which is the moment decided. But no action starts or ends there: an actor whose planned ability
  takes its action is left out of the initiative queue (`Initiative`), and durations, triggers and passives never hear
  of an action of its.
- **Whose:** actors with a planned ability that takes their action (`CasterConsumesAction`), each turn it is executed (a
  build: every turn it goes on). Others (e.g. the UEE structures' builds) act in the action phase as before.
- **Start:** when the actor's first such ability of the turn is executed, right before it, in the order the server
  relays the executions (the same on every peer). An actor that dies of it doesn't execute the ability.
- **End:** once every planned ability was executed, before the initiative queue is built. Durations end first, then
  doodads affect who stands on them, as after any action.
- **Passives** that trigger on actions do so on planned ones too (the user), before the first actor acts. They ask the
  server for their executions, so it has to wait for them: the end needs an event of its own from the server, between
  the last planned execution and `ActionPhaseStartedEvent`, resolved by every peer like an action's end. A new event
  type changes no existing event; a save from before it has none, and has to load and replay without it.
- **Apart from an action in the queue:** own turn flow notifications, so rules (durations, triggers, passives, doodads)
  listen to both, while the camera, the turn panel and the AI's steps only follow the actions somebody plays.
- **Scenarios:** a muddied builder is hurt when its build goes on and clean after it; one that dies of it builds
  nothing; one still in the mud is muddied anew; a debuff counted in actions runs out on an actor that plans every
  turn; a passive triggering on its owner's action does so before the first actor acts; an actor whose planned ability
  doesn't take its action still acts; the same on every peer and in a continued save.
- **Docs:** gameplay-systems.md (decided rules), architecture.md (the turn flow), `docs/turns.excalidraw`.

## Steps (one PR each)

1. **Done. Stat minimums** (data + core). Design 1; `data.json` regenerated. Tests: core unit tests (vision 5 − 3
   → 2, 2 − 3 → 1, restored afterwards; the 2–4 grenade −3 → 2–2; a 1–1 melee stays 1–1); `RealContentTests`: every Vision
   stat has minimum 1. *Verify:* pure .NET tests; the bot report shows nothing new (nothing in play lowers these
   stats).
2. **Done. Doodads and `CreateEntity`** (core, runner, engine plumbing). Design 2. Gameplay test blueprint: a
   generalized doodad (a 1×1 puddle, one per tile) and a tile-targeted ability creating it (low ground only, gone at the end of the
   action phase through a wait). Scenarios H (new numbers): the puddle lands on every peer with the same id, owner and
   tile; units move through and stop on it, a building can be placed on it; refused on a tile that has one, on high
   ground and out of range; gone when its wait ends; a save continued with a puddle on the map
   (`ScenarioBuilder.Continuing`). `BotChecks`: a doodad is listed by its tiles' doodads, never as an occupant, and
   every listed doodad exists and covers the tile. Bot: doodads are no attack targets, and entity-targeted abilities
   refuse them (`CommandContracts`). Engine: `Entities` gives doodads a generic view (its
   tiles tinted; design 6), so a doodad never throws there; no content creates one yet. *Verify:* pure .NET tests,
   bot report.
3. **Done. Collision effects and growth** (core). Designs 3 and 4: the after-durations notification,
   `EntityStartedAction`, the damage source rule. Gameplay test blueprint: the puddle's collision search applies a
   sticky debuff (vision and distance down until the end of the unit's next action, damage at that action's start), and
   the puddle grows to 3×3 at the end of the action phase and is gone at the end of the next. Scenarios I (new numbers):
   entering, landing or growing on a unit debuffs it at once; standing in it when any action ends debuffs it; at its own
   action's start the unit takes the damage, acts debuffed even after walking out and is clean once that action ends;
   still in the puddle then, it stays debuffed (the ordering); overlapping puddles debuff once; growth clipped at the
   map's edge; the debuff outlives the puddle by one action; a unit killed by the damage at its action start (the turn
   goes on); the damage is credited to the thrower. The passives' scenarios pass unchanged. `docs/turns.excalidraw` gets
   the new notification if its action end lists the hooks. *Verify:* pure .NET tests, bot report.
4. **Done. Wondrous Goo** (data, bot, smoke save). Design 5; `data.json` regenerated. Bot upkeep: `RandomBot`'s tile
   targets get the goo accepted (the report's "abilities never accepted"; they were, rarely, so the bot aims at tiles
   in reach more often: `TargetTileInReach`); `CommandContracts`: an accepted throw puts a goo on the tile on every
   peer. Smoke test: a save in `tests/save-replay/saves` that throws goo (a bot game with `LOWAGE_BOT_SEEDS`, or one
   played by hand), since the smoke saves cover every ability id.
   *Verify in game:* Revelators with a Shaman against a second client with a ranged unit. In the action phase, throw
   goo at a low ground tile within 4: the goo shows on both clients. The enemy
   unit standing in it (or moving onto or over it)
   is contaminated (vision and maximum distance −4, not below its minimum distance); at its action's start it loses 3
   health and stays contaminated through that action even after walking out; afterwards it is clean. At the end of
   the action phase the goo grows to 3×3; at the end of the next action phase it is gone. A throw at a high ground
   tile or onto goo is refused with a message. Save, load: the same.
5. **The goo's look** (data and assets). Design 6 as data (visual-identity.md, "From an image to what the game
   draws"): the goo's tiles derived from the concept art (decision 11), its patch with transitions, the contamination's
   overlay of drips (decision 13). The Godot smoke test stays clean (step 4's goo save replays a spreading goo, also
   through live delivery).
   *Verify in game:* on both clients, a goo aimed (its preview), landing, spreading as the planning
   phase opens (units it reaches marked at that moment), seen through the fog of war like a unit, draining away at the
   end of the next action phase, and two overlapping goos; once at each animation speed setting.
6. **Done. Inspecting doodads** (engine, decision 12). The views' list of what is on a tile
   (`Tiles.TileInstance.GetEntities`: its doodads, then its occupants) feeds the focused-tile notification; the rules
   keep doodads apart (design 2). Hovering: the top actor by its sprite (`Entities.GetTopEntity` skips doodads), else
   the tile's last occupant, else its last doodad (the focus selection key skips the sprites, so the tile's actors
   come first); never a doodad while an attack or ability is aimed (players never target one). A patch is drawn in a
   `CanvasGroup`, so a hovered or selected doodad gets an outline around its own shape (`PatchOutline.gdshader`,
   whose colour and pulse it shares with the entity shader through `Outline.gdshaderinc`). Selected, the entity panel
   shows its name, description (`View.Description`) and behaviours; a behaviour's visual may have a `Preview`, shown
   on its entity while the entity is selected (the goo's wait: where it will spread). Doodads' names lost their
   actor's.
   *Verify in game:* hovering and selecting a goo, and a unit standing in one.
7. **Clean-up** (always last, `/implementation-plan`): move what lasts into the permanent docs (gameplay-systems.md:
   doodads, `CreateEntity`, collision effects, `SizeModification`, `EntityStartedAction`, stat minimums and the goo's
   decided rules; architecture.md: doodads on the map, ids from the shared random, synchronous collisions and the
   after-durations notification; testing.md: the blueprint's puddle; game-design.md's glossary if needed), delete
   this plan and its references, trim the context files. How visuals are drawn is documented in data-pipeline.md.

Steps 1 and 2 don't depend on each other; 3 needs 2; 4 needs 1 and 3; 5 and 6 need 4. "Planned abilities" (design 7) is
done.

## Settled questions

1.–3. The texture, inspecting a goo and the contamination's mark: decisions 11–13 (2026-12-22).

## Later (not in this plan)

- The other doodads' needs: occupying space (a pathfinding entity like a unit: Pyre's cargo, Omen's rendition), being
  attacked (stats and the damage pipeline), stats copied from their source (Cannon), periodic effects (Vessel), tethers
  (Pyre), revealing tiles (Radar), `CreateEntity` of units and structures.
- High ground collision effects (`HighGround.OnCollisionEffects`, the high ground buff, a known gap in
  gameplay-systems.md) could reuse step 3's collision effects.
- `SizeModification` on units and structures.
