# AR-P09-02 · Performance and thermal profiling

**Device measurements pending.** The [host tests](../../tests/host/PerformanceTrialTests.cs) exercise the recorder with synthetic frames. The [report tests](../../tests/test_profile_report.py) check data quality. Neither provides a phone benchmark.

## What the recorder measures

[PerformanceTrial](../../unity/Assets/PulseArena/Runtime/PerformanceTrial.cs) is enabled only for the host harness or a development player compiled with `PULSE_ARENA_PROFILE`. The default player omits it. Each `PulseProfile` line contains one active minute, a random run ID and the build GUID. Changing mode or LAN seat count starts a different series. Tracking loss, recalibration, menus and background time break frame continuity. Active seconds accumulate across consecutive matches. The series ends at 15 active minutes.

| Measure | Interpretation |
| --- | --- |
| FPS | Frame intervals × 1,000 / elapsed milliseconds in that minute. The report flags any minute below 30 before rounding. Record total wall time and interruptions separately. |
| Frame p95 | Nearest rank, rounded up to milliseconds. The last bucket, 2,001, includes all intervals longer than two seconds. |
| Local response | Target Lab accepted input to the next repaint that draws its feedback. This excludes display scanout and earlier OS input delivery. |
| LAN response | A non-host player's sent hit to the first local update showing an increase in that player's host-confirmed score. Each scenario uses a single monotonic clock. Misses and predicted results cannot count as confirmations. |
| Sample quality | Response counts, lost inputs and response p95 accumulate within the series. Overlapping inputs are excluded, and unresolved inputs are flagged. Frame count, breaks and peak thermal status are per minute. |
| Memory | Android [process PSS](https://developer.android.com/reference/android/os/Debug#getPss()) sampled at each minute boundary in kB. A missing or zero reading requires review. This is a snapshot, so inspect transient peaks separately. |
| Temperature and throttling | Record the [battery temperature extra](https://developer.android.com/reference/android/os/BatteryManager#EXTRA_TEMPERATURE) in its raw units and the peak [PowerManager thermal status](https://developer.android.com/reference/android/os/PowerManager#getCurrentThermalStatus()). Confirm sensor scale on the device. Battery temperature cannot establish processor temperature. Status −1 and battery value −2147483648 mean unavailable. Severe status or higher needs investigation. |

## Later hardware run

1. Use the [three-model matrix](DEVICE_REGRESSION.md). On the Galaxy A54 reference, collect separate 10-minute Target Lab and LAN series and a 15-minute thermal series. Use one build and network condition per run. Record ambient conditions, power source, graphics settings, test duration, game interruptions and thermal warnings. End the trial on safety warnings and retain the incomplete result.
2. For a LAN series fix the mode and player count, use the measured phone as a peer, and reserve targets for its shots. Collect at least 100 distinct responses per scenario. Repeat three-player Circuit and Reactor on each network. Recheck dropped shots, backgrounding and reconnect separately. The profiler counts active play across replays, so an interrupted series cannot certify uninterrupted sustained performance.
3. Capture the app process's raw Unity log locally. Save only lines starting with `PulseProfile ` in a UTF-8 text file inside the ignored `local-evidence/` directory. Start from a fresh process for each run. Keep single-run files separate. Omit serials, private room details and raw logs from shared reports.
4. Use the [offline reader](../../tools/profile_report.py) from the repository root. Use 10 for a performance series or 15 for thermal review.

~~~sh
python tools/profile_report.py local-evidence/solo.log --minutes 10
python tools/profile_report.py local-evidence/lan.log --minutes 10
python tools/profile_report.py local-evidence/thermal.log --minutes 15
~~~

Exit code 2 means invalid or incomplete records. Code 1 identifies review findings including p95 at or above 100 ms local or 200 ms LAN. Code 0 means no automatic finding. All outcomes require manual review against the [measurement protocol](GATES.md), including raw timing, device identity, missing samples and measurement overhead. Do not combine different sessions to reach a sample threshold.
