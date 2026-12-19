# Pulse Arena AR — Development Tracker
**Version 1.1 · 19 December 2026 · AR-P00 complete · G1 pending**

## Execution rules
- Attach evidence before closing a task. Use [verification gates](docs/qa/GATES.md) and the [run template](docs/qa/RECORD.md).
- Status values: NOT STARTED, IN PROGRESS, BLOCKED, IMPLEMENTED (UNVERIFIED), VERIFIED, DEFERRED.
- Dependencies are task IDs with AR-P prefix. Independent work can proceed once dependencies are satisfied.
- Record evidence, device models, observed results and commit IDs; simulated tests never substitute for real AR acceptance.
- Keep CI, deployment, store publishing and paid services disabled until explicitly approved.

## Summary
- Tasks: 79 across 11 phases. 5 verified, 72 not started and 2 deferred.
- Next is AR-P01-01 for native Unity setup. The separate WebXR experiment does not advance G1.

| Phase | Name | Tasks | Status |
|---|---|---:|---|
| AR-P00 | Product baseline and feasibility | 5 | VERIFIED |
| AR-P01 | AR foundation prototype | 9 | NOT STARTED |
| AR-P02 | Core rules and solo target practice | 8 | NOT STARTED |
| AR-P03 | Drone survival and boss encounters | 7 | NOT STARTED |
| AR-P04 | LAN and private rooms | 8 | NOT STARTED |
| AR-P05 | Shared AR and local multiplayer modes | 7 | NOT STARTED |
| AR-P06 | UI/UX and content production | 9 | NOT STARTED |
| AR-P07 | Progression and offline persistence | 6 | NOT STARTED |
| AR-P08 | Commercial monetization and optional online planning | 7 | NOT STARTED |
| AR-P09 | Safety, security and device QA | 8 | NOT STARTED |
| AR-P10 | Release preparation | 5 | NOT STARTED |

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
| AR-P01-01 | Initialize Unity Android project and URP | AR-P00-03, AR-P00-04 | Editor opens cleanly and Android target configured | NOT STARTED |
| AR-P01-02 | Implement AR provider adapter and capabilities | AR-P01-01 | Supported, unsupported and degraded states correctly routed | NOT STARTED |
| AR-P01-03 | Camera permissions and live rendering | AR-P01-02 | Real device camera appears; denial and retry work | NOT STARTED |
| AR-P01-04 | Tracking quality and stationary safety checks | AR-P01-03 | Tracking loss pauses controls; explicit resume check | NOT STARTED |
| AR-P01-05 | Reference anchor and virtual target placement | AR-P01-03 | Targets remain stable during stationary rotation | NOT STARTED |
| AR-P01-06 | Build simple virtual target interaction | AR-P01-05 | Virtual target taps score once; invalid/duplicate inputs rejected | NOT STARTED |
| AR-P01-07 | Add pause, lifecycle and thermal hooks | AR-P01-04, AR-P01-06 | Background, pause and thermal state handled safely | NOT STARTED |
| AR-P01-08 | Real-device AR feasibility test | AR-P01-07 | Three-minute run on available certified hardware; frame/time and tracking measured | NOT STARTED |
| AR-P01-09 | G1 acceptance | AR-P01-08 | Prototype results meet defined gate or remediation blockers documented | NOT STARTED |

## AR-P02 — Core rules and solo target practice
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P02-01 | Pure domain state machine | AR-P01-09 | Deterministic start, play, pause, end transitions covered by tests | NOT STARTED |
| AR-P02-02 | Timer and energy model | AR-P02-01 | Monotonic tick, regeneration, cooldown and pause tests pass | NOT STARTED |
| AR-P02-03 | Virtual objective event validation | AR-P02-01 | Membership, event ID and target-state validation tested | NOT STARTED |
| AR-P02-04 | Scoring and result receipts | AR-P02-03 | Replay produces identical totals; duplicate events ignored | NOT STARTED |
| AR-P02-05 | Target Lab level generation | AR-P02-02, AR-P02-03 | Seeded virtual targets bounded to calibrated region | NOT STARTED |
| AR-P02-06 | Game HUD and accessibility controls | AR-P02-02 | UI-12 and pause controls usable; no flash required | NOT STARTED |
| AR-P02-07 | Save and replay match results | AR-P02-04 | Local result persisted once; replay resets state | NOT STARTED |
| AR-P02-08 | Run offline target lab regression | AR-P02-05, AR-P02-06, AR-P02-07 | Airplane-mode target lab succeeds on physical device | NOT STARTED |

## AR-P03 — Drone survival and boss encounters
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P03-01 | Create original virtual drone models | AR-P02-01 | Original assets with provenance and sensible mobile budgets | NOT STARTED |
| AR-P03-02 | Wave scheduler and reactor defense | AR-P02-03 | Five reproducible waves, victory/failure transitions tested | NOT STARTED |
| AR-P03-03 | Core Guardian boss phases | AR-P03-02 | Three readable phases; deterministic completion | NOT STARTED |
| AR-P03-04 | Energy tools and support abilities | AR-P02-02, AR-P03-02 | Four balanced tools and abilities; cooldown tests | NOT STARTED |
| AR-P03-05 | Drone HUD, effects and audio | AR-P03-01, AR-P03-03 | UI-13/14 on device; reduced-effects alternatives | NOT STARTED |
| AR-P03-06 | Tutorial and replay flow | AR-P03-04, AR-P03-05 | Three valid target interactions plus ability; skip and replay | NOT STARTED |
| AR-P03-07 | G2 offline solo acceptance | AR-P03-06, AR-P02-08 | All solo modes complete offline; pause/recovery and device performance verified | NOT STARTED |

