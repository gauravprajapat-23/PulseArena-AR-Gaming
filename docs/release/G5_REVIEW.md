# G5 decision · Hold release

**26 December 2026 · AR-P10-04 and AR-P10-05 · 0.1.0-rc.10**

The [source snapshot](candidate.json) is available for private review. G5 acceptance is blocked. There is no signed candidate, release sign-off or permission to distribute. The [initial review](../qa/evidence/AR-P10.md), [LAN retest](../qa/evidence/AR-P10B.md) and [tracker](../../DEVELOPMENT_TRACKER.md) document the work that can be evaluated today.

## Open risks and required evidence

| Priority and owner | Finding | Evidence to close |
| --- | --- | --- |
| Release blocker · Networking | [AR-P10B](../qa/evidence/AR-P10B.md) replaced plaintext game transport with pinned TLS. Native provider compatibility and traffic remain unverified. | Verify both connections on devices, including wrong keys, interrupted setup, dual-link reconnect and disclosure of discovery metadata. Repeat the [traffic audit](../qa/PRIVACY_REVIEW.md), update the listing and [Data safety worksheet](DATA_SAFETY.md). |
| High · Multiplayer QA | In the [retry simulation](../qa/LAN_REGRESSION.md), three-player Circuit and Reactor improved from 220 ms to 120 ms p95. Two connections increase traffic and can stall together. | Measure latency, traffic and thermal cost under shared loss. Record at least 100 validated echoes per scenario, including retries, on a private router and hotspot. Require p95 below 200 ms and evidence of correct convergence. |
| Release blocker · QA | [G1–G4](../qa/GATES.md) lack physical acceptance. Critical defects and data loss remain unassessed on phones. | Complete tracking, interruption, safety, airplane-mode solo, shared calibration, native accessibility and recovery checks. Run the [20-match matrix](../qa/DEVICE_REGRESSION.md) on the [three models](../DEVICES.md). Preserve failures and reruns. Verify zero critical defects and zero data loss. |
| High · Performance QA | No measured sustained frame rate, local input latency, memory, heat or crash-free rate. | Attach [10-minute solo and LAN measurements and 15-minute thermal run](../qa/PERFORMANCE.md). Report beta population, sessions, crashes and observation period. Compare each result with the [PRD](../../PULSE_ARENA_AR_PRD.md). |
| Release blocker · Build owner | No signed AAB or verified identity. The source digest cannot identify an Android binary. | After separate authorization, confirm package and version history, use approved key custody, record the exact commit, AAB digest and certificate fingerprint. Check signing, 16 KB compatibility, merged manifest, device filtering and all resolved SDKs against the [Play review](PLAY_REVIEW.md). Never record keys or passwords. |
| Release blocker · Publisher | Privacy contact, public policy URL, identity, audience, rating, advertising declarations, territories, licensing and account requirements remain open. | Reconcile [privacy text](PRIVACY_NOTICE.md), SDK observations, reset and backup behavior. Confirm legal review, rights, tester requirements and Console answers. Retest sandbox commerce if enabled. India testing prices grant no commercial activation. |
| Release blocker · Creative review | The prototype sheet cannot substantiate phone gameplay. | Capture and approve the [six planned screenshots](STORE_LISTING.md) from the exact candidate, verify all claims, review alt text and clear rights to all assets. |

## Sign-off record

QA, security, build, privacy, creative and publisher sign-offs are **pending**. Each reviewer should record the candidate commit and binary digest, their name and role, review date, evidence references, outstanding risks and decision. Reopen affected checks if source, SDKs, signing, territory or assets change. Keep G5 on hold until the evidence is complete and the owner accepts the candidate.

## Approval request draft · Unsent

AR-P10-05 depends on acceptance. No approval is requested while the hold and the owner's instruction against publication and deployment remain in place. When eligible, identify the reviewed commit, artifact digest, evidence links and approver. Ask for a separate decision for each action below. A missing decision means no authorization.

| Action | Scope the request must identify | Current decision |
| --- | --- | --- |
| Run CI | Workflow, revision, runner, permissions and outputs | Off |
| Upload to Play | Signed artifact, account, app and destination track | Off |
| Distribute a test build | Track, tester group, dates and withdrawal procedure | Off |
| Deploy a service or policy page | Environment, endpoint, data flows, cost limit and rollback owner | Off |
| Publish publicly | Countries, pricing, rollout fraction, monitoring and stop criteria | Off |

Source commits grant none of these permissions. No live purchase, ad serving or online service activation is included.
