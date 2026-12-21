# AR-P09-01 and AR-P09-08 · Stationary play review

20 December 2026 · Host only · [FR-05](../../PULSE_ARENA_AR_PRD.md)

The adult and private-space prompts are player confirmations. The game cannot tell whether a space is private, detect a bystander or establish that a table is safe. Before play, clear the space, keep people outside the camera view and stay in one spot. Pause if conditions change or the marker moves. Stop if uncomfortable. Only virtual objects are targets.

## Regression evidence

The same [12 safety cases](../../tests/host/SafetyTests.cs) ran against an isolated copy of AR-P08 at `c74b067` and the updated controller. Before the fixes 3 passed and 9 failed. After the fixes all 12 passed. The focused run with [21 existing provider tests](../../tests/host/RoomProviderTests.cs) passed 33 of 33. The host supplied synthetic positions, timestamps, camera callbacks, permissions, thermal readings and local loopback connections. Run from the repository root with .NET 8 and IPv4 loopback.

```sh
dotnet run --project tests/host -- --noresult --workers=0 --where="test =~ 'OfflineLabTests.Safety' or class =~ 'RoomProviderTests'"
```

| Finding | Before | After |
| --- | --- | --- |
| Interruption and return · 3 cases | A checked space persisted after loss of focus. A late permission grant could restart scanning. Recalibration could start while paused. | [Lifecycle handlers](../../unity/Assets/PulseArena/Runtime/TargetLab.cs) invalidate the check and cancel pending scans. Both focus and resume are required before explicit recalibration. A held pulse cannot carry over. |
| Movement · 2 cases | Camera motion while awaiting the anchor was ignored. A 30 cm move before placement followed by another 16 cm could still spend energy. | [RoomProvider](../../unity/Assets/PulseArena/Runtime/AR/RoomProvider.cs) checks the existing 45 cm limit from the first tracked position as well as the controller’s placement check. Moving too far interrupts setup or play. A late anchor cannot replace the next scan. |
| Frame freshness · 1 case | Decreasing timestamps kept an old image eligible for interaction. | After a timestamped frame, missing, repeated or decreasing timestamps cannot refresh the stream. A stale stream over 500 ms stops input. |
| LAN · 3 cases | An invite confirmation could hide a heat alert. Opening squad controls kept camera and readiness active. Guard could apply after tracking failed between updates. | [LAN controls](../../unity/Assets/PulseArena/Runtime/LanController.cs) prioritize heat and interruption messages, unplace before squad selection and check tracking at Guard activation. |
| Solo alerts · 3 cases | Low light, excessive motion and unavailable camera already blocked a shot before the next update. | Drone Defense and Core Guardian retained visible warnings, blocked input and released the camera. |

## Pending on hardware

- Repeat focus, task switching, permission dialogs and AR service installation in different callback orders. A system dialog can interrupt setup and require a deliberate retry. Check cold start and resume after permission revocation.
- Compare tracking loss, anchor drift, plane changes and missing timestamps under different lighting. A provider without timestamps can only be assessed by frame arrival. The displacement check starts at the first tracked frame, measures phone position and cannot distinguish body motion from arm motion or tracking drift.
- Confirm that heat warnings and camera shutdown are visible on each tier. Thermal availability and polling delay depend on the device. Exercise stale feeds, pause and peer inactivity with actual phones in the [physical matrix](GATES.md). Keep G1–G5 open.
