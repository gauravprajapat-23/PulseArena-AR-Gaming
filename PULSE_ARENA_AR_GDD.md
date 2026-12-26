# Pulse Arena AR — Game Design Document
**Version 1.1 · 19 December 2026 · AR-P00 game design baseline**

## 1. Vision
A phone-only, original sci-fi augmented-reality party game where players use a fictional energy tool to interact with holographic targets in private, cleared spaces. Solo play works offline; nearby multiplayer works over a local network. Remote co-op is a later, separate mode with virtual enemies in each player's own room.

**Pillars:** instant setup; safe stationary play; readable holograms; fair skill-based scoring; offline-first; social replayability. Target audience: adults 18+ initially (provisional product decision); Android first. iOS is a later expansion. No existing game's artwork, UI, levels, audio, names or code are reused.

### Real-world placement

The [Target Lab reference experience](docs/AR-P00-SCOPE.md) uses a real tabletop as the origin. The player sees a placement ring through the rear camera. After confirmation the virtual prism stays above that spot, even when the player turns the phone. Tags are computed in three dimensions. Any loss of tracking pauses the round until the player confirms a fresh placement. Screen practice has its own label and cannot count toward AR tests.

## 2. World and visual identity
Players are operators of a fictional energy research network restoring fractured energy cores. Art direction: saturated teal, indigo and amber holographic geometric silhouettes, abstract emitters (not realistic guns), matte graphite UI, clear luminous edges. Enemies are invented geometric machines rather than human characters. No gore. Original score and sound design: soft pulses, crystalline chimes and directional drone cues. A subdued effects mode substitutes static cues for flashes and disables vibration.

## 3. Core loop
1. Open app → choose guest profile → check device capability.
2. Select mode, equipment and accessibility options.
3. Confirm a private, cleared play zone and stationary position; complete tracking calibration.
4. Interact with virtual targets using screen controls and phone rotation; complete the objective.
5. Results → earned XP and deterministic credits → cosmetic unlocks → next match.
Pause while repositioning, tracking fails, an interruption occurs, or conditions change. Resume only after rechecking the play zone. No walking/running gameplay, public-space missions or real-person target recognition.

## 4. Modes and scope
| Mode | Players | Objective | Rules & finish | Release |
|---|---:|---|---|---|
| Target Lab | 1 | Clear virtual targets | 60-second score challenge; stationary surface placement | Prototype |
| Drone Defense | 1 | Protect holographic reactor | 5 escalating waves; reactor depleted or waves cleared | MVP |
| Core Guardian | 1 | Defeat fictional boss | Three phases with readable cues; time or energy limit | MVP |
| Pulse Duel | 2 | Score on shared virtual gates | 90 seconds; highest score wins; tie = draw | MVP |
| Arena Circuit | 2–4 | Clear shared target sequences | 3 rounds, points scored on virtual targets | MVP |
| Team Reactor | 2–4 | Co-op reactor protection | Shared objective; no player contact required | MVP |
| Core Relay | 2–8 | Capture virtual core by interacting from stationary spots | 3-minute score limit; no movement incentive | Later |
| Endless Orbit | 1 | Survive progressively harder virtual waves | Ends on reactor depletion; local best | Later |
| Remote Defense | 2–4 | Shared mission from separate rooms | Synchronized waves; no shared physical coordinates | Later |
| Party Mix | 2–8 | Rotation of quick virtual challenges | Best of 3–5 rounds | Later |

No real-world people are scored as targets. Nearby multiplayer uses shared virtual objectives, not physical pursuit.

## 5. Mechanics
### Input and interface
- Landscape gameplay; portrait-compatible menus where appropriate.
- Primary tap/hold interacts with a visible virtual target; release stops. Separate tool ability, pause, volume and accessibility controls.
- Rotate device from a stationary position. Optional reduced-motion interaction uses screen selection.
- HUD includes reactor integrity, energy meter, objective, timer, score, tracking indicator and large pause button. Large touch areas and color-independent team markings.
- Tracking quality loss disables interactions and pauses local play; multiplayer player goes inactive until recalibration.