## AR-P04 — LAN and private rooms
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P04-01 | Transport abstraction and session protocol | AR-P02-01 | Versioned messages, serialization and malformed packet tests | NOT STARTED |
| AR-P04-02 | Host and peer join over local network | AR-P04-01 | 2–4 devices join without WAN | NOT STARTED |
| AR-P04-03 | Discovery and manual address/code fallback | AR-P04-02 | Router and hotspot discovery/fallback tested | NOT STARTED |
| AR-P04-04 | Lobby and readiness state | AR-P04-02 | Host-only start; version/member/ready checks | NOT STARTED |
| AR-P04-05 | Canonical game state and snapshots | AR-P04-01, AR-P04-04 | All clients converge on score and match phase | NOT STARTED |
| AR-P04-06 | Disconnect and reconnect | AR-P04-05 | Expired/replayed/duplicate sessions rejected; inactive player state | NOT STARTED |
| AR-P04-07 | LAN security and privacy review | AR-P04-03, AR-P04-06 | No camera data in app messages; invalid membership rejected | NOT STARTED |
| AR-P04-08 | LAN multi-device network test | AR-P04-07 | 2/3/4-device loss, jitter, disconnect and host shutdown evidence | NOT STARTED |

## AR-P05 — Shared AR and local multiplayer modes
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P05-01 | Common reference alignment feasibility | AR-P01-09, AR-P04-02 | Measured error and drift using consented geometric marker | NOT STARTED |
| AR-P05-02 | Shared spatial transforms and quality | AR-P05-01 | Anchor revision and confidence synchronized; invalid alignment blocks start | NOT STARTED |
| AR-P05-03 | Shared virtual objective placement | AR-P05-02, AR-P04-05 | Peers agree on virtual positions within documented tolerance | NOT STARTED |
| AR-P05-04 | Pulse Duel and Arena Circuit | AR-P05-03 | Rules and equal mechanical access; no real person targets | NOT STARTED |
| AR-P05-05 | Team Reactor co-op | AR-P05-03, AR-P03-02 | Shared reactor state and contribution score consistent | NOT STARTED |
| AR-P05-06 | Recovery on tracking loss during match | AR-P05-02, AR-P04-06 | Inactive/restore flow avoids scoring while uncalibrated | NOT STARTED |
| AR-P05-07 | G3 local multiplayer acceptance | AR-P05-04, AR-P05-05, AR-P05-06, AR-P04-08 | Physical multi-device matrix meets calibration and network targets | NOT STARTED |

## AR-P06 — UI/UX and content production
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P06-01 | Create original design system and 30-screen prototype | AR-P00-01 | UI-01–30 designed, linked flows and accessible tokens reviewed | NOT STARTED |
| AR-P06-02 | Implement launch, guest and capability screens | AR-P01-09, AR-P06-01 | UI-01–06 tested including denial and unavailable device | NOT STARTED |
| AR-P06-03 | Home, mode and briefing navigation | AR-P06-02 | UI-07–09 routes function with offline state | NOT STARTED |
| AR-P06-04 | Implement calibration, tutorial and gameplay HUDs | AR-P03-07, AR-P06-01 | UI-10–14,21–23 checked on reference resolutions | NOT STARTED |
| AR-P06-05 | Implement room, lobby and team screens | AR-P05-07, AR-P06-01 | UI-15–20,24 support errors and recovery | NOT STARTED |
| AR-P06-06 | Implement results, progress and inventory views | AR-P02-07, AR-P06-01 | UI-25–27 show actual state, no placeholders | NOT STARTED |
| AR-P06-07 | Settings/help/privacy and store views | AR-P06-01 | UI-28–30 native settings, reset confirmation and unavailable store state | NOT STARTED |
| AR-P06-08 | Produce original cosmetics and sound assets | AR-P06-01 | 12 skins, 8 trails, 6 emblems, original/ licensed audio recorded | NOT STARTED |
| AR-P06-09 | Responsive UI and accessibility audit | AR-P06-03, AR-P06-04, AR-P06-05, AR-P06-06, AR-P06-07 | All 30 screens fit, predictable navigation, safe insets and contrast | NOT STARTED |

