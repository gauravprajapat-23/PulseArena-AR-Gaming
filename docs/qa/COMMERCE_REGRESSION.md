# AR-P09-06 · Billing and ad regression

20 December 2026 · Host only · Base AR-P08 `c74b067`

The default Unity checkout keeps billing and ads **disabled**. The [India-only test policy](../MONETIZATION.md) is unchanged. The [source checks](../../tests/test_commerce.py) found no commerce packages in the Unity manifest, no active SDK references in the project assemblies or runtime sources, and no test symbols enabled by the checked settings. Both optional providers remain outside Assets behind Android development and provider-specific flags. The [controller tests](../../tests/host/SandboxShopTests.cs) also exercised the unavailable shop with zero store connections or ad requests.

## Findings and retest

Five new cases failed against the previous implementation. All five passed after the fixes below. Both findings concern the optional test integration only.

| Finding | Fix and observed host result |
| --- | --- |
| Losing tester eligibility left the selected checkout active and allowed late payments to reach the old session. | [SandboxShop](../../unity/Assets/PulseArena/Runtime/SandboxShop.cs) now abandons the selection, disconnects and blocks reconnection until eligibility returns. Existing verified gear remains usable. Late callbacks cannot grant access. Withdrawing only ad consent leaves the supervised test store available. |
| A failed acknowledgement followed by loss or corruption of the grant file could be retried against an in-memory record alone. | [GrantCache](../../unity/Assets/PulseArena/Runtime/Rules/GrantCache.cs) now checks the verified file before reporting success. Redelivery repaired both missing and truncated records. A blocked path suppressed acknowledgement until the next successful restore. |

## Repeat on the host

Use the [.NET 8 host project](../../tests/host/PulseArena.Host.csproj) from the repository root. The focused run passed **66 C# tests** with simulated providers, signed test grants and temporary storage. All **three Python checks** passed.

~~~sh
python -m unittest discover -s tests -p 'test_commerce.py' -v
dotnet run --project tests/host -- --noresult --workers=0 --where='test =~ /EligibilityWithdrawal|AdPolicyTests|StoreSessionTests|SandboxAuthorityTests|ShopIsDisabled|OfferDetailRequires|PaidCosmetic|RewardedPreview|PurchaseOfAdFree|LostFocusCancels|SwitchingGuestsDrops|BreakPlacementOnly/'
~~~

**Pending on Android.** Verify the merged manifest, installed dependencies and runtime traffic for the default build. If the optional providers are enabled for supervised testing, repeat the [license-test scenarios](../BILLING_SANDBOX.md) and [ad lifecycle checks](../AD_POLICY.md) on hardware. No Play transaction, ad impression, external verification or device run took place.
