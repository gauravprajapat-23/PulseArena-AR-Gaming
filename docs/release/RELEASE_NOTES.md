# Pulse Arena AR · Internal candidate 0.1.0-rc.10

**26 December 2026 · Source review only · HOLD**
Package `com.gamingworld.pulsearena` · Existing Unity version `0.1.0` · Android version code `1` · ARM64 · Minimum API 26 · Target API 36

The source review label distinguishes this snapshot from the version shown by Android. No signed player, APK, AAB, store entry or GitHub Release was created. The package identity and unused version code still need publisher verification.

## Player-facing draft

Place a virtual arena on your table. Tag crystals in Target Lab, defend your reactor through five waves or challenge the Core Guardian. Play as a guest, earn cosmetic gear and adjust contrast, motion and sound. Screen practice works without camera access.

For local games, use two to four compatible phones on trusted Wi-Fi. LAN Sprint uses independent placements. Duel, Circuit and Reactor share a marker. Find the drawing guide in Help & privacy under Safety & setup. Check the host key on both phones before connecting. Discovery is visible to the local network.

## Changes for reviewers

- The [rc.9 record](candidate-rc9.json) is preserved. Verify [aim, shields and damage](../qa/DEVICE_REGRESSION.md#aim-and-hit-feedback) with all five guns.

- The [rc.8 record](candidate-rc8.json) is preserved. Check [live scan recovery](../qa/DEVICE_REGRESSION.md#live-scan-recovery) in solo modes and LAN Sprint.

- The [rc.7 record](candidate-rc7.json) is preserved. Check the [five 3D gun models](../Guns.jpg) and their [device tests](../qa/DEVICE_REGRESSION.md#first-person-animation).

- The [rc.6 record](candidate-rc6.json) is preserved. This update adds [gun selection and target damage feedback](../qa/DEVICE_REGRESSION.md#guns-and-damage).

- The [rc.5 record](candidate-rc5.json) is preserved. This update handles [stalled scans and interrupted rounds](../qa/DEVICE_REGRESSION.md#scan-and-rematch-recovery), checks marker clearance earlier and times out pending room creation.

- The [rc.4 record](candidate-rc4.json) is preserved. This snapshot includes the December 25 input fixes, stable AR startup sampling and a camera-free practice shortcut after failed setup. See [device checks](../qa/DEVICE_REGRESSION.md#startup-calibration).

- The [rc.3 record](candidate-rc3.json) is preserved. This update integrates [Alloy artwork](../../unity/SETUP.md#alloy-artwork) and match-clock animation. Verify imported materials, reduced motion and performance in the Android player.

- The [previous rc.2 record](candidate-rc2.json) is preserved. This source-only update includes Prism recovery, permission rechecks, LAN suspension fixes and [cloud setup instructions](../../unity/SETUP.md). It removes the obsolete package backup, matches the resolved Test Framework and includes Unity’s exact package policy file. No Android or distribution approval is implied.

- [AR-P10B](../qa/evidence/AR-P10B.md) adds a fresh host key, pinned TLS and simultaneous delivery over two connections. All phones need this version. Review the new **Verify host** step and retest LAN traffic and battery use on hardware.

- Camera setup now explains Google’s AR processing before the permission request. Help & privacy includes provider details and user-initiated links.
- A ruler and A4 paper are enough to reproduce the shared reference. The room menu points players to the guide and explains the network risk.
- The [AR-P09 fixes](../qa/evidence/AR-P09.md) cover interrupted tracking, stale readiness, local history isolation, reduced effects and test-store recovery. Billing, ads and optional online services remain disabled.

## Limits and rollback

The [G5 review](G5_REVIEW.md) records the open security, performance, device, legal and distribution checks. The player-facing text is a draft for internal review only. There is no deployed version to roll back. The previous [AR-P10 snapshot](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/f397cba7a0eeb66ec0c15694dba8c9e0c3c9e03b) retains the rc.1 record for comparison. Keep its unencrypted transport out of distribution. Preserve saves and failed evidence. Do not downgrade a populated device or replace a signed artifact under an existing version code.

## Reproduce the internal source snapshot

Use Git and Python 3.10+ in a clean checkout of the rc.10 source review commit, before opening Unity.

~~~sh
python tools/release_review.py
python tools/release_review.py --bundle
~~~

The [offline checker](../../tools/release_review.py) reads tracked Unity blobs from the Git index. It rejects unstaged or untracked Unity source, checks the Android identity and version settings against the [review record](candidate.json), checks English listing fields and compares the deterministic ZIP digest. The second command also writes the verified ZIP under ignored `local-evidence/`. A different archive at the same path is preserved and the command stops.

The archive contains only the Unity project and its tracked guides. The ZIP hash detects changes relative to this record. It provides no publisher signature, resolved dependency inventory or Android verification. Keep this baseline with its commit and review any changed snapshot separately.