### Prototype tuning (fictional game values, subject to testing)
| Energy tool | Interaction | Energy per action | Recovery | Role |
|---|---|---:|---:|---|
| Prism | single pulse | 10 | 0.4 s | Standard |
| Arc | short burst | 20 | 0.8 s | Groups of virtual targets |
| Echo | sustained link | 15/s | 1 s | Reactor objectives |
| Halo | wide virtual field | 30 | 2 s | Support |
| Nova | heavy single shot | 32 | 1.45 s | Burst damage |
Energy max 100; after 1.5 s without interaction, regenerate at 15/s. Values are prototype tuning, not real-world specifications. No impact mechanics targeting people.

### Abilities
Phase Guard (temporary virtual reactor shield), Energy Bloom (restore reactor energy), Time Ripple (slow simulated drones), Signal Lens (highlight virtual objectives). Cooldowns and duration are visible. MVP unlocks through play; all competitive players have the same mechanical options.

### Enemy / challenge design
- Orbiter: drifts around the virtual reactor in a bounded AR region.
- Prism Mite: small geometric target with clear contrast.
- Relay Sentinel: shield changes according to visible symbol sequence.
- Core Guardian: three phases, with telegraphed abstract hazards and a recovery window.
No target spawns encourage moving toward obstacles; targets outside the calibrated safe view reset or disappear.

### Scoring
Base valid target = 100 points; objective completion = 250; support contribution = 50; consecutive valid target multiplier up to 2×. Each event has a unique ID and authority validation. Ties use equal rank, not hidden tie-breakers. No bonus for physical travel. Results display contributions, accuracy on virtual targets, and earned rewards.

## 6. Progression and economy
- XP: completed target 10, objective 50, match completion 100; one reward per validated event. XP thresholds start 250 and increase by 100 per level through level 20, then tune after tests.
- Credits: transparent deterministic match rewards, daily mission completion, no paid random rewards. No gameplay advantage from purchases.
- Content: 5 original emitter styles, 12 skins, 8 trails, 6 player emblems, 3 original drone types plus boss for initial scope.
- Daily mission examples: finish a lab session, clear two waves, complete a co-op round. Local date manipulation cannot mint online rewards; offline rewards tagged as local.
- New players can use all required core mechanics immediately. Progression is cosmetics and achievements, not stronger competitive stats.
- No loss of purchased content due to temporary network failure; restore purchases with platform billing.

## 7. Onboarding and tutorial
Guest profile → permission rationale → compatibility report → safety acknowledgment → rotate gently to calibrate → select and interact with 3 targets → try one ability → complete short objective → results. Hand overlay or contextual highlight inside actual gameplay, skippable and replayable. Failed tracking offers retry or non-AR practice; no fabricated success.

## 8. Safety, privacy and inclusion
Adults-only initial scope, private indoor/enclosed private spaces with permission, stationary sessions, no real-person targeting, no outdoor/public location discovery. Disable interaction on tracking loss, app background, unsafe lighting/thermal warnings when detectable, or suspected movement. Safety checks are supplemental, not hazard guarantees. Low flash default, sound/haptic toggles, reduced motion, high contrast, subtitles and color-independent symbols. No camera footage collected or transmitted by the application; disclose any AR SDK environment processing separately and require consent before cloud spatial hosting. Private rooms only; no public chat or precise location sharing. Provide immediate leave/pause and reporting for later online modes.

## 9. Audio, visual assets and performance
Original assets, licensed dependencies only; maintain attribution register. Mesh budgets and texture sizes are profiled on target phones. Prioritize tracking stability, consistent cadence, thermal management, readable text and low effects overhead over photorealism. Audio never the sole warning signal. Baseline target: 30 FPS on certified test devices, 60 FPS optional after profiling.

## 10. Release gates and playtesting
Prototype: stable target placement and three-minute solo run on real hardware.
MVP: offline solo, 2–4-device local matches, calibration, replay, deterministic progression, accessibility, safe interruptions and reliable match recovery.
Commercial release: evidence from diverse physical Android devices; purchase restore; privacy disclosures; safety review; performance/thermal profiling; no critical bugs; store compliance check. Later features are not labeled complete until tested.
Playtesting: measure time to first match, tracking interruptions, calibration success rate, match completion, false target registrations, responsiveness, retention and player feedback. No claim of safety based solely on tests.
