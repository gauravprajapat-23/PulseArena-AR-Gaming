using System;
using UnityEngine;

namespace PulseArena
{
    // Summaries for local debug trials only. Never record scene imagery, coordinates or serials.
    internal sealed class TrialLog
    {
        [Serializable]
        sealed class Sample
        {
            public string run, build, kind, reason;
            public int round, frames, elapsedMs, p95Ms, hits, attempts, pauses, thermal;
        }

        readonly Sample sample = new Sample();
        readonly int[] histogram = new int[501];
        double previous;
        public int Number => sample.round;

        public void Begin(LabRound game, int thermal)
        {
            sample.run = Guid.NewGuid().ToString("N");
            sample.build = (Application.buildGUID ?? string.Empty).Replace("-", "");
            sample.round = 0;
            Next();
            Write("start", game, thermal);
        }

        public void Next()
        {
            sample.round++;
            sample.frames = sample.pauses = 0;
            previous = -1;
            Array.Clear(histogram, 0, histogram.Length);
        }

        public void Frame(double now)
        {
            if (previous >= 0)
            {
                int dt = (int)Math.Round(1000 * (now - previous));
                if (dt >= 0 && dt <= 500)
                {
                    histogram[dt]++;
                    sample.frames++;
                }
            }
            previous = now;
        }

        public void Write(string kind, LabRound game, int thermal, string reason = "none")
        {
            if (!Debug.isDebugBuild || string.IsNullOrEmpty(sample.run)) return;
            if (kind == "pause") sample.pauses++;
            previous = -1;
            sample.kind = kind;
            sample.reason = reason;
            sample.thermal = thermal;
            sample.elapsedMs = (int)Math.Round((60 - game.SecondsLeft) * 1000);
            sample.hits = game.Hits;
            sample.attempts = game.Attempts;
            int threshold = (int)Math.Ceiling(sample.frames * .95);
            for (int i=0; i<histogram.Length; i++)
            {
                threshold -= histogram[i];
                if (threshold <= 0) { sample.p95Ms = i; break; }
            }
            Debug.Log("PulseLabG1 " + JsonUtility.ToJson(sample));
        }
    }
}
