# Pulse Arena AR — Development Tracker
**Version 1.14 · 25 December 2026 · Virtual-input and AR-calibration host follow-up passed · Device QA pending · G5 blocked**

## Execution rules
- Attach evidence before closing a task. Use [verification gates](docs/qa/GATES.md) and the [run template](docs/qa/RECORD.md).
- Status values: NOT STARTED, IN PROGRESS, BLOCKED, IMPLEMENTED (UNVERIFIED), HOST VERIFIED, VERIFIED, DEFERRED.
- Dependencies are task IDs with AR-P prefix. Full verification requires verified dependencies. HOST VERIFIED covers implementation and local regression while the Android build and physical trials remain pending. It grants no device or release approval.
- Record evidence, device models, observed results and commit IDs. Simulated tests never substitute for real AR acceptance.
- Keep CI, deployment, store publishing and paid services disabled until explicitly approved.

## Summary
- Tasks: 83 across 12 phases. 5 verified, 62 host verified, 7 implemented awaiting verification, 5 in progress, 4 blocked and 0 not started.
- All eight [AR-P02](docs/qa/evidence/AR-P02.md), seven [AR-P03](docs/qa/evidence/AR-P03.md), eight [AR-P04](docs/qa/evidence/AR-P04.md), seven [AR-P05](docs/qa/evidence/AR-P05.md), nine [AR-P06](docs/qa/evidence/AR-P06.md), six [AR-P07](docs/qa/evidence/AR-P07.md) and seven [AR-P08](docs/qa/evidence/AR-P08.md) tasks have host evidence. The [Unity build](unity/SETUP.md), [physical Android trial](docs/qa/ANDROID_TRIAL.md) and airplane-mode acceptance remain pending by request.
- [AR-P09](docs/qa/evidence/AR-P09.md) covers all eight tasks on the host. Six have host verification. Reference phone measurements and the three-model regression remain in progress. No device acceptance or release clearance has been granted.
- [AR-P10](docs/qa/evidence/AR-P10.md) has an internal source candidate and draft listing. The signed build, device checks, screenshot captures and acceptance remain pending. Release is on hold.
- [AR-P10B](docs/qa/evidence/AR-P10B.md) protects room traffic and reconnect credentials with pinned TLS. Three-player retry p95 fell from 220 ms to 120 ms on the host simulator. Native transport, radio and power checks remain open.

| Phase | Name | Tasks | Status |
|---|---|---:|---|
| AR-P00 | Product baseline and feasibility | 5 | VERIFIED |
| AR-P01 | AR foundation prototype | 9 | IN PROGRESS |
| AR-P02 | Core rules and solo target practice | 8 | HOST VERIFIED |
| AR-P03 | Drone survival and boss encounters | 7 | HOST VERIFIED |
| AR-P04 | LAN and private rooms | 8 | HOST VERIFIED |
| AR-P05 | Shared AR and local multiplayer modes | 7 | HOST VERIFIED |
| AR-P06 | UI/UX and content production | 9 | HOST VERIFIED |
| AR-P07 | Progression and offline persistence | 6 | HOST VERIFIED |
| AR-P08 | Commercial monetization and optional online planning | 7 | HOST VERIFIED |
| AR-P09 | Safety, security and device QA | 8 | IN PROGRESS |
| AR-P10 | Release preparation | 5 | IN PROGRESS |
| AR-P10B | LAN security and latency fixes | 4 | HOST VERIFIED |

## AR-P00 — Product baseline and feasibility
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P00-01 | Approve GDD, PRD and scope | — | [Scope and G0 decisions](docs/AR-P00-SCOPE.md) define the original Android MVP and boundaries | VERIFIED |
| AR-P00-02 | Inventory test devices and AR compatibility | AR-P00-01 | [Three candidates](docs/DEVICES.md) with documented OS, ARCore listing and planned performance tier | VERIFIED |
| AR-P00-03 | Select and pin Unity/AR packages | AR-P00-02 | [Editor, provider, URP and build SDK pins](unity/README.md) checked against vendor documentation | VERIFIED |
| AR-P00-04 | Create repository and project conventions | AR-P00-01 | [Existing private repository](README.md) carries the project documents, conventions, ignore rules and license register | VERIFIED |
| AR-P00-05 | Define test and evidence template | AR-P00-01 | [Test gates](docs/qa/GATES.md) and [run record](docs/qa/RECORD.md) cover all six gates | VERIFIED |

