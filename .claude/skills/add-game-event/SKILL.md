---
name: add-game-event
description: How to add a new networked game event (IGameEvent) to The Low Age so a state change is synchronized to all peers, replayable from saves, and coordinated by the server. Use when a new player action or server decision must change shared game state.
---

# Add a game event

Background: `docs/claude/architecture.md` → "Lockstep game events". The server relays and coordinates; every client
simulates. Saves are lists of serialized events, so events must replay deterministically.

1. **Decide the shape**
   - Client action broadcast to all → single event (e.g. `UnitMovedAlongPathEvent`).
   - Needs all players / server arbitration → `XxxRequestEvent` (client) + `XxxResponseEvent` (server), and possibly
     a `XxxResolvedEvent` ack per client (see planning/action end).
2. **Create the class** in the core: `core/Events/XxxEvent.cs` (namespace `LowAgeCore`, no Godot types)
   ```csharp
   namespace LowAgeCore;

   public class XxxEvent : IGameEvent
   {
       public Guid Id { get; init; } = Guid.NewGuid();
       public required Guid SomeEntityId { get; init; }   // reference entities by InstanceId, players by StableId
   }
   ```
   Only JSON-serializable data (ids, value objects like `AbilityId`, `Vector2Int`, lists). No node references.
   Serialization goes through `GameEventSerializer`/`GameEventTypeBinder` (allowlist + stable `$type` names, written
   without assembly): every `IGameEvent` and `IAbilityFocus` type is allowed automatically. A framework type that ends up
   with a `$type` (e.g. an array in an `IEnumerable<T>` property) must be added to
   `GameEventTypeBinder.AllowedFrameworkTypes`, otherwise serializing fails fast. **Renaming** an event or focus class
   changes its serialized name: add the old name to `GameEventSerializer.LegacyNames` so old saves still load.
3. **Request it from the core**: the rule or `LocalPlayer` command that decides it calls the game world's `Request`
   (e.g. `Movement`, `Combat` in `core/Game/Rules`); the core `Game` raises `EventRequested`, which `ClientGame` (and
   the AI seats, and the runner's peers) send to the relay. Nothing in input or UI builds events.
4. **Apply it**: add a `case` in the core `Game.Apply` (`core/Game/Game.cs`) and apply the core rules there; an
   engine-side extra (a view to show) goes through an `IGameHost` method (`core/Game/IGameHost.cs`) that `ClientGame`
   and the runner's `RecordingHost` implement. Received events always go through the game's ordered queue
   (`GameEventQueue`), never applied directly, so every peer and every save applies them in the same order. Applying
   must not depend on which player is local, except for the perspective's own concerns (intents, own plans, vision).
5. **Server**: if the server must react (aggregate, gate phase transitions, answer), add a `case` in the core
   `SessionCoordinator.HandleEvent` (turn and phase coordination in `TurnCoordinator`); what it raises, `ServerGame`
   relays.
6. **Saves/replay**: a replayed save requests nothing (`Game.Events` knows it is loading), but its events are still
   applied. A *new* event type is compatible with old saves. **Changing an existing event's shape bumps
   `Save.CurrentGameVersion`** (tell the user old saves may no longer replay) and the bumping commit gets a pushed
   lightweight tag `vX.Y.Z` (CLAUDE.md, rule 4).
7. **Test it**: a runner scenario that plays the event between peers (`tests/core-tests/Runner`), and the bot games
   (a new player command also needs bot upkeep, CLAUDE.md definition of done, step 7). Update `docs/turns.excalidraw`
   and architecture.md if the turn handshake changed. Run `/verify`.
