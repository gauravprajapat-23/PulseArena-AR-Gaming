using System;
using System.Collections.Generic;
using System.Reflection;
using PulseArena;
using UnityEngine.Purchasing;

// Host-only harness. Exercise the adapter with real Unity IAP models, without
// initializing a Unity player, connecting to Play or exposing native checkout.
// Reflection is confined here because Unity creates Product internally.
internal static class PlayTestBillingChecks
{
    sealed class Info : IOrderInfo
    {
        public IAppleOrderInfo Apple => null;
        public IGoogleOrderInfo Google => null;
        public IPaymentProvidersOrderInfo PaymentProviders => null;
        public List<IPurchasedProductInfo> PurchasedProductInfo { get; set; }
        public string Receipt => "{}";
        public string TransactionID { get; set; }
    }

    static Product ProductFor(string id, decimal price) => (Product)Activator.CreateInstance(
        typeof(Product), BindingFlags.Instance | BindingFlags.NonPublic, null,
        new object[] { new ProductDefinition(id, ProductType.NonConsumable),
            new ProductMetadata("₹" + price, id, id, "INR", price), true }, null);

    static void Main()
    {
        var adapter = new PlayTestBillingProvider(() => false);
        int errors = 0, checks = 0;
        void Require(bool condition)
        {
            if (!condition) throw new Exception("Failed check " + (checks + 1));
            checks++;
        }
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        void Set(string name, object value) => adapter.GetType().GetField(name, flags).SetValue(adapter, value);
        void Send(string name, object value) => adapter.GetType().GetMethod(name, flags).Invoke(adapter, new[]{value});
        adapter.Connect(_ => throw new Exception(), _ => throw new Exception(), _ => errors++);
        Require(errors == 1);
        var aurora = ProductFor(StoreIds.Aurora, 99m);
        var adFree = ProductFor(StoreIds.AdFree, 149m);
        StoreOffer[] offers = null;
        Set("ready", (Action<StoreOffer[]>)(o => offers = o));
        Send("Products", new List<Product>{aurora,adFree});
        Require(offers.Length == 2 && offers[0].Approved && offers[1].Approved);
        var received = new List<StorePurchase>();
        Set("purchase", (Action<StorePurchase>)received.Add);
        var cart = new Cart(new CartItem(aurora));
        var deferred = new DeferredOrder(cart, new Info());
        Send("Deferred", deferred);
        Require(received[0].State == PurchaseState.Pending && received[0].Receipt == null);
        Send("Failed", new FailedOrder(deferred, PurchaseFailureReason.UserCancelled, ""));
        Require(received[1].State == PurchaseState.Cancelled);
        Send("Failed", new FailedOrder(deferred, PurchaseFailureReason.ProductUnavailable, ""));
        Require(received[2].State == PurchaseState.Failed);
        var confirmed = new ConfirmedOrder(new Cart(new CartItem(adFree)), new Info{TransactionID="test-b"});
        var paid = new PendingOrder(cart, new Info{TransactionID="test-a"});
        var orders = new Orders(new[]{confirmed}, new[]{paid}, Array.Empty<DeferredOrder>());
        bool restored = false;
        Set("restore", (Action<bool>)(v => restored = v));
        Send("Paid", paid);
        Send("Fetched", orders);
        Require(restored && received.Count == 5);
        Require(received[3].State == PurchaseState.Purchased && received[3].ProductId == StoreIds.Aurora);
        Require(received[4].State == PurchaseState.Purchased && received[4].ProductId == StoreIds.AdFree);
        adapter.Confirm("test-b");
        adapter.Disconnect();
        Send("Paid", paid);
        Require(received.Count == 5);
        Set("error", (Action<string>)(_ => errors++));
        Set("ready", (Action<StoreOffer[]>)(_ => throw new Exception()));
        Send("Products", new List<Product>{aurora});
        Require(errors == 2);
        Set("ready", (Action<StoreOffer[]>)(o => offers = o));
        Send("Products", new List<Product>{ProductFor(StoreIds.Aurora, 199m),adFree});
        Require(offers.Length == 1 && offers[0].ProductId == StoreIds.AdFree);
        Console.WriteLine("Passed " + checks + " managed IAP adapter assertions");
    }
}
