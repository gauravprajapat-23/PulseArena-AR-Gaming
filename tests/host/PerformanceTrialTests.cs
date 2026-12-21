using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        [Test]
        public void DebugProfileSpansReplaysWithoutCountingResultsTime()
        {
            bool debug = Debug.isDebugBuild;
            try
            {
                Debug.isDebugBuild = true;
                Debug.Messages.Clear();
                Tap("I’m 18+ and ready");
                Place();
                void Frame()
                {
                    Advance();
                    HostScene.Invoke(game,"LateUpdate");
                }
                Frame();
                Tap("Pulse");
                for (int i=0;i<601;i++) Frame();
                Expect("Saved locally");
                Assert.False(Debug.Messages.Any(s => s.StartsWith("PulseProfile ")));
                Time.realtimeSinceStartupAsDouble += 90;
                Tap("Play again");
                Place();
                for (int i=0;i<12;i++) Frame();
                const string prefix = "PulseProfile ";
                string line = Debug.Messages.Single(s => s.StartsWith(prefix));
                using var doc = JsonDocument.Parse(line.Substring(prefix.Length));
                var minute = doc.RootElement;
                Assert.AreEqual(1,minute.GetProperty("responses").GetInt32());
                Assert.AreEqual(1,minute.GetProperty("breaks").GetInt32());
                Assert.AreEqual(600,minute.GetProperty("frames").GetInt32());
                Assert.AreEqual(60000,minute.GetProperty("elapsedMs").GetInt32());
                Assert.False(line.Contains(PlayerPrefs.GetString("guestId")));
                Assert.False(line.Contains(root));
            }
            finally { Debug.isDebugBuild = debug; Debug.Messages.Clear(); }
        }
    }

    public sealed class PerformanceTrialTests
    {
        [Test]
        public void FifteenActiveMinutesKeepMinuteAndCumulativeDistributionsSeparate()
        {
            var samples = new List<PerformanceTrial.Minute>();
            var trial = new PerformanceTrial(0,1,samples.Add);
            trial.Frame(0,0,-1);
            for (int i=1;i<=16*1800;i++)
            {
                double now = i/30.0;
                trial.Frame(now,i == 10 ? 2 : 0,-1);
                if (i%60 == 1)
                {
                    trial.Input(now,-1);
                    trial.Repaint(now+.021);
                    trial.Repaint(now+.1);
                }
            }
            Assert.AreEqual(15,samples.Count);
            for (int i=0;i<samples.Count;i++)
            {
                var row = samples[i];
                Assert.AreEqual(i+1,row.minute);
                Assert.AreEqual(1800,row.frames);
                Assert.AreEqual(60000,row.elapsedMs);
                Assert.AreEqual(34,row.frameP95Ms);
                Assert.AreEqual(30*(i+1),row.responses);
                Assert.AreEqual(21,row.responseP95Ms);
                Assert.AreEqual(i == 0 ? 2 : 0,row.peakThermal);
                Assert.AreEqual(samples[0].run,row.run);
                Assert.AreEqual(-1,row.pssKb);
            }
        }

        [Test]
        public void NetworkMeasuresOnlyLocalScoreConfirmationAndKeepsLongStalls()
        {
            PerformanceTrial.Minute result = null;
            var trial = new PerformanceTrial(3,3,s => result=s);
            Assert.False(trial.Matches(3,2));
            Assert.False(trial.Matches(2,3));
            trial.Frame(0,0,0);
            for (int i=0;i<100;i++)
            {
                double now=i*.5;
                trial.Input(now,i*100);
                trial.Repaint(now+.004);
                trial.Frame(now+.04,0,i*100);
                trial.Frame(now+(i<94?.18:.22),0,(i+1)*100);
            }
            trial.Input(50,10000);
            trial.Frame(51,1,10000);
            trial.Break(3);
            trial.Break(0);
            trial.Frame(151,0,10000);
            trial.Frame(160,0,10000);
            Assert.AreEqual(100,result.responses);
            Assert.AreEqual(220,result.responseP95Ms);
            Assert.AreEqual(1,result.lost);
            Assert.AreEqual(1,result.breaks);
            Assert.AreEqual(3,result.peakThermal);
            Assert.AreEqual(60000,result.elapsedMs);
            Assert.AreEqual(202,result.frames);
        }

        [Test]
        public void OverlappingRequestsNeverShortenTheMeasuredEcho()
        {
            PerformanceTrial.Minute result = null;
            var trial = new PerformanceTrial(1,2,s => result=s);
            trial.Frame(0,0,0);
            trial.Input(0,0);
            trial.Input(.4,0);
            trial.Frame(.42,0,100);
            trial.Input(59.99,100);
            trial.Frame(60,0,100);
            Assert.AreEqual(0,result.responses);
            Assert.AreEqual(2,result.lost);
            Assert.AreEqual(1,result.outstanding);
        }

        [Test]
        public void MissingFramesOrClockRollbackNeverImproveResponseTime()
        {
            PerformanceTrial.Minute result = null;
            var trial = new PerformanceTrial(0,1,s => result=s);
            trial.Frame(10,-1,-1);
            trial.Input(10,-1);
            trial.Frame(9,-1,-1);
            trial.Repaint(11);
            trial.Frame(12,-1,-1);
            trial.Frame(72,-1,-1);
            Assert.AreEqual(1,result.lost);
            Assert.AreEqual(1,result.frames);
            Assert.AreEqual(2001,result.frameP95Ms);
            Assert.AreEqual(-1,result.responseP95Ms);
            Assert.AreEqual(-1,result.peakThermal);
        }
    }
}