## AR-P01 — AR foundation prototype
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P01-01 | Initialize Unity Android project and URP | AR-P00-03, AR-P00-04 | [Editor setup](unity/Assets/Editor/AndroidSetup.cs) configures the player, XR, URP and scene. Clean Editor import and generated settings remain to verify. | IMPLEMENTED (UNVERIFIED) |
| AR-P01-02 | Implement AR provider adapter and capabilities | AR-P01-01 | [Provider](unity/Assets/PulseArena/Runtime/AR/RoomProvider.cs) handles availability, installation and degraded tracking. Simulations passed. Confirm on device. | IMPLEMENTED (UNVERIFIED) |
| AR-P01-03 | Camera permissions and live rendering | AR-P01-02 | [Camera flow](unity/Assets/PulseArena/Runtime/AR/AndroidRoomServices.cs) and [manifest checks](unity/Assets/Editor/GeneratedManifestCheck.cs) added. Verify live rendering, denial and retry on Android. | IMPLEMENTED (UNVERIFIED) |
| AR-P01-04 | Tracking quality and stationary safety checks | AR-P01-03 | [Controller](unity/Assets/PulseArena/Runtime/TargetLab.cs) freezes play and requires re-placement. Check physical displacement and tracking loss. | IMPLEMENTED (UNVERIFIED) |
| AR-P01-05 | Reference anchor and virtual target placement | AR-P01-03 | [Placement](unity/Assets/PulseArena/Runtime/AR/RoomProvider.cs) requires a stable plane and tracked anchor. Measure drift during rotation on a real table. | IMPLEMENTED (UNVERIFIED) |
| AR-P01-06 | Build simple virtual target interaction | AR-P01-05 | [Rule tests](unity/Assets/PulseArena/Tests/Editor/LabRoundTests.cs) passed for hits, misses, cooldown and stale or duplicate input. Verify [HUD taps](unity/Assets/PulseArena/Runtime/LabHud.cs) on the phone. | IMPLEMENTED (UNVERIFIED) |
| AR-P01-07 | Add pause, lifecycle and thermal hooks | AR-P01-04, AR-P01-06 | [Lifecycle tests](tests/host/RoomProviderTests.cs) cover camera release and heat interruption. Check Android backgrounding, resume and thermal behavior. | IMPLEMENTED (UNVERIFIED) |
| AR-P01-08 | Real-device AR feasibility test | AR-P01-07 | [Preflight](tools/device_trial.py) found zero connected devices. Run [three 60-second rounds](docs/qa/ANDROID_TRIAL.md) on a certified phone and record tracking and frame times. | BLOCKED |
| AR-P01-09 | G1 acceptance | AR-P01-08 | [G1 review and corrective actions](docs/qa/evidence/G1.md) recorded. Approval requires a successful AR-P01-08 and manual checks. | BLOCKED |

