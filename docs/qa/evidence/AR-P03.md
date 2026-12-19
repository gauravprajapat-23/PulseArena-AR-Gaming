# AR-P03 · Offline solo run 01

**19 December 2026 · Host checks passed · G1 and G2 still open**

Based on [1d0b1b9](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/1d0b1b95d1a2d9a60eefcbde63dac6072a95b27b). Find the tested revision using `git log --diff-filter=A -1 --format=%H -- docs/qa/evidence/AR-P03.md`. See the [tracker](../../../DEVELOPMENT_TRACKER.md) and [controls](../../../unity/DEFENSE.md).

## Host results

| Task | Evidence |
| --- | --- |
| 01 · Original models | [Hull generator](../../../unity/Assets/PulseArena/Runtime/Rules/DroneShape.cs) produces 32 Mite, 76 Orbiter, 40 Sentinel and 92 Guardian triangles, including the eye. Tests checked distinct counts, palette indices and vertex bounds. See [provenance](../../../LICENSE.md). |
| 02 · Waves | Same seed and input schedule reproduced five stages and 2,750 points. Idle defense reached zero integrity. The inactive guide timed out at 120 seconds. |
| 03 · Guardian | Three phases yielded 1,050 points. Checked shield rejection, block timing, recovery hits, reactor damage and defeat. |
| 04 · Tools and abilities | [Rule tests](../../../unity/Assets/PulseArena/Tests/Editor/DefenseTests.cs) covered burst, link release, energy costs, switching during cooldown, guard, repair, slowed hazards, lens duration and interruption. |
| 05 · HUD and cues | [Controller tests](../../../tests/host/OfflineLabTests.cs) exercised logical control bounds at 604×348, 800×360 and 1280×800 with simulated insets. Five generated 4,410-sample tones stayed within range. Muting and reduced-motion suppression of vibration passed with simulated output. |
| 06 · Guide | Three successful direct target interactions and one Guard activation advanced to wave two. Premature activation failed. Replay and skip worked. |
| 07 · Offline regression | Target Lab, Drone Defense and Core Guardian completed using simulated AR. Tested manual pause, tracking loss, re-placement, retry, repeated formation with a fresh ID, saved result reload, corruption detection and duplicate protection. |

The first controller run caught an immediate Echo press being discarded after switching tools. The fix updates the input revision for the unchanged formation. The regression now covers immediate press, hold and release.

[Defense rendering](../../../unity/Assets/PulseArena/Runtime/DefenseArt.cs) reuses four hull meshes and three contact slots, their shield rings and glyphs. No per-wave model creation occurs. Hull counts exclude rings, glyphs, UI and the reactor. On-device draw calls, thermal behavior, visual clarity and playback remain unmeasured.

## Run environment

Linux x86-64, Roslyn C# 9, CoreCLR 10.0.11 and NUnitLite 3.14.0. The runner denied IPv4 and IPv6 socket creation to the C# process, checked both denials and ran the sources linked in [PulseArena.Host.csproj](../../../tests/host/PulseArena.Host.csproj). Unity services, tracking, rendering, touch delivery and sound output were simulated. The native controller, game rules, mesh and sample generators, HUD logic and local disk store ran directly.

- 74 C# tests passed, including 10 defense rule and model tests, 16 controller tests, 19 Target Lab rule tests, 21 AR provider tests, 5 storage tests and 3 trial logger tests.
- 11 Python and 15 JavaScript regressions passed separately with loopback available. Total across suites was 100.
- All 13 runtime C# sources compiled against the managed Unity and XR references described in [G1](G1.md). This check excludes Editor import, shader processing and Android packaging.

Repeat the [host procedure](AR-P02.md) with the current source revision. The [repository commands](../../../README.md) also run structural checks. No Android build, physical test or performance measurement was performed.

## Pending G2 trial

1. Complete [G1](../ANDROID_TRIAL.md) and identify the exact revision, build, phone, OS and AR service version. After setup enable airplane mode and keep Wi-Fi off.
2. Complete Target Lab, Guided defense through wave five, and all Guardian phases. Test a loss, a missed hit, Sentinel symbols, shield timing, hold and release, volume, reduced motion, vibration and high contrast. Check cue visibility on bright and dark backgrounds.
3. Pause, obscure tracking and background the app. Check that damage, energy, time and inputs freeze. Re-place before resuming. Repeat the formation, force-close after saving and relaunch offline. Verify one receipt per completed match and the last score for each mode.
4. Measure ten minutes on the mid-range reference handset using the [gate protocol](../GATES.md). Record per-minute frame counts, p95 intervals, tracking interruptions, thermal changes and sustained FPS against the 30 FPS target. The G1 collector only measures Target Lab. Use native profiling for the other modes.
5. Add a [separate record](../RECORD.md) with actual outcomes and retest any failures before approving G2. Keep device serials and room imagery out of Git.
