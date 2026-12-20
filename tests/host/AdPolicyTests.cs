using System;
using System.Threading.Tasks;
using NUnit.Framework;

namespace PulseArena.Tests
{
    public sealed class AdPolicyTests
    {
        sealed class FakeAds : ILoadingAdProvider
        {
            public int Calls, Cancels, PresentChecks;
            public bool Accept = true, ThrowOnShow, ThrowOnPresent, ThrowOnCancel;
            public AdOutcome? Immediate;
            public Action<AdOutcome> Finish;

            public bool Show(AdKind kind, Action<AdOutcome> finish)
            {
                Calls++;
                Finish = finish;
                if (Immediate.HasValue) finish(Immediate.Value);
                if (ThrowOnShow) throw new InvalidOperationException();
                return Accept;
            }

            public void PresentIfLoaded()
            {
                PresentChecks++;
                if (ThrowOnPresent) throw new InvalidOperationException();
            }

            public void Cancel()
            {
                Cancels++;
                Finish(AdOutcome.Earned);
                if (ThrowOnCancel) throw new InvalidOperationException();
            }
        }

        FakeAds ads;
        AdPolicy policy;
        int previews;

        [SetUp]
        public void Start()
        {
            ads = new FakeAds();
            previews = 0;
            policy = new AdPolicy(ads, () => previews++);
        }

        void Tick(double now = 0, AdSurface surface = AdSurface.Shop, bool consent = true,
            bool eligible = true, string region = "IN", bool? adFree = false,
            bool rewarded = true, bool interstitial = true) =>
            policy.Update(now, surface, consent, eligible, region, adFree, rewarded, interstitial);

        void Matches(int offset = 0)
        {
            for (int i = 0; i < 3; i++) policy.RecordMatch("solo" + (offset + i));
        }

        [Test]
        public void DefaultsMissingProviderAndMissingRewardSuppressRequests()
        {
            Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
            policy = new AdPolicy(null, () => previews++);
            Tick();
            Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
            policy = new AdPolicy(ads, null);
            Tick();
            Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
            Assert.AreEqual(0, ads.Calls);
        }

        [TestCase(false, true, "IN", false, true)]
        [TestCase(true, false, "IN", false, true)]
        [TestCase(true, true, "US", false, true)]
        [TestCase(true, true, null, false, true)]
        [TestCase(true, true, "IN", true, true)]
        [TestCase(true, true, "IN", null, true)]
        [TestCase(true, true, "IN", false, false)]
        public void BothPlacementsFailClosed(bool consent, bool eligible, string region, bool? adFree, bool enabled)
        {
            Matches();
            foreach (var surface in new[] { AdSurface.Shop, AdSurface.BetweenMatches })
            {
                Tick(0, surface, consent, eligible, region, adFree, enabled, enabled);
                Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
                Assert.IsFalse(policy.TryShow(AdKind.Interstitial));
            }
            Assert.AreEqual(0, ads.Calls);
        }

        [Test]
        public void OnlyExplicitRequestsOnAllowedSurfacesAreAccepted()
        {
            Matches();
            Tick(surface: AdSurface.Blocked);
            Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
            Assert.IsFalse(policy.TryShow(AdKind.Interstitial));
            Tick(surface: (AdSurface)45);
            Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
            Tick(interstitial: false);
            Assert.IsTrue(policy.CanShow(AdKind.Rewarded));
            Assert.IsFalse(policy.TryShow(AdKind.Interstitial));
            Tick(surface: AdSurface.BetweenMatches, rewarded: false);
            Assert.IsFalse(policy.TryShow((AdKind)45));
            Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
            Assert.IsTrue(policy.CanShow(AdKind.Interstitial));
            Assert.AreEqual(0, ads.Calls);
        }

        [Test]
        public void InterstitialNeedsThreeNewDistinctMatchesAndFreshResults()
        {
            Tick(surface: AdSurface.BetweenMatches);
            policy.RecordMatch(null);
            policy.RecordMatch(" ");
            policy.RecordMatch("solo0");
            policy.RecordMatch("solo1");
            policy.RecordMatch("solo0");
            Assert.IsFalse(policy.TryShow(AdKind.Interstitial));
            policy.RecordMatch("solo2");
            Assert.IsTrue(policy.CanShow(AdKind.Interstitial));
            Tick(surface: AdSurface.Blocked);
            Tick(surface: AdSurface.BetweenMatches);
            Matches();
            Assert.IsFalse(policy.TryShow(AdKind.Interstitial));
            policy.RecordMatch("solo3");
            Assert.IsTrue(policy.TryShow(AdKind.Interstitial));
            ads.Finish(AdOutcome.Earned);
            Tick(surface: AdSurface.BetweenMatches);
            Assert.AreEqual(0, previews);
            Tick(120, AdSurface.BetweenMatches);
            Matches(3);
            Assert.IsFalse(policy.TryShow(AdKind.Interstitial));
            policy.RecordMatch("solo6");
            Assert.IsTrue(policy.TryShow(AdKind.Interstitial));
            ads.Finish(AdOutcome.Closed);
            Tick(121, AdSurface.BetweenMatches);
            Matches(7);
            Tick(241, AdSurface.BetweenMatches);
            Assert.IsFalse(policy.TryShow(AdKind.Interstitial));
            Assert.AreEqual(2, ads.Calls);
        }

