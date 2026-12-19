# Physical Android trial for AR-P01

**Scope** AR-P01-08 covers a three-minute native game trial. AR-P01-09 requires a separate decision against [G1](GATES.md). A host test, emulator or WebXR run cannot establish physical tracking.

## Prepare the test

Use one certified ARM64 Android handset with API 26 or newer and an up-to-date Google Play Services for AR installation. Compare the exact model with the [device inventory and Google list](../DEVICES.md). Choose a clear private room and a textured, stationary table. Remain seated or standing in one place. Stop before repositioning or if the area becomes unsafe.

Use the native development APK built from the revision under review. Follow the [Unity setup](../../unity/SETUP.md). Record the commit, package lock, actual editor version, build identifier and any build warnings. On Windows install Python 3.10+ and [Android SDK platform-tools](https://developer.android.com/tools/adb), add adb to PATH and authorize USB debugging on a trusted computer. Run from the repository root.

~~~powershell
py -3 tools/device_trial.py
~~~

The default command reads prerequisites only. It checks device selection, emulator markers, ARM64, API version and the presence of the AR service. Check the physical model and the live in-app availability state yourself. If several devices are connected, add `--serial <device>` locally to every command. Keep serial numbers out of shared reports.

The next command installs or updates the supplied APK with existing app data retained, then launches the game. Use your own test build only. Omit either option if you already completed that step. No command clears data, grants permissions, changes device settings or resets logs.

~~~powershell
py -3 tools/device_trial.py --install unity/Builds/Android/PulseArena-AR-P01.apk --launch
~~~

## Manual checks

Record each outcome and any defect in a fresh [test record](RECORD.md). Capture timings and observations without room imagery.

| Check | Evidence to record |
| --- | --- |
| First-use permissions | Decline the camera request. Verify an explanation and retry or settings path. Allow it and confirm the live rear camera renders. No points accrue before placement. |
| Surface quality | Try a low-texture surface and a tilted or moving candidate. Then scan a stable, well-lit tabletop. Record time to accepted placement, false accepts, failures and retry behavior. |
| Spatial lock | Compare the target's base to an identifiable tabletop detail. Rotate the phone away and back from the same spot. Note visible drift or jumps before and after. Avoid confusing a target change after a hit with tracking drift. |
| Interaction | Try a miss, a single valid hit and rapid repeated input on the previous position. Check that an expired target cannot score twice and HUD actions cannot trigger hits. |
| Tracking and lifecycle | Briefly obscure the camera until tracking is lost. Test pause, Home and return. Check that controls and the active timer freeze, stale input is discarded and explicit recheck and placement are required before play resumes. |
| Heat and movement | Note any thermal warning, movement warning and interruption. Never deliberately overheat the phone or move through the room. Record unobserved conditions as NOT RUN. |
| End session | Check that quitting releases the camera and that a new session starts at zero. Do this before the timed trial or after collecting its logs. |

## Timed run

1. Begin one fresh Target Lab session with the same installed build. Complete **three consecutive 60-second rounds**. Use replay after the first and second rounds. Place on a real surface and register at least one valid hit in each. Record interruptions, drift and any freezes.
2. Keep the game open on the **third results screen**. Run the following immediately so the current process and events are still available. Use a unique output filename per attempt.

~~~powershell
py -3 tools/device_trial.py --collect --output local-evidence/G1.json
~~~

The collector reads the running game's Unity messages using [logcat](https://developer.android.com/tools/logcat). It selects the latest session beginning with a PulseLabG1 start record. A different run or build, stale replay, missing placement, invalid event, incomplete duration or absence of hits cannot qualify. Recording can fail if Android rotated the log buffer. Keep the failed attempt, then repeat the trial when possible.

The report includes model, Android and AR service versions, session and build IDs, active frame counts, average FPS, p95 frame interval in milliseconds, attempts, hits, pause counts, thermal readings and interruption reasons. Thermal status −1 means unavailable. The helper excludes unrelated log lines and device serials. Review the report for private details before sharing. Retain raw local files outside Git and disable USB debugging when finished.

| Exit | Meaning |
| --- | --- |
| 0 | Requested action succeeded. For collection, three round records were found and manual review is still required. |
| 1 | Trial evidence is incomplete. Review the reported problem and repeat if necessary. |
| 2 | Prerequisite, command or file error. Resolve it before relying on the report. |

## Acceptance decision

Match the build ID and run to the actual handset and test revision. Compare each log summary against the observed timing and scoring. File sanitized evidence under docs/qa/evidence with the manual checks, physical handset details, active-run metrics and any failed attempts. Mark G1 verified only after the required device and gameplay checks pass. Missing physical evidence keeps AR-P01-08 blocked and AR-P01-09 open. Logging alone cannot establish drift, camera behavior or tracking safety.