## AR-P02 — Core rules and solo target practice
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P02-01 | Pure domain state machine | AR-P01-09 | Deterministic start, pause, resume, cancellation and time expiry covered by [state tests](unity/Assets/PulseArena/Tests/Editor/LabRoundTests.cs). | HOST VERIFIED |
| AR-P02-02 | Timer and energy model | AR-P02-01 | [Active clock and energy tests](unity/Assets/PulseArena/Tests/Editor/LabRoundTests.cs) pass for cooldown, delayed recovery, pauses and long gaps. | HOST VERIFIED |
| AR-P02-03 | Virtual objective event validation | AR-P02-01 | [Local event checks](unity/Assets/PulseArena/Runtime/Rules/LabRound.cs) reject mismatched match or player IDs, repeated events and stale targets. | HOST VERIFIED |
| AR-P02-04 | Scoring and result receipts | AR-P02-03 | [Replay tests](unity/Assets/PulseArena/Tests/Editor/LabRoundTests.cs) reproduce score, streak, XP and credit receipts from accepted events. | HOST VERIFIED |
| AR-P02-05 | Target Lab level generation | AR-P02-02, AR-P02-03 | [Plane clearance](unity/Assets/PulseArena/Runtime/AR/RoomProvider.cs) and seeded layout keep the ring within simulated boundaries. Physical accuracy pending. | HOST VERIFIED |
| AR-P02-06 | Game HUD and accessibility controls | AR-P02-02 | [UI-12 and pause](unity/Assets/PulseArena/Runtime/LabHud.cs) exercise shape and text lock cues, reduced motion and high contrast. [Host controls](tests/host/OfflineLabTests.cs) pass. Native touch and legibility pending. | HOST VERIFIED |
| AR-P02-07 | Save and replay match results | AR-P02-04 | [Local saves](unity/Assets/PulseArena/Runtime/Rules/ResultStore.cs) survive reopening and reject duplicate awards. [Storage tests](tests/host/ResultStoreTests.cs) cover conflicting retries, damage, interruption and concurrency. | HOST VERIFIED |
| AR-P02-08 | Run offline target lab regression | AR-P02-05, AR-P02-06, AR-P02-07 | [Offline controller regression](docs/qa/evidence/AR-P02.md) passed with IP sockets blocked. The original physical airplane-mode Target Lab test remains pending by request. | HOST VERIFIED |

## AR-P03 — Drone survival and boss encounters
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P03-01 | Create original virtual drone models | AR-P02-01 | [Original procedural hulls](unity/Assets/PulseArena/Runtime/Rules/DroneShape.cs) tested for size and triangle counts. [Provenance](LICENSE.md) recorded. Profile live renderer on Android. | HOST VERIFIED |
| AR-P03-02 | Wave scheduler and reactor defense | AR-P02-03 | [Five waves](unity/Assets/PulseArena/Runtime/Rules/DefenseRound.cs) reproduce stages, damage, score, clear and loss with the same seed and inputs. | HOST VERIFIED |
| AR-P03-03 | Core Guardian boss phases | AR-P03-02 | [Three Guardian phases](unity/Assets/PulseArena/Tests/Editor/DefenseTests.cs) test shield, warning, strike, recovery and completion. Check cue readability on device. | HOST VERIFIED |
| AR-P03-04 | Energy tools and support abilities | AR-P02-02, AR-P03-02 | [Four tools and four abilities](unity/DEFENSE.md) cover costs, recharge, hold and release, shields and shared cooldowns. Playtest balance on hardware. | HOST VERIFIED |
| AR-P03-05 | Drone HUD, effects and audio | AR-P03-01, AR-P03-03 | [UI-13 and UI-14](unity/Assets/PulseArena/Runtime/DefenseController.cs) and [generated audio](unity/Assets/PulseArena/Runtime/DefenseSound.cs) pass host checks for controls, effects and accessibility. Device rendering, sound and haptics pending. | HOST VERIFIED |
| AR-P03-06 | Tutorial and replay flow | AR-P03-04, AR-P03-05 | [Guided defense](tests/host/OfflineLabTests.cs) requires three real game hit events and Phase Guard. Skip, replay, interruption and fresh match IDs tested. | HOST VERIFIED |
| AR-P03-07 | G2 offline solo acceptance | AR-P03-06, AR-P02-08 | [Offline host run](docs/qa/evidence/AR-P03.md) passed for all three modes. Android airplane mode, force-close recovery, ten-minute performance and G2 approval remain pending. | HOST VERIFIED |

