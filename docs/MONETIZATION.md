# AR-P08 · India test policy

Approved by the project owner on 20 December 2026 **for testing only**. No live payments, live ads, online accounts, publishing or deployment. The default game has no store connection or ad provider. Offline solo, private LAN, starter gear, earned items and progress remain available without purchases or ads.

| One-time item | India test price | Effect |
| --- | ---: | --- |
| Aurora · `pulsearena.aurora` | ₹99 | Optional two-tone sight fins with a crystal accent. Equip or remove from the test shop. |
| Ad-free · `pulsearena.adfree` | ₹149 | Suppress both ad placements, including the opt-in reward. |

No subscriptions, paid currency, random rewards or competitive benefits. The shop requires the verified India test market and current eligibility. It only offers the exact approved INR prices from the platform. Review item details and confirm before launching a checkout. The browser walkthrough has an in-memory India demo only.

The approved [ad formats](AD_POLICY.md) are opt-in rewarded and capped between-match placements. The test defaults allow three shop previews and two optional breaks per app session with 120 seconds between requests and three distinct completed solo matches per break. An attempt counts even on failure. The reward previews Aurora on the current shop visit only.

## Integration boundary

[SandboxShop](../unity/Assets/PulseArena/Runtime/SandboxShop.cs) exposes `ConfigureSandbox` only to development players and the host suite. At Home, supply the [billing provider](BILLING_SANDBOX.md), independent receipt verifier, its public key, optional test ad provider, verified market code, eligibility and current ad consent. Reject unverified identities. Call `UpdateAdPermission` on changes. Never initialize ads before consent. A failed restore, missing ad-free metadata, unresolved payment for ad-free or corrupt grant blocks ads. Focus loss or leaving a placement cancels the request. Retest native overlay lifecycle before using the adapter on hardware.

1. Opening the test shop connects and fetches orders. **Restore** repeats the query. **Reconnect** abandons a stalled request and invalidates its callbacks. Leaving the shop remains possible during store outages.
2. A deferred payment is pending. It grants nothing. A successful new snapshot replaces the pending list, including a slow decline that disappeared. A purchased order enters independent verification. A failed check or write leaves the order unconfirmed so restore can retry.
3. [The host authority](TEST_AUTHORITY.md) takes an injected synthetic Play lookup. The client verifies the signed response against a public key and checks application scope, guest, product, transaction digest, revision and ownership. Only after durable publication does the client request acknowledgement. Duplicate deliveries in a snapshot have one effect.
4. [GrantCache](../unity/Assets/PulseArena/Runtime/Rules/GrantCache.cs) stores a signed record for each product. The raw Play receipt, token and order ID stay out of the files, guest profile, progress export and LAN protocol. A flushed same-directory stage replaces the current record. An unpublished stage confers no access. Restore can redeliver after interruption.
5. On restart the sandbox reads verified grants before any connection. Offline or empty responses preserve ownership. A newer signed revocation replaces the grant, and stale revisions are rejected while the newer record remains. The local cache cannot detect rollback of the entire filesystem. Confirmed local reset removes grants and stages, ends the session and invalidates late callbacks. It cannot cancel a store purchase.

**Remaining boundaries.** No Play verification service, account migration or revocation feed is deployed. Reinstall and new-guest restore require a trusted ownership check and reissue. Never copy a previous guest’s grant or put a signing key in Unity. Verify plugin import, license-test identity, Android storage, native callbacks, privacy disclosures, refunds, consent withdrawal and device recovery before any release decision. See [host evidence](qa/evidence/AR-P08.md).
