# Bot plan: verification and an AI player

What the headless runner's bot (`runner/LowAgeRunner/Bot.cs`, see testing.md "Bot games") verifies in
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
  message): a summary, the groups (games, ended, average turns, games with new problems, weights), the games with
  problems and the problems grouped by kind, each with its count, the games it appeared in, and its first occurrence
  (game, turn, phase, peer, the event that was just applied, the entity by blueprint, owner, id and position, the
  values found and expected). Problems matching a known issue (`BotGames.KnownIssues`, each pointing to its entry
  below) are listed apart; the run fails on new ones. Every implementation task reads the report after its tests
  (CLAUDE.md, definition of done, step 2).
- **Many bots** (2026-12-15): groups of games, each with its own varied weights (group 0 the defaults), 3 groups ×
  100 games of up to 30 turns, all in parallel within `dotnet test`: about 5 minutes on a 12-thread machine (~1.2
  games/s with the server GC, which the test project uses: the workstation GC halved it). The user asked for hundreds
  of groups × hundreds of games; at this throughput 3 × 100 is what fits 5 minutes, so the number of groups was
  reduced. Longer soaks: `LOWAGE_BOT_GROUPS`, `LOWAGE_BOT_GAMES_PER_GROUP`. A parallel game plays exactly like a
  sequential one (checked once, comparing their end states without entity ids).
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
- **A larger unit stepping off high ground overlaps an ally or a structure on the low ground** (300 bot games,
  2026-12-15: game 10005, the Leader stepped down from an Outpost onto a Slave; game 68, the Leader stepped down and
  kept covering the Outpost's tile). Cause: `Movement.CanStandOn` skips every covered tile the moving unit itself
  occupies at its current position (to ignore its own footprint), but it skips the whole tile, so whatever else stands
  there on the low ground is never checked; coming down from high ground, its footprint there includes low ground tiles
  with other entities. It should only ignore the moving unit itself. **To fix together with the entry above** (same
  function), with tests.
- Both are registered as a known issue in `BotGames` (reported, not counted as new) until fixed; remove the entry then.
- Not a problem: a defeated player's stockpile can exceed their storage, which went with their entities; the
  resource check skips defeated players. Open question for later: when a storage structure is destroyed in a running
  game, should the stockpile above the remaining storage be lost? (Today it stays.)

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

## AI player (investigation, 2026-12-15)

Question (the user): how hard is it to turn the random bot into an AI a real player can play against, now that it lives
in the test runner? What would it take to make it a player in the game?

### Where things stand

- **The design already expects it.** The core entity model's agreed design ("Perspectives" in
  `core-entity-model.md`): an AI opponent is a core `Game` for its own perspective plus a controller issuing events like
  a human client, and the engine renders only the human's `Game`. So an AI sees only what a player in its seat sees
  (its own fog of war), and saves and replays need nothing special: its commands are ordinary events.
- **The bot is mostly that controller already.** `Bot` decides only through its peer's `LocalPlayer` (commands and
  queries a human has) and the core `Game` (what it sees). Its ties to the runner are small:
  - after each command it calls `Session.Run()` to let the requests travel through the relay and come back applied
    (9 calls); in a real game that round trip is asynchronous (the network, the server, frames);
  - `BotGame` drives whose turn it is by inspecting the session; in a game, the AI reacts to its own `Game`'s turn
    flow instead;
  - a `Game` needs an `IGameHost`/`IMapView` (`RecordingHost` in the runner); an AI needs a no-op one.
- **The server is the natural host.** Local play already starts a local server process and connects to it
  (`MainMenu.OnPlayLocallyPressed` → `Server.RunLocalServerInstance`), and online games run on the server too, so an
  AI hosted there works for single-player and multiplayer alike. The server already records every event, relays it to
  the clients and runs the core `SessionCoordinator` over all players' stable ids
  (`Players.Instance.GetAllStableIds()`). An AI seat there is what the runner's `Peer` is: its own `Game` fed every
  recorded event in order, its requests registered as if they came from a client (`OnRegisterNewGameEvent`), its
  acknowledgements (`AbilityExecutionCompleted`, phase and action ends) coming from its `Game` automatically.
