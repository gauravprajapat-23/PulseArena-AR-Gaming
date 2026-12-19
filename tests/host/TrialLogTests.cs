using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    [NonParallelizable]
    public sealed class TrialLogTests
    {
        [SetUp]
        public void Reset()
        {
            Debug.Messages.Clear();
            Debug.isDebugBuild = true;
        }

        static JsonElement Latest()
        {
            const string prefix = "PulseLabG1 ";
            var message = Debug.Messages.Last();
            StringAssert.StartsWith(prefix, message);
            using var data = JsonDocument.Parse(message.Substring(prefix.Length));
            return data.RootElement.Clone();
        }

        [Test]
        public void ThreeRoundsShareAnIdAndResetMetrics()
        {
            var round = new LabRound();
            var trial = new TrialLog();
            trial.Begin(round, -1);
            var start = Latest();
            Assert.AreEqual("start", start.GetProperty("kind").GetString());
            Assert.AreEqual(32, start.GetProperty("build").GetString().Length);
            for (int i = 1; i <= 3; i++)
            {
                if (i > 1)
                {
                    round.Reset();
                    trial.Next();
                }
                int time = 100 * i;
                Assert.IsTrue(round.Start(time));
                trial.Write("placed", round, 1);
                Assert.Zero(Latest().GetProperty("frames").GetInt32());
                Assert.Greater(round.Pulse(round.TargetId, true, time), 0);
                for (int frame = 0; frame <= 1800; ++frame)
                {
                    double now = time + frame/30.0;
                    round.Tick(now);
                    trial.Frame(now);
                }
                trial.Write("round", round, 2);
                var end = Latest();
                Assert.AreEqual(start.GetProperty("run").GetString(), end.GetProperty("run").GetString());
                Assert.AreEqual(i, end.GetProperty("round").GetInt32());
                Assert.AreEqual(60000, end.GetProperty("elapsedMs").GetInt32());
                Assert.AreEqual(1800, end.GetProperty("frames").GetInt32());
                Assert.AreEqual(33, end.GetProperty("p95Ms").GetInt32());
                Assert.AreEqual(1, end.GetProperty("hits").GetInt32());
            }
            Assert.AreEqual(7, Debug.Messages.Count);
        }

        [Test]
        public void RecalibrationExcludesPausedTimeFromNearestRank()
        {
            var round = new LabRound();
            var trial = new TrialLog();
            trial.Begin(round, 0);
            round.Start(0);
            trial.Write("placed", round, 0);
            for (int i = 0; i <= 19; i++) trial.Frame(i * .02);
            round.Tick(.38);
            round.Pause();
            trial.Write("pause", round, 0, "tracking");
            round.Start(10);
            trial.Write("placed", round, 0);
            trial.Frame(10);
            trial.Frame(10.1);
            round.Tick(10.1);
            round.Pause();
            trial.Write("pause", round, 3, "thermal");
            var result = Latest();
            Assert.AreEqual(2, result.GetProperty("pauses").GetInt32());
            Assert.AreEqual(20, result.GetProperty("frames").GetInt32());
            Assert.AreEqual(20, result.GetProperty("p95Ms").GetInt32());
            Assert.AreEqual(480, result.GetProperty("elapsedMs").GetInt32());
        }

        [Test]
        public void NoTrialMessagesInReleaseMode()
        {
            Debug.isDebugBuild = false;
            var trial = new TrialLog();
            var round = new LabRound();
            trial.Begin(round, 0);
            trial.Write("placed", round, 0);
            trial.Write("exit", round, 0, "exit");
            Assert.IsEmpty(Debug.Messages);
        }
    }
}
