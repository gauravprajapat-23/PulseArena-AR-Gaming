# Pulse Arena AR

Open [the 30-screen prototype](prototype/interface/index.html) locally with its adjacent CSS and JavaScript. Use the selector to jump to a screen, or follow **Play as guest** through a simulated match. The prototype runs offline without a camera. See the [interface test report](docs/qa/evidence/AR-P06.md).

In Unity choose **Play as Guest**, set up a local profile, then choose camera access or **Screen practice**. Confirm the safety checklist. Home offers **Play Solo**, **Play Together**, saved progress, [equipment](unity/CONTENT.md), settings and help. From practice, choose **Set up AR** to enable the AR modes.

[Preview the five first-person models](docs/Guns.jpg). The game generates these from C# at runtime, including the moving slide and automatic power-cell reload. No Unity Build Automation asset step is needed.

Choose **Guns** on Home, tap a gun and try **Test fire** against a 10 HP target. Choose **Set primary** or **Set backup** to save your pair on this device. Tap **Swap** in a match. Drone Defense and Core Guardian use individual damage values. Guided lessons start with Prism. Screen practice, Lab and LAN keep the same scoring for every gun.

During a solo or LAN Sprint scan, if the phone position shifts, stay seated and return the phone to its starting position. If the warning persists, check your space, tap **Recalibrate** and hold steady until **Place** becomes available.

Choose **Play Solo** for the mode list. **Guided defense** teaches the first wave on the actual game board. [Drone Defense and Core Guardian](unity/DEFENSE.md) add five waves and a three-phase boss to the tabletop arena.

**Target Lab** is a 60-second tabletop AR game for one player. Point a supported Android phone at a textured table, place the arena, then turn your phone to line up a floating crystal with the reticle. Tap **Pulse** to tag it. Each hit shifts the next target to a different position around the same real-world spot.

The [native Android project](unity/README.md) uses Unity, AR Foundation and ARCore. It supports interactions with spawned virtual game objects by pointing the phone or directly tapping the prism. The camera tracks the tabletop, not people; there is no physical-person targeting. The [virtual input and AR calibration follow-up](docs/qa/evidence/AR-AIM-2026-12-25.md) has host evidence; actual Android acceptance is pending. The [WebXR experiment](prototype/target-lab/) is also available for a browser trial. Both use original geometry.

**Play Together** requires the same secure room version on all phones and offers [Pulse Duel, Arena Circuit and Team Reactor](unity/SHARED_AR.md) on a shared table using an [A4 marker](unity/SharedMarker.svg). [LAN Sprint](unity/LAN.md) keeps separate placements. Use trusted private Wi-Fi. [Host verification](docs/qa/evidence/AR-P05.md) covers synthetic tracking and local sockets. Handset validation remains pending.

## Offline progress

Choose **Home → Progress** to claim daily missions and lifetime milestones. Saved solo rounds also unlock Vesper, Orbit and Nova automatically. The [progression guide](unity/PROGRESSION.md) explains credit values, migration, recovery and confirmed reset. [AR-P07 host verification](docs/qa/evidence/AR-P07.md) is complete. G4 still requires device evidence.

## Optional store and online planning

[AR-P08 host checks](docs/qa/evidence/AR-P08.md) cover the [India test shop](docs/MONETIZATION.md), offline ownership, opt-in ads and [online feasibility model](docs/ONLINE_PLAN.md). The default Unity project keeps billing and ads disabled. Try **Shop** in the local browser prototype to simulate approval, cancellation, pending payment and restore. No online service is deployed.

## Safety and QA

The [AR-P09 regression report](docs/qa/evidence/AR-P09.md) covers safety, LAN, privacy, accessibility, optional commerce and 20 sequential matches on the host. The [device matrix](docs/qa/DEVICE_REGRESSION.md) and [performance protocol](docs/qa/PERFORMANCE.md) are ready for later hardware testing. [AR-P10B](docs/qa/evidence/AR-P10B.md) adds encrypted rooms and in-person host verification. Two connections carry each player's messages. Three-player Circuit and Reactor retry p95 fell from 220 ms to 120 ms in simulation. Real Wi-Fi latency, traffic and battery cost remain unmeasured.

## Internal source review

[AR-P10](docs/qa/evidence/AR-P10.md) prepared the first source review. The private 0.1.0-rc.10 source snapshot includes the [Unity Build Automation setup](unity/SETUP.md) and Android recovery fixes. Run `python tools/release_review.py` in a clean checkout to check the recorded snapshot. See the [release notes](docs/release/RELEASE_NOTES.md), [listing draft](docs/release/STORE_LISTING.md) and [prototype previews](docs/release/PREVIEWS.md).

**Release is on hold.** Check the host key in person. Discovery is visible on the LAN. Room encryption and reconnect still need Android verification. Use isolated, trusted networks only for testing. The [G5 decision](docs/release/G5_REVIEW.md) records this and the other blockers. In the game, open **Help & privacy → AR & data** for provider details or **Safety & setup → Shared marker** for drawing instructions.

## Build and test native Target Lab