## AR-P04 — LAN and private rooms
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P04-01 | Transport abstraction and session protocol | AR-P02-01 | [Host run](docs/qa/evidence/AR-P04.md) · Versioned messages, bounded queues, malformed frames and fragmentation passed. | HOST VERIFIED |
| AR-P04-02 | Host and peer join over local network | AR-P04-01 | [Host run](docs/qa/evidence/AR-P04.md) · 2–4 seats joined over TCP loopback. Physical no-WAN trial pending. | HOST VERIFIED |
| AR-P04-03 | Discovery and manual address/code fallback | AR-P04-02 | [Host run](docs/qa/evidence/AR-P04.md) · UDP query, expiry and manual TCP fallback passed on loopback. Router and hotspot trials pending. | HOST VERIFIED |
| AR-P04-04 | Lobby and readiness state | AR-P04-02 | [Host run](docs/qa/evidence/AR-P04.md) · Placement and readiness checked separately. Only the host can start a valid room. | HOST VERIFIED |
| AR-P04-05 | Canonical game state and snapshots | AR-P04-01, AR-P04-04 | [Host run](docs/qa/evidence/AR-P04.md) · Host clock, score, contested targets, convergence and rematch passed. | HOST VERIFIED |
| AR-P04-06 | Disconnect and reconnect | AR-P04-05 | [Host run](docs/qa/evidence/AR-P04.md) · Inactive seats, 15-second recovery, duplicate and expired session rejection passed. | HOST VERIFIED |
| AR-P04-07 | LAN security and privacy review | AR-P04-03, AR-P04-06 | [Host run](docs/qa/evidence/AR-P04.md) · Message review and membership checks passed. Trusted LAN only. Device traffic audit pending. | HOST VERIFIED |
| AR-P04-08 | LAN multi-device network test | AR-P04-07 | [Host run](docs/qa/evidence/AR-P04.md) · 2/3/4-seat loss, jitter, disconnect and host shutdown simulated. Physical multi-device matrix pending. | HOST VERIFIED |

## AR-P05 — Shared AR and local multiplayer modes
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P05-01 | Common reference alignment feasibility | AR-P01-09, AR-P04-02 | [Evidence](docs/qa/evidence/AR-P05.md) · Printed reference and synthetic drift study complete. Physical measurements pending. | HOST VERIFIED |
| AR-P05-02 | Shared spatial transforms and quality | AR-P05-01 | [Evidence](docs/qa/evidence/AR-P05.md) · Rigid transforms, fit threshold, revision and start checks passed. | HOST VERIFIED |
| AR-P05-03 | Shared virtual objective placement | AR-P05-02, AR-P04-05 | [Evidence](docs/qa/evidence/AR-P05.md) · Eight common slots agreed across four simulated coordinate systems. | HOST VERIFIED |
| AR-P05-04 | Pulse Duel and Arena Circuit | AR-P05-03 | [Evidence](docs/qa/evidence/AR-P05.md) · Two-player Duel and three-stage Circuit passed with shared scoring rules. | HOST VERIFIED |
| AR-P05-05 | Team Reactor co-op | AR-P05-03, AR-P03-02 | [Evidence](docs/qa/evidence/AR-P05.md) · Five-wave Reactor win, loss, damage and individual contributions converged. | HOST VERIFIED |
| AR-P05-06 | Recovery on tracking loss during match | AR-P05-02, AR-P04-06 | [Evidence](docs/qa/evidence/AR-P05.md) · Loss, drift, reset, stale input and realignment checks passed. | HOST VERIFIED |
| AR-P05-07 | G3 local multiplayer acceptance | AR-P05-04, AR-P05-05, AR-P05-06, AR-P04-08 | [Evidence](docs/qa/evidence/AR-P05.md) · Host matrix completed. Two retry scenarios reached 220 ms p95. Physical matrix and G3 approval pending. | HOST VERIFIED |

