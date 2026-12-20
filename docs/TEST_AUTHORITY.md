# AR-P08-04 · Offline purchase verification

[SandboxAuthority](../tests/host/SandboxAuthority.cs) is a C# host fixture outside the Unity player. Its only source of Play data is a function supplied by the [tests](../tests/host/SandboxAuthorityTests.cs). It makes no requests, stores nothing on disk and cannot authorize a Play transaction. No fixture key ships with the game.

## Test contract

1. Accept a purchased Aurora or Ad-Free item and a canonical guest ID. Unwrap the Unity IAP 5.6.2 GooglePlay receipt. Its `TransactionID` is the purchase token. Decode the string `Payload`, then its string `json`. Require a nonempty signature field as a structural check. The fixture does not authenticate this placeholder signature. Reject duplicate fields, wrong package, mismatched token, product or state, and inconsistent quantities.
2. Look up the pair `com.gamingworld.pulsearena` and token independently on every attempt. Use the [Play lookup parameters](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.productsv2/getproductpurchasev2) and a synthetic [ProductPurchaseV2](https://developers.google.com/android-publisher/api-ref/rest/v3/purchases.productsv2) response. Fail closed on missing or malformed data and timeouts.
3. Require `purchaseStateContext.purchaseState = PURCHASED`, `testPurchaseContext.fopType = TEST`, `regionCode = IN` and matching nonempty order IDs. Only the test-card scenario is modeled. Require one matching `productLineItem` with one unit, one refundable unit, unconsumed status and no rental or preorder. Orders without IDs fall outside this fixture.
4. Use the token as the unique key in memory. Rechecks for the same guest, product and order return the original grant if still eligible. Conflicting claims fail. Each new grant has an increasing revision, a token digest and an RSA/SHA-256 signature from a temporary per-test key. The signature covers the exact [GrantCache](../unity/Assets/PulseArena/Runtime/Rules/GrantCache.cs) payload. No raw token or order ID appears in it.

## Limits before any live integration

The first accepted guest claim is a test assumption. It cannot establish ownership, license-tester identity or continuity across reinstalls or process restarts. The fixture cannot issue revocations for previously cached grants. A live design would need authenticated account binding, trusted Play API access, durable atomic token claims and revisions, key management, acknowledgement, refund and revocation handling, retention controls and actual [license testing](https://developer.android.com/google/play/billing/test). Review [Google’s verification guidance](https://developer.android.com/google/play/billing/security) before any integration. Store activation, Android builds and device trials remain pending.
