# Pulse Arena AR

**Target Lab** is a 60-second tabletop AR game for one player. Point a supported Android phone at a textured table, place the arena, then turn your phone to line up a floating crystal with the reticle. Tap **Pulse** to tag it. Each hit shifts the next target to a different position around the same real-world spot.

AR-P00 sets the Android development baseline. The included [WebXR experiment](prototype/target-lab/) runs locally with no external game assets or web services. The native [Unity project baseline](unity/README.md) is ready for AR-P01 setup. A Unity APK and multiplayer are still pending.

## Try it on an Android phone from Windows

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
| [Unity baseline](unity/README.md) | Exact versions and Android configuration |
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

The host suite uses synthetic XR poses and a mock USB device. Review the [gate record](docs/qa/evidence/G0.md) before interpreting any test result as device validation.