## AR-P06 — UI/UX and content production
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P06-01 | Create original design system and 30-screen prototype | AR-P00-01 | [Evidence](docs/qa/evidence/AR-P06.md) · UI-01–30 designed, linked flows and accessible tokens reviewed | HOST VERIFIED |
| AR-P06-02 | Implement launch, guest and capability screens | AR-P01-09, AR-P06-01 | [Evidence](docs/qa/evidence/AR-P06.md) · UI-01–06 tested including denial and unavailable device | HOST VERIFIED |
| AR-P06-03 | Home, mode and briefing navigation | AR-P06-02 | [Evidence](docs/qa/evidence/AR-P06.md) · UI-07–09 routes function with offline state | HOST VERIFIED |
| AR-P06-04 | Implement calibration, tutorial and gameplay HUDs | AR-P03-07, AR-P06-01 | [Evidence](docs/qa/evidence/AR-P06.md) · UI-10–14,21–23 checked on reference resolutions | HOST VERIFIED |
| AR-P06-05 | Implement room, lobby and team screens | AR-P05-07, AR-P06-01 | [Evidence](docs/qa/evidence/AR-P06.md) · UI-15–20,24 support errors and recovery | HOST VERIFIED |
| AR-P06-06 | Implement results, progress and inventory views | AR-P02-07, AR-P06-01 | [Evidence](docs/qa/evidence/AR-P06.md) · UI-25–27 show actual state, no placeholders | HOST VERIFIED |
| AR-P06-07 | Settings/help/privacy and store views | AR-P06-01 | [Evidence](docs/qa/evidence/AR-P06.md) · UI-28–30 native settings, reset confirmation and unavailable store state | HOST VERIFIED |
| AR-P06-08 | Produce original cosmetics and sound assets | AR-P06-01 | [Evidence](docs/qa/evidence/AR-P06.md) · 12 skins, 8 trails, 6 emblems, original/ licensed audio recorded | HOST VERIFIED |
| AR-P06-09 | Responsive UI and accessibility audit | AR-P06-03, AR-P06-04, AR-P06-05, AR-P06-06, AR-P06-07 | [Evidence](docs/qa/evidence/AR-P06.md) · All 30 screens fit, predictable navigation, safe insets and contrast | HOST VERIFIED |

## AR-P07 — Progression and offline persistence
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P07-01 | Versioned saves and guest identity | AR-P02-07 | [Evidence](docs/qa/evidence/AR-P07.md) · Versioned guest migration, staged publication and backup recovery passed. | HOST VERIFIED |
| AR-P07-02 | XP and deterministic credit receipts | AR-P07-01 | [Evidence](docs/qa/evidence/AR-P07.md) · XP and credit totals survived parallel retries and interrupted writes. | HOST VERIFIED |
| AR-P07-03 | Inventory, cosmetic unlocks and equip | AR-P07-02, AR-P06-08 | [Evidence](docs/qa/evidence/AR-P07.md) · 26 starter items and three earned cosmetics passed ownership and equip checks. | HOST VERIFIED |
| AR-P07-04 | Daily missions and achievements | AR-P07-02 | [Evidence](docs/qa/evidence/AR-P07.md) · Two daily missions and three milestones passed rollover and duplicate claim tests. | HOST VERIFIED |
| AR-P07-05 | Data reset and privacy controls | AR-P07-01, AR-P06-07 | [Evidence](docs/qa/evidence/AR-P07.md) · Confirmed reset, cancellation, restart and unrelated data preservation passed. | HOST VERIFIED |
| AR-P07-06 | G4 UI/content/progression acceptance | AR-P07-03, AR-P07-04, AR-P07-05, AR-P06-09 | [Evidence](docs/qa/evidence/AR-P07.md) · All 30 prototype views, native host flows and persistence regressions passed. G4 device approval remains pending. | HOST VERIFIED |

