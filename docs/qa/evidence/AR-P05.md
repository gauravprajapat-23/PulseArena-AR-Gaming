# AR-P05 · Shared tabletop host verification

**19 December 2026 · All seven host checks completed · G3 physical acceptance pending**

Based on [1891330](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/189133078432a195385c98df780f3dbd7a02babc). Find the tested revision with `git log --diff-filter=A -1 --format=%H -- docs/qa/evidence/AR-P05.md`. See the [tracker](../../../DEVELOPMENT_TRACKER.md), [play instructions](../../../unity/SHARED_AR.md) and [printable reference](../../../unity/SharedMarker.svg).

## Task evidence

| Task | Host result |
| --- | --- |
| 01 · Common reference | [Frame tests](../../../tests/host/SharedFrameTests.cs) measured synthetic disagreement across four device poses. Degenerate, reversed, skewed, tilted and nonfinite samples failed calibration. No real sheet or camera was observed. |
| 02 · Transforms and fit | [SharedFrame](../../../unity/Assets/PulseArena/Runtime/Rules/SharedFrame.cs) estimates a rigid horizontal transform from two measured directions. The [protocol](../../../unity/Assets/PulseArena/Runtime/Lan/LanProtocol.cs) transmits fit and reference revision. Out-of-range quality, stale commands and attempts to bypass calibration were rejected. |
| 03 · Objective placement | Every peer reconstructs the same eight offsets from the round seed and fixed 0.23 m layout parameter. [SharedController](../../../unity/Assets/PulseArena/Runtime/SharedController.cs) caches the world targets relative to the local anchor. The [gate, prisms, drone and reactor](../../../unity/Assets/PulseArena/Runtime/SharedArt.cs) use procedural geometry. Ray tests use the rendered objective centre. |
| 04 · Competitive modes | [Loopback matches](../../../tests/host/LanRoomSocketTests.cs) verified the two-seat Duel limit, draw and rematch, Circuit changes at 30 and 60 seconds, scoring continuity and expiry at 90 seconds. All seats use a 400 ms cooldown and identical 100-point award. Host processing order breaks contested hits. |
| 05 · Cooperative mode | Two, three and four seats agreed on damage, wave, score and success. Reactor failed after ten unopposed strikes. The clock and damage paused while the only peer was reconnecting. |
| 06 · Recovery | [Controller tests](../../../tests/host/OfflineLabTests.cs) exercised the mode picker, swapped marks, successful rotated placement, scoring and 25 mm anchor displacement in all three modes. [Impaired sessions](../../../tests/host/LanImpairmentTests.cs) blocked input on local tracking loss and rejected stale updates. Reference reset froze the clock until all remaining participants realigned and confirmed. |
| 07 · G3 rehearsal | Synthetic placement checks, loopback sessions and 1,400 simulated input confirmations completed. Two retry scenarios exceeded the latency target. No physical G3 approval. |

## Calibration measurements

[RoomProvider](../../../unity/Assets/PulseArena/Runtime/AR/RoomProvider.cs) samples the same tracked plane in O, F, R, O order. Each mark requires at least 350 ms within 8 mm. Returning to O must agree within 12 mm. Horizontal arms must measure 120 ± 12 mm with a maximum 8 mm height spread, correct handedness and at most 8° skew. The resulting geometric fit ranges from 75 to 100. The anchor must resolve within 15 mm of O with at least 250 mm usable clearance. Reconstructed reference drift above 20 mm or yaw change above 5° triggers a reset while tracking is valid. Moving paper alone may leave the AR anchor unchanged. Players must report movement manually.

The initial exploratory check used the larger 0.30 m solo layout and produced maximum pairwise errors of 9.00 mm initially and 24.14 mm at the end. The final regression uses the shipped shared layout at 0.23 m. With random seed 530, 20 trials, four independent gravity-aligned coordinate systems, eight slots, ±2 mm per-axis sample noise and a final 9 mm local X shift, the largest initial difference was **7.13 mm**, the largest final difference **23.09 mm** and the largest single-view change **14.14 mm**. The regression bounds are 20, 40 and 30 mm respectively. These are measurements of the transform under prescribed noise. They cannot predict camera accuracy, human aiming error or tracking drift.

