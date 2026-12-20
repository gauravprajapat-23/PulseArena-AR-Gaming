#if UNITY_ANDROID && DEVELOPMENT_BUILD && PULSE_ARENA_TEST_BILLING && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine.Purchasing;

namespace PulseArena
{
    // Exclusive owner of Unity IAP in a supervised license-test session. Google Play
    // can charge real money even in development builds. See BILLING_SANDBOX.md.
    internal sealed class PlayTestBillingProvider : IBillingProvider
    {
        readonly Func<bool> indiaLicenseTestApproved;
        readonly Dictionary<string, PendingOrder> unconfirmed = new Dictionary<string, PendingOrder>();
        readonly HashSet<string> fetchedTokens = new HashSet<string>();
        readonly Dictionary<string, Product> catalog = new Dictionary<string, Product>();
        StoreController store;
        Action<StoreOffer[]> ready;
        Action<StorePurchase> purchase;
        Action<string> error;
        Action<bool> restore;

        public PlayTestBillingProvider(Func<bool> indiaLicenseTestApproved)
        {
            this.indiaLicenseTestApproved = indiaLicenseTestApproved ??
                throw new ArgumentNullException(nameof(indiaLicenseTestApproved));
        }

        public async void Connect(Action<StoreOffer[]> onReady, Action<StorePurchase> onPurchase, Action<string> onError)
        {
            Disconnect();
            StoreController session = null;
            try
            {
                if (!indiaLicenseTestApproved())
                {
                    onError("License testing unavailable");
                    return;
                }
                session = UnityIAPServices.StoreController(GooglePlay.Name);
                store = session;
                ready = onReady;
                purchase = onPurchase;
                error = onError;
                store.OnStoreDisconnected += Disconnected;
                store.OnProductsFetched += Products;
                store.OnProductsFetchFailed += ProductsFailed;
                store.OnPurchaseConfirmed += Confirmation;
                store.OnPurchaseFailed += Failed;
                store.OnPurchaseDeferred += Deferred;
                store.OnPurchasesFetched += Fetched;
                store.OnPurchasesFetchFailed += FetchFailed;
                store.OnPurchasePending += Paid;
                await session.Connect();
                if (store != session) return;
                session.FetchProductsWithNoRetries(new List<ProductDefinition>
                {
                    new ProductDefinition(StoreIds.Aurora, ProductType.NonConsumable),
                    new ProductDefinition(StoreIds.AdFree, ProductType.NonConsumable)
                });
            }
            catch (Exception)
            {
                if (store != session) return;
                Disconnect();
                onError("Play connection failed");
            }
        }

        static StoreOffer Offer(Product product)
        {
            var price = product?.metadata;
            if (price == null || product.type != ProductType.NonConsumable ||
                !product.availableToPurchase || product.uSku != product.definition?.storeSpecificId)
                return null;
            return new StoreOffer(product.uSku, price.localizedPriceString,
                price.isoCurrencyCode, price.localizedPrice);
        }

        void Products(List<Product> products)
        {
            if (ready == null) return;
            var offers = new List<StoreOffer>();
            var seen = new HashSet<string>();
            foreach (var product in products)
            {
                var offer = Offer(product);
                if (offer == null || !StoreIds.Known(offer.ProductId)) continue;
                if (!seen.Add(offer.ProductId)) { Stop("Ambiguous Play catalog"); return; }
                if (!offer.Approved) continue;
                catalog.Add(product.uSku, product);
                offers.Add(offer);
            }
            // Play can omit owned orders when metadata is unavailable. Never
            // interpret a partial catalog as evidence that ads are allowed.
            if (!seen.Contains(StoreIds.Aurora) || !seen.Contains(StoreIds.AdFree))
            {
                Stop("Incomplete Play catalog");
                return;
            }
            var notify = ready;
            ready = null;
            // Restore is requested by the coordinator, including for an empty catalog.
            notify(offers.ToArray());
        }

        public void Buy(string productId)
        {
            if (store == null || restore != null || !indiaLicenseTestApproved() ||
                !catalog.TryGetValue(productId, out var product) || Offer(product)?.Approved != true)
            {
                purchase?.Invoke(new StorePurchase(productId, null, null, PurchaseState.Failed));
                return;
            }
            store.PurchaseProduct(product);
        }

