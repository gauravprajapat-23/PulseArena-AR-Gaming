#if PULSE_ARENA_TEST_ADS && UNITY_ANDROID && DEVELOPMENT_BUILD
using System;
using GoogleMobileAds.Api;
using GoogleMobileAds.Common;

namespace PulseArena
{
    // Optional sample only. The consent-aware host must initialize the SDK first.
    internal sealed class GoogleTestAdProvider : ILoadingAdProvider
    {
        const string RewardedUnit = "ca-app-pub-3940256099942544/5224354917";
        const string InterstitialUnit = "ca-app-pub-3940256099942544/1033173712";
        Action<AdOutcome> active;
        Action present, destroy;

        public bool Show(AdKind kind, Action<AdOutcome> finish)
        {
            if (active != null || finish == null) return false;
            active = finish;
            if (kind == AdKind.Rewarded)
            {
                RewardedAd.Load(RewardedUnit, new AdRequest(), (ad, error) =>
                    MobileAdsEventExecutor.ExecuteInUpdate(() =>
                    {
                        if (active != finish) { ad?.Destroy(); return; }
                        if (ad != null) destroy = ad.Destroy;
                        if (error != null || ad == null) { Complete(finish, AdOutcome.Failed); return; }
                        bool earned = false;
                        ad.OnAdFullScreenContentClosed += () => MobileAdsEventExecutor.ExecuteInUpdate(
                            () => Complete(finish, earned ? AdOutcome.Earned : AdOutcome.Closed));
                        ad.OnAdFullScreenContentFailed += _ => MobileAdsEventExecutor.ExecuteInUpdate(
                            () => Complete(finish, AdOutcome.Failed));
                        present = () =>
                        {
                            if (!ad.CanShowAd()) { Complete(finish, AdOutcome.Failed); return; }
                            ad.Show(_ => MobileAdsEventExecutor.ExecuteInUpdate(() => earned = true));
                        };
                    }));
            }
            else if (kind == AdKind.Interstitial)
            {
                InterstitialAd.Load(InterstitialUnit, new AdRequest(), (ad, error) =>
                    MobileAdsEventExecutor.ExecuteInUpdate(() =>
                    {
                        if (active != finish) { ad?.Destroy(); return; }
                        if (ad != null) destroy = ad.Destroy;
                        if (error != null || ad == null) { Complete(finish, AdOutcome.Failed); return; }
                        ad.OnAdFullScreenContentClosed += () => MobileAdsEventExecutor.ExecuteInUpdate(
                            () => Complete(finish, AdOutcome.Closed));
                        ad.OnAdFullScreenContentFailed += _ => MobileAdsEventExecutor.ExecuteInUpdate(
                            () => Complete(finish, AdOutcome.Failed));
                        present = () =>
                        {
                            if (!ad.CanShowAd()) { Complete(finish, AdOutcome.Failed); return; }
                            ad.Show();
                        };
                    }));
            }
            else { active = null; return false; }
            return true;
        }

        // Only called from AdPolicy.Update after checking the latest context.
        public void PresentIfLoaded()
        {
            var show = present;
            present = null;
            show?.Invoke();
        }

        void Complete(Action<AdOutcome> request, AdOutcome result)
        {
            if (active != request) return;
            Cancel();
            request(result);
        }

        public void Cancel()
        {
            active = null;
            present = null;
            var release = destroy;
            destroy = null;
            release?.Invoke();
        }
    }
}
#endif