1. Open the repository’s **unity** folder in Unity 6000.3.30f1 with Android Build Support. Switch to Android, then choose **Pulse Arena → Configure Android**. This creates the playable scene and sets up the mobile renderer.
2. Follow the [build guide](unity/SETUP.md) to run EditMode tests and build the debug APK. Windows PowerShell commands are included.
3. Use a [certified Android phone](docs/DEVICES.md) and the [device checklist](docs/qa/ANDROID_TRIAL.md). In a clear private space, stay in one spot, scan a textured table and press **Place** when the ring turns green. Play three 60-second rounds using **Play again**. Stop on the third results screen to collect the measurements.

## Solo practice

The game measures room on the detected table and scales the eight target positions to fit. Use **High contrast** or **Reduced motion** before starting or while paused. A lock changes the reticle shape and displays a text cue. Pausing freezes the clock and requires a fresh placement.

After a full minute, review accuracy, best streak, score and local rewards. **Play again** starts a new course. **Repeat same course** keeps the target order and resets the score, energy and clock. You can also select **Repeat course** in the Target Lab briefing after a restart. The new placement determines the physical scale.

The [Target Lab](docs/qa/evidence/AR-P02.md) and [defense and Guardian](docs/qa/evidence/AR-P03.md) host suites passed. The [G1 trial](docs/qa/evidence/G1.md), Unity import, Android APK and physical airplane-mode run remain pending.

## Try the separate browser experiment on Android from Windows

Install Python 3.10 or newer and Android SDK platform-tools. Connect one supported phone to your own computer by USB, enable USB debugging for the test and authorize that computer. Update Chrome and Google Play Services for AR first. See [candidate devices](docs/DEVICES.md).

~~~powershell
git clone https://github.com/gauravprajapat-23/PulseArena-AR-Gaming.git
Set-Location PulseArena-AR-Gaming
py -3 tools/serve_lab.py --usb
~~~

1. Open **http://localhost:8190** in Chrome on the connected phone. The command maps this port to the PC over USB for this run. It serves only the five game files on loopback.
2. Confirm the private space is clear and tap **Start room AR**. Allow the browser's AR request. Remain seated or standing in one place. Scan a textured tabletop gently with the phone. The ring needs a steady upward surface 0.65–2.25 m away.
3. Tap **Place** when the ring is ready. Aim at the floating prism. A dashed reticle indicates a lock. Press **Pulse**. Space your shots to manage energy. A streak increases points up to 2×.
4. Use **Pause** to recalibrate, **Play again** after a round or **Exit** to close the session. If tracking is interrupted, the game freezes play and asks for another placement. Stop the local server with Ctrl+C and disable USB debugging when done.

For a camera-free input check, run `py -3 tools/serve_lab.py` and open the same address on the PC. Choose **Play screen practice** and click the prism. Desktop practice measures rules and inputs only. The GitHub file viewer cannot start a phone's camera session.

**If AR is unavailable**, check browser permissions, the exact phone variant, AR services and [WebXR prerequisites](https://developers.google.com/ar/develop/webxr/requirements). This version requires immersive AR, hit testing and DOM overlay. It uses session anchors when available and otherwise retains a hit pose in local coordinates. Resetting the reference space requires recalibration. There is no cloud map or obstacle detection.

## Project documents

| Document | Purpose |
| --- | --- |
| [Game design](PULSE_ARENA_AR_GDD.md) | Rules, ten modes, scoring, player progression and artwork direction |
| [Requirements](PULSE_ARENA_AR_PRD.md) | 21 functional requirements and performance goals |
| [UI/UX plan](PULSE_ARENA_AR_UI_UX.md) | 30 screen specifications and navigation |
| [Development tracker](DEVELOPMENT_TRACKER.md) | 79 dependencies and tasks across 11 phases |
| [Real-world AR scope](docs/AR-P00-SCOPE.md) | Table placement, virtual targets and shared-room alignment |
| [Device inventory](docs/DEVICES.md) | Candidate handsets and preflight |
| [Unity project](unity/README.md) · [Build guide](unity/SETUP.md) | Versions, Android setup and native gameplay |
| [Test gates](docs/qa/GATES.md) · [Record template](docs/qa/RECORD.md) · [G0 evidence](docs/qa/evidence/G0.md) | Verification and outstanding hardware tests |
| [License and dependency register](LICENSE.md) | Project rights and third-party review |

## Working conventions

Keep the native application under `unity/`. Use `prototype/` for isolated experiments, `tools/` for local commands and `tests/` for host regressions. Commit Unity .meta files with their assets. Keep caches, raw captures, secrets and build products out of Git. Use a task ID in commit subjects and record the exact tests run. CI, deployment, paid services and store uploads are outside this phase.

Run the following from the repository root with Python 3.10+ and Node.js 22+.

~~~powershell
py -3 tools/verify_baseline.py
py -3 -m unittest discover -s tests -v
node --test tests/rules.test.mjs tests/session.test.mjs
~~~

With the .NET 8 SDK, run the native rules, simulated AR lifecycle and LAN checks with IPv4 loopback available from the same directory. The first run restores the two test packages.

~~~powershell
dotnet run --project tests/host -- --noresult --workers=0
~~~

With Playwright and Chromium installed, run `node prototype/interface/audit.cjs` for the separate 30-screen walkthrough. The host suites exercise game logic, simulated XR states and a mock USB device. Only the [physical Android trial](docs/qa/ANDROID_TRIAL.md) can establish camera behavior and spatial stability.