## AR-P07 — Progression and offline persistence
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P07-01 | Versioned saves and guest identity | AR-P02-07 | Atomic writes, migration and corruption recovery tests | NOT STARTED |
| AR-P07-02 | XP and deterministic credit receipts | AR-P07-01 | Duplicate and interrupted reward writes tested | NOT STARTED |
| AR-P07-03 | Inventory, cosmetic unlocks and equip | AR-P07-02, AR-P06-08 | Ownership persisted, mid-match equip blocked | NOT STARTED |
| AR-P07-04 | Daily missions and achievements | AR-P07-02 | Offline date handling local only; no duplicate claims | NOT STARTED |
| AR-P07-05 | Data reset and privacy controls | AR-P07-01, AR-P06-07 | Confirmed reset removes intended local records; reinitialize safely | NOT STARTED |
| AR-P07-06 | G4 UI/content/progression acceptance | AR-P07-03, AR-P07-04, AR-P07-05, AR-P06-09 | Screen matrix, offline persistence and unlock regression passes | NOT STARTED |

## AR-P08 — Commercial monetization and optional online planning
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P08-01 | Approve monetization and pricing policy | AR-P07-06 | User approval of cosmetic products/ads/regions; no activation | NOT STARTED |
| AR-P08-02 | Integrate platform billing sandbox | AR-P08-01 | Purchase, cancellation, pending and restore tested | NOT STARTED |
| AR-P08-03 | Optional rewarded and between-match ads | AR-P08-01 | No ads during gameplay; consent and entitlement suppression tested | NOT STARTED |
| AR-P08-04 | Entitlement and offline restore handling | AR-P08-02 | Purchase receipt validation and offline cached access documented | NOT STARTED |
| AR-P08-05 | Define optional online service architecture | AR-P05-07 | Cost, authority, account deletion and privacy reviewed; no deployment | NOT STARTED |
| AR-P08-06 | Online private rooms feasibility (P2 deferred) | AR-P08-05 | Approved separate scope; prototype only after authorization | DEFERRED |
| AR-P08-07 | Remote co-op and verified leaderboards (P2 deferred) | AR-P08-06 | Separate spaces, verified score, opt-in and moderation requirements | DEFERRED |

## AR-P09 — Safety, security and device QA
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P09-01 | Review stationary/private-space safeguard behavior | AR-P05-07, AR-P07-06 | Tracking, pause, background and alerts tested; residual risks listed | NOT STARTED |
| AR-P09-02 | Mobile performance/thermal profile | AR-P07-06 | Reference device FPS, latency, memory and temperature measures | NOT STARTED |
| AR-P09-03 | Network regression and malformed message tests | AR-P05-07 | Loss, duplicates, reconnect, host exit and version mismatch suite | NOT STARTED |
| AR-P09-04 | Persistence and privacy audit | AR-P07-06 | Camera traffic inspection, permission audit and recovery report | NOT STARTED |
| AR-P09-05 | Accessibility and reduced effects tests | AR-P06-09 | No color-only indicators; no flashing required; readable controls | NOT STARTED |
| AR-P09-06 | Billing and ads regression if enabled | AR-P08-03, AR-P08-04 | Sandbox evidence or disabled feature documented | NOT STARTED |
| AR-P09-07 | Consolidated Android real-device regression | AR-P09-01, AR-P09-02, AR-P09-03, AR-P09-04, AR-P09-05 | Three-device matrix and 20-match suite; failures logged | NOT STARTED |
| AR-P09-08 | Fix critical/high issues and rerun | AR-P09-07 | No unresolved critical bugs; regression evidence attached | NOT STARTED |

## AR-P10 — Release preparation
| Task ID | Development work | Dependencies | Acceptance evidence | Status |
|---|---|---|---|---|
| AR-P10-01 | Create internal candidate and release notes | AR-P09-08 | Versioned signed candidate; no publishing | NOT STARTED |
| AR-P10-02 | Review current Play requirements and legal disclosures | AR-P10-01 | Age, privacy, safety, data safety, assets and billing verified | NOT STARTED |
| AR-P10-03 | Prepare store listing and original screenshots | AR-P10-02 | Truthful store text, original screenshots, supported claims | NOT STARTED |
| AR-P10-04 | G5 candidate acceptance | AR-P10-03 | Evidence, tracker, risk list, sign-off and blockers reviewed | NOT STARTED |
| AR-P10-05 | Request explicit release/CI/deployment approval | AR-P10-04 | No CI, store upload or public release before authorization | NOT STARTED |

## Gate status
| Gate | Required output | Status |
|---|---|---|
| G0 | [Scope, device catalogue, toolchain, repository and QA evidence](docs/qa/evidence/G0.md) | VERIFIED |
| G1 | Physical AR prototype validated | NOT STARTED |
| G2 | Offline solo modes verified | NOT STARTED |
| G3 | Multi-device LAN and spatial calibration validated | NOT STARTED |
| G4 | UI, original content, progression and local persistence | NOT STARTED |
| G5 | Release candidate acceptance | NOT STARTED |

## Evidence log

| Date | Task | Environment | Result | Record |
| --- | --- | --- | --- | --- |
| 19 December 2026 | AR-P00-01 through AR-P00-05 | GitHub, vendor sources, local host | G0 verified | [Run record](docs/qa/evidence/G0.md) |

## Outstanding validation

The private repository was initialized by its owner. The AR-P00 device inventory documents candidates. Physical phones, Unity package resolution, permission behavior, camera and anchor accuracy, device performance, LAN and builds remain unverified. No production service or store release is active.
