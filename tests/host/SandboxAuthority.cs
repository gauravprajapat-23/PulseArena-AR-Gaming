using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PulseArena.Tests
{
    // Host-only, single-process fixture. The lookup is trusted test data, never a client field.
    internal sealed class SandboxAuthority : IReceiptVerifier
    {
        const string Package = "com.gamingworld.pulsearena";
        readonly Func<string,string,string> lookup;
        readonly RSA signer;
        readonly Dictionary<string,(string Guest,string Product,string Order,string Grant)> issued = new();

        internal SandboxAuthority(Func<string,string,string> lookup,RSA signer)
        {
            this.lookup = lookup;
            this.signer = signer;
        }

        public void Verify(StorePurchase purchase,string guestId,Action<string> reply)
        {
            string result = null;
            try
            {
                lock (issued) result = Check(purchase,guestId);
            }
            catch (Exception e) when (e is JsonException || e is InvalidOperationException ||
                e is KeyNotFoundException || e is FormatException || e is ArgumentException ||
                e is TimeoutException || e is IOException || e is CryptographicException) { }
            reply(result);
        }

        static JsonDocument Parse(string input)
        {
            if (string.IsNullOrWhiteSpace(input) || input.Length > 65536) throw new JsonException();
            return JsonDocument.Parse(input,new JsonDocumentOptions { MaxDepth = 12 });
        }

        // Reject ambiguous objects rather than silently picking the last duplicate field.
        static JsonElement Fields(JsonElement element)
        {
            var names = new HashSet<string>();
            foreach (var property in element.EnumerateObject())
                if (!names.Add(property.Name)) throw new JsonException();
            return element;
        }

        static string Text(JsonElement obj,string field)
        {
            string value = obj.GetProperty(field).GetString();
            if (string.IsNullOrWhiteSpace(value)) throw new JsonException();
            return value;
        }

        string Check(StorePurchase purchase,string guest)
        {
            if (purchase == null || purchase.State != PurchaseState.Purchased ||
                !StoreIds.Known(purchase.ProductId) || !Guid.TryParseExact(guest,"N",out var id) ||
                id == Guid.Empty || guest != id.ToString("N")) return null;

            using var receipt = Parse(purchase.Receipt);
            var wrapper = Fields(receipt.RootElement);
            string token = Text(wrapper,"TransactionID");
            if (Text(wrapper,"Store") != "GooglePlay" || token != purchase.TransactionId) return null;
            using var envelope = Parse(Text(wrapper,"Payload"));
            var payload = Fields(envelope.RootElement);
            Text(payload,"signature"); // Placeholder only. Trust comes from the independent lookup.
            using var original = Parse(Text(payload,"json"));
            var item = Fields(original.RootElement);
            string order = Text(item,"orderId");
            if (Text(item,"packageName") != Package || Text(item,"productId") != purchase.ProductId ||
                Text(item,"purchaseToken") != token || item.GetProperty("purchaseState").GetInt32() != 0 ||
                (item.TryGetProperty("quantity",out var qty) && qty.GetInt32() != 1)) return null;

            using var response = Parse(lookup(Package,token));
            var play = Fields(response.RootElement);
            if (Text(play,"regionCode") != "IN" || Text(play,"orderId") != order ||
                Text(Fields(play.GetProperty("purchaseStateContext")),"purchaseState") != "PURCHASED" ||
                Text(Fields(play.GetProperty("testPurchaseContext")),"fopType") != "TEST") return null;
            var lines = play.GetProperty("productLineItem");
            if (lines.GetArrayLength() != 1) return null;
            var line = Fields(lines[0]);
            var details = Fields(line.GetProperty("productOfferDetails"));
            if (Text(line,"productId") != purchase.ProductId || details.GetProperty("quantity").GetInt32() != 1 ||
                details.GetProperty("refundableQuantity").GetInt32() != 1 ||
                Text(details,"consumptionState") != "CONSUMPTION_STATE_YET_TO_BE_CONSUMED" ||
                details.TryGetProperty("rentOfferDetails",out _) ||
                details.TryGetProperty("preorderOfferDetails",out _)) return null;

            // Recheck Play even on a retry. Bind the first valid claim to one guest.
            if (issued.TryGetValue(token,out var prior))
                return prior.Guest == guest && prior.Product == purchase.ProductId && prior.Order == order
                    ? prior.Grant : null;

            string body = GrantCache.Payload(guest,purchase.ProductId,token,issued.Count + 1L,true);
            var signature = signer.SignData(Encoding.UTF8.GetBytes(body),HashAlgorithmName.SHA256,
                RSASignaturePadding.Pkcs1);
            string grant = body + "|" + Convert.ToBase64String(signature);
            issued.Add(token,(guest,purchase.ProductId,order,grant));
            return grant;
        }
    }
}
