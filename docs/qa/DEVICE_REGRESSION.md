# AR-P09-07 · Twenty-match matrix

**21 December 2026 · Physical runs NOT RUN.** The [automated host companion](../../tests/host/TwentyMatchTests.cs) used synthetic camera and clock input, local files and loopback TCP. Hardware acceptance is separate. Retain the same guest throughout each series and run the sequence once with each [candidate](../DEVICES.md) as the phone under test.

| Reference phone | Initial settings | Solo M01–10 | LAN M11–20 | Performance and thermal | Manifest and traffic |
| --- | --- | --- | --- | --- | --- |
| Motorola moto g54 5G | Low graphics, reduced motion | NOT RUN | NOT RUN | NOT RUN | NOT RUN |
| Samsung Galaxy A54 5G | Standard, 30 FPS reference | NOT RUN | NOT RUN | NOT RUN | NOT RUN |
| Google Pixel 8 Pro | High contrast, muted audio | NOT RUN | NOT RUN | NOT RUN | NOT RUN |

For each run record the exact hardware, OS, AR service, build ID, source commit, light and surface category in a [run record](RECORD.md). Use a clear private space and stay stationary. Reserve a fourth certified handset for M17–18. Mark those rows blocked if unavailable. Use an isolated router and repeat the LAN sequence on a hotspot without internet. Rotate host and peer roles. Include manual IP entry as well as discovery.

Before M11 verify the secure setup in [AR-P10B](evidence/AR-P10B.md). Compare keys, try an incorrect key, change the host between sessions and check both TLS connections on rejoin. Record only redacted results. Capture latency under shared Wi-Fi loss, traffic volume and battery cost. Add a three-player Reactor run alongside M15–16 for the affected retry case.

Before the sequence, run the [25 December virtual-input and tabletop tracking follow-up](evidence/AR-AIM-2026-12-25.md) on the actual candidate. Compare Screen practice, native virtual controls, angled/overhead scans, black-margin rejection, shield/lock cues, failure diagnostics and shared arm samples. Host simulation is not a device result.

## Sequence and expected results

| ID | Scenario | Required observation |
| --- | --- | --- |
| M01 | Target Lab, airplane mode | Place and hit. A second immediate pulse is rejected. One saved round. |
| M02 | Repeat course | Same seed, new result ID and reset energy. |
| M03 | Tracking interruption | Pause, stop scoring, recalibrate, resume and save once. |
| M04 | Reopen and play | Retain guest and prior results across restart. |
| M05 | Drone Defense, let reactor fall | Record one loss and release camera. |
| M06 | Repeat formation and clear | Five waves, same seed and full starting health. |
| M07 | Defense, interrupt and lose | No input during interruption. One result after resuming. |
| M08 | Core Guardian, lose | Normal phase and health reset. No prior Defense score. |
| M09 | Repeat Guardian and win | Complete all phases with fresh health. |
| M10 | Guardian, interrupt and lose | Resume only after recalibration. Verify ten solo receipts. |
| M11 | Sprint, two players | Independent placements, agreed scores and no solo rewards. |
| M12 | Sprint rematch | Rejoin, replace, confirm Ready, finish and close the room. |
| M13 | Duel, two players | Shared marker and consistent objective. |
| M14 | Duel rematch | Reset alignment and scores. Rejoin, finish and end room. |
| M15 | Circuit, three players | Check calibration and validated score convergence. |
| M16 | Circuit rematch | Rejoin and realign. Record delayed or missing echoes. |
| M17 | Reactor, four players | Let the reactor fall and compare results on all screens. |
| M18 | Reactor rematch | Rejoin, realign and finish with 20 accepted hits. |
| M19 | Reactor, two players | New room, fresh squads, no previous score. Let reactor fall. |
| M20 | Reactor rematch | Rejoin, clear, close, restart and compare progress with M10. |

For each LAN pair, check rejection of an already scored target. Disconnect one peer during the second round and confirm it cannot shoot until replacement and fresh readiness. Host exit must close the session for all. Check that LAN play does not change solo totals. Match points on a real phone depend on player actions. The [host record](evidence/AR-P09.md) gives the deterministic fixture totals.

## Failure and retest record

Use a fresh copy of this row for each observation and preserve failed runs alongside retests. Do not substitute the host result for any phone result.

| Run and match | Phone and build | Status | Observed behavior and reproduction | Severity | Evidence | Fix and retest |
| --- | --- | --- | --- | --- | --- | --- |
| Pending | Pending | NOT RUN | — | — | — | — |

Stop the affected run for a safety failure, unexpected camera use, crash, data loss or unauthorized disclosure. Record the last safe state, redact identifying data and repeat the affected scenario plus the full sequence after remediation. Attach [profiling](PERFORMANCE.md), [privacy](PRIVACY_REVIEW.md), [accessibility](ACCESSIBILITY.md) and [network](LAN_REGRESSION.md) records before G5 review.

## Startup calibration

26 December 2026 · The host reproduced seven failures on dbcaaf6 using synthetic poses and timestamps. A startup correction from a default transform to a valid tracked pose could incorrectly end setup. After the fix, 363 managed tests passed, including a return from practice to a new AR attempt. A phone trace is needed to establish which condition triggered a particular device warning.

