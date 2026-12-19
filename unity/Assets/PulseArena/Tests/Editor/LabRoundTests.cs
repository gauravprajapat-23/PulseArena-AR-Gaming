using NUnit.Framework;

namespace PulseArena.Tests
{
    public sealed class LabRoundTests
    {
        static LabRound Playing(double start = 0)
        {
            var round = new LabRound();
            Assert.IsTrue(round.Start(start));
            return round;
        }

        static void Advance(LabRound round, int fromMs, int toMs, int stepMs = 100)
        {
            for (int ms = fromMs + stepMs; ms < toMs; ms += stepMs)
                round.Tick(ms / 1000.0);
            round.Tick(toMs / 1000.0);
        }

        [Test]
        public void FreshRoundWaitsForPlacement()
        {
            var r = new LabRound();
            Assert.AreEqual(LabPhase.Ready, r.Phase);
            Assert.IsFalse(r.CanPulse);
            Assert.AreEqual(-1, r.Pulse(r.TargetId, true, 0));
            Assert.AreEqual(0, r.Attempts);
            Assert.AreEqual(100, r.Energy);
            Assert.AreEqual(60, r.SecondsLeft);
            Assert.IsTrue(r.Start(2));
            Assert.IsFalse(r.Start(2.5));
            r.Tick(2.5);
            Assert.AreEqual(59.5, r.SecondsLeft);
        }

        [Test]
        public void DuplicateAndDebouncedInputsHaveNoScoreOrEnergyEffect()
        {
            var r = Playing(4.2);
            long first = r.TargetId;
            Assert.AreEqual(100, r.Pulse(first, true, 4.2));
            Assert.AreEqual(-1, r.Pulse(r.TargetId, true, 4.599999));
            Assert.AreEqual(-1, r.Pulse(first, true, 4.6));
            Assert.AreEqual(125, r.Pulse(r.TargetId, true, 4.6));
            Assert.AreEqual(225, r.Score);
            Assert.AreEqual(2, r.Attempts);
            Assert.AreEqual(80, r.Energy);
        }

        [Test]
        public void StreakIsCappedAndMissResetsItWithoutMovingTheTarget()
        {
            var r = Playing();
            int[] points = {100, 125, 150, 175, 200, 200};
            for (int i = 0; i < points.Length; i++)
                Assert.AreEqual(points[i], r.Pulse(r.TargetId, true, i * .4));

            LabPoint oldSlot = r.Offset;
            long oldId = r.TargetId;
            Assert.AreEqual(0, r.Pulse(oldId, false, 2.4));
            Assert.AreEqual(oldSlot, r.Offset);
            Assert.AreEqual(0, r.Streak);
            Assert.AreEqual(-1, r.Pulse(oldId, false, 2.8));
            Assert.AreEqual(100, r.Pulse(r.TargetId, true, 2.8));
            Assert.AreEqual(7, r.Hits);
            Assert.AreEqual(8, r.Attempts);
            Assert.AreEqual(1050, r.Score);
        }

        [Test]
        public void EnergyRecoversOnlyAfterTheDelayAndCapsAtFull()
        {
            var r = Playing();
            for (int i = 0; i < 10; i++)
                Assert.AreEqual(0, r.Pulse(r.TargetId, false, i * .4));
            Assert.AreEqual(0, r.Energy);
            Advance(r, 3600, 5100);
            Assert.AreEqual(-1, r.Pulse(r.TargetId, true, 5.1));
            Assert.AreEqual(10, r.Attempts);
            Assert.AreEqual(0, r.Energy);
            Advance(r, 5100, 6100);
            Assert.AreEqual(15, r.Energy);
            Advance(r, 6100, 15000);
            Assert.AreEqual(100, r.Energy);
        }

        [Test]
        public void RecoveryIsIndependentOfFrameRateAcrossTheDelayBoundary()
        {
            var a = Playing();
            var b = Playing();
            a.Pulse(a.TargetId, true, 0);
            b.Pulse(b.TargetId, true, 0);
            Advance(a, 0, 1700, 16);
            Advance(b, 0, 1700, 333);
            Assert.AreEqual(93, a.Energy);
            Assert.AreEqual(a.Energy, b.Energy);
            Assert.AreEqual(a.SecondsLeft, b.SecondsLeft);
        }

        [Test]
        public void TrackingPauseFreezesEnergyAndTimeAndRejectsStaleInputAfterResume()
        {
            var r = Playing();
            r.Pulse(r.TargetId, true, 0);
            r.Tick(.2);
            long previous = r.TargetId;
            r.Pause();
            Assert.AreEqual(-1, r.Pulse(previous, true, 1));
            r.Tick(21);
            Assert.AreEqual(59.8, r.SecondsLeft);
            Assert.AreEqual(90, r.Energy);
            Assert.IsTrue(r.Start(21));
            Assert.AreEqual(-1, r.Pulse(r.TargetId, true, 21.1));
            Assert.AreEqual(-1, r.Pulse(previous, true, 21.2));
            Assert.AreEqual(125, r.Pulse(r.TargetId, true, 21.2));
            Assert.AreEqual(59.6, r.SecondsLeft);
        }

