# Optional online play

**AR-P08-05 to AR-P08-07 · planning only.** Keep solo and private LAN independent of accounts, connectivity, purchases and hosted services. The P2 proposal needs separate approval before a network prototype, spend or rollout. No endpoint, SDK, cloud account or deployment is included.

## AR-P08-05 · Proposed service boundaries

An adult player would explicitly choose remote play, review data use and select an available region. An identity service would issue a short-lived session for a pseudonymous account. A regional gateway would check the session, limits and room membership on each action. A single authority per match would serialize events and own time, target order and scores. If that authority fails, cancel the round without ranking it. Never promote a phone to online authority.

Only the authority could finalize a result. A private results service would deduplicate by match, rules version and participant, then project eligible entries to a separate public board. Reject client scores and all local saves, LAN receipts, purchases and offline XP. If publication fails, retain the private result within its expiry window and retry only while consent remains active.

### Cost and limits

Illustrative pilot assumptions in USD for 30 days, independent of provider pricing. No budget is approved.

| Item | Assumption | Monthly amount |
|---|---|---:|
| Room processing | 100 starts/day × 30 days × 3 minutes × $0.001/room-minute | $9.00 |
| Outbound traffic | 3,000 rooms × 4 players × 2 MB/player × $0.10/decimal GB | $2.40 |
| Identity, database, logs and backups | Fixed planning allowance | $10.00 |
| Infrastructure total | Excludes staffing, moderation, taxes and support | $21.40 |

Before any pilot, price the actual regions, idle capacity, rejected requests and staffing. Proposed ceiling $30/month. Warn at $22.50 and block new admissions when committed usage plus the next reservation would exceed the ceiling. Count cancelled rounds. Limit to 10 concurrent rooms and 100 starts/day globally, three invitations per lobby, five lobby creations per account per hour and ten input attempts per second per player. Limit message sizes and throttled traffic at ingress. Fail closed if usage accounting is unavailable. A remote-play switch should stop new rooms while existing rounds finish or expire. Keep deletion available.

### Privacy and deletion

Keep camera frames, room scans, poses, anchor IDs, contacts, exact location and speech on the phone. Avoid free text, public discovery and ad identifiers. Restrict regional access to the account key, selected region, ephemeral invites, membership, event counters and results. Redact secrets and identifiers from diagnostics. Review provider handling of connection metadata, retention and transfers before approval.

Proposed retention is one room lifetime for live state, seven days for private receipts and 30 days for rankings and reviewed abuse records. Recheck consent on every projection. Withdrawal removes the public entry immediately. Account deletion should reauthenticate the requester, including suspended users through recovery, revoke sessions and invites, cancel active membership and remove aliases, results, reports and identity links. Confirm completion across stores and caches, retry failed removals, and replay deletions before restoring any backup. Set a 30-day backup expiry. Local profile reset stays independent.

## AR-P08-06 · Private room feasibility

The [offline model](../tools/online_simulation.py) represents one regional room with opaque session handles. The host harness stands in for authentication, the authority clock and staff decisions. Region names are fixtures. A production invite would need a private, unguessable token bound to the recipient, region and room. No room listing or automatic cross-region fallback.

- The owner opens a 60-second lobby. Each invite expires after 30 seconds and works once. Only the owner can start with two to four ready members. Starting locks the roster.
- A disconnect freezes scoring for everyone. The round clock continues. The same account has ten seconds to obtain a fresh session, resume from a snapshot and confirm local safety again. Old sessions cannot submit events. Expired grace, session or round cancels scoring.
- Room state is small and bounded. Feasibility still depends on measuring regional latency, loss, concurrent joins, authority failure and replay handling under real transport conditions. Review the impact of disruptive disconnects before a pilot.

## AR-P08-07 · Remote Defense and rankings

Each phone places its own virtual reactor in a safe private space. Only a readiness flag crosses the model boundary. Tracking loss, backgrounding or an unsafe state must inhibit input locally and clear readiness. A returning client receives wave, objective ID, next personal sequence and remaining time. It can rebuild the scene anywhere safe without sharing a coordinate system.

The test round uses five waves of four ordered targets, 90 seconds and a 400 ms personal cooldown. Each accepted hit adds 100 contribution points exactly once. Racing participants cannot both claim a target. A clear qualifies only if every member participated. The model checks logical consistency only. A scripted client could still simulate legal hits. Keep public rankings disabled until independent abuse review, anomaly detection and adjudication have been validated.

Publication defaults off. A participant can opt in before start under a generated alias. Equal scores share rank. A report flags an alias for review and cannot directly change a score. A confirmed violation removes the entry and blocks access. A live service would need report quotas, staff-only evidence access, a review and appeal channel, and explicit deletion handling for suspended accounts.

### Host evidence

Run `python -m unittest discover -s tests -p 'test_online_simulation.py' -v` from the repository root. The [tests](../tests/test_online_simulation.py) exercise membership, timing, replay rejection, reconnect, scoring, consent, reports and in-memory deletion. Real authentication, storage, budget enforcement, multi-room isolation, network behavior and physical AR safety remain unverified. Android builds and physical tests are pending.
