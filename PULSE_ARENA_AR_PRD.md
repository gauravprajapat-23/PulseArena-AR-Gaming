# Pulse Arena AR — Product Requirements Document
**Version 1.1 · 19 December 2026 · AR-P00 engineering baseline**
**Product:** Android-first original AR party game. GDD defines game rules; UI/UX spec defines views; tracker governs execution.

## 1. Goal and users
Build a reliable stationary AR experience with low-friction solo and local social play. Initial users: adult mobile gamers and private party groups with compatible Android phones. User needs: discover whether device works, play quickly without registration, join friends without cloud infrastructure, understand tracking and safety, retain progress, enjoy optional customization.

## 2. Scope and priorities
| Priority | Requirements |
|---|---|
| P0 prototype | Android AR capability probe, live camera, reference tracking, visible original virtual targets, tap interaction, pause, results, real-device validation |
| P0 MVP | Guest profile, offline solo, local private rooms 2–4, shared coordinate alignment, reconnect/leave, score validation, local saves, accessibility, basic progression |
| P1 commercial | Original assets, cosmetics, purchase restore, reporting, privacy controls, device QA, store preparation, optional ads only outside gameplay |
| P2 expansion | Online private rooms, remote co-op, account sync, seasons, global leaderboard, optional iOS, 8-player modes |
Non-goals: exact recreation of any existing game, realistic people targeting, public location-based play, mandatory backend for solo/LAN, paid randomized drops, voice/public chat, unverified real-device claims.

## 3. Functional requirements
| ID | Requirement | Acceptance criteria |
|---|---|---|
| FR-01 | Capability detection | Supported/unsupported/degraded state explicit; unsupported devices get practice mode or clear explanation; no camera crash |
| FR-02 | Guest access | First launch reaches menu without network/account; profile alias editable; local ID stable |
| FR-03 | Permissions | Camera/motion rationale shown before system prompt; denial offers settings/retry/practice |
| FR-04 | Calibration | Require a stable surface hit and confirmed placement before scoring. Show shared alignment status in multiplayer. Allow retry on failure |
| FR-05 | Safety controls | Stationary confirmation, immediate pause, tracking-loss and background interruption stops input; resume requires check |
| FR-06 | Solo Target Lab | Session starts offline, validates target events, ends with deterministic score |
| FR-07 | Solo Defense | Five waves and boss run with clear completion/failure and recoverable pause |
| FR-08 | Local room | Host creates room, peers join over Wi-Fi/hotspot via discovery or code/IP fallback; 2–4 participants; no WAN required |
| FR-09 | Lobby | Ready state, mode, connection quality, host role and calibrated status visible; host cannot start invalid room |
| FR-10 | Match state | Host controls timers, virtual objective events, score, round phase; duplicate events ignored; invalid actions rejected |
| FR-11 | Reconnect | Disconnected participant inactive; rejoin same session within configured window or safely exit; no duplicated score |
| FR-12 | Results | Summary includes objective/score/team contributions, rank, rewards; replay and exit function |
| FR-13 | Persistence | Atomic/versioned local save; migrations validated; corrupted data recovery and reset prompt; no silent progress loss |
| FR-14 | Equipment | Clearly show unlock status and stats; apply selections before match only; competitive mechanics equal |
| FR-15 | Missions & XP | Deterministic receipts; deduplication per completed event; offline/local and online/verified records separated |
| FR-16 | Accessibility | Reduced motion/flash, haptic/audio toggles, large touch targets, color-independent markers, text legibility |
| FR-17 | Billing | Optional store items explicitly priced; purchase verification, cancellation and restore; no ads during match |
| FR-18 | Privacy | Camera stays local by default; disclose SDK processing; delete/reset local data; later online deletion workflow |
| FR-19 | Online rooms (P2) | Private invites, region selection, authenticated membership, server-validated scoring, disconnect handling |
| FR-20 | Leaderboard (P2) | Verified online results only, opt-in aliases, privacy controls, abuse protection |
| FR-21 | Remote co-op (P2) | Separate local AR spaces, shared logical objectives; reconnect without needing common physical coordinates |

## 4. User journeys
First-time: welcome → guest → permissions → capability → safety → home → Target Lab → calibration → tutorial → result.
Returning solo: home → mode → briefing → calibration → match → result.
LAN: home → host/join → lobby → shared calibration → ready → match → results → rematch.
Unlocks: home → progression → reward receipt → inventory → equip.
Purchase: shop → item details → native billing → receipt/restore; failure never grants entitlement prematurely.

## 5. Architecture decision
The [Unity 6.3 baseline](unity/README.md) pins C# project dependencies for URP, AR Foundation and the ARCore XR provider. Verify package resolution and native device behavior in AR-P01. A separate [WebXR feasibility game](prototype/target-lab/) exercises session-local surface placement, aiming and scoring. Modular scenes: Boot, Shell, Calibration, Arena, Results. Separate domain logic from Unity presentation and AR provider.
- Core: pure deterministic match state machine, objective resolver, scoring, progression.
- AR: provider adapter, tracking health, reference anchor, target placement and reset.
- Transport: LAN reliable event channel plus state snapshots; discovery fallback; later relay/dedicated authoritative service.
- Local data: atomic versioned persistence behind repository interfaces; encrypted sensitive fields when required; no plain credentials.
- Services: explicit optional interfaces for billing, analytics, cloud sync, remote rooms. Local MVP has no required hosted dependency.
Use a printed geometric marker or other consented common reference to align devices in the MVP; measure drift and reject poor calibration. Cloud Anchor research is later, dependent on privacy/cost review. No upload of camera frames by application networking.

