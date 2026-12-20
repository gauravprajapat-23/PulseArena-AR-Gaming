# AR-P06 · Interface and content verification

**20 December 2026 · Nine tasks host verified · G4 open**

Base revision [9fa09cb](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/9fa09cb55608c57219de4dccd0da78944e8f2fd1). Identify this run with `git log --diff-filter=A -1 --format=%H -- docs/qa/evidence/AR-P06.md`.

## Screen coverage

| Task | Coverage | What passed |
| --- | --- | --- |
| 01 | [Interactive prototype](../../../prototype/interface/index.html) | Open the local HTML file with its adjacent CSS and JS. The selector reaches all 30 screens. The browser uses fictional guests, in-memory data and simulated matches. |
| 02 | UI-01–06 · [Guest setup](../../../tests/host/ArenaShellTests.cs) | Missing graphics and retry, incomplete profile, alias rules, adult and space checks, denial, late callback, timeout, AR update, unsupported device and thermal warning. Screen practice pauses on background and grants no rewards. |
| 03 | UI-07–09 · [Home and routes](../../../unity/Assets/PulseArena/Runtime/ArenaShell.cs) | Home opens solo, practice, rooms and profiles. A player can equip a skin from the briefing and return. Repeated visits to Shop and Equipment keep Back usable. Cancelling setup retains the existing practice preference. |
| 04 | UI-10–14, 21–23 · [Controller tests](../../../tests/host/OfflineLabTests.cs) | Stable placement, guided steps, skip, solo results, lock, pause, shared marker placement and recovery run with simulated tracking. HUD rectangle tests cover inset phone and tablet layouts. |
| 05 | UI-15–20, 24 · [LAN tests](../../../tests/host/LanImpairmentTests.cs) | A three-seat host admits two guests and rejects the fourth player. Sun and Tide stay balanced. Ready players cannot switch. Simultaneous Guard requests block one impact. The next wave and rematch restore the charge. [PA3 checks](../../../tests/host/LanProtocolTests.cs) reject old versions and inconsistent room data. |
| 06 | UI-25–27 · [Progress tests](../../../tests/host/ProfileViewTests.cs) | Saved solo receipts supply XP, credits, hit totals, levels and milestones. Damaged or misplaced files flag incomplete totals. LAN results stay in the room. Gear persists across visits. Daily claims and unlocks belong to AR-P07. |
| 07 | UI-28–30 · [Settings and privacy](../../../unity/Assets/PulseArena/Runtime/ProfileViews.cs) | Settings persist. Defaults preserve results. Copy exports a local summary. Cancel and Back preserve data. Confirm clears owned records and preferences while preserving unrelated files and keys. Native purchases stay unavailable. Only the prototype simulates cancellation. |
| 08 | [Content register](../../../unity/CONTENT.md) | [Tests](../../../tests/host/CosmeticsTests.cs) cover 12 skins, eight trace profiles, six emblems, saved selection bounds, mid-round restrictions, six distinct synthesized waveforms and muting. |
| 09 | [Browser audit](../../../prototype/interface/audit.cjs) and [native controls](../../../tests/host/ArenaShellTests.cs) | 120 browser layouts passed. Unity host checks measured logical button sizes and separation along the tested paths. Device readability remains open. |

## Reproduce on a host

Run the [repository checks](../../../README.md) from the project root with local sockets enabled. This run used Debian 13, Roslyn 4.10, C# 9, .NET 8.0.11 and NUnitLite 3.14.0 with the [host project](../../../tests/host/PulseArena.Host.csproj) source list, UNITY_ANDROID and `--noresult --workers=0`. **170 C#, 11 Python and 15 JavaScript tests passed**. The separate reference compile covered all 24 runtime sources with zero errors using the managed Unity and XR references described in [AR-P05](AR-P05.md). The [G1 exclusions](G1.md) apply.

For the browser audit install Playwright and its Chromium browser in a development environment, then run `node prototype/interface/audit.cjs`. Set `CHROMIUM` to the local executable path for a separately installed browser. This run used Playwright 1.62.1 and headless Chromium 137. The prototype itself needs no packages or server.

- Screen sizes were 360×800, 800×360, 1024×768 and 1280×800. Checks cover horizontal overflow, HUD height, label and control bounds, and 48 CSS pixel touch targets. Menus can scroll vertically. Interactive paths include launch retry, permission denial, practice fallback, solo recalibration, team alignment, rejoin, guest start, equipment, purchase cancellation and cancelled reset.
- The lowest tested text contrast against the menu surfaces was 5.71 to 1 in standard mode and 6.81 to 1 in enhanced mode. Control edges measured at least 4.12 to 1. These values cover the tested CSS tokens. Camera imagery and device font rendering need separate checks.
- Unity uses landscape. Host layouts used 604×348, 800×360, 1024×768 and 1280×800 with simulated insets. The host doubles do not measure Android density, font shaping, soft keyboard occlusion or actual touch response.

## Open checks

All phones in a room require PA3. The [three-seat delay finding](AR-P05.md) reproduced at 220 ms p95 for Circuit and Reactor under simulated retries, above the target of less than 200 ms. Confirm on real networks. G1–G4 stay open. Unity import, APK build, camera, audio, vibration, on-device layout and multiplayer acceptance are pending. G4 also needs AR-P07 persistence and recovery tests. No CI, billing, deployment or publishing was enabled.
