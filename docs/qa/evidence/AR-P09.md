# AR-P09 · Safety, security and device QA

**21 December 2026 · Host regression complete. Physical acceptance pending.** The branch `development/ar-p09` starts at [AR-P08 on main](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/c74b06778e47f5e91b16dabe7d1c9598b176ffb5). The focused runs on 20 December and the consolidated rerun on 21 December cover all eight work items. No Android build, attached phone, store session, CI or deployment was used.

## Scope and results

| Task | Host evidence | Remaining check |
| --- | --- | --- |
| 01 | [Safety review](../SAFETY_REVIEW.md) covers interrupted setup, stale frames, movement, tracking and alerts. | Verify actual callback order, camera release, thermal and movement behavior. |
| 02 | [Profiling](../PERFORMANCE.md) includes a development-only recorder, four sampling tests, a controller replay test and five report tests. | Measure FPS, response latency, memory and temperature on phones. |
| 03 | [LAN regression](../LAN_REGRESSION.md) covers all four local modes, 76 tests and 1,400 simulated score echoes. | Repeat router and hotspot runs, especially three-seat retries. |
| 04 | [Privacy review](../PRIVACY_REVIEW.md) inspected application traffic in memory, storage, recovery and permissions. Six C# and five Python cases passed. | Inspect the actual merged manifest, permission prompts, SDK traffic, recovery and erase on Android. |
| 05 | [Accessibility review](../ACCESSIBILITY.md) covers attack text, reticle contrast, motion and vibration. All 240 browser layouts passed. | Assess camera overlays, native glyphs, actual touch sizing, haptics and TalkBack. |
| 06 | [Commerce review](../COMMERCE_REGRESSION.md) confirmed the default project has no active store or ad provider. Simulated providers exercised revocation of test access and durable redelivery. | Only a separately enabled test configuration needs native billing and ad acceptance. Live services remain off. |
| 07 | [Twenty consecutive matches](../../../tests/host/TwentyMatchTests.cs) passed with one guest and seven modes. | The [three-model matrix](../DEVICE_REGRESSION.md) is prepared. Every physical row remains NOT RUN. |
| 08 | Defects reproduced before remediation passed the consolidated host rerun below. | Keep device triage, the latency exception and release clearance open. |

## Failure and retest log

| Area | Reproduced on AR-P08 | Correction and retest |
| --- | --- | --- |
| Safety · high | Nine new cases failed across setup, focus changes, scan displacement, stale frames and LAN controls. | Invalidate the safety prompt on interruption, check foreground and tracking, preserve the first tracked origin, reject old timestamps and prioritize alerts. All 12 safety cases passed. |
| LAN · high | Eight new cases exposed stale Ready state or invalid match transitions. | Require fresh readiness after placement changes. Reject backward state and changed locked rosters. All 29 impairment tests passed. |
| Local history · high | Three cases could give a new guest access to orphaned results, staged saves or claims. | Block guest creation until recovery or confirmed reset. All three paths passed and unrelated files survived. |
| Test store | Five cases exposed stale tester access or a grant acknowledgement after file loss. | Invalidate the store connection and check the saved grant on retry. All five cases passed. |
| Accessibility | Low graphics could vibrate on damage and imminent strikes needed a clearer visual cue. | Both subdued modes mute haptics. The countdown remains visible with sound off. All four new controller cases passed. |
| Performance · open | Three-player Circuit and Reactor measured 220 ms p95 under simulated retries. The goal is below 200 ms. | The test observed no extra application polling tick. Unchanged delay assumptions reproduced the miss. G3 remains open. |

No known critical or high functional failure from these host reproductions remains open. Device-specific risks remain unassessed. A green host run does not clear the performance target or G1–G5.

## Consolidated rerun

Use the [host commands](../../../README.md) with IPv4 loopback available. The run used Debian Linux, Roslyn 4.10, C# 9, .NET 8.0.11, NUnitLite 3.14, synthetic XR and temporary storage. The runner compiled the [host project source list](../../../tests/host/PulseArena.Host.csproj) with `UNITY_ANDROID` and `PULSE_ARENA_HOST`, then ran with `--noresult --workers=0`.

- 315 C# tests passed with no skips. The sequential M01–M20 test counts as one case. Each Target Lab round scored 100 points. Defense and Guardian clears scored 2,750 and 1,050 points. Each LAN pair included a rematch, reconnect and host exit. The guest retained 10 unique solo receipts, 1,620 XP and 138 credits after restarting.
- 36 Python tests and 15 JavaScript tests passed. The Chromium walkthrough passed 30 views at four viewport sizes with both palettes, including keyboard and interactive flows.
- All 32 game runtime sources compiled against managed Unity and XR references. A separate compile of 34 sources included the profiling symbol and optional adapters against Unity IAP 5.6.2 and Google Mobile Ads 11.7.0. The [managed billing harness](../../BILLING_SANDBOX.md) passed 11 assertions. Unity import, IL2CPP and package behavior on hardware remain unverified.
