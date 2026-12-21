using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        void TestStore(ShopFixture api,bool consent = true)
        {
            ReturnHome();
            Assert.IsTrue(game.ConfigureSandbox(api,api,api.PublicKey,api,"IN",true,consent));
            Assert.IsFalse(room.IsRunning);
            Tap("Shop");
        }

        [Test]
        public void ShopIsDisabledByDefaultAndRejectsUnapprovedMarketOrContext()
        {
            using var api = new ShopFixture();
            Assert.False(game.ConfigureSandbox(api,api,api.PublicKey,api,"IN",true,true));
            ReturnHome();
            Assert.False(game.ConfigureSandbox(api,api,api.PublicKey,api,"US",true,true));
            Assert.False(game.ConfigureSandbox(api,api,api.PublicKey,api,"IN",false,true));
            Tap("Shop");
            Expect("Purchases unavailable");
            Assert.Zero(api.Connects);
            Assert.Zero(api.AdRequests);
        }

        [Test]
        public void EligibilityWithdrawalClosesCheckoutAndPreventsReconnect()
        {
            using var api = new ShopFixture();
            TestStore(api);
            Tap("Aurora · ₹99");
            Expect("Test buy ₹99");
            game.UpdateAdPermission(false,true);
            Draw();
            Assert.False(GUI.Labels.ContainsKey("Test buy ₹99"));
            Assert.False(GUI.Labels.ContainsKey("Watch ad · Shop preview only"));
            Tap("Restore");
            Tap("Back");
            Tap("Shop");
            Assert.AreEqual(1,api.Connects);
            Assert.Zero(api.Buys);
            game.UpdateAdPermission(true,false);
            Draw();
            Tap("Restore");
            Expect("Aurora · ₹99");
            Assert.AreEqual(2,api.Connects);
            Assert.False(GUI.Labels.ContainsKey("Watch ad · Shop preview only"));
        }

        [Test]
        public void EligibilityWithdrawalInvalidatesOldPaymentCallbacksButKeepsSavedAccess()
        {
            using var api = new ShopFixture();
            TestStore(api);
            api.Send(ShopFixture.Order());
            game.UpdateAdPermission(false,false);
            api.Send(ShopFixture.Order(StoreIds.AdFree));
            Draw();
            Expect("Equip Aurora");
            Assert.AreEqual(1,api.Confirms);
            Assert.IsFalse(File.Exists(Path.Combine(root,StoreIds.AdFree+".test-grant")));
        }

        [Test]
        public void OfferDetailRequiresConfirmationAndHandlesCancellation()
        {
            using var api = new ShopFixture();
            TestStore(api);
            Tap("Aurora · ₹99");
            Expect("Cosmetic only");
            Tap("Cancel");
            Assert.Zero(api.Buys);
            Tap("Aurora · ₹99");
            Tap("Test buy ₹99");
            Assert.AreEqual(StoreIds.Aurora,api.Selected);
            api.Send(ShopFixture.Order(StoreIds.Aurora,PurchaseState.Cancelled));
            Draw();
            Expect("Purchase cancelled");
            Expect("Aurora · ₹99");
            Assert.IsEmpty(Directory.GetFiles(root,"*.test-grant"));
        }

        [Test]
        public void PaidCosmeticSurvivesOfflineRestartAndConfirmedResetClearsIt()
        {
            using var api = new ShopFixture();
            TestStore(api);
            Tap("Aurora · ₹99");
            Tap("Test buy ₹99");
            api.Send(ShopFixture.Order(StoreIds.Aurora,PurchaseState.Pending));
            Draw();
            Expect("Aurora · Pending");
            api.Send(ShopFixture.Order());
            Draw();
            Tap("Equip Aurora");
            Expect("Remove Aurora");
            Assert.AreEqual(0,ResultStore.Summarize(root).Credits);
            HostScene.Invoke(game,"OnDisable");
            api.Available = false;
            Open();
            TestStore(api);
            Expect("Offline");
            Expect("Equip Aurora");
            Tap("Back");
            Tap("Help & privacy");
            Tap("Reset data");
            Tap("Erase local data");
            api.Send(ShopFixture.Order());
            Assert.IsEmpty(Directory.GetFiles(root,"*.test-grant"));
            Assert.AreEqual(1,api.Confirms);
        }

        [Test]
        public void RewardedPreviewOnlyLastsForThisShopVisit()
        {
            using var api = new ShopFixture();
            TestStore(api,false);
            const string action = "Watch ad · Shop preview only";
            Assert.False(GUI.Labels.ContainsKey(action));
            game.UpdateAdPermission(true,true);
            Draw();
            Tap(action);
            api.AdResult(AdOutcome.Earned);
            Advance();
            Expect("Shop preview");
            Expect("Aurora · ₹99");
            Assert.IsEmpty(Directory.GetFiles(root,"*.test-grant"));
            Tap("Back");
            Tap("Shop");
            Assert.False(GUI.Labels.ContainsKey("Shop preview"));
            Assert.AreEqual(1,api.AdRequests);
        }

        [Test]
        public void PurchaseOfAdFreeStopsAdsIncludingQueuedReward()
        {
            using var api = new ShopFixture();
            TestStore(api);
            const string action = "Watch ad · Shop preview only";
            Tap(action);
            api.AdResult(AdOutcome.Earned);
            api.Send(ShopFixture.Order(StoreIds.AdFree));
            Advance();
            Expect("Ad-free · Owned");
            Assert.False(GUI.Labels.ContainsKey("Shop preview"));
            Time.realtimeSinceStartupAsDouble += 121;
            Advance();
            Assert.False(GUI.Labels.ContainsKey(action));
        }

        [Test]
        public void LostFocusCancelsLoadingAndLateCallbacksCannotGrantPreview()
        {
            using var api = new ShopFixture();
            TestStore(api);
            Tap("Watch ad · Shop preview only");
            HostScene.Invoke(game,"OnApplicationFocus",false);
            api.AdResult(AdOutcome.Earned);
            HostScene.Invoke(game,"OnApplicationFocus",true);
            Advance();
            Assert.False(GUI.Labels.ContainsKey("Shop preview"));
            Tap("Back");
            Tap("Screen practice");
            Assert.False(GUI.Labels.ContainsKey("Optional ad"));
        }

        [Test]
        public void SwitchingGuestsDropsThePreviousAdProvider()
        {
            using var api = new ShopFixture();
            TestStore(api);
            Tap("Back");
            Tap("Help & privacy");
            Tap("Reset data");
            Tap("Erase local data");
            Onboard();
            using var next = new ShopFixture();
            TestStore(next);
            Tap("Watch ad · Shop preview only");
            Assert.AreEqual(1,next.AdRequests);
            Assert.Zero(api.AdRequests);
        }

        [Test]
        public void BreakPlacementOnlyOnHomeAfterThreeCompletedSoloRounds()
        {
            using var api = new ShopFixture();
            TestStore(api);
            Tap("Back");
            Tap("Play Solo");
            Tap("Target Lab");
            Tap("I’m 18+ and ready");
            for (int i = 0; i < 3; i++)
            {
                if (i > 0) Tap("Play again");
                Place();
                Assert.False(GUI.Labels.ContainsKey("Optional ad"));
                Advance(601);
                Assert.False(GUI.Labels.ContainsKey("Optional ad"));
            }
            ReturnHome();
            Assert.AreEqual(0,api.AdRequests);
            Tap("Optional ad");
            Assert.False(room.IsRunning);
            Assert.AreEqual(1,api.AdRequests);
            api.AdResult(AdOutcome.Closed);
            Advance();
            Expect("Play Solo");
            Assert.False(GUI.Labels.ContainsKey("Optional ad"));
        }
    }
}
