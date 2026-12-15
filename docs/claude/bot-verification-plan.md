# Bot verification plan

What the headless runner's bot (`runner/LowAgeRunner/Bot.cs`, milestone 5 of `headless-runner-plan.md`) verifies in
each game and how it reports the problems it finds. Agreed with the user on 2026-12-15: problems are logged into a
report and the game goes on (it doesn't stop at the first one); start simple, extend in the order below.

## Done

- **Logging instead of stopping:** a problem found in a game is recorded with its context and the game continues. Two
  exceptions: an exception thrown by the game ends that game (its state can't be trusted), and once a game's peers
  diverged, only the first divergence is described (later ones are counted). The other games still run.
- **Rule invariants, checked on every peer after every event it applies:**
  - resources: no stockpile below 0; a limited resource not above the storage it is stored as;
  - vitals: health and shields between 0 and their maximum; a complete entity that isn't being destroyed has
    health above 0;
  - action economy: no action count below 0;
  - occupation and position: placed entities inside the map; every tile an entity occupies lists it as an occupant
    and every occupant of a tile occupies it; no two units on the same tile; a unit on a structure's tile only where
    the structure lets it stand (walkable areas, high ground); a unit marked as on high ground stands on high ground.
- **Game-level checks:** peers consistent at every sync point, the game progresses (it ends or reaches the turn
  limit), it reaches combat, its save replays to the same shared state from every perspective, and some games end.
- **Report:** one `report.md` per run (written under the temp folder, its path in the test output and the failure
  message): a summary, a table of the games (seed, delivery, weights, turns, result, problems) and the problems grouped
  by kind, each with its count, the games it appeared in, and its first occurrence (game, turn, phase, peer, the event
  that was just applied, the entity by blueprint, owner, id and position, the values found and expected). The run
  fails when the report lists any problem.
- **Many bots:** `dotnet test` runs the bot games in parallel within the test (8 games in ~13 s); a parallel game
  plays exactly like a sequential one (checked once, comparing their end states without entity ids).
- **Tests of the checks:** `BotChecksTests` breaks each invariant on purpose and expects its finding; a correct game
  has none.

## Found so far

- **A size 2 unit on high ground overlaps a structure without high ground** (soak of 48 games, game 117 with varied
  weights): the Revelators' Leader (2×2) stood on an Outpost's high ground (1×1) at (0, 3); its other three tiles were
  low ground, one of them inside the UEE Battery Core. Standing partly on an *ascendable* high ground (the Outpost has
  one) is intended: otherwise larger units would be at a big disadvantage, since enemies could easily hold such
  positions; standing partly on a pure high ground (without an ascendable) is not allowed (the user, 2026-12-15). The
  bug is the overlap with the Battery Core, a low ground entity providing no high ground: the pathfinding offered the
  point, and `Movement.CanStandOn` skips covered tiles without a high ground tile at a high ground point. **To fix
  later:** check how the occupation of units on high ground is calculated when part of it overlaps a low ground
  entity without high ground, fix it, and cover it with tests in the pathfinding project (and a runner scenario).

## Later, in this order

1. **More invariants:**
   - references: nothing points to a destroyed entity (the initiative queue, the actor in action, "targeted by" marks,
     queued ability foci, behaviour origins, build helpers, "working on" entries);
   - abilities and behaviours: cooldowns and durations not below 0, stack counts matching their stacked instances,
     "working on" matching the queued foci, action counts not above their maximum;
   - turn flow: turns and phases only move forward; the actor in action exists, is alive and has actions;
   - defeat: a defeated player has no entities; once the game is over nothing else happens;
   - vision: a player always sees their own entities.
2. **Command contracts:** every command the game accepts takes effect on every peer (a move ends on the target with
   the path's cost spent; an attack lands or uses an interception; an ability is queued, then executed or requeued,
   never silently dropped; a placement becomes a candidate, then is placed where it stood or cancelled for a
   conflict; a cancel refunds the payment and the action); every refusal has a message.
3. **Liveness and runaway detection:** every ability execution is acknowledged by every peer; an action phase ends
   within a bounded number of actions; events per turn are capped and reported with the event types that dominate
   (e.g. an infinite trigger loop); slow turns are reported.
4. **Determinism and saves:** the same seed played twice gives an identical event log (entity ids are random GUIDs
   today, so compare without them or seed them); the save is replayed and
   compared at checkpoints (every N turns, at a sync point), not only at the end, to narrow down where a live game and
   its replay part; every event survives a serialization round trip.
5. **Richer reports:**
   - divergences as entity and field differences (e.g. `Marksman f58b… / ActionEconomy.Ability: −1 ≠ 0`) instead of
     snapshot lines;
   - what led there: the last events in readable form, each bot's last commands with their results, the entity's
     history (created, damaged, behaviours attached and removed, abilities queued and executed);
   - output files next to `report.md`: `game.save` (the session's events, loadable in the game to watch the problem),
     the snapshots compared and their diff;
   - a one-line reproduction (seed, weights, delivery, until event N);
   - grouping across many games by check, top core stack frame and blueprint, with the smallest reproducing seed;
   - the content: `data.json`'s hash and the content items involved, so data-only regressions point to their item;
   - severity: crash, desync, replay mismatch, rule violation, stall, suspicious.
6. **Soak script** (e.g. `tools/bot-soak`): many seeds and varied weights on demand (the repository has no CI),
   writing the grouped report and statistical signals: abilities never accepted, dominating refusal reasons,
   entities never built, win rates per faction, average game length.
7. **Shrinking:** the bot records its commands; a failing game is replayed with commands removed while the problem
   stays, down to a minimal sequence, which becomes a handwritten scenario on the gameplay test blueprint once fixed.
