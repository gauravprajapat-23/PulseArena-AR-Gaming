# Verification gates

AR-P00-05 · Copy [the test record](RECORD.md) per run to docs/qa/evidence. Give each record the date, gate and run number. Preserve failed runs alongside the retest. A verified task links to a commit plus evidence. Simulated inputs can verify game rules but never physical tracking.

| Gate | Entry and test | Evidence needed to pass |
| --- | --- | --- |
| G0 · planning | Inspect scope, compare device catalogue, pin dependencies, test local tools, inspect repository and evidence template | All five AR-P00 rows link to a decision, inventory, version source, repository contents and test procedure. Source hashes match GitHub. |
| G1 · physical prototype | Build ARM64 Unity player on one certified Android device. Check camera denial and recovery, calibration, real placement, scoring, loss of tracking, pause, quit and three consecutive 60 s rounds | Record build ID, phone and OS, tracking and frame-time log, interruptions, drift observations and failure cases. No duplicate scoring, background input or lost tracking treated as valid. |
| G2 · solo | Enable airplane mode after setup. Run Target Lab, all five waves, boss, interruption and resume, replay, force-close and restart | Offline round results, save integrity and unique rewards. Report 10-minute performance on the mid-range reference phone. |
| G3 · LAN | Run pairs, trios and four handsets on an isolated router and a hotspot. Place one common reference. Disconnect a peer and then the host. Replay duplicate events | Capture calibration distribution, error, drift, p95 LAN update, state convergence and rejection of invalid events. Document host exit and rejoin. |
| G4 · content | Walk all 30 screens, settings, low effects, high contrast, tutorial, inventory, duplicate reward and interrupted-save cases | Device layout log, accessibility results and deterministic before/after save comparisons. Include negative cases. |
| G5 · release candidate | Repeat scripted 20-match regression on the three-model matrix, 15-minute thermal test, 10-minute solo and LAN tests, permission and traffic checks, sandbox purchases when enabled | Zero critical defects or data loss. Record measured PRD performance results, beta sample size and crash-free rate, privacy and license review, release sign-off and open risks. No automatic publication. |

## Measurement protocol

- In each controlled room record surface, lighting category and distance without identifying the location. Time from scan start to accepted placement. Count timeouts and failures in the denominator. Use at least 20 independent attempts per test configuration. Target 19 of 20 within 30 seconds.
- Use a physical calibration reference with known spacing. All peers observe the same reference within 2 m. Record the largest difference in reconstructed target positions at placement and again at round end. Target at most 20 cm after alignment. A shifted reference requires recalibration.
- Record frame count, elapsed seconds, frame intervals, thermal warnings and interruptions. Mid-tier target at least 30 FPS sustained over ten minutes. Report each minute and p95 frame time. For p95, sort samples and use nearest rank, rounding 0.95 × count up.
- Measure local input to local response on the same monotonic clock. Measure LAN input to validated host echo on the originating client. Use at least 100 per scenario. Target p95 below 100 ms local and 200 ms LAN. Never subtract unrelated phone clocks.
- For any skipped prerequisite, mark the affected test BLOCKED or NOT RUN. Separate the host tests, mock sessions, physical WebXR trial and native Android build records.
