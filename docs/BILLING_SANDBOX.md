# AR-P08-02 · Google Play license testing

Testing approval covers India and two non-consumable items. Aurora (`pulsearena.aurora`, ₹99) changes appearance only. Ad-free (`pulsearena.adfree`, ₹149) suppresses both optional placements. Neither product grants combat advantages. [PlayTestBillingProvider](../integrations/billing/PlayTestBillingProvider.cs) is an optional Unity IAP 5.6.2 adapter outside Unity Assets. The default project has no IAP dependency, bootstrap, credentials or active checkout.

## Host verification

Roslyn 4.10 compiled the adapter, [StoreSession](../unity/Assets/PulseArena/Runtime/Rules/StoreSession.cs) and [GrantCache](../unity/Assets/PulseArena/Runtime/Rules/GrantCache.cs) against the managed Unity IAP 5.6.2 library with Unity 6000.3 references. [PlayTestBillingChecks](../integrations/billing/tests/PlayTestBillingChecks.cs) passed 11 assertions using the SDK's product, cart and order models and synthetic receipts. Coverage includes disabled access, catalog filtering, cancellation, failure, deferred payment, duplicate delivery during restore, confirmed ownership, incomplete metadata and late callbacks. These tests never initialize the native store.

To repeat the optional checks, create a temporary .NET 8 console project outside the repository. Replace its sample program with the checks file and copy the three linked implementation files into the same folder. Supply a locally compiled Unity IAP 5.6.2 `Unity.Purchasing.dll` in that folder. Add the following inside the temporary project element and run `dotnet run`. Keep the SDK binaries outside source control.

```xml
<PropertyGroup>
  <DefineConstants>UNITY_ANDROID;DEVELOPMENT_BUILD;PULSE_ARENA_TEST_BILLING</DefineConstants>
  <ImplicitUsings>disable</ImplicitUsings>
</PropertyGroup>
<ItemGroup>
  <Reference Include="Unity.Purchasing">
    <HintPath>Unity.Purchasing.dll</HintPath>
  </Reference>
</ItemGroup>
```

## Future device setup · pending

1. Use a separate supervised QA checkout and [Google Play license tester](https://developer.android.com/google/play/billing/test) account. Verify the package `com.gamingworld.pulsearena`, India storefront and both test product IDs. A development build or internal track alone can incur real charges. Cancel immediately unless the Play sheet identifies a test purchase using a test payment instrument. Never use a real card.
2. In that checkout only, install `com.unity.purchasing` 5.6.2 and add `Unity.Purchasing` to the references in `PulseArena.Runtime.asmdef`. Copy only the adapter into that assembly. Keep codeless auto-initialization off and give this adapter exclusive use of the Play store connection. Review SDK telemetry, logging and storage before connecting. Its compile guard requires an Android development player, the custom `PULSE_ARENA_TEST_BILLING` symbol and no editor.
3. Supply a supervised QA eligibility check to `new PlayTestBillingProvider(indiaLicenseTestApproved)`. It must deny by default and recheck the authorized tester and market for each operation. Currency, device locale and build flags alone cannot establish account eligibility. Invoke `TargetLab.ConfigureSandbox` on the main thread at Home with this provider, an independent test receipt verifier, its public verification key, the verified market and current eligibility and consent. Leave the ad provider null for billing-only tests. No tester identity service or trusted verifier is deployed. The [host fixture](TEST_AUTHORITY.md) cannot authorize real Play orders. Leave checkout disabled until these prerequisites exist.
4. Open the test shop to connect and restore. Use Restore to repeat the query. Confirm both displayed prices come from Play. Test cancellation, decline, slow approval, slow decline, disconnection and duplicate delivery. Repeat after interruption during verification, after local persistence but before acknowledgement, on reinstall with the same tester, and offline after a verified purchase. Confirm that gameplay, LAN and AR never initiate checkout. Record only redacted outcomes.

## Order handling

Unity [purchase events](https://docs.unity.com/en-us/iap/purchases) distinguish a deferred payment from a paid order awaiting fulfillment. A deferred order grants nothing. A pending order requires independent validation and durable storage before `ConfirmPurchase`. On [restore](https://docs.unity.com/en-us/iap/restore-purchases), confirmed non-consumables also require verification, without a second acknowledgement. A failed acknowledgement can retry through a fresh restore. Missing orders alone cannot revoke cached ownership.

The Google Play adapter in Unity IAP 5.6.2 uses the **purchase token** as `TransactionID`. Keep the token and receipt in memory only. Never print them, include them in crash reports or pass them to ads. The adapter clears outstanding references at disconnect. The host cache keeps signed grants with token digests. Device acceptance must separately inspect SDK logs and persistent storage.
