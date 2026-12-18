# Plan: Shaman's Wondrous Goo (`AbilityId.Shaman.WondrousGoo`), the first doodad

Status: **steps 1 and 2 done (2026-12-18); the open questions are for the visuals step.** Decisions taken with the user
(2026-12-17). Steps are one PR each; the last step deletes this plan (`/implementation-plan`). The goo's look is data on
the visual data set of a separate plan, data-driven visuals (`docs/claude/data-driven-visuals-plan.md`, its own PR):
step 5 waits for its parts the goo needs.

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

**The data is complete; the runtime has almost none of it.**

| Piece (data) | State |
|---|---|
| `WondrousGoo` (`Target`, action phase, `Circle(4)`, cooldown `EndOf.Second.ActionPhase`, effect `WondrousGooCreateEntity`) | Commented out on the Shaman (`//AbilityId.Shaman.WondrousGoo`). `Target` works, aimed at tiles since its first effect targets `Location.Point` |
| `WondrousGooCreateEntity` (`CreateEntity` of the `ShamanWondrousGoo` doodad, initial behaviour `WondrousGooFeatureWait`) | Works since step 2 |
| Doodad `ShamanWondrousGoo` (1×1, `OnCollisionEffect: WondrousGooSearch`, `CollisionFilters: Unit`, `OnlyOneCanExist`) | A core doodad since step 2; its collision effect does nothing yet |
| `WondrousGooFeatureWait` (`Wait` until the end of this action phase, then `WondrousGooFeatureBuff`) | Works (`Wait` came with Camou's Infiltration) |
| `WondrousGooFeatureBuff` (`Buff`: `SizeModification(SetMax, 3)` keeping the centre; final effect `WondrousGooDestroy`; until the end of this action phase) | `SizeModification` is ignored (`ModificationApplier` changes actor stats only). Applied while the action phase ends, it counts down from the next action phase's end (a C# event calls the handlers subscribed when it was raised), as the description wants |
| `WondrousGooSearch` (`Search`, radius 0 around the goo, low ground only, units of every player; `AppliedOnEnter`, `AppliedOnEveryAction`; applies `WondrousGooBuff`) | `Search` works; the trigger flags exist only in `Passive`, whose executions its owner's peer requests through game events |
| `WondrousGooBuff` (melee and ranged max distance −3; ends at the start of the unit's next action with `WondrousGooDamage`, 1 Pure) | No Vision −3 (the texts promise it), nothing enforces the minimum of 1, and a unit in goo acts at full range (below) |
| `WondrousGooDamage`, `WondrousGooDestroy` | Work, but a damage effect needs an actor as its source (`Damage.Execute`) and the goo isn't one: the contamination's damage would be dropped |
| `icon_ability_wondrous_goo.png` | Exists |

- **The data's timing doesn't work:** the debuff ends at the start of the unit's own action and `AppliedOnEveryAction`
  re-applies it at the end of actions (as passives implement the flag), so a unit in goo always acts at full range.
- **Nothing in playable content lowers vision or attack distances today** (the goo's buff is the only `SubtractMax` on
  them), so stat minimums change no current play.
- **Seven more doodads are in data**, none on a playable unit: Pyre's cargo and flames, the Cannon's danger zone, the
  Radar's sweep and red dot, the Vessel's fortification and the Omen's rendition. They bring what the goo doesn't need:
  occupying space, being attacked, copied stats, periodic effects, tethers, revealing tiles.
- Footholds: `GameSnapshot` already names a "doodad" kind; `EntityPanel` has a doodad TODO; `StructureFoundation` (a
  `TileMapLayer` with terrain autotiling under structures) is a precedent for drawing a ground patch; the core handles
  `TargetIsLowGround`; `Event.EntityStartedAction` exists in data, but the core `TriggerHandler` ignores it.

## Decisions (the user, 2026-12-17)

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
8. **Visuals are data, not code for the goo:** a separate plan makes visuals data-driven (looks of tile patches from
   tileable textures, transitions, marks on units, outlines; the existing sprites and the terrain moved into a visual
   data set), and the goo's look is data on it. Nothing in the engine is specific to the goo.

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
  - `AppliedOnEnter`: a unit ends a move or a teleport on it, or is placed on it (a unit falling from destroyed high
    ground onto it is caught at the next action's end);
  - `AppliedOnEveryAction`: **after** the durations that ended with the action, through a new turn flow notification
    raised right after `ActionEnded`'s handlers (working name `AfterActionEnded`). A unit whose contamination ended
    with its own action and still stands in goo is then contaminated again (decision 1); on `ActionEnded` itself the
    goo, subscribed before the contamination, would re-apply first and the ending contamination would win. Passives
    keep `ActionEnded`: their executions arrive through later events anyway;
  - `RemovedOnExit` (the goo doesn't use it): what it applied is undone when an entity leaves.
- Tracking (which entities it affects, removing what it applied) is shared with `Passive`, so both give the flags one
  meaning.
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

How it is drawn is the data-driven visuals plan's (decision 8); the goo is its first consumer and needs from it:
- the look of a patch of tiles from a tileable texture (the concept art made into one), drawn on the tiles a doodad
  covers, above the fog and below the overlays and entities, overlapping like two puddles where goos overlap;
- transitions for appearing, growing (spilling outward from the centre) and disappearing (draining away);
- a mark a behaviour puts on its unit (the contamination);
- an outline of an area (the 3×3 a fresh goo will spread to, also in the target preview).

On the goo plan's side:
- Seen like a unit (decision 6): the whole patch for its owner and, for others, while one of its tiles is visible
  (drawn over the fog then, like structure foundations).
- The area a doodad will grow to comes from the core (the size change its waiting behaviour will apply), so the view
  decides nothing.
- Until a doodad has a look, the engine draws any doodad generically (its tiles tinted, its upcoming area fainter,
  repainted at once when it grows or goes): nothing specific to the goo.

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
3. **Collision effects and growth** (core). Designs 3 and 4: the after-durations notification, `EntityStartedAction`,
   the tracking shared with `Passive`, the damage source rule. Gameplay test blueprint: the puddle's collision search
   applies a sticky debuff (vision and distance down until the end of the unit's next action, damage at that action's
   start), and the puddle grows to 3×3 at the end of the action phase and is gone at the end of the next. Scenarios I
   (new numbers): entering, landing or growing on a unit debuffs it at once; standing in it when any action ends
   debuffs it; at its own action's start the unit takes the damage, acts debuffed even after walking out and is clean
   once that action ends; still in the puddle then, it stays debuffed (the ordering); overlapping puddles debuff once;
   growth clipped at the map's edge; the debuff outlives the puddle by one action; a unit killed by the damage at its
   action start (the turn goes on); the damage is credited to the thrower. The passives' scenarios pass unchanged.
   `docs/turns.excalidraw` gets the new notification if its action end lists the hooks. *Verify:* pure .NET tests,
   bot report.
4. **Wondrous Goo** (data, bot, smoke save). Design 5; `data.json` regenerated. Core: the area a doodad will grow to
   (from its waiting growth; unit tested), which the generic doodad view tints fainter, so the rules can be played
   before the art. Bot upkeep: `RandomBot`'s tile targets get the goo accepted (the report's "abilities never
   accepted"; if not, a nudge toward tiles in the ability's area); `CommandContracts`: an accepted throw puts a goo on
   the tile on every peer. Smoke test: a save in `tests/save-replay/saves` that throws goo (a bot game with
   `LOWAGE_BOT_SEEDS`, or one played by hand), since the smoke saves cover every ability id.
   *Verify in game:* Revelators with a Shaman against a second client with a ranged unit. In the action phase, throw
   goo at a low ground tile within 4: the goo shows on both clients, its upcoming 3×3 fainter around it. The enemy
   unit standing in it (or moving onto it)
   is contaminated (vision and maximum distance −3, not below its minimum distance); at its action's start it loses 1
   health and stays contaminated through that action even after walking out; afterwards it is clean. At the end of
   the action phase the goo grows to 3×3; at the end of the next action phase it is gone. A throw at a high ground
   tile or onto goo is refused with a message. Save, load: the same.
5. **The goo's look** (data and assets; after the visuals plan's tile patches, transitions, marks and outlines; the
   user brings the concept art). Design 6 as data: the concept art made into a tileable texture in the visuals plan's
   tile layout, the goo's look, transitions and outline, the contamination's mark. Generic doodad UI (engine):
   inspecting a doodad (hover info, selecting a doodad's tile without a unit on it, the `EntityPanel`'s doodad TODO:
   description and timers) and the target preview with the area a doodad will grow to. The Godot smoke test stays
   clean (step 4's goo save replays a spreading goo, also through live delivery).
   *Verify in game:* on both clients, a goo landing (its outline around it), spreading as the planning phase opens
   (units it reaches marked at that moment), seen through the fog of war like a unit, draining away at the end of the
   next action phase, and two overlapping goos; once at each animation speed setting.
6. **Clean-up** (always last, `/implementation-plan`): move what lasts into the permanent docs (gameplay-systems.md:
   doodads, `CreateEntity`, collision effects, `SizeModification`, `EntityStartedAction`, stat minimums and the goo's
   decided rules; architecture.md: doodads on the map, ids from the shared random, synchronous collisions and the
   after-durations notification; testing.md: the blueprint's puddle; game-design.md's glossary if needed), delete
   this plan and its references, trim the context files. How visuals are drawn is the visuals plan's to document.

Steps 1 and 2 don't depend on each other; 3 needs 2; 4 needs 1 and 3; 5 needs 4 and the visuals plan's steps for
tile patches, transitions, marks and outlines.

## Open questions (for the visuals step)

1. Making the concept art into a tileable texture in the visuals plan's tile layout: by the user, or derived
   together from the art?
2. The outline of the 3×3 a fresh goo will spread to, also in the target preview: wanted?
3. How players inspect a goo: hover info only, or also selecting a goo tile without a unit on it (the entity panel
   showing its description and its timers)?
4. The contamination mark on units: a tint, an overlay on the unit (e.g. dripping goo), or only the behaviour in the
   entity panel?

## Later (not in this plan)

- The other doodads' needs: occupying space (a pathfinding entity like a unit: Pyre's cargo, Omen's rendition), being
  attacked (stats and the damage pipeline), stats copied from their source (Cannon), periodic effects (Vessel), tethers
  (Pyre), revealing tiles (Radar), `CreateEntity` of units and structures.
- High ground collision effects (`HighGround.OnCollisionEffects`, the high ground buff, a known gap in
  gameplay-systems.md) could reuse step 3's collision effects.
- `SizeModification` on units and structures.