## Network measurements

PA2 replaces PA1. Each command carries the reference revision. Each snapshot includes mode, reference revision, integrity, recalibration state and four fit scores. No marker coordinates or camera frames travel between devices. The host trusts local calibration and hit declarations. Use private Wi-Fi because packets are unencrypted.

Each cell covers five deterministic sessions of 20 confirmed hits on the first peer. Inputs are spaced 700 ms apart. The clock advances in 20 ms steps. Delays cycle from 20 to 80 ms one way. The retry variant adds 120 ms to every fifth transmission while preserving stream order. Latency runs from input to score confirmation on the same simulated peer. The 95th sorted observation of 100 gives p95.

| Mode | Seats | Simulated p95 with jitter | Simulated p95 with jitter and retries |
| --- | ---: | ---: | ---: |
| Pulse Duel | 2 | 140 ms | 140 ms |
| Arena Circuit | 2 | 140 ms | 140 ms |
| Arena Circuit | 3 | 140 ms | 220 ms |
| Arena Circuit | 4 | 140 ms | 160 ms |
| Team Reactor | 2 | 140 ms | 140 ms |
| Team Reactor | 3 | 140 ms | 220 ms |
| Team Reactor | 4 | 140 ms | 160 ms |

All 1,400 confirmations arrived with consistent scores. The three-seat retry results exceed the project target of less than 200 ms. The retry pattern is deterministic and depends on send order. These samples cannot rank real networks or player counts. The separate [TCP test](../../../tests/host/LanTransportTests.cs) confirmed that an idle link attempts a nonblocking write immediately in both directions without waiting for the next sender poll. This removes a source of frame delay in live sockets. The simulation uses its own transport.

## Reproduction

Run the [host commands](../../../README.md) with loopback enabled. This run used Debian 13, Roslyn 4.10, C# 9, .NET 8.0.11, NUnitLite 3.14.0 and the sources linked by [PulseArena.Host.csproj](../../../tests/host/PulseArena.Host.csproj), invoking the compiled entry point with `--noresult --workers=0`. Tests used simulated Unity input, tracking and graphics, real local sockets and an in-memory network.

- 145 C# cases passed, including 54 network tests, four frame tests and 22 controller tests. Eleven Python and 15 JavaScript tests passed. Total across suites was 171.
- All 21 runtime files compiled without errors using Unity 6000.3.30f1 engine and Mono managed references, AR Foundation and ARCore 6.3.5, Core Utils 2.5.3 and XR Management 4.5.3. The [G1 exclusions](G1.md) apply. This check does not render the scene or verify an Editor import, IL2CPP or Android build.

## Physical G3 matrix · NOT RUN

Follow the [measurement protocol](../GATES.md) and [record template](../RECORD.md) after the Android and device work resumes. Complete G1 first. For each row run both a private router and a hotspot with WAN disconnected. Record the exact revision, build, device models and versions, lighting, surface and distance without storing imagery, codes, identifiers or coordinates.

| Handsets | Modes | Router | Hotspot |
| --- | --- | --- | --- |
| 2 | Duel, Circuit, Reactor | Pending | Pending |
| 3 | Circuit, Reactor | Pending | Pending |
| 4 | Circuit, Reactor | Pending | Pending |

1. Use one agreed reference within 2 m. For each configuration record at least 20 independent attempts including failures. Require at least 95% within 30 seconds and at most 20 cm between reconstructed positions. Check at placement and at round end. Record drift separately.
2. Measure at least 100 validated echoes per scenario on the originating handset. Require p95 below 200 ms. Check local response below 100 ms at p95, sustained 30 FPS over ten minutes, thermal status and visual readability.
3. Check marker movement, loss of tracking, inactive hits, stale commands, disconnect, rejoin, expiry, host shutdown, rematch, contested hits, contribution totals and discovery fallback. Repeat the three-seat tests with loss and jitter. Record failures, retests and reviewer sign-off before closing G3.
