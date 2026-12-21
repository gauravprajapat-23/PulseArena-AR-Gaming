using System.Security.Cryptography;
using UnityEngine;

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        StoreSession shop;
        AdPolicy ads;
        bool adConsent, testEligible, pausedApp, lostFocus, betweenMatches, previewAurora, wearAurora;
        string selectedOffer;

#if DEVELOPMENT_BUILD || PULSE_ARENA_HOST
        // No production entry point, SDK discovery or automatic connection.
        internal bool ConfigureSandbox(IBillingProvider billing,IReceiptVerifier verifier,
            RSAParameters key,IAdProvider provider,string market,bool eligible,bool consent)
        {
            if (market != "IN" || !eligible || !CommerceSafe || shell != Shell.Home ||
                shop != null || billing == null || verifier == null || key.Modulus == null ||
                key.Modulus.Length < 256 || key.Exponent == null) return false;
            shop = new StoreSession(billing,verifier,new GrantCache(Root,guestId,key));
            if (ads == null) ads = new AdPolicy(provider,() => previewAurora = true);
            else ads.ChangeProvider(provider);
            UpdateAdPermission(eligible,consent);
            return true;
        }
#endif

        internal void UpdateAdPermission(bool eligible,bool consent)
        {
            // A tester losing eligibility invalidates the entire store connection.
            // Withdrawing only ad consent still permits a supervised test purchase.
            if (!eligible && testEligible)
            {
                selectedOffer = null;
                previewAurora = false;
                shop?.Disconnect();
            }
            testEligible = eligible;
            adConsent = consent;
            RefreshAds();
        }

        bool CommerceSafe => (shop == null || testEligible) && onboarded && !settingsFailed && !recoveryBlocked && !resetPending &&
            !pausedApp && !lostFocus && Application.isFocused && !runActive && lan == null &&
            panel == MenuPanel.None && !waiting && room && !room.IsRunning && !room.IsStarting;

        void RefreshAds()
        {
            if (ads == null) return;
            if (shell != Shell.Shop) { selectedOffer = null; previewAurora = false; }
            if (shell != Shell.Home && shell != Shell.None) betweenMatches = false;
            var surface = AdSurface.Blocked;
            if (CommerceSafe && shop != null)
            {
                if (shell == Shell.Shop && selectedOffer == null) surface = AdSurface.Shop;
                else if (shell == Shell.Home && betweenMatches) surface = AdSurface.BetweenMatches;
            }
            ads.Update(Now,surface,adConsent,testEligible,"IN",shop?.AdFree,
                !previewAurora && shop?.Owns(StoreIds.Aurora) == false,true);
        }

        void CloseSandbox()
        {
            adConsent = testEligible = previewAurora = wearAurora = betweenMatches = false;
            selectedOffer = null;
            ads?.ChangeProvider(null);
            shop?.Close();
            shop = null;
        }

        void DrawAurora(Vector2 at)
        {
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 5; i++)
            {
                float dx = 46+System.Math.Abs(i-2)*3;
                Fill(new Rect(at.x+side*dx-2,at.y+i*5-12,4,4),i < 2 ? Mint : i == 2 ? Color.white : new Color(.78f,.52f,1));
            }
        }

        void DrawTestShop(float x,float y)
        {
            RefreshAds();
            bool safe = CommerceSafe && !ads.Showing;
            if (selectedOffer != null)
            {
                bool cosmetic = selectedOffer == StoreIds.Aurora;
                var price = shop.Price(selectedOffer);
                Text(new Rect(x,y+62,504,48),cosmetic ? "Aurora pack" : "Ad-free upgrade",21,Mint,true);
                Text(new Rect(x,y+114,504,74),cosmetic ?
                    "Two-tone sight fins and a crystal accent. Cosmetic only. One-time test purchase." :
                    "Turns off both optional ad formats. One-time test purchase.",17,Soft);
                Text(new Rect(x,y+186,504,48),price == null ? "Offer unavailable" : "India · Test store only",16,Gold);
                if (Button(new Rect(x,y+244,244,50),"Cancel")) selectedOffer = null;
                else if (Button(new Rect(x+260,y+244,244,50),"Test buy "+price,true,safe && price != null))
                { shop.Buy(selectedOffer); selectedOffer = null; }
                return;
            }

            bool owned = shop.Owns(StoreIds.Aurora);
            if (!owned) wearAurora = false;
            if (owned || previewAurora)
            {
                DrawAurora(new Vector2(x+252,y+90));
                Text(new Rect(x,y+65,184,50),owned ? "Aurora owned" : "Shop preview",16,Mint,true);
            }
            else Text(new Rect(x,y+62,504,48),"India · Test store only",16,Mint,true);
            Text(new Rect(x,y+110,504,48),testEligible ? shop.Notice : "Test access paused. Saved items still work.",16,Gold);
            if (owned)
            {
                if (Button(new Rect(x,y+166,246,50),wearAurora ? "Remove Aurora" : "Equip Aurora"))
                    wearAurora = !wearAurora;
            }
            else Offer(x,y+166,StoreIds.Aurora,"Aurora",safe);
            Offer(x+258,y+166,StoreIds.AdFree,"Ad-free",safe);
            if (Button(new Rect(x,y+232,148,54),shop.Busy ? "Reconnect" : "Restore",false,safe))
            {
                if (shop.Busy) shop.Disconnect();
                if (shop.Ready) shop.Restore();
                else shop.Connect();
                return;
            }
            if (ads.CanShow(AdKind.Rewarded))
            {
                if (Button(new Rect(x+158,y+232,346,54),"Watch ad · Shop preview only",false,safe))
                    ads.TryShow(AdKind.Rewarded);
            }
            else if (Button(new Rect(x+158,y+232,346,54),"Browse equipment")) OpenShell(Shell.Equipment);
        }

        void Offer(float x,float y,string product,string title,bool safe)
        {
            string price = shop.Price(product);
            string label = shop.Owns(product) ? "Owned" : shop.Pending(product) ? "Pending" : price ?? "Unavailable";
            if (Button(new Rect(x,y,246,50),title+" · "+label,false,safe && price != null))
                selectedOffer = product;
        }
    }
}
