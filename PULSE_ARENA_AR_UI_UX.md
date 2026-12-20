# Pulse Arena AR — UI/UX Specification (30 screens)
**Version 1.3 · 20 December 2026 · Interface and native screen plan**

The [30-screen interactive prototype](prototype/interface/index.html) uses sample data. The [Unity implementation](unity/Assets/PulseArena/Runtime/ArenaShell.cs) uses local guest data and live game state. See the [screen matrix](docs/qa/evidence/AR-P06.md) for tested paths and remaining device checks. Native billing stays disabled by default. The [test shop](docs/MONETIZATION.md) covers the India offers, pending payment, confirmation, cancellation and restore. The [offline progression flows](docs/qa/evidence/AR-P07.md) cover daily claims, milestones, earned items, backup recovery and reset.

## Design direction
Original futuristic recreational sports UI, not an imitation of a specific title. Graphite surface, cyan and amber accents, violet atmospheric gradients, angular holographic targets. Use original geometric art; never realistic weapon imagery. Menus may use portrait and landscape responsive layouts; matches default landscape. Priority: readability, large controls, predictable back navigation, immediate pause.
Tokens: background #101520; surface #1D2534; primary #46E0D0; secondary #FFB85E; text #F4F7FA; muted #A8B4C6; warning #FFCC67; error #F47783. Validate contrast. Typography: licensed modern sans, 16sp body, 22sp headings, 32sp scores. Spacing 4/8/12/16/24/32; min touch target 48dp; 12–16dp radii. Don't rely on color alone. Keep reduced flash/motion settings consistent across all screens.

## Screen inventory
| ID | Screen | Content/layout | Main interactions | States/acceptance |
|---|---|---|---|---|
| UI-01 | Launch | Logo, short loading status | Auto transition | Startup error retry; no indefinite spinner |
| UI-02 | Welcome | Original key art, Play as Guest | Continue, privacy link | Offline guest enabled |
| UI-03 | Profile setup | Alias, avatar selector, age eligibility | Save, exit | Invalid alias, ineligible user cannot continue |
| UI-04 | Permissions | Camera rationale, optional sensor explanation | Allow, practice, open settings | Permission denied/permanently denied |
| UI-05 | Compatibility | AR readiness, performance tier, service status | Retry, practice, continue | Unsupported/needs update/degraded |
| UI-06 | Safety briefing | Stationary private-play checklist, effects controls | Confirm, leave | Cannot bypass initial confirmation |
| UI-07 | Home | Profile, Play Solo, Play Together, inventory, settings | Navigate, resume | Offline mode clearly indicated |
| UI-08 | Mode selection | Mode cards with players, duration, availability | Choose, details | Locked future modes omitted or explicitly unavailable |
| UI-09 | Mode briefing | Objective, controls, equipment summary | Start, edit, back | Mode prerequisites clear |
| UI-10 | Solo calibration | Live camera, ring on real surface, tracking guidance | Place, retry, cancel | Place disabled without stable hit. Recalibrate on reset |
| UI-11 | Tutorial | Actual AR board with contextual pointers | Interact, ability, skip, replay | Step validation; no fake progression |
| UI-12 | Target Lab HUD | World-locked prism, aim reticle, timer, score, energy | Aim, pulse, pause | Lock indicated by shape and text. Tracking loss freezes scoring |
| UI-13 | Drone Defense HUD | Reactor status, wave, energy, score | Interact, support ability, pause | Wave transition, failure, success |
| UI-14 | Boss encounter HUD | Boss phase/health, objective cue | Interact, pause | Telegraph with nonflashing cues |
| UI-15 | Multiplayer landing | Create room, Join room, local connection state | Host/join | Network denied/unavailable |
| UI-16 | Create room | Mode, player limit, name, private code | Create, cancel | Input error, network failure |
| UI-17 | Join room | Nearby rooms and manual code/address | Join, refresh | Empty state, timeout, version mismatch |
| UI-18 | Lobby | Participants, host, ready state, connection quality | Ready, invite, start, leave | Host-only start with calibration requirements |
| UI-19 | Shared calibration | Marker/reference view, quality per device | Calibrate, retry | Unaligned disables ready/start |
| UI-20 | Team setup | Participant cards, symbol/color assignments | Choose team, balance | Team sizes valid |
| UI-21 | Duel/Circuit HUD | Round/timer, scores, virtual objectives | Interact, pause/leave | Disconnect and invalid event feedback |
| UI-22 | Team Reactor HUD | Team contributions, shared reactor, wave | Interact, support, pause/leave | Teammate inactive health state |
| UI-23 | Pause / safety overlay | Large pause, status, safety reminder | Resume after check, settings, leave | App background / tracking loss |
| UI-24 | Reconnect/recovery | Status, countdown, session info | Retry, leave, recalibrate | Expiry or host ended session |
| UI-25 | Result | Outcome, score, accuracy, team stats, reward receipt | Replay, home, details | Duplicate receipt prevented |
| UI-26 | Progress | Level/XP, missions, achievements, earned credits | Claim if eligible, inspect | Offline progress visibly local |
| UI-27 | Equipment & cosmetics | Owned items, slots, preview | Inspect, equip | Locked/unlocked; no match editing |
| UI-28 | Shop & purchases | Fixed cosmetic items, native price, restore | Purchase, restore | Offline, cancel, pending, unavailable |
| UI-29 | Settings | Controls, graphics, sound, haptics, flash, privacy | Apply, reset data, replay tutorial | Confirm destructive action; restore defaults |
| UI-30 | Help & privacy | Safety, compatibility, local/cloud data controls, feedback | Help, reset/export, report | Clear data deletion consequences |

## Main navigation
Home → Solo/Multiplayer → Mode Briefing → Calibration/Lobby → Arena → Results → Home/Rematch.
Home → Progress → Equipment → Shop → Home.
Home → Settings → Help/Privacy. Pause available from every active match; background/poor tracking automatically invokes appropriate pause/recovery.

## Layout requirements
- Landscape HUD: timer centered top, score and team symbols top right, reactor/energy top left, primary interaction bottom right, ability bottom left, pause top edge with safe inset. No important text over bright camera region without dark scrim.
- Menu: main action prominent; avoid nested tabs beyond two levels; back button available except controlled loading states.
- Calibration: center target area with contrast overlay, short feedback (good / adjust / unavailable), explicit cancel.
- Lobby: invite code clearly copyable, participant cards with text status; team readiness separated from AR tracking status.
- Results: outcome headline, concise performance stats, deterministic rewards, two primary actions (rematch/home).
- No ads or modal purchases in active AR sessions.

## Prototype requirements
Design all 30 views in Figma or equivalent; reusable auto-layout components and semantic tokens; 360x800 portrait shell and 800x360 landscape baseline with safe-area constraints; demonstrate phone/tablet variants. Include interactive paths for first launch, offline solo, multiplayer room flow, failed tracking, disconnect recovery, inventory and purchase cancellation. Use synthetic player names and fictional data. Screen components: top bar, navigation, mode card, status strip, HUD chip, progress ring, result card, primary/secondary buttons, dialog, empty/error state, accessibility toggles.
Visual acceptance: readable at intended device sizes, no clipped text, touch targets ≥48dp, contrast tested, overlays preserve real-world view, no text-only onboarding when practical.