## AR-P08 — Commercial monetization and optional online planning
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P08-01 | Approve monetization and pricing policy | AR-P07-06 | [India testing approval](docs/MONETIZATION.md) for ₹99 Aurora, ₹149 ad-free and two optional ad formats. No activation | HOST VERIFIED |
| AR-P08-02 | Integrate platform billing sandbox | AR-P08-01 | [Unity IAP adapter](docs/BILLING_SANDBOX.md), cancellation, pending, checkout and restore exercised on host. Play trial pending | HOST VERIFIED |
| AR-P08-03 | Optional rewarded and between-match ads | AR-P08-01 | [Ad policy](docs/AD_POLICY.md) covers consent, caps, play exclusion and ad-free suppression. SDK device trial pending | HOST VERIFIED |
| AR-P08-04 | Entitlement and offline restore handling | AR-P08-02 | [Signed offline grants](docs/MONETIZATION.md) and [synthetic Play verification](docs/TEST_AUTHORITY.md) cover replay, recovery and reset | HOST VERIFIED |
| AR-P08-05 | Define optional online service architecture | AR-P05-07 | [Architecture review](docs/ONLINE_PLAN.md) covers cost, authority, privacy and deletion. No deployment | HOST VERIFIED |
| AR-P08-06 | Online private rooms feasibility (P2 deferred) | AR-P08-05 | [Private room feasibility](docs/ONLINE_PLAN.md) checked offline. Separate authorization required for a network prototype | HOST VERIFIED |
| AR-P08-07 | Remote co-op and verified leaderboards (P2 deferred) | AR-P08-06 | [Separated play spaces, authority scoring, opt-in and moderation](docs/ONLINE_PLAN.md) modeled offline. Live P2 deferred | HOST VERIFIED |

## AR-P09 — Safety, security and device QA
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P09-01 | Review stationary/private-space safeguard behavior | AR-P05-07, AR-P07-06 | [Safety review](docs/qa/SAFETY_REVIEW.md) covers movement, pause, background, tracking, alerts and residual risks | HOST VERIFIED |
| AR-P09-02 | Mobile performance/thermal profile | AR-P07-06 | [Recorder and analysis tests](docs/qa/PERFORMANCE.md) passed. Reference device FPS, latency, memory and temperature pending | IN PROGRESS |
| AR-P09-03 | Network regression and malformed message tests | AR-P05-07 | [LAN suite](docs/qa/LAN_REGRESSION.md) covers loss, duplicates, reconnect, host exit and version mismatch. The original timing miss is addressed in [AR-P10B](docs/qa/evidence/AR-P10B.md) | HOST VERIFIED |
| AR-P09-04 | Persistence and privacy audit | AR-P07-06 | [Recovery, permissions and in-memory traffic](docs/qa/PRIVACY_REVIEW.md) checked. Actual merged manifest and device trace pending | HOST VERIFIED |
| AR-P09-05 | Accessibility and reduced effects tests | AR-P06-09 | [Redundant cues, controls and reduced effects](docs/qa/ACCESSIBILITY.md) tested on host. Native readability pending | HOST VERIFIED |
| AR-P09-06 | Billing and ads regression if enabled | AR-P08-03, AR-P08-04 | [Default-disabled configuration and sandbox regressions](docs/qa/COMMERCE_REGRESSION.md) checked. No activation | HOST VERIFIED |
| AR-P09-07 | Consolidated Android real-device regression | AR-P09-01, AR-P09-02, AR-P09-03, AR-P09-04, AR-P09-05 | [20-match dry run and three-device matrix](docs/qa/DEVICE_REGRESSION.md) prepared. Host run passed. Physical suite and failure log pending | IN PROGRESS |
| AR-P09-08 | Fix critical/high issues and rerun | AR-P09-07 | [Host fixes and rerun](docs/qa/evidence/AR-P09.md) passed. Device triage and critical-issue clearance pending AR-P09-07 | HOST VERIFIED |

## AR-P10 — Release preparation
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P10-01 | Create internal candidate and release notes | AR-P09-08 | [0.1.0-rc.2 source archive and notes](docs/release/RELEASE_NOTES.md) verified. Signed Android candidate pending | IN PROGRESS |
| AR-P10-02 | Review current Play requirements and legal disclosures | AR-P10-01 | [Age, privacy, safety, Data safety, assets and billing review](docs/release/PLAY_REVIEW.md) prepared. Publisher, legal and native security checks open | IN PROGRESS |
| AR-P10-03 | Prepare store listing and original screenshots | AR-P10-02 | [Draft listing, artwork and capture plan](docs/release/STORE_LISTING.md) ready. Six prototype previews reviewed. Original phone captures and claim verification pending | IN PROGRESS |
| AR-P10-04 | G5 candidate acceptance | AR-P10-03 | [Risk and evidence review](docs/release/G5_REVIEW.md) completed. Hold for blockers and sign-off | BLOCKED |
| AR-P10-05 | Request explicit release/CI/deployment approval | AR-P10-04 | [Approval scope](docs/release/G5_REVIEW.md) drafted. Request unsent pending acceptance. CI, uploads, publication and deployment off | BLOCKED |

