# AR-P08-03 · Optional ads

Testing approval covers India only, the ₹99 Aurora cosmetic pack, the ₹149 ad-free upgrade, opt-in rewarded ads and capped between-match ads. Both placements remain off in the default project. No ads package, live ad units, automatic initialization or network requests are added to that build.

## Test rules

[AdPolicy](../unity/Assets/PulseArena/Runtime/Rules/AdPolicy.cs) accepts a request only with explicit current consent, confirmed eligibility, the exact test market code `IN`, a provider, an enabled placement and a confirmed absence of ad-free access. A positive or unresolved ad-free entitlement suppresses **both** formats. Keep eligibility false while the audience, consent or privacy review is unresolved. Never infer market or age from the camera, location or device language.

| Placement | When a request is allowed | Proposed cap per app session |
| --- | --- | --- |
| Rewarded | Choose “Watch ad · Shop preview only” in the shop to preview Aurora until leaving the shop | Three requests |
| Interstitial | Choose “Optional ad” on the first Home visit after solo results, once at least three distinct solo matches have completed since the last attempt | Two requests |

The numbers are conservative test defaults. Both formats share a 120-second cooldown from completion, failure or cancellation. A declined request counts toward the limit and never retries automatically. The results screen stays ad-free. Leaving that first Home visit expires the opportunity. Reopening old results cannot create another one. Guest reset clears match IDs and cancels outstanding work while retaining caps and cooldown. Reuse one policy instance for the app session.

Only a completed rewarded request with an earned callback grants one preview. Closing early, failure, cancellation, interstitial completion and duplicate events confer nothing. The shop-only preview cannot be equipped and never changes ownership, currency, scores or progression. Declining or skipping an ad leaves replay and exit available.

## Host contract

1. Call `Update` on the main thread using monotonic seconds every frame, before requests and immediately on relevant state changes. Default to `Blocked`. Block onboarding, transitions, active AR or camera work, any room, gameplay, pause, background and teardown. Enter `Shop` or `BetweenMatches` only when all blockers are clear.
2. Record a stable local match ID once on solo completion. Do not count abandonment, LAN rounds or reopening results. IDs stay in memory and never reach the provider.
3. Use `CanShow` to offer a placement and `TryShow` to request it. Asynchronous loaders stage the ad until `PresentIfLoaded` runs under a fresh eligibility check. Keep gameplay suspended while native fullscreen content is open.
4. Each callback belongs to one request. The next valid update drains its first terminal result. A change of context, guest reset, invalid clock or 120-second timeout discards outstanding work before calling provider cleanup. Late events cannot affect another request.

The [host tests](../tests/host/AdPolicyTests.cs) use a fake provider. They cover both eligibility gates, placement rules, caps, cooldown, duplicate matches, queued and late callbacks, failures, clock anomalies and cancellation before presentation.

## Optional Android test adapter

[GoogleTestAdProvider](../integrations/ads/GoogleTestAdProvider.cs) stays outside Unity Assets. Its two fixed Android demo unit IDs come from Google's [rewarded](https://developers.google.com/admob/unity/rewarded) and [interstitial](https://developers.google.com/admob/unity/interstitial) guides.

For a separately prepared test build, follow Google's [Unity setup](https://developers.google.com/admob/unity/quick-start) and [test ads guide](https://developers.google.com/admob/unity/test-ads). Include the sample in the PulseArena runtime assembly with references to the plugin. It compiles only with `PULSE_ARENA_TEST_ADS`, `UNITY_ANDROID` and `DEVELOPMENT_BUILD`. Review native startup behavior and any provider data collection before adding the package. The test harness must resolve eligibility and consent before initializing the SDK, wait for initialization and explicitly inject the provider. It must also refresh eligibility on withdrawal. The sample dispatches SDK events to the [Unity main thread](https://developers.google.com/admob/unity/global-settings) and releases each ad after use.

**Host verification** — The policy and adapter compiled together under C# 9 with Unity managed references and the real `GoogleMobileAds`, `GoogleMobileAds.Common` and `GoogleMobileAds.Core` DLLs from OpenUPM `com.google.ads.mobile` 11.7.0. This isolated check used the three test build symbols and left the Unity project dependencies unchanged.

**Pending** — Unity plugin import, Android builds and physical-device checks. Verify test labels, offline and no-fill behavior, pause and focus events around native fullscreen presentation, reward and close ordering, cancellation during loading and suppression after ad-free restore. Cancellation discards local work and releases ad objects. Verify native dismissal separately and prevent gameplay from resuming underneath an open native ad. Production activation remains outside this test approval.
