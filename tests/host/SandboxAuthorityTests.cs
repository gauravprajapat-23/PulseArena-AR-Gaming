using System;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using NUnit.Framework;

namespace PulseArena.Tests
{
    public sealed class SandboxAuthorityTests
    {
        const string Guest = "30df1388a97b4cc6b2b9a86bc0ba4404";
        const string Token = "synthetic-token";
        const string Package = "com.gamingworld.pulsearena";
        const string Order = "synthetic-order";
        RSA key;
        JsonNode response;
        SandboxAuthority authority;
        int calls;

        [SetUp]
        public void Setup()
        {
            calls = 0;
            key = RSA.Create(2048);
            authority = new SandboxAuthority((package,token) =>
            {
                calls++;
                return package == Package && token == Token ? response?.ToJsonString() : null;
            },key);
            response = JsonSerializer.SerializeToNode(new
            {
                orderId = Order, regionCode = "IN",
                purchaseStateContext = new { purchaseState = "PURCHASED" },
                testPurchaseContext = new { fopType = "TEST" },
                productLineItem = new[] { new
                {
                    productId = StoreIds.Aurora,
                    productOfferDetails = new { quantity = 1, refundableQuantity = 1,
                        consumptionState = "CONSUMPTION_STATE_YET_TO_BE_CONSUMED" }
                } }
            });
        }

        [TearDown]
        public void DisposeKey() => key.Dispose();

        static StorePurchase Purchase(string product = StoreIds.Aurora,string token = Token,
            string store = "GooglePlay",string package = Package,string order = Order,
            string innerToken = null,int state = 0,PurchaseState status = PurchaseState.Purchased)
        {
            string json = JsonSerializer.Serialize(new
            {
                packageName = package, productId = product, orderId = order,
                purchaseToken = innerToken ?? token, purchaseState = state
            });
            string payload = JsonSerializer.Serialize(new { json, signature = "fixture", skuDetails = new string[0] });
            string receipt = JsonSerializer.Serialize(new { Store = store, TransactionID = token, Payload = payload });
            return new StorePurchase(product,token,receipt,status);
        }

        string Verify(StorePurchase purchase,string guest = Guest)
        {
            int replies = 0;
            string grant = null;
            authority.Verify(purchase,guest,value => { replies++; grant = value; });
            Assert.AreEqual(1,replies);
            return grant;
        }

        [TestCase(StoreIds.Aurora)]
        [TestCase(StoreIds.AdFree)]
        public void SignedGrantIsScopedAndReplayIsIdempotent(string product)
        {
            response["productLineItem"][0]["productId"] = product;
            var purchase = Purchase(product);
            string grant = Verify(purchase);
            string payload = GrantCache.Payload(Guest,product,Token,1,true);
            Assert.That(grant,Does.StartWith(payload+"|").And.Not.Contain(Token));
            using var verifier = RSA.Create();
            verifier.ImportParameters(key.ExportParameters(false));
            Assert.True(verifier.VerifyData(Encoding.UTF8.GetBytes(payload),
                Convert.FromBase64String(grant.Substring(payload.Length+1)),
                HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1));
            Assert.AreEqual(grant,Verify(purchase));
            Assert.IsNull(Verify(purchase,Guid.NewGuid().ToString("N")));
            response["purchaseStateContext"]["purchaseState"] = "CANCELLED";
            Assert.IsNull(Verify(purchase));
            Assert.AreEqual(4,calls);
        }

        [Test]
        public void RejectMalformedAndMismatchedReceiptsBeforeLookup()
        {
            var purchase = Purchase();
            foreach (var raw in new[] { null, "[]", "{", "{}", new string('a',65537),
                purchase.Receipt.Insert(1,"\"Store\":\"GooglePlay\",") })
                Assert.IsNull(Verify(new StorePurchase(StoreIds.Aurora,Token,raw,PurchaseState.Purchased)));
            Assert.IsNull(Verify(new StorePurchase(StoreIds.AdFree,Token,purchase.Receipt,PurchaseState.Purchased)));
            Assert.IsNull(Verify(new StorePurchase(StoreIds.Aurora,"other",purchase.Receipt,PurchaseState.Purchased)));
            Assert.IsNull(Verify(Purchase(store:"Other")));
            Assert.IsNull(Verify(Purchase(package:"another.package")));
            Assert.IsNull(Verify(Purchase(innerToken:"other")));
            Assert.IsNull(Verify(Purchase(product:"unknown")));
            Assert.IsNull(Verify(Purchase(state:4)));
            Assert.IsNull(Verify(Purchase(status:PurchaseState.Pending)));
            Assert.IsNull(Verify(purchase,"invalid"));
            Assert.AreEqual(0,calls);
        }

        [Test]
        public void RequireIndependentOrderTokenAndProductMatch()
        {
            Assert.IsNull(Verify(Purchase(order:"different")));
            Assert.IsNull(Verify(Purchase(token:"other")));
            Assert.IsNull(Verify(Purchase(product:StoreIds.AdFree)));
            Assert.AreEqual(3,calls);
            Assert.IsNotNull(Verify(Purchase()));
            response["orderId"] = "changed";
            Assert.IsNull(Verify(Purchase(order:"changed")));
        }

        [TestCase("regionCode","US")]
        [TestCase("purchaseStateContext.purchaseState","PENDING")]
        [TestCase("purchaseStateContext.purchaseState","CANCELLED")]
        [TestCase("testPurchaseContext.fopType","FOP_TYPE_UNSPECIFIED")]
        [TestCase("testPurchaseContext",null)]
        public void OnlyCompletedIndianTestCardPurchases(string field,string value)
        {
            var path = field.Split('.');
            if (path.Length == 1) response[path[0]] = value;
            else response[path[0]][path[1]] = value;
            Assert.IsNull(Verify(Purchase()));
        }

        [Test]
        public void RejectIneligibleOffersAndMultipleLines()
        {
            var lines = response["productLineItem"].AsArray();
            var offer = lines[0]["productOfferDetails"];
            foreach (var name in new[] { "quantity", "refundableQuantity", "consumptionState",
                "rentOfferDetails", "preorderOfferDetails" })
            {
                var previous = offer[name];
                if (name == "consumptionState") offer[name] = "CONSUMPTION_STATE_CONSUMED";
                else if (name == "quantity") offer[name] = 2;
                else if (name == "refundableQuantity") offer[name] = 0;
                else offer[name] = new JsonObject();
                Assert.IsNull(Verify(Purchase()),name);
                offer.AsObject().Remove(name);
                if (previous != null) offer[name] = previous;
            }
            lines.Add(lines[0].DeepClone());
            Assert.IsNull(Verify(Purchase()));
            lines.Clear();
            Assert.IsNull(Verify(Purchase()));
        }

        [Test]
        public void MissingMalformedOrTimedOutLookupFailsClosed()
        {
            foreach (string data in new[] { null, "{", "{}", "false" })
            {
                authority = new SandboxAuthority((_,_) => data,key);
                Assert.IsNull(Verify(Purchase()));
            }
            authority = new SandboxAuthority((_,_) => throw new TimeoutException(),key);
            Assert.IsNull(Verify(Purchase()));
        }
    }
}