## AR-P10B — LAN security and latency fixes
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P10B-01 | Protect LAN messages and reconnect secrets | AR-P09-04, AR-P10-02 | [Pinned TLS](docs/qa/evidence/AR-P10B.md) rejects cleartext and substituted certificates. Unity provider exercised on host | HOST VERIFIED |
| AR-P10B-02 | Verify invitations and bind reconnect to the host | AR-P10B-01 | [Room setup](unity/LAN.md) supports manual comparison and explicit paste. Wrong-host rejoin preserves the original reservation | HOST VERIFIED |
| AR-P10B-03 | Reduce retry latency while preserving authoritative scores | AR-P09-03 | [Paired transport](docs/qa/evidence/AR-P10B.md) passed 6,800 simulated confirmations including baseline and offset sweeps | HOST VERIFIED |
| AR-P10B-04 | Rerun security, latency and match regressions | AR-P10B-02, AR-P10B-03 | [Consolidated rerun](docs/qa/evidence/AR-P10B.md) passed. Device, radio and thermal tests pending | HOST VERIFIED |

## Gate status
| Gate | Required output | Status |
|---|---|---|
| G0 | [Scope, device catalogue, toolchain, repository and QA evidence](docs/qa/evidence/G0.md) | VERIFIED |
| G1 | [Physical AR prototype validation](docs/qa/evidence/G1.md) requires Android hardware | BLOCKED |
| G2 | [Three solo modes passed host checks](docs/qa/evidence/AR-P03.md). Physical acceptance and performance pending | IN PROGRESS |
| G3 | [LAN](docs/qa/evidence/AR-P04.md) and [shared-mode host runs](docs/qa/evidence/AR-P05.md) recorded. Physical calibration, drift and network checks pending | IN PROGRESS |
| G4 | [UI and content checks](docs/qa/evidence/AR-P06.md) passed on host. [Progression and recovery](docs/qa/evidence/AR-P07.md) passed on host. Device checks pending | IN PROGRESS |
| G5 | [Release on hold](docs/release/G5_REVIEW.md) pending security, performance, device, publisher and signed candidate evidence | BLOCKED |

## Evidence log

