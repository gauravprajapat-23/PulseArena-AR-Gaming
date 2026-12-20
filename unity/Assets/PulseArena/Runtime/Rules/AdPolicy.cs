using System;
using System.Collections.Generic;

namespace PulseArena
{
    internal enum AdSurface { Blocked, Shop, BetweenMatches }
    internal enum AdKind { Rewarded, Interstitial }
    internal enum AdOutcome { Earned, Closed, Failed }

    internal interface IAdProvider
    {
        bool Show(AdKind kind, Action<AdOutcome> finish);
        void Cancel();
    }

    // Providers that load asynchronously must wait for a fresh policy check to present.
    internal interface ILoadingAdProvider : IAdProvider
    {
        void PresentIfLoaded();
    }

    internal sealed class AdPolicy
    {
        const int RewardedCap = 3, InterstitialCap = 2, MatchesPerBreak = 3;
        const double CooldownSeconds = 120, TimeoutSeconds = 120;

        // Each callback writes only its own request. The app consumes the first
        // terminal result on the main thread, after refreshing consent and context.
        sealed class Request
        {
            public readonly AdKind Kind;
            public readonly double Started;
            AdOutcome? outcome;

            public Request(AdKind kind, double now) { Kind = kind; Started = now; }
            public void Finish(AdOutcome value) { lock (this) outcome ??= value; }
            public AdOutcome? Result { get { lock (this) return outcome; } }
        }

        IAdProvider provider;
        readonly Action grantPreview;
        readonly HashSet<string> matches = new HashSet<string>(StringComparer.Ordinal);
        Request current;
        AdSurface surface;
        bool rewarded, interstitial, freshResult;
        int rewardedCount, interstitialCount, matchesSinceBreak;
        double clock, nextAllowed;

        public AdPolicy(IAdProvider provider, Action grantPreview)
        {
            this.provider = provider;
            this.grantPreview = grantPreview;
        }

        public bool Showing => current != null;

        public void RecordMatch(string matchId)
        {
            if (provider == null || interstitialCount >= InterstitialCap ||
                string.IsNullOrWhiteSpace(matchId) || !matches.Add(matchId)) return;
            matchesSinceBreak++;
            freshResult = true;
        }

        public void Update(double now, AdSurface surface, bool consent, bool eligible,
            string region, bool? adFree, bool rewardedEnabled, bool interstitialEnabled)
        {
            bool validTime = !double.IsNaN(now) && !double.IsInfinity(now) && now >= clock;
            if (validTime) clock = now;
            if (this.surface == AdSurface.BetweenMatches && surface != this.surface)
                freshResult = false;
            this.surface = surface;
            bool allowed = validTime && consent && eligible && region == "IN" && adFree == false;
            rewarded = allowed && rewardedEnabled && surface == AdSurface.Shop && grantPreview != null;
            interstitial = allowed && interstitialEnabled && surface == AdSurface.BetweenMatches;

            var request = current;
            if (request == null) return;
            if (!Allowed(request.Kind) || clock - request.Started >= TimeoutSeconds)
            {
                Cancel();
                return;
            }

            if (request.Result == null && provider is ILoadingAdProvider loading)
            {
                try { loading.PresentIfLoaded(); }
                catch (Exception) { Cancel(); return; }
            }
            var outcome = request.Result;
            if (current != request || outcome == null) return;
            current = null;
            nextAllowed = clock + CooldownSeconds;
            if (request.Kind == AdKind.Rewarded && outcome == AdOutcome.Earned)
                grantPreview();
        }

        bool Allowed(AdKind kind) =>
            kind == AdKind.Rewarded ? rewarded : kind == AdKind.Interstitial && interstitial;

        public bool CanShow(AdKind kind)
        {
            if (provider == null || Showing || !Allowed(kind) || clock < nextAllowed) return false;
            return kind == AdKind.Rewarded ? rewardedCount < RewardedCap :
                interstitialCount < InterstitialCap && freshResult && matchesSinceBreak >= MatchesPerBreak;
        }

        public bool TryShow(AdKind kind)
        {
            if (!CanShow(kind)) return false;
            // Count attempts, including failures, to prevent retry loops.
            if (kind == AdKind.Rewarded) rewardedCount++;
            else
            {
                interstitialCount++;
                matchesSinceBreak = 0;
                freshResult = false;
            }
            var request = current = new Request(kind, clock);
            try
            {
                if (provider.Show(kind, request.Finish)) return current == request;
            }
            catch (Exception) { /* An unavailable provider must leave play accessible. */ }
            Cancel();
            return false;
        }

        void Cancel()
        {
            if (!Showing) return;
            current = null;
            nextAllowed = clock + CooldownSeconds;
            try { provider.Cancel(); }
            catch (Exception) { /* The request has already been invalidated. */ }
        }

        public void ChangeProvider(IAdProvider next)
        {
            ResetGuest();
            provider = next;
        }

        public void ResetGuest()
        {
            rewarded = interstitial = freshResult = false;
            matches.Clear();
            matchesSinceBreak = 0;
            Cancel();
        }
    }
}
