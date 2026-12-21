# Pulse Arena AR · Internal candidate 0.1.0-rc.1

**21 December 2026 · Source review only · HOLD**
Package `com.gamingworld.pulsearena` · Existing Unity version `0.1.0` · Android version code `1` · ARM64 · Minimum API 26 · Target API 36

The source review label distinguishes this snapshot from the version shown by Android. No signed player, APK, AAB, store entry or GitHub Release was created. The package identity and unused version code still need publisher verification.

## Player-facing draft

Place a virtual arena on your table. Tag crystals in Target Lab, defend your reactor through five waves or challenge the Core Guardian. Play as a guest, earn cosmetic gear and adjust contrast, motion and sound. Screen practice works without camera access.

For local games, use two to four compatible phones on trusted Wi-Fi. LAN Sprint uses independent placements. Duel, Circuit and Reactor share a marker. Find the drawing guide in Help & privacy under Safety & setup. Local room traffic is unencrypted.

## Changes for reviewers

- Camera setup now explains Google’s AR processing before the permission request. Help & privacy includes provider details and user-initiated links.
- A ruler and A4 paper are enough to reproduce the shared reference. The room menu points players to the guide and explains the network risk.
- The [AR-P09 fixes](../qa/evidence/AR-P09.md) cover interrupted tracking, stale readiness, local history isolation, reduced effects and test-store recovery. Billing, ads and optional online services remain disabled.

## Limits and rollback

The [G5 review](G5_REVIEW.md) records the open security, performance, device, legal and distribution checks. The player-facing text is a draft for internal review only. There is no deployed version to roll back. For a source comparison use a separate clean checkout of [AR-P09](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/8dd1cc2489f2561842f1e417504277bf89f5b4fc). Preserve saves and failed evidence. Do not downgrade a populated device or replace a signed artifact under an existing version code.

## Reproduce the internal source snapshot

Use Git and Python 3.10+ in a clean checkout of the AR-P10 commit, before opening Unity.

~~~sh
python tools/release_review.py
python tools/release_review.py --bundle
~~~

The [offline checker](../../tools/release_review.py) reads tracked Unity blobs from the Git index. It rejects unstaged or untracked Unity source, checks the Android identity and version settings against the [review record](candidate.json), checks English listing fields and compares the deterministic ZIP digest. The second command also writes the verified ZIP under ignored `local-evidence/`. A different archive at the same path is preserved and the command stops.

The archive contains only the Unity project and its tracked guides. The ZIP hash detects changes relative to this record. It provides no publisher signature, resolved dependency inventory or Android verification. Keep this baseline with its commit and review any changed snapshot separately.