On an ARCore handset, stay seated in one spot with a clear, well-lit textured table. Cold-start Target Lab, Guided defense, Drone Defense and Core Guardian. Hold steady until the table is found. Verify the camera has settled before Place enables, then play, pause, recalibrate and finish. Check LAN marker sampling too. Timing requires at least four fresh samples over 0.30 s within 4 cm during startup, plus normal table validation. Tracking interruptions never move the 45 cm reference automatically. Before placement, solo and Sprint can explicitly restart calibration as described below.

If tracking fails, note the message and mode. Retry should acquire a fresh sample. Screen practice should release the camera, let the guest tag a target, then return home and start AR again. Verify on hardware before sign-off.

## Scan and rematch recovery

26 December 2026 · Device runs pending. Host tests use simulated AR, UI and clocks with loopback network tests.

1. In Target Lab, Guided defense, Drone Defense and Core Guardian, keep tracking active without a usable table for 30 seconds. Check that the camera stops. Retry with a suitable table and place. A stable Place prompt should remain available beyond 30 seconds.
2. Earn points, pause and select Clear to recalibrate. Cancel should return to the paused round. After a failed scan use Back to pause. Recalibrate and verify the same score and remaining time. End round still abandons the match.
3. In Sprint, Duel, Circuit and Reactor, let a scan time out. Check that the lobby stays connected and the seat is unready. Scan again, confirm placement and tap Ready. Shared modes require a clear radius of at least 28 cm at O including the placement inset. F and R remain samples only.
4. Check anchor creation taking over five seconds. A late result must never place an arena. Retry after the prompt. For delayed private host setup, verify a timeout after 20 seconds and no listener from the old attempt.
5. On two phones, interrupt a running match, reconnect during the grace period, place again and confirm Ready. Finish, rematch, return home and start a solo game. Compare readiness, scores and camera release on both phones.

## Guns and damage

- On a small landscape screen open Home → Guns. Preview all five profiles, fire Nova at the 10 HP dummy and expect 7, 4, 1, 0, then reset. Check muted sound and reduced motion.
- Set Nova primary and Echo backup. Restart and check both choices. Finish or skip Guided, then start Drone Defense. Swap after firing and verify cooldown remains. Hold Echo, release, and verify recovery. Check HP loss and KO against the remaining HP.
- Cycle **Gun ›** to Prism then Arc for a Sentinel. Check that wrong shots leave shields intact. Try Halo on a group and Nova against Core Guardian during shielded and open phases.
- In practice, Lab and a two-phone LAN game, swap while aligned. Verify no shot or miss from the button and equal scoring across guns. Rejoin and compare results with the host.

## First-person animation

[Host frames](../Guns.jpg) use the game model and perspective renderer. Android acceptance is pending.

- Compare the range and match views for every gun. Check the flash, slide travel, recoil, cell lift and return. Hold Echo, release, and check the final one-second recovery. Fire during a swap and verify the selected model responds.
- In Defense, Lab, practice and LAN check landscape edges, reticle visibility, unchanged aim and touch controls. Pause, resume and restart. Verify the view disappears on menus and during scanning.
- Check reduced flash, reduced motion and low effects. Profile frame time on a low-end phone while holding Echo and cycling all five guns. Verify no growing texture count after repeated matches.

## Live scan recovery

On an ARCore phone test each solo mode and LAN Sprint before placement. Remain seated. When a pose shift exceeds 45 cm the camera should stay open, the candidate should disappear and **Recalibrate** should replace **Place**. Return the phone to its original position and confirm a fresh stable sample is required. Alternatively check the space is clear, tap **Recalibrate**, hold steady, then use **Place**. Confirm ongoing movement never enables placement. Let the scan time out and verify Retry and practice remain available in solo.

Check that a late anchor from an interrupted attempt cannot start play. In Sprint verify the lobby survives and Ready requires placement. Shared marker modes still restart on movement. Once placed, excess movement must still pause gameplay. Android acceptance pending.

## Aim and hit feedback

- In Target Lab and LAN Sprint, aim near the outer prism orbit. Press Pulse while locked and release within 200 ms with a small phone tilt. Expect one hit on the same target. Check that a longer hold uses release aim and an interrupted press cannot score. Reacquire after a miss and check the old message disappears.
- With each gun in Drone Defense, tap the visible rim and shoot using Fire. A centre trigger can retain the last displayed lock for 100 ms within 1 cm beyond the same rim. Direct taps and sustained Echo ticks use the actual ray. Check that a clear miss, a dead drone and a tap outside the camera view cannot award damage.
- Check the Guardian shield and then shoot during OPEN. Confirm Prism, Arc, Echo, Halo and Nova remove 1, 2, 1 per tick, 1 and 3 HP respectively, capped at remaining HP. Core damage belongs on the Core chip. Check Sentinel prompts, chain damage and group damage separately.

Host simulations cover synthetic rays, controller input and local LAN sessions. Device camera alignment and touch timing remain unverified.