        [Test]
        public void OnlyFirstCompletionCountsAfterRecheckingAndCooldownIsShared()
        {
            Tick();
            Assert.IsTrue(policy.TryShow(AdKind.Rewarded));
            Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
            Assert.IsTrue(policy.Showing);
            Task.Run(() => ads.Finish(AdOutcome.Earned)).Wait();
            ads.Finish(AdOutcome.Closed);
            Assert.AreEqual(0, previews);
            Tick(5);
            ads.Finish(AdOutcome.Earned);
            Tick(6);
            Assert.AreEqual(1, previews);
            Assert.IsFalse(policy.Showing);
            Matches();
            Tick(124.99, AdSurface.BetweenMatches);
            Assert.IsFalse(policy.TryShow(AdKind.Interstitial));
            Tick(125, AdSurface.BetweenMatches);
            Assert.IsTrue(policy.TryShow(AdKind.Interstitial));
        }

        [Test]
        public void DeclineOrFailureCannotEarnAndOldCallbacksCannotSettleNewRequests()
        {
            Tick();
            policy.TryShow(AdKind.Rewarded);
            var stale = ads.Finish;
            stale(AdOutcome.Closed);
            stale(AdOutcome.Earned);
            Tick();
            Tick(120);
            Assert.IsTrue(policy.TryShow(AdKind.Rewarded));
            stale(AdOutcome.Earned);
            Tick(121);
            Assert.IsTrue(policy.Showing);
            ads.Finish(AdOutcome.Failed);
            Tick(122);
            Assert.IsFalse(policy.Showing);
            Assert.AreEqual(0, previews);
        }

        [Test]
        public void SynchronousCompletionsCannotBypassSessionCapOrReset()
        {
            ads.Immediate = AdOutcome.Earned;
            for (int i = 0; i < 3; i++)
            {
                Tick(i * 120);
                Assert.IsTrue(policy.TryShow(AdKind.Rewarded));
                Assert.AreEqual(i, previews);
                Tick(i * 120);
            }
            policy.ResetGuest();
            Tick(360);
            Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
            Assert.AreEqual(3, previews);
        }

        [TestCase("consent")]
        [TestCase("eligibility")]
        [TestCase("region")]
        [TestCase("entitlement")]
        [TestCase("flag")]
        [TestCase("blocked")]
        [TestCase("reset")]
        [TestCase("timeout")]
        [TestCase("rollback")]
        [TestCase("invalid")]
        public void InvalidationWinsOverQueuedAndLateRewards(string reason)
        {
            Tick(1);
            Assert.IsTrue(policy.TryShow(AdKind.Rewarded));
            ads.Finish(AdOutcome.Earned);
            switch (reason)
            {
                case "consent": Tick(2, consent: false); break;
                case "eligibility": Tick(2, eligible: false); break;
                case "region": Tick(2, region: ""); break;
                case "entitlement": Tick(2, adFree: true); break;
                case "flag": Tick(2, rewarded: false); break;
                case "blocked": Tick(2, AdSurface.Blocked); break;
                case "reset": policy.ResetGuest(); break;
                case "timeout": Tick(121); break;
                case "rollback": Tick(0); break;
                case "invalid": Tick(double.NaN); break;
            }
            ads.Finish(AdOutcome.Earned);
            Tick(300);
            Assert.IsFalse(policy.Showing);
            Assert.AreEqual(1, ads.Cancels);
            Assert.AreEqual(0, previews);
        }

        [Test]
        public void ADelayedInterstitialCannotPresentAfterEnteringGameplay()
        {
            Matches();
            Tick(surface: AdSurface.BetweenMatches);
            Assert.IsTrue(policy.TryShow(AdKind.Interstitial));
            Tick(1, AdSurface.BetweenMatches);
            Assert.AreEqual(1, ads.PresentChecks);
            Tick(2, AdSurface.Blocked);
            Tick(3, AdSurface.BetweenMatches);
            Assert.AreEqual(1, ads.PresentChecks);
            Assert.AreEqual(1, ads.Cancels);
            Assert.IsFalse(policy.Showing);
        }

        [TestCase("decline")]
        [TestCase("show")]
        [TestCase("present")]
        public void ProviderFailuresAreContainedAndThrottled(string stage)
        {
            ads.ThrowOnCancel = true;
            ads.ThrowOnShow = stage == "show";
            ads.ThrowOnPresent = stage == "present";
            ads.Accept = stage != "decline";
            if (!ads.ThrowOnPresent) ads.Immediate = AdOutcome.Earned;
            Tick();
            Assert.AreEqual(ads.ThrowOnPresent, policy.TryShow(AdKind.Rewarded));
            Tick(1);
            Assert.IsFalse(policy.Showing);
            Assert.IsFalse(policy.TryShow(AdKind.Rewarded));
            Assert.AreEqual(1, ads.Cancels);
            Assert.AreEqual(0, previews);
        }
    }
}
