# Data safety worksheet · AR-P10-02

**21 December 2026 · Draft only.** Scope is the default Android guest game, 0.1.0 (1). No Console declaration has been filed. The [Play form guide](https://support.google.com/googleplay/android-developer/answer/10787469) treats data sent off the device, including by SDKs, as collection. Local processing alone is excluded. Include ephemeral transfers in the questionnaire. Check all distributed variants before filing. Exclusively internal testing has a form exemption.

## Top-level questions

| Question | Draft answer |
| --- | --- |
| Collect or share any listed data? | **Yes.** ARCore collects identifiers, diagnostics and app activity. LAN play adds optional transfers. |
| Encrypt all collected data in transit? | **Unresolved.** Room messages now use pinned TLS. UDP discovery still exposes addresses and query metadata. Verify both links on Android and review all SDKs and discovery before claiming encryption for all collected data. |
| Account creation methods? | None identified. A local guest has no login, external registration or hosted account. Signing into Google on a phone does not create a game account. |
| Data deletion request? | Local guest reset exists. Do not claim an external request service or automatic deletion period. Confirm the publisher's process and URL before selecting any such option. |
| Independent security review? | No evidence of an eligible external assessment. The host suite is internal QA. |
| Privacy policy and contact? | [Draft notice](PRIVACY_NOTICE.md) only. Owner details, working contact, approved public URL and territory review remain open. |

## Per-type handling

Use the [Google ARCore disclosure](https://developers.google.com/ar/develop/play-safety-label) for the resolved Android SDK. Its description covers the latest SDK. The [Unity package version](../../unity/Packages/manifest.json) alone does not identify the packaged native library. Confirm the versions and observed traffic before final answers.

| Play field | Collection, choice and retention | Purpose and sharing review |
| --- | --- | --- |
| Personal info → User IDs | Yes. Required by ARCore when the player is signed in to Google. Stored by Google. | Analytics, including AR engagement. Review the Google transfer below. |
| Device or other IDs | Yes. Required by ARCore when signed out. Stored by Google. | Analytics. Check any additional Unity or device identifiers separately. |
| App info and performance → Diagnostics | Yes. Required and retained by ARCore, including frame, battery, latency and loading metrics. | Analytics and service quality. Reconcile actual SDK fields with other performance data. |
| App activity → App interactions | Yes. Required ARCore API usage and app activity are retained. | Analytics and AR functionality. |
| App activity → Other actions | Treat gameplay sent to LAN peers as collected. Players can opt out by playing solo. The room keeps state in memory for the match and reconnection. | App functionality. Check peer sharing, retention and ephemeral eligibility before filing. |
| LAN addressing and session identifiers | Discovery exposes local IP and query metadata. Seat, temporary session and reconnect details are carried inside encrypted room connections. Classify identifiers by actual use. No location inference found in game code. | App functionality and room access. Review Device or other IDs and User IDs where linkable. A temporary identifier is not automatically anonymous. |
| Crash logs and other app performance | No separate reporting path found in game logic. Pending verification of Unity Diagnostics and resolved SDKs. | If enabled, map traces, identifiers, diagnostics, retention, recipients, controls and purposes to the applicable fields. |
| Photos, videos and precise or approximate location | No game upload path found for frames, poses or room maps. ARCore documents conditional video and precise-location collection for specific APIs. No Cloud Anchor or Geospatial use found. | Camera permission still requires disclosure. Verify camera traffic and that SDKs do not derive location or upload images before omitting these fields. |
| Names, guest data and local files | Alias, guest ID, settings, daily claims, equipment and solo history stay in local files or preferences in the reviewed game. Explicit copy actions put a summary or room invite on the system clipboard. | Verify backup, transfer, logging and paste behavior. Local reset does not erase clipboard copies or other devices. |
| Financial info, purchase history and ad data | No live billing or ad SDK in the default project. Local credits have no cash value. | Reassess if either [test integration](../MONETIZATION.md) is packaged, even if offers remain hidden. |
| Remaining personal details, health, messages, audio, contacts, calendar, browsing and installed apps | No corresponding off-device collection identified in the default game source. Game sounds are synthesized. | Confirm against the merged manifest, final dependencies and device trace. |

## Unresolved sharing and retention decisions

- **Google.** ARCore reports no onward third-party sharing for the four mandatory categories. Separately determine whether the app-to-Google transfer qualifies for a Play exception. Document the applicable provider role and purpose for every category before answering the sharing field. Do not infer an exemption solely from the absence of a game backend.
- **Other phones.** Check whether each transfer is reasonably expected from a specific player action. Review discovery broadcasts separately from room joins. Treat peer transfers as shared until an exception can be supported. Room data surviving a request or reconnect grace period needs specific review before claiming ephemeral processing.
- **Unity.** Verify [Unity 6.3 Diagnostics](https://docs.unity.com/en-us/engine/6000.3/manual/unity-editor/editor-settings-reference/comp-manager-group/diagnostics-settings), cloud linkage, dashboard settings and build-profile overrides. A missing Analytics package cannot establish that engine diagnostics are disabled. Exclude development logs and profiling symbols from distribution.
- **Deletion.** Local reset clears the owned guest records. Confirm actual backup behavior, app removal, peer retention and provider retention separately. A game reset cannot delete information held by Google.

## Evidence still required

Follow the [device privacy protocol](../qa/PRIVACY_REVIEW.md) on the exact candidate. Compare fresh install, denial, practice, active AR, background, reset and LAN discovery, join and reconnect. Compare Google sign-in states using controlled testers. Record only redacted observations of destinations, purpose, transport and retention. Investigate unknown traffic. Reconcile this worksheet with the [privacy policy](https://support.google.com/googleplay/android-developer/answer/10144311), in-game notice and Console answers. Keep submission on hold until all unresolved items are reviewed.