- **What the engine side lacks:**
  - players are network peers: `Players.Instance` entries have a peer id, the lobby adds them when they connect, the
    server waits for each one's `OnClientLoaded`. An AI needs an entry without a connection (a reserved id), added by
    the host in the lobby, always ready, reported as loaded by the server itself; nothing may target it with an RPC
    (today only the server is targeted by id, broadcasts are fine);
  - saves don't know which players were AIs (`SavePlayer`: faction, team, name), so loading a game can't bring its AI
    seats back without a save format change.
- **The real gap is the AI's play, not its wiring.** The random bot is legal but aimless (it ended 74 of 300 games
  within 30 turns, mostly by chance); as an opponent it needs a strategy layer: an economy and build order per
  faction, producing an army, choosing targets (focus fire, the enemy's key entity), defending its own key entity,
  using abilities where they help, and difficulty levels. That is open-ended work; the bot games can measure it (AI
  vs random bot, AI vs AI: win rates, game length) in the report.

Estimate: wiring an AI seat into the game is moderate (a few PRs, mostly engine-side lobby/server/save work); a
playable-but-weak opponent comes with it; a good opponent is the large, open-ended part.

### Milestones (proposed)

1. **AI project.** Move the bot's decisions into a pure .NET project `ai/LowAgeAI` (depends on the core only):
   `AiPlayer` (a seat: its `Game`, a no-op host and map view, its controller) and an asynchronous controller: on each
   tick it issues the next command only when its `Game` has applied everything it requested before (no `Session.Run`
   inside), and it reacts to its own turn flow (its planning phase, its actor in action). The decisions stay the
   current `Bot` logic with `BotWeights`. The runner's `Bot`/`BotGame` become a thin adapter (tick and run the
   session), so the bot games keep testing exactly the AI that plays in the game. Done: bot games unchanged in
   results and duration.
2. **AI seats on the server.** `Players` entries for AI seats (reserved ids, a name, faction and team, always ready);
   lobby: the host adds and removes AI seats and picks their faction and team; `ServerGame` creates an `AiPlayer` per
   seat, feeds it every recorded event in order, registers its requests like a client's, reports it loaded, confirms
   its map ready, and ticks it every frame; the clients show AI players like others. The runner gets a session with
   AI seats driven by ticks (as the server does), checked by a scenario. Manual: play locally against one AI, two
   humans and one AI, and AI against AI watched by a human.
3. **Saves with AI seats.** `SavePlayer` records whether a seat was an AI (a save format change: game version bump
   and tag); loading a save brings its AI seats back on the server; a save made against an AI replays and continues.
4. **Pacing and presentation.** AI commands are spaced out in the action phase (a configurable delay, so a human can
   follow), its planning doesn't hold the phase up; the UI marks AI players.
5. **A real opponent.** A strategy layer on top of the legal commands: per-faction economy and build orders,
   production, target selection (focus fire, the enemy's key entity), defending its key entity, ability heuristics,
   retreating damaged units; difficulty levels (weights and handicaps, never extra information). Measured by bot games
   (AI vs random bot, AI vs AI, per faction) with win rates and game lengths in the report.
6. **Later, if needed:** decisions on a background thread (deeper search), learned weights (the `BotWeights.Vary`
   groups already explore the weights; the report could rank them by win rate).

### Decisions to make (the user)

1. Where AI seats run: on the server (recommended: one place for local and online games; the server already
   coordinates every player) or on the host player's client.
2. The first goal: a playable but weak opponent first (milestones 1–4), then improving it (5); or a competent AI
   before it is offered in the game.
3. Whether saves remember AI seats (milestone 3: a save format change and a game version bump).
4. Which games: one human against AIs, mixed (several humans and AIs), AI against AI with humans watching.