        [Test]
        public void GapsPauseBeforeScoringAndRequireExplicitResume()
        {
            var r = Playing();
            r.Tick(.5);
            Assert.AreEqual(LabPhase.Playing, r.Phase);
            Assert.AreEqual(-1, r.Pulse(r.TargetId, true, 1.000001));
            Assert.AreEqual(LabPhase.Paused, r.Phase);
            r.Tick(10);
            Assert.AreEqual(0, r.Attempts);
            Assert.AreEqual(59.5, r.SecondsLeft);
            Assert.IsTrue(r.Start(10));
            r.Tick(9.99);
            Assert.AreEqual(LabPhase.Paused, r.Phase);
            Assert.IsFalse(r.Start(9.99));
        }

        [Test]
        public void InvalidClocksCannotBeginOrAdvancePlay()
        {
            foreach (double time in new[] {-1.0, double.NaN, double.NegativeInfinity, double.PositiveInfinity, double.MaxValue})
            {
                var r = new LabRound();
                Assert.IsFalse(r.Start(time));
                Assert.IsTrue(r.Start(3));
                r.Tick(time);
                Assert.AreEqual(LabPhase.Paused, r.Phase);
                Assert.AreEqual(60, r.SecondsLeft);
            }
        }

        [Test]
        public void FinishesAtSixtySecondsAndResetInvalidatesOldInput()
        {
            var r = Playing();
            long first = r.TargetId;
            r.Pulse(first, true, 0);
            Advance(r, 0, 59999);
            Assert.AreEqual(LabPhase.Playing, r.Phase);
            long last = r.TargetId;
            Assert.AreEqual(-1, r.Pulse(last, true, 60));
            Assert.AreEqual(LabPhase.Finished, r.Phase);
            Assert.AreEqual(0, r.SecondsLeft);
            Assert.AreEqual(100, r.Score);
            Assert.IsFalse(r.Start(61));
            r.Reset();
            Assert.IsTrue(r.Start(62));
            Assert.AreEqual(-1, r.Pulse(first, true, 62));
            Assert.AreEqual(-1, r.Pulse(last, true, 62));
            Assert.AreEqual(0, r.Score);
            Assert.AreEqual(100, r.Energy);
            Assert.AreEqual(60, r.SecondsLeft);
        }

        [Test]
        public void EightBoundedAnchorOffsetsRepeatWithDistinctTokens()
        {
            var r = Playing();
            LabPoint first = r.Offset;
            long firstId = r.TargetId;
            for (int i = 0; i < 8; i++)
            {
                Assert.That(r.Offset.X, Is.InRange(-.18, .18));
                Assert.That(r.Offset.Y, Is.InRange(.12, .22));
                Assert.That(r.Offset.Z, Is.InRange(-.04, .04));
                Assert.Greater(r.Pulse(r.TargetId, true, i * .4), 0);
            }
            Assert.AreEqual(first, r.Offset);
            Assert.AreNotEqual(firstId, r.TargetId);
        }

        [Test]
        public void RayTestHandlesOffCentreDirectionsTangencyAndInvalidInputs()
        {
            LabPoint origin = new LabPoint(0, 0, 0);
            LabPoint forward = new LabPoint(0, 0, 1);
            Assert.IsTrue(LabRound.Intersects(origin, forward, new LabPoint(.074, 0, 1)));
            Assert.IsFalse(LabRound.Intersects(origin, forward, new LabPoint(.075, 0, 1)));
            Assert.IsTrue(LabRound.Intersects(origin, new LabPoint(.3, 0, 2), new LabPoint(.15, 0, 1)));
            Assert.IsFalse(LabRound.Intersects(origin, forward, new LabPoint(0, 0, -1)));
            Assert.IsFalse(LabRound.Intersects(origin, origin, forward));
            Assert.IsFalse(LabRound.Intersects(origin, new LabPoint(0, 0, double.NaN), forward));
            Assert.IsFalse(LabRound.Intersects(origin, forward, new LabPoint(0, 0, double.PositiveInfinity)));
        }

        [Test]
        public void StationaryLimitUsesThreeDimensionalDisplacement()
        {
            LabPoint origin = new LabPoint(0, 0, 0);
            Assert.IsTrue(LabRound.WithinStationaryLimit(origin, new LabPoint(.45, 0, 0)));
            Assert.IsFalse(LabRound.WithinStationaryLimit(origin, new LabPoint(.4501, 0, 0)));
            Assert.IsFalse(LabRound.WithinStationaryLimit(origin, new LabPoint(.3, .3, .3)));
            Assert.IsFalse(LabRound.WithinStationaryLimit(origin, new LabPoint(0, double.NaN, 0)));
        }
    }
}
