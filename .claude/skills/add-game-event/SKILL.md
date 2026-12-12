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
   changes its serialized name: add the old name to the binder's `legacyNames` so old saves still load.
3. **Raise it on the client**: the owning node exposes `public event Action<XxxEvent> Xxx = delegate { };`; wire
   `+= RegisterNewGameEvent` in `ClientGame.ConnectSignals` and `-=` in `DisconnectSignals`.
4. **Apply it**: add a `case` in the core `Game.Apply` (`core/Game/Game.cs`). Apply core rules there directly; for
   parts that still live in nodes add an `IGameHost` method (`core/Game/IGameHost.cs`) implemented by `ClientGame`,
   which delegates to the owner's `HandleEvent(XxxEvent)`. Never call `ExecuteGameEvent` directly on the client — received events go through `GameNode`'s ordered queue
   (`EnqueueGameEvent` → `ExecutePendingEvents`), which guarantees the same ordering on every peer and in saves.
   Applying must not depend on which player is local unless intentionally (e.g. UI only).
5. **Server**: if the server must react (aggregate, gate phase transitions, emit a response), add a `case` in
   `ServerGame.ExecuteGameEvent` + `HandleEvent`; emit server events via `OnRegisterServerEvent`. Turn/phase
   coordination belongs in the core `TurnCoordinator` (`HandleEvent` overload; decisions via its `EventRaised`).
6. **Saves/replay**: make sure replay during `LoadingSavedGame` behaves (registering is suppressed while loading;
   handlers still run). Adding a *new* event type is compatible with old saves. **Changing an existing event's shape
   requires bumping `Save.CurrentGameVersion` (core)** (saves store `GameVersion` + `DataHash`) and telling the user old saves
   may no longer replay. Then tag the commit that bumps it with the new version, like the earlier versions (lightweight tags `vX.Y.Z`
   on the bumping commit, e.g. `v0.6.6`): `git tag vX.Y.Z <commit>` and `git push origin vX.Y.Z`.
7. Update `docs/turns.excalidraw` / `docs/claude/architecture.md` if the turn handshake changed. Run `/verify`.