        public void Restore(Action<bool> finish)
        {
            if (store == null || ready != null || restore != null || !indiaLicenseTestApproved())
            {
                finish(false);
                return;
            }
            restore = finish;
            try { store.FetchPurchases(); }
            catch (Exception) { FinishRestore(false); }
        }

        void Fetched(Orders orders)
        {
            if (restore == null) return;
            foreach (var order in orders.ConfirmedOrders) Paid(order);
            // Unity may also raise OnPurchasePending during FetchPurchases. The
            // per-fetch token set covers both routes without preventing future retries.
            foreach (var order in orders.PendingOrders) Paid(order);
            foreach (var order in orders.DeferredOrders) Deferred(order);
            FinishRestore(true);
        }

        void FinishRestore(bool success)
        {
            fetchedTokens.Clear();
            var finish = restore;
            restore = null;
            finish?.Invoke(success);
        }

        static string Item(Order order)
        {
            var items = order?.CartOrdered?.Items();
            if (items == null || items.Count != 1 || items[0].Quantity != 1) return null;
            string id = items[0].Product?.uSku;
            return StoreIds.Known(id) ? id : null;
        }

        void Paid(Order order)
        {
            string id = Item(order);
            if (purchase == null || ready != null) return;
            if (id == null)
            {
                purchase(new StorePurchase(null, null, null, PurchaseState.Failed));
                return;
            }
            // TransactionID is the Google purchase token. Keep it in memory only.
            string token = order.Info?.TransactionID;
            string receipt = order.Info?.Receipt;
            if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(receipt))
            {
                purchase(new StorePurchase(id, null, null, PurchaseState.Failed));
                return;
            }
            if (restore != null && !fetchedTokens.Add(token)) return;
            if (order is PendingOrder pending) unconfirmed[token] = pending;
            else unconfirmed.Remove(token);
            purchase(new StorePurchase(id, token, receipt, PurchaseState.Purchased));
        }

        void Deferred(DeferredOrder order) =>
            purchase?.Invoke(new StorePurchase(Item(order), null, null, PurchaseState.Pending));

        void Failed(FailedOrder order) =>
            purchase?.Invoke(new StorePurchase(Item(order), null, null,
                order.FailureReason == PurchaseFailureReason.UserCancelled ?
                    PurchaseState.Cancelled : PurchaseState.Failed));

        public void Confirm(string transactionId)
        {
            if (!unconfirmed.TryGetValue(transactionId, out var order)) return;
            unconfirmed.Remove(transactionId);
            store.ConfirmPurchase(order);
        }

        void Confirmation(Order order)
        {
            if (order is FailedOrder) error?.Invoke("Play acknowledgement failed. Retry Restore.");
        }

        void FetchFailed(PurchasesFetchFailureDescription _) => FinishRestore(false);
        void ProductsFailed(ProductFetchFailed _) => Stop("Play catalog unavailable");
        void Disconnected(StoreConnectionFailureDescription _) => Stop("Play disconnected");

        void Stop(string reason)
        {
            var notify = error;
            Disconnect();
            notify?.Invoke(reason);
        }

        public void Disconnect()
        {
            var session = store;
            store = null;
            ready = null;
            purchase = null;
            error = null;
            restore = null;
            fetchedTokens.Clear();
            catalog.Clear();
            unconfirmed.Clear();
            if (session == null) return;
            session.OnStoreDisconnected -= Disconnected;
            session.OnProductsFetched -= Products;
            session.OnProductsFetchFailed -= ProductsFailed;
            session.OnPurchaseConfirmed -= Confirmation;
            session.OnPurchaseFailed -= Failed;
            session.OnPurchaseDeferred -= Deferred;
            session.OnPurchasesFetched -= Fetched;
            session.OnPurchasesFetchFailed -= FetchFailed;
            session.OnPurchasePending -= Paid;
            try { session.GooglePlayStoreExtendedService?.EndConnection(); }
            catch (Exception) { /* The SDK may already be disconnected. */ }
        }
    }
}
#endif