### Logical flow
Device AR state → local virtual target input → host checks session/event/target/cooldown/phase → canonical match update → participants update HUD → result receipt → local save. Solo uses the same domain authority locally. LAN host is trusted for private casual play; competitive online requires server authority and verified identity. Do not market LAN as tamper-proof.

### Data entities
Profile(id, alias, settingsRef); Settings(accessibility, privacy, controls); Equipment(id, cosmetics, unlocks); Progress(xp, credits, receipts); Session(id, mode, host, phase, seed, version); Participant(id, ready, trackingStatus, score); AnchorRef(id, quality, revision); Objective(id, type, state); MatchEvent(eventId, seq, actor, objectiveId, monotonicTick); Result(sessionId, scores, rewardReceipt); Entitlement(productId, platformReceiptStatus).
No persistent raw images, face templates or room scans in the local app. Never store purchase tokens unencrypted; avoid collecting unnecessary identifiers.

## 6. Non-functional acceptance targets
Targets are engineering goals, not measured results.
| Category | Target / gate |
|---|---|
| Frame rate | Sustained >=30 FPS on reference mid-range ARCore phone in 10-minute solo and LAN test; profile frame-time distribution |
| Responsiveness | p95 local UI response <100 ms; p95 LAN validated update <200 ms under reference network |
| Calibration | ≥95% successful within 30 s in controlled test rooms across reference devices; physical alignment error target ≤20 cm within 2 m range after calibration |
| Stability | No critical crash/data loss in scripted 20-match suite; >=99% crash-free beta sessions before launch with sufficient sample size |
| Network | 2–4 phones, room discovery and manual fallback; cover loss, latency, jitter, disconnect, duplicate packets |
| Thermal | 15-minute run; monitor throttling and thermal status, reduce effects or pause when necessary |
| Accessibility | Validate reduced effects, readable HUD, no color-only cues; no flashing required |
| Security | Room membership, event validation, idempotency, malformed messages, session expiry; no client claim trusted in online leaderboard |
| Privacy | Inspect permissions/network traces; no application transmission of camera frames; verify deletion/reset |
| Offline | Airplane-mode solo and local network without internet; no compulsory login or server |
| Storage | Install-size budget measured during asset build; proposed <=250 MB initial Android delivery, revise with evidence |

## 7. Test matrix
Unit: game rules, timers, scoring, cooldowns, progression receipts, migrations, state transitions.
Integration: AR provider simulation, permission denial, settings, save/restore, host/client event replay, malformed packets, reconnect.
Device: minimum three certified Android models spanning low/mid/high performance with different vendors; compare lighting, texture-rich/poor scenes, controlled distance, app lifecycle, orientation and thermal behavior. LAN 2/3/4 players; hotspot and router without WAN. Physical hardware required for real AR acceptance.
Release: billing sandbox and restore, privacy/permission audit, safety review, regression report, signing and store checklist. No CI/deployment/publication or paid service activation without user approval.

## 8. Metrics and decision gates
Prototype: median first target time, tracking success, stability. MVP: match completion, setup time, connection failure, replay rate, player reports. Commercial: opt-in aggregate sessions, retention, purchases, reward ad engagement. Avoid recording footage and precise location. Define metrics sampling and minimum evidence before making market claims.
G0 product scope agreed; G1 AR prototype proven; G2 solo complete; G3 LAN/shared reference measured; G4 content/UI/progress complete; G5 release candidate verified. Fail any gate → log blocker, remediation and retest, no premature phase completion.

## 9. Risks
| Risk | Mitigation |
|---|---|
| Device fragmentation | Compatibility check, tiered quality, device matrix |
| Anchor drift / inconsistent views | Common reference, alignment thresholds, recalibration, pause |
| Guest progress loss | Atomic saves, migrations, export/reset options |
| Unstable local networking | Discovery fallback, reconnect, host loss handling |
| Privacy and physical surroundings | Virtual targets only, stationary mode, no raw camera upload, consented optional services |
| Battery/thermal load | Frame-rate cap, pooling, dynamic effects, fail-safe pause |
| Monetization harms trust | Cosmetics only, optional ads outside sessions, no paid chance rewards |
| Online cost/cheating | Defer cloud, authority layer, quotas and budget approval |
| Store/age compliance | Current policy review before release; initial adults-only proposal |

## 10. Assumptions and decisions requiring confirmation
Working name Pulse Arena AR is not trademark-cleared. The [G0 scope](docs/AR-P00-SCOPE.md) selects Android-first Unity development, stationary virtual targets and 2–4 player LAN MVP play. iOS, internet rooms and eight-player modes are deferred. Ads, cloud hosting, paid assets and billing are not commitments. Validate engine licensing, compatible SDK versions, device access, legal/store requirements and final brand before commercial release.
