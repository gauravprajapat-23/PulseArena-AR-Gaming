using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    internal sealed class ShopFixture : IBillingProvider,IReceiptVerifier,IAdProvider,IDisposable
    {
        readonly RSA signer = RSA.Create(2048);
        public RSAParameters PublicKey => signer.ExportParameters(false);
        public StoreOffer[] Offers = {
            new StoreOffer(StoreIds.Aurora,"₹99","INR",99), new StoreOffer(StoreIds.AdFree,"₹149","INR",149)
        };
        public Action<StorePurchase> Send;
        public Action<string> Error;
        public Action<string> Reply;
        public Action<AdOutcome> AdResult;
        public StorePurchase[] Orders = Array.Empty<StorePurchase>();
        public bool Available = true, Fetch = true, Delay, Reject, FailConfirm;
        public int Connects, Buys, Confirms, Checks, AdRequests;
        public string Selected;

        public void Connect(Action<StoreOffer[]> ready,Action<StorePurchase> send,Action<string> error)
        {
            Connects++;
            Send = send;
            Error = error;
            if (Available) ready(Offers);
            else Error("synthetic-token");
        }

        public void Restore(Action<bool> finish)
        {
            if (Fetch) foreach (var order in Orders) Send(order);
            finish(Fetch);
        }

        public void Buy(string productId) { Buys++; Selected = productId; }
        public void Disconnect() {}
        public void Confirm(string transactionId)
        {
            if (FailConfirm) throw new IOException();
            Confirms++;
        }

        public string Sign(string guest,string product,string transaction,long revision = 1,bool owned = true)
        {
            var body = GrantCache.Payload(guest,product,transaction,revision,owned);
            return body+"|"+Convert.ToBase64String(signer.SignData(Encoding.UTF8.GetBytes(body),
                HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
        }

        public void Verify(StorePurchase purchase,string guest,Action<string> reply)
        {
            Checks++;
            Reply = reply;
            if (!Delay) reply(Reject ? null : Sign(guest,purchase.ProductId,purchase.TransactionId));
        }

        public static StorePurchase Order(string id = StoreIds.Aurora,PurchaseState state = PurchaseState.Purchased)
            => new StorePurchase(id,"synthetic-token-"+id,"private-receipt",state);

        public bool Show(AdKind kind, Action<AdOutcome> finish)
        { AdRequests++; AdResult = finish; return true; }
        public void Cancel() {}
        public void Dispose() => signer.Dispose();
    }

    internal sealed class StoreSessionTests
    {
        const string Guest = "3ef8210431be43cda5072dca01287573";
        const string Aurora = StoreIds.Aurora, AdFree = StoreIds.AdFree;
        ShopFixture api;
        StoreSession session;
        string root;
        GrantCache Cache() => new GrantCache(root,Guest,api.PublicKey);

        [SetUp]
        public void Start()
        {
            root = Directory.CreateTempSubdirectory().FullName;
            api = new ShopFixture();
            session = new StoreSession(api,api,Cache());
        }

        [TearDown]
        public void Stop()
        {
            session.Close();
            api.Dispose();
            Directory.Delete(root,true);
        }

        [Test]
        public void OnlyTheTwoApprovedOffersCanBePurchasedAfterRestore()
        {
            Assert.IsNull(session.AdFree);
            Assert.False(session.Buy(Aurora));
            api.Fetch = false;
            session.Connect();
            Assert.False(session.Buy(Aurora));
            Assert.IsNull(session.AdFree);
            api.Fetch = true;
            session.Restore();
            Assert.AreEqual(false,session.AdFree);
            Assert.IsNull(session.Price("power"));
            Assert.AreEqual("₹149",session.Price(AdFree));
            Assert.True(session.Buy(Aurora));
            Assert.False(session.Buy(AdFree));
            Assert.AreEqual(Aurora,api.Selected);
            Assert.AreEqual(1,api.Buys);
        }

        [TestCase("USD",99,"$99")]
        [TestCase("INR",100,"₹100")]
        [TestCase("INR",99," ")]
        public void RejectMismatchedOrMissingPrice(string currency,int amount,string price)
        {
            api.Offers = new[] { new StoreOffer(Aurora,price,currency,amount) };
            session.Connect();
            Assert.IsFalse(session.Buy(Aurora));
            Assert.AreEqual(0,api.Buys);
        }

        [Test]
        public void MissingAdFreeMetadataKeepsBothPlacementsSuppressed()
        {
            api.Offers = new[] { api.Offers[0] };
            session.Connect();
            Assert.IsNull(session.AdFree);
        }

        [Test]
        public void DuplicateCatalogEntriesAreAmbiguous()
        {
            api.Offers = api.Offers.Concat(api.Offers).ToArray();
            session.Connect();
            Assert.IsFalse(session.Buy(AdFree));
            Assert.IsFalse(session.Buy(Aurora));
        }

        [TestCase(PurchaseState.Cancelled)]
        [TestCase(PurchaseState.Failed)]
        [TestCase(PurchaseState.Pending)]
        public void NoGrantOrAcknowledgementBeforePaid(PurchaseState state)
        {
            session.Connect();
            Assert.True(session.Buy(AdFree));
            api.Send(ShopFixture.Order(AdFree,state));
            Assert.AreEqual(0,api.Checks);
            Assert.False(session.Owns(AdFree));
            Assert.AreEqual(0,api.Confirms);
            if (state == PurchaseState.Pending)
            {
                Assert.IsNull(session.AdFree);
                Assert.False(session.Buy(AdFree));
            }
            session.Restore();
            Assert.True(session.Buy(AdFree));
        }

        [Test]
        public void DeferredThenPaidAndDuplicateCallbacksAreIdempotent()
        {
            session.Connect();
            api.Send(ShopFixture.Order(AdFree,PurchaseState.Pending));
            api.Delay = true;
            var paid = ShopFixture.Order(AdFree);
            api.Send(paid);
            api.Send(paid);
            Assert.IsNull(session.AdFree);
            Assert.AreEqual(0,api.Confirms);
            string grant = api.Sign(Guest,AdFree,paid.TransactionId);
            api.Reply(grant);
            api.Reply(grant);
            api.Send(paid);
            Assert.AreEqual(1,api.Checks);
            Assert.AreEqual(1,api.Confirms);
            Assert.AreEqual(true,session.AdFree);
            Assert.False(session.Buy(AdFree));
            Assert.True(Cache().Owns(AdFree));
            var data = File.ReadAllText(Directory.GetFiles(root).Single());
            StringAssert.DoesNotContain(paid.TransactionId,data);
            StringAssert.DoesNotContain(paid.Receipt,data);
        }

        [Test]
        public void FailedVerificationOrWriteDoesNotConfirmAndRestoreRetries()
        {
            api.Reject = true;
            api.Orders = new[] { ShopFixture.Order() };
            session.Connect();
            Assert.IsNull(session.AdFree);
            Assert.False(session.Owns(Aurora));
            api.Reject = false;
            string path = Path.Combine(root,Aurora+".test-grant.tmp");
            Directory.CreateDirectory(path);
            session.Restore();
            Assert.False(session.Owns(Aurora));
            Assert.AreEqual(0,api.Confirms);
            Directory.Delete(path);
            session.Restore();
            Assert.True(Cache().Owns(Aurora));
            Assert.AreEqual(1,api.Confirms);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RedeliveryRepairsLostOrCorruptGrantBeforeConfirming(bool missing)
        {
            api.Orders = new[] { ShopFixture.Order() };
            api.FailConfirm = true;
            session.Connect();
            string path = Path.Combine(root,Aurora+".test-grant");
            if (missing) File.Delete(path);
            else File.WriteAllText(path,"truncated");
            api.FailConfirm = false;
            session.Restore();
            Assert.True(Cache().Owns(Aurora));
            Assert.AreEqual(1,api.Confirms);
        }

        [Test]
        public void BlockedGrantRepairWaitsForDurableStorageBeforeAcknowledgement()
        {
            api.Orders = new[] { ShopFixture.Order() };
            api.FailConfirm = true;
            session.Connect();
            string path = Path.Combine(root,Aurora+".test-grant");
            File.Delete(path);
            Directory.CreateDirectory(path);
            api.FailConfirm = false;
            session.Restore();
            Assert.Zero(api.Confirms);
            Assert.IsNull(session.AdFree);
            Directory.Delete(path);
            session.Restore();
            Assert.True(Cache().Owns(Aurora));
            Assert.AreEqual(1,api.Confirms);
        }

        [Test]
        public void LostConfirmationAndEmptyOrUnavailableStoreKeepOfflineAccess()
        {
            api.FailConfirm = true;
            api.Orders = new[] { ShopFixture.Order() };
            session.Connect();
            Assert.True(Cache().Owns(Aurora));
            api.FailConfirm = false;
            session.Restore();
            Assert.AreEqual(1,api.Confirms);
            api.Orders = Array.Empty<StorePurchase>();
            session.Restore();
            Assert.True(session.Owns(Aurora));
            api.Error("synthetic-token");
            StringAssert.DoesNotContain("synthetic-token",session.Notice);
            Assert.True(session.Owns(Aurora));
            Assert.IsNull(session.AdFree);
        }

        [Test]
        public void StaleCallbacksCannotRecreateErasedAccess()
        {
            session.Connect();
            api.Delay = true;
            var order = ShopFixture.Order();
            api.Send(order);
            session.Close();
            GrantCache.Clear(root,false);
            api.Reply(api.Sign(Guest,Aurora,order.TransactionId));
            api.Send(order);
            Assert.IsEmpty(Directory.GetFiles(root));
            Assert.AreEqual(0,api.Confirms);
        }

        [Test]
        public void SignatureScopeRevocationAndRevisionSurviveRestart()
        {
            var cache = Cache();
            string first = api.Sign(Guest,Aurora,"a");
            Assert.False(cache.Apply(Aurora,"b",first));
            Assert.False(cache.Apply(AdFree,"a",first));
            Assert.False(cache.Apply(Aurora,"a",first.Replace("|1|1|","|2|1|")));
            Assert.True(cache.Apply(Aurora,"a",first));
            Assert.False(new GrantCache(root,Guid.NewGuid().ToString("N"),api.PublicKey).Owns(Aurora));
            Assert.False(cache.Apply(Aurora,"a",api.Sign(Guest,Aurora,"a",1,false)));
            Assert.True(cache.Apply(Aurora,"a",api.Sign(Guest,Aurora,"a",2,false)));
            cache = Cache();
            Assert.False(cache.Owns(Aurora));
            Assert.False(cache.Apply(Aurora,"a",first));
            Assert.True(cache.Apply(Aurora,"b",api.Sign(Guest,Aurora,"b",3)));
            Assert.True(Cache().Owns(Aurora));
        }

        [Test]
        public void CorruptedCacheSuppressesAdsAndCanBeRestored()
        {
            File.WriteAllText(Path.Combine(root,AdFree+".test-grant"),"bad");
            var fresh = new StoreSession(api,api,Cache());
            fresh.Connect();
            Assert.IsNull(fresh.AdFree);
            Assert.False(fresh.Owns(AdFree));
            api.Orders = new[] { ShopFixture.Order(AdFree) };
            fresh.Restore();
            Assert.True(Cache().Owns(AdFree));
            Assert.AreEqual(true,fresh.AdFree);
            fresh.Close();
        }
    }
}
