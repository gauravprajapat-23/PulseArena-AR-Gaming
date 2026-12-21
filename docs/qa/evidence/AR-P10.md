# AR-P10 · Internal release preparation

**21 December 2026 · G5 review 01 · HOLD**

The private branch `development/ar-p10` starts at [AR-P09 on main](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/8dd1cc2489f2561842f1e417504277bf89f5b4fc). This record covers the [0.1.0-rc.1 source snapshot](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/blob/f397cba7a0eeb66ec0c15694dba8c9e0c3c9e03b/docs/release/candidate.json). No Unity import, Android build, signing, phone trial, Play submission, CI, deployment or publication took place.

| Task | Work reviewed on the host | What remains |
| --- | --- | --- |
| 01 | Created the reproducible Unity source archive, checked its SHA-256 and ZIP integrity and prepared [release notes](../../release/RELEASE_NOTES.md). | Publisher identity and version history, a signed Android candidate and binary verification. |
| 02 | Reviewed [Play requirements](../../release/PLAY_REVIEW.md). Prepared the [privacy draft](../../release/PRIVACY_NOTICE.md) and [Data safety answers](../../release/DATA_SAFETY.md). Added the ARCore notice before camera permission, provider links and a warning about unencrypted room credentials. | Resolve LAN credential exposure. Reconcile SDKs and the device trace with publisher, legal and Console decisions. |
| 03 | Prepared [English (India) copy, artwork and six shot descriptions](../../release/STORE_LISTING.md). Added a shared marker guide in the game. Captured [labeled prototype views](../../release/PREVIEWS.md). | Confirm rights and claims, then capture actual phone screenshots when testing resumes. |
| 04 | Reviewed the [open risks and evidence](../../release/G5_REVIEW.md). | G1–G4 remain open. No physical regression or release sign-off. |
| 05 | Drafted separate approval scopes in the G5 review. | Blocked by G5. Request unsent. No action authorized. |

## Host results

Linux · Roslyn 4.10 · C# 9 · .NET 8.0.11 · NUnitLite 3.14 · simulated XR · IPv4 loopback · temporary files · Chromium. Use the [host test commands](../../../README.md) and [reproduction steps](../../release/RELEASE_NOTES.md).

- **318 C# tests passed, zero skipped.** The [shell tests](../../../tests/host/ArenaShellTests.cs) cover provider links, permission timing, marker navigation and the LAN warning. The 20-match sequence completed through the Reactor rematch. Each of the two three-player retry scenarios still measured 220 ms p95 over 100 echoes. The performance target remains below 200 ms.
- **42 Python and 15 JavaScript tests passed.** Six [source review tests](../../../tests/test_release_review.py) cover reproducibility, changed files, disallowed paths, identity mismatch, release hold and invalid copy. Two local bundle runs produced the same hash for 99 Unity files. The archive passed the ZIP integrity test.
- **240 browser layout checks and interactive flows passed.** Six offline previews measured 2560 × 1440. The 512 × 512 RGBA icon was 192,172 bytes and the 1024 × 500 RGB graphic was 311,057 bytes. Browser evidence covers the prototype only. The in-game notices still need native readability checks.
- All 32 runtime files compiled against managed Unity and XR references. The separate 34-file managed compile included profiling and optional adapters against Unity IAP 5.6.2 and Google Mobile Ads 11.7.0. All 11 synthetic billing assertions passed. The default project keeps commerce disabled.
