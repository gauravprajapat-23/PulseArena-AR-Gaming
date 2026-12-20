using System;
using System.Collections.Generic;

namespace PulseArena
{
    internal static class StoreIds
    {
        public const string Aurora = "pulsearena.aurora", AdFree = "pulsearena.adfree";
        public static bool Known(string id) => id == Aurora || id == AdFree;
    }

    internal enum PurchaseState { Pending, Purchased, Cancelled, Failed }

    internal sealed class StoreOffer
    {
        public readonly string ProductId, Price, Currency;
        public readonly decimal Amount;
        public StoreOffer(string productId,string price,string currency,decimal amount)
        { ProductId = productId; Price = price; Currency = currency; Amount = amount; }

        public bool Approved => StoreIds.Known(ProductId) && Currency == "INR" &&
            Amount == (ProductId == StoreIds.Aurora ? 99m : 149m) &&
            !string.IsNullOrWhiteSpace(Price) && Price.Length <= 20;
    }

    internal sealed class StorePurchase
    {
        public readonly string ProductId, TransactionId, Receipt;
        public readonly PurchaseState State;
        public StorePurchase(string productId,string transactionId,string receipt,PurchaseState state)
        { ProductId = productId; TransactionId = transactionId; Receipt = receipt; State = state; }
    }

    // Provider and verifier callbacks are delivered on the Unity main thread.
    internal interface IBillingProvider
    {
        void Connect(Action<StoreOffer[]> onReady,Action<StorePurchase> onPurchase,Action<string> onError);
        void Buy(string productId);
        void Restore(Action<bool> finish);
        void Confirm(string transactionId);
        void Disconnect();
    }

    internal interface IReceiptVerifier
    {
        void Verify(StorePurchase purchase,string guestId,Action<string> reply);
    }

    internal sealed class StoreSession
    {
        readonly IBillingProvider provider;
        readonly IReceiptVerifier verifier;
        readonly GrantCache cache;
        readonly Dictionary<string,string> prices = new Dictionary<string,string>();
        readonly HashSet<string> verifying = new HashSet<string>();
        readonly HashSet<string> acknowledged = new HashSet<string>();
        readonly HashSet<string> pending = new HashSet<string>();
        int epoch;
        bool connected, restoring, restored, checkFailed, closed;
        string checkout;
        public string Notice { get; private set; } = "Connect to check prices and restore.";
        public bool Busy => restoring || checkout != null || verifying.Count != 0;
        public bool Ready => connected && !Busy;
        public bool Pending(string product) => pending.Contains(product);
        public bool Owns(string product) => cache.Owns(product);
        public bool? AdFree => Owns(StoreIds.AdFree) ? true :
            !Ready || !restored || checkFailed || !prices.ContainsKey(StoreIds.AdFree) || cache.Damaged || pending.Contains(StoreIds.AdFree) ? (bool?)null : false;

        public StoreSession(IBillingProvider provider,IReceiptVerifier verifier,GrantCache cache)
        {
            this.provider = provider;
            this.verifier = verifier;
            this.cache = cache;
            if (cache.Damaged) Notice = "Saved access needs a restore.";
        }

        public string Price(string product) => Ready && restored && !checkFailed && !Owns(product) && !pending.Contains(product) &&
            prices.TryGetValue(product,out string price) ? price : null;

        public void Connect()
        {
            if (closed || connected || restoring || provider == null || verifier == null) return;
            int session = ++epoch;
            restoring = true;
            Notice = "Connecting to test store…";
            try
            {
                provider.Connect(offers => {
                    if (session != epoch || connected) return;
                    connected = true;
                    restoring = false;
                    var seen = new HashSet<string>();
                    foreach (var offer in offers ?? Array.Empty<StoreOffer>())
                    {
                        if (offer == null || !StoreIds.Known(offer.ProductId)) continue;
                        if (!seen.Add(offer.ProductId)) prices.Remove(offer.ProductId);
                        else if (offer.Approved) prices[offer.ProductId] = offer.Price;
                    }
                    Restore();
                }, purchase => { if (session == epoch) Receive(purchase); },
                _ => { if (session == epoch) Disconnect(); });
            }
            catch (Exception) { Disconnect(); }
        }

        public void Restore()
        {
            if (!Ready) return;
            int session = epoch;
            // Rebuild deferred orders from this snapshot. A failed snapshot
            // blocks both buying and ads until another successful restore.
            pending.Clear();
            acknowledged.Clear();
            restored = checkFailed = false;
            restoring = true;
            Notice = "Checking purchases…";
            bool done = false;
            try
            {
                provider.Restore(ok => {
                    if (session != epoch || done) return;
                    done = true;
                    restoring = false;
                    restored = ok;
                    if (!ok) Notice = "Restore unavailable. Saved items still work.";
                    else if (!checkFailed && !Busy && pending.Count == 0)
                        Notice = prices.Count == 0 ? "No approved prices. Saved items still work." : "Purchases checked.";
                });
            }
            catch (Exception) { Disconnect(); }
        }

        public bool Buy(string product)
        {
            if (Price(product) == null) return false;
            checkout = product;
            Notice = "Waiting for test store…";
            try { provider.Buy(product); return true; }
            catch (Exception) { Disconnect(); return false; }
        }

        void Receive(StorePurchase purchase)
        {
            if (purchase == null || !StoreIds.Known(purchase.ProductId)) { Failed(); return; }
            string id = purchase.ProductId;
            if (checkout == id) checkout = null;
            if (purchase.State == PurchaseState.Pending)
            {
                pending.Add(id);
                Notice = "Payment pending. Access waits for approval.";
                return;
            }
            pending.Remove(id);
            if (purchase.State == PurchaseState.Cancelled) { Notice = "Purchase cancelled."; return; }
            string tx = purchase.TransactionId;
            if (purchase.State != PurchaseState.Purchased || string.IsNullOrWhiteSpace(tx) ||
                string.IsNullOrWhiteSpace(purchase.Receipt)) { Failed(); return; }
            if (acknowledged.Contains(tx) || !verifying.Add(tx)) return;
            int session = epoch;
            Notice = "Verifying purchase…";
            bool answered = false;
            void Reply(string grant)
            {
                if (session != epoch || answered) return;
                answered = true;
                verifying.Remove(tx);
                if (!cache.Apply(id,tx,grant)) { Failed(); return; }
                if (!Owns(id)) { Notice = "Purchase revoked."; return; }
                Notice = "Purchase verified and saved.";
                try { acknowledged.Add(tx); provider.Confirm(tx); }
                catch (Exception) { checkFailed = true; Notice = "Saved. Restore to retry confirmation."; }
            }
            try { verifier.Verify(purchase,cache.Guest,Reply); }
            catch (Exception) { Reply(null); }
        }

        void Failed()
        {
            checkFailed = true;
            checkout = null;
            Notice = "Purchase not verified. Try Restore.";
        }

        public void Disconnect()
        {
            epoch++;
            restored = connected = restoring = false;
            checkout = null;
            prices.Clear();
            verifying.Clear();
            acknowledged.Clear();
            Notice = "Offline. Saved items still work.";
            try { provider?.Disconnect(); }
            catch (Exception) { /* All callbacks from the old connection are invalid. */ }
        }

        public void Close() { closed = true; Disconnect(); }
    }
}
