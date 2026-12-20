# AR-P07 · Offline progression host verification

**20 December 2026 · Six tasks host verified · G4 device approval pending**

Based on [AR-P06 at 7a2f770](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/7a2f77074f53becc86ac52d15809ba6689e0d6f2). Find the tested revision with `git log --diff-filter=A -1 --format=%H -- docs/qa/evidence/AR-P07.md`. See the [tracker](../../../DEVELOPMENT_TRACKER.md) and [reward and storage rules](../../../unity/PROGRESSION.md).

| Task | Evidence |
| --- | --- |
| 01 · Guest identity | [Guest store tests](../../../tests/host/GuestStoreTests.cs) exercised preference migration, staged first save, concurrent writes, identity conflicts, damaged primary and backup, future versions, linked files and selective reset. The controller showed recovery or a blocking retry screen as appropriate. |
| 02 · Match receipts | [Reward tests](../../../tests/host/RewardTests.cs) preserved v1 totals. A 12-way retry produced one match and one bonus. Complete pending files recovered once. Torn writes could be retried. Cross-mode ID reuse was rejected and copied legacy duplicates flagged. |
| 03 · Equipment | [Inventory tests](../../../tests/host/CosmeticsTests.cs) covered 29 items, restored selections without preferences, earned unlocks, invalid saved choices, corrupt history, failed equip rollback, and active match and room restrictions. |
| 04 · Local claims | Two daily missions and three milestones passed eligibility, replay, calendar rollover, stale UI, date rollback and corrupt-claim checks. The progress view refreshes on a local date change and checks eligibility again at claim time. |
| 05 · Privacy and erase | [Controller flows](../../../tests/host/ProgressionFlowTests.cs) covered clipboard contents, incomplete setup, cancelled and confirmed reset, blocked storage, interruption after partial deletion, a new guest identity and fresh safety confirmation. [Privacy tests](../../../tests/host/ProfileViewTests.cs) retained unrelated files and rejected linked directories. |
| 06 · G4 host matrix | [Browser walkthrough](../../../prototype/interface/audit.cjs) checked all 30 screens at four sizes, simulated earning, claiming, equipping, practice and LAN exclusions, cancellation and reset. [Native host layout checks](../../../tests/host/ArenaShellTests.cs) cover the daily and lifetime views, high contrast, safe bounds and button separation. |

## Before and after

| Scenario | Observed host result |
| --- | --- |
| Three synthetic solo receipts | 660 XP, level 3, 51 credits |
| Claim both dailies and all three milestones | 110 bonus credits, 161 total, XP unchanged |
| Remove legacy preferences and reopen | Same guest, 161 credits, five claims, Vesper still equipped |
| Confirm erase and onboard again | New guest ID, zero XP and credits, 26 starter items, Vesper locked |
| Fifteen maximum-hit lab receipts | Level 20, 24,000 XP, 2,400 credits |
| Browser demo · one Target Lab sample | 13 match credits plus 20 daily and 15 lifetime. Balance stayed at 48 through practice and LAN play. Demo reset returned it to zero. |

## Run record

Run the [repository commands](../../../README.md) with loopback sockets enabled. The host used Debian 13, .NET 8.0.11, Roslyn 4.10, C# 9, NUnitLite 3.14.0 and the sources in [PulseArena.Host.csproj](../../../tests/host/PulseArena.Host.csproj). The compiled runner used UNITY_ANDROID and `--noresult --workers=0` with simulated Unity and XR interfaces, temporary storage and local sockets.

- 210 C# tests, 11 Python tests and 15 JavaScript tests passed. All 27 runtime source files compiled against the managed Unity and XR references with zero errors. The [reference compile limits](G1.md) apply.
- The separate browser audit used Playwright 1.62.1 and Chromium 137. All 120 layouts passed at 360×800, 800×360, 1024×768 and 1280×800. The minimum tested menu text ratios were 5.71 to 1 in standard mode and 6.81 to 1 in enhanced mode. The browser is an in-memory simulation. It does not exercise the Unity filesystem.
- The existing [three-player LAN retry finding](AR-P05.md) reproduced at 220 ms p95 for Circuit and Reactor. The target is below 200 ms. G3 remains open.

## Pending device evidence

Keep [G4](../GATES.md) open. On a test installation, verify upgrade from AR-P06, Android file replacement, real process termination during a save and claim, restart without connectivity, date changes, full storage, recovery and confirmed reset. Check the native screens with the keyboard, display cutouts, low effects, audio, vibration and accessibility settings. Measure launch and progress-view latency with a long history because rebuilding totals reads the local records. Unity Editor import, Android builds and physical trials were excluded from this run. No CI, purchases, ads, deployment or publishing were enabled.
