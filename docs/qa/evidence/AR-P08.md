# AR-P08 · Host run on 20 December 2026

Base [AR-P07 on main](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/26795323900009a78854761dff411d438ef6bfda). Branch `development/ar-p08`. All seven tasks have host or planning evidence. Android and service acceptance remain open.

| Task | Evidence | Observed result |
| --- | --- | --- |
| 01 | [Owner-approved test policy](../../MONETIZATION.md) | India only. ₹99 Aurora and ₹149 ad-free. Other prices, currencies, unapproved contexts and duplicate offers rejected. |
| 02 | [Billing integration](../../BILLING_SANDBOX.md) and [shop flow](../../../tests/host/SandboxShopTests.cs) | Test confirmation, cancellation, deferred approval, slow decline, duplicate delivery and failed restore exercised. No actual Play session. |
| 03 | [Ad gates](../../../tests/host/AdPolicyTests.cs) and [policy](../../AD_POLICY.md) | Consent withdrawal, unresolved ownership, ad-free, blocked play, lost focus, stale callbacks and request caps tested. After three simulated rounds the optional action appeared at Home with the camera stopped. |
| 04 | [Verification](../../TEST_AUTHORITY.md) and [store tests](../../../tests/host/StoreSessionTests.cs) | Wrong scope, invalid signatures, replay and failed storage blocked. Confirmed ownership survived offline reopening. Reset removed local grants. |
| 05 | [Service plan](../../ONLINE_PLAN.md) | Cost assumptions, accounts, deletion, room authority, failure handling and privacy reviewed as design work. No spending or deployment. |
| 06 | [Offline simulation](../../../tools/online_simulation.py) | Invite expiry, participant limits, safe readiness, reconnect and stale session rejection modeled. |
| 07 | [Model tests](../../../tests/test_online_simulation.py) | Ordered contributions across separate spaces, opt-in aliases, rejection of duplicate scores, report review and deletion tested in memory. |

## Host checks

The [repository commands](../../../README.md) cover the baseline, Python, JavaScript, C# and browser walkthrough. This Linux host used Roslyn 4.10, C# 9, .NET 8.0.11 and NUnitLite 3.14 against the source list in [PulseArena.Host.csproj](../../../tests/host/PulseArena.Host.csproj) with simulated Unity/XR, temporary storage and IPv4 loopback. The runner used `--noresult --workers=0`.

- 271 C# tests, 23 Python tests including 12 online model cases, and 15 JavaScript tests passed.
- All 31 Unity runtime files compiled against managed Unity and XR references. The separate 33-file development compile included both optional adapters with Unity IAP 5.6.2 and Google Mobile Ads 11.7.0. The [managed billing harness](../../../integrations/billing/tests/PlayTestBillingChecks.cs) passed 11 additional assertions.
- Chromium passed 120 layout checks across four viewport sizes, plus checkout cancellation, pending payment, restore and reset interactions. The prototype uses in-memory samples.
- The [existing LAN retry case](AR-P05.md) still measured 220 ms p95 for three-seat Circuit and Reactor against a target under 200 ms.

## Outstanding checks

G1–G5 remain open. Unity plugin import, Android builds, physical device testing, test-card billing, trusted Play verification, native ad lifecycle and performance measurements remain pending. No live billing or ads, backend, CI, hosting or publication was activated. Both P2 tasks covered feasibility and planning only. A network prototype requires separate approval.
