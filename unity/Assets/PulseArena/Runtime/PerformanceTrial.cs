using System;
using UnityEngine;

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        // Unimplemented partial calls (including argument evaluation) disappear in normal builds.
        partial void ProfileInput(double now,int score);
        partial void ProfileRepaint();
        partial void BreakProfile();

#if (DEVELOPMENT_BUILD && PULSE_ARENA_PROFILE) || PULSE_ARENA_HOST
        PerformanceTrial profile;

        void LateUpdate()
        {
            if (!Debug.isDebugBuild) return;
            bool network = placed && lan != null && lan.CanPlay && !lan.IsHost;
            bool solo = runActive && !Defending && screen == ScreenState.Active;
            if (!room || !room.IsTracking || (!network && !solo))
            {
                BreakProfile();
                return;
            }
            int players = network ? lan.Count : 1;
            int scenario = network ? (int)lan.Mode+1 : 0;
            if (profile == null || !profile.Matches(scenario,players))
                profile = new PerformanceTrial(scenario,players,LogProfile);
            profile.Frame(Now,room.ThermalStatus,network ? lan.Score(lan.Self) : -1);
        }

        partial void BreakProfile() => profile?.Break(room ? room.ThermalStatus : -1);
        partial void ProfileInput(double now,int score) => profile?.Input(now,score);
        partial void ProfileRepaint()
        {
            if (profile != null && Event.current.type == EventType.Repaint && screen == ScreenState.Active)
                profile.Repaint(Now);
        }

        static void LogProfile(PerformanceTrial.Minute sample)
        {
#if UNITY_ANDROID && !UNITY_EDITOR && !PULSE_ARENA_HOST
            try
            {
                using var debug = new AndroidJavaClass("android.os.Debug");
                sample.pssKb = debug.CallStatic<long>("getPss");
            }
            catch (AndroidJavaException) { /* Unavailable stays explicit. */ }
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var filter = new AndroidJavaObject("android.content.IntentFilter","android.intent.action.BATTERY_CHANGED");
                using var intent = activity.Call<AndroidJavaObject>("registerReceiver",null,filter);
                if (intent != null) sample.batteryRaw = intent.Call<int>("getIntExtra","temperature",int.MinValue);
            }
            catch (AndroidJavaException) { /* Optional battery reading. */ }
#endif
            Debug.Log("PulseProfile "+JsonUtility.ToJson(sample));
        }
#endif
    }

#if (DEVELOPMENT_BUILD && PULSE_ARENA_PROFILE) || PULSE_ARENA_HOST
    // Accumulate active play only. Keep a separate distribution for each minute
    // and a cumulative response distribution for this one scenario.
    internal sealed class PerformanceTrial
    {
        [Serializable]
        internal sealed class Minute
        {
            public string build, run;
            public int scenario, players, minute, frames, elapsedMs, frameP95Ms;
            public int responses, responseP95Ms, lost, breaks, peakThermal, outstanding;
            public int batteryRaw = int.MinValue;
            public long pssKb = -1;
        }

        sealed class Distribution
        {
            readonly int[] bins = new int[2002];
            public int Count { get; private set; }
            public void Add(double seconds)
            {
                // Last bin includes all stalls longer than two seconds.
                int ms = (int)Math.Min(2001,Math.Ceiling(seconds*1000-1e-7));
                bins[Math.Max(0,ms)]++;
                Count++;
            }
            public int P95()
            {
                if (Count == 0) return -1;
                int rank = (Count*95+99)/100;
                for (int i=0;i<bins.Length;i++) if ((rank -= bins[i]) <= 0) return i;
                return -1;
            }
            public void Reset() { Count = 0; Array.Clear(bins,0,bins.Length); }
        }

        readonly string run = Guid.NewGuid().ToString("N");
        readonly int scenario, players;
        readonly Action<Minute> write;
        readonly Distribution frames = new Distribution(), responses = new Distribution();
        double previous = -1, elapsed, pending = -1;
        int minute, breaks, lost, priorScore, peak = -1;

        public PerformanceTrial(int scenario,int players,Action<Minute> write)
        { this.scenario = scenario; this.players = players; this.write = write; }

        public bool Matches(int mode,int seats) => scenario == mode && players == seats;

        public void Input(double now,int score)
        {
            if (minute >= 15 || previous < 0 || (scenario == 0) != (score < 0)) return;
            // Two overlapping requests make a later score change ambiguous.
            // Exclude both instead of timing the older echo against a newer tap.
            if (pending >= 0)
            {
                lost += 2;
                pending = -1;
                return;
            }
            priorScore = score;
            pending = now;
        }

        public void Repaint(double now)
        {
            if (scenario == 0) Resolve(now);
        }

        void Resolve(double now)
        {
            if (pending < 0) return;
            if (now >= pending) responses.Add(now-pending);
            else lost++;
            pending = -1;
        }

        public void Break(int thermal)
        {
            if (previous < 0) return;
            peak = Math.Max(peak,thermal);
            breaks++;
            if (pending >= 0) lost++;
            pending = previous = -1;
        }

        public void Frame(double now,int thermal,int score)
        {
            if (minute >= 15) return;
            if (now < previous || double.IsNaN(now) || double.IsInfinity(now))
            { Break(thermal); return; }
            peak = Math.Max(peak,thermal);
            if (previous < 0) { previous = now; return; }
            if (scenario != 0 && pending >= 0 && score > priorScore) Resolve(now);
            elapsed += now-previous;
            frames.Add(now-previous);
            previous = now;
            if (elapsed < 60-1e-7) return;
            write(new Minute {
                run=run, build=(Application.buildGUID ?? "").Replace("-",""),
                scenario=scenario, players=players, minute=++minute, frames=frames.Count,
                elapsedMs=(int)Math.Round(elapsed*1000), frameP95Ms=frames.P95(),
                responses=responses.Count, responseP95Ms=responses.P95(), lost=lost,
                breaks=breaks, peakThermal=peak, outstanding=pending >= 0 ? 1 : 0
            });
            frames.Reset();
            peak = -1;
            elapsed = breaks = 0;
        }
    }
#endif
}