| Date | Task | Environment | Result | Record |
| --- | --- | --- | --- | --- |
| 19 December 2026 | AR-P00-01 through AR-P00-05 | GitHub, vendor sources, local host | G0 verified | [Run record](docs/qa/evidence/G0.md) |
| 19 December 2026 | AR-P01-01 through AR-P01-09 | Linux, Roslyn, Unity references, synthetic XR, ADB | Host checks passed. G1 blocked | [Trial 01](docs/qa/evidence/G1.md) |
| 19 December 2026 | AR-P02-01 through AR-P02-08 | Linux, simulated AR, local files, IP sockets denied for C# | 55 C#, 11 Python and 15 browser regressions passed | [Host run](docs/qa/evidence/AR-P02.md) |
| 19 December 2026 | AR-P03-01 through AR-P03-07 | Linux, simulated AR, local files, IP sockets denied for C# | 74 C#, 11 Python and 15 browser tests passed | [Solo evidence](docs/qa/evidence/AR-P03.md) |
| 19 December 2026 | AR-P04-01 through AR-P04-08 | Linux, loopback TCP and UDP, simulated delay and XR | 115 C#, 11 Python and 15 JavaScript tests passed | [LAN evidence](docs/qa/evidence/AR-P04.md) |
| 19 December 2026 | AR-P05-01 through AR-P05-07 | Linux, synthetic marker observations, TCP loopback and simulated networks | 145 C#, 11 Python and 15 JavaScript tests passed. G3 remains open | [Shared AR evidence](docs/qa/evidence/AR-P05.md) |
| 20 December 2026 | AR-P06-01 through AR-P06-09 | Linux, simulated Unity, loopback sockets and Chromium | 170 C#, 11 Python, 15 JavaScript and 120 browser layouts passed. G4 remains open | [Interface evidence](docs/qa/evidence/AR-P06.md) |
| 20 December 2026 | AR-P07-01 through AR-P07-06 | Linux, temporary files, simulated Unity, loopback and Chromium | 210 C#, 11 Python, 15 JavaScript and 120 browser layouts passed. G4 remains open | [Progression evidence](docs/qa/evidence/AR-P07.md) |
| 20 December 2026 | AR-P08-01 through AR-P08-07 | Linux, managed SDK references, simulated store and ads, offline room simulation | 271 C#, 11 IAP assertions, 23 Python, 15 JavaScript and 120 browser layouts passed | [Test shop and planning](docs/qa/evidence/AR-P08.md) |
| 21 December 2026 | AR-P09-01 through AR-P09-08 | Linux, simulated XR, loopback, managed references and Chromium | 315 C#, 36 Python, 15 JavaScript, 11 billing assertions and 240 layouts passed. Physical acceptance pending | [Regression and failure log](docs/qa/evidence/AR-P09.md) |
| 21 December 2026 | AR-P10-01 through AR-P10-05 | Linux, synthetic XR, loopback, managed references and Chromium | 318 C#, 42 Python, 15 JavaScript, 11 billing assertions and 240 layouts passed. G5 blocked | [Source and release review](docs/qa/evidence/AR-P10.md) |
| 21 December 2026 | AR-P10B-01 through AR-P10B-04 | Linux, paired TLS loopback, Unity managed provider, synthetic loss and Chromium | 336 C#, 42 Python, 15 JavaScript, 11 billing assertions and 240 layouts passed. G3 and G5 open | [Security and timing](docs/qa/evidence/AR-P10B.md) |

| 25 December 2026 | Virtual input and AR calibration follow-up | Linux, synthetic Unity/XR, game viewport, loopback TLS | 351 C#, 50 Python, 15 JavaScript and structural checks passed; no device/Unity acceptance | [Virtual input and tracking](docs/qa/evidence/AR-AIM-2026-12-25.md) |
| 25 December 2026 | AR component interruption during HUD input | Linux, synthetic missing camera between update and GUI input, loopback TLS | 4 reproduced errors/failed pause behaviors fixed; 355/355 full C# host regressions passed; native acceptance remains open | [Recovery follow-up](docs/qa/evidence/AR-AIM-2026-12-25.md#camera-interruption-follow-up) |

## Outstanding validation

The Unity import, Android build and physical tests remain pending. G1 requires the live AR trial. G2 requires all three solo modes in airplane mode, including native controls, graphics and audio, pause and recovery, local save integrity across force-close and a measured ten-minute run. Use the [G2 checklist](docs/qa/evidence/AR-P03.md) and keep the gates open until device evidence exists.

G3 requires the [physical network and alignment matrix](docs/qa/evidence/AR-P05.md). Retest three-player Circuit and Reactor under shared Wi-Fi loss. Measure power use and traffic. Verify both encrypted connections on join and rejoin. [Shared play](unity/SHARED_AR.md) uses a common printed reference. [LAN Sprint](unity/LAN.md) retains independent placements.

G4 requires the [native screen and content checks](docs/qa/evidence/AR-P06.md) and [persistence, unlock and recovery checks](docs/qa/evidence/AR-P07.md) on hardware.

G5 requires the [three-model, 20-match regression](docs/qa/DEVICE_REGRESSION.md), [performance and thermal measurements](docs/qa/PERFORMANCE.md), [device privacy review](docs/qa/PRIVACY_REVIEW.md) and critical defect clearance. It also requires [store and ad checks](docs/qa/evidence/AR-P08.md) on eligible hardware if enabled. The India policy covers testing only. Real purchases, ad serving, online services and deployment remain off. AR-P08-06 and AR-P08-07 cover planning only. P2 network implementation remains deferred.
