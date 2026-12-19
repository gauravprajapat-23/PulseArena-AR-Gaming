using System;
using NUnit.Framework;

namespace PulseArena.Tests
{
    public sealed class DefenseTests
    {
        static DefenseRound Start(bool boss = false, bool guided = false)
        {
            var r = new DefenseRound(boss, 12, guided);
            Assert.IsFalse(r.Start(0,.14));
            Assert.IsTrue(r.Start(0,.15));
            return r;
        }

        static void Advance(DefenseRound r, int from, int to)
        {
            for (int ms = from+50; ms <= to; ms+=50) r.Tick(ms/1000.0);
        }

        [Test]
        public void ModelsUseDistinctLowPolygonSilhouettes()
        {
            var counts = new System.Collections.Generic.HashSet<int>();
            foreach (Drone kind in Enum.GetValues(typeof(Drone)))
            {
                var faces = DroneShape.Build(kind);
                Assert.IsTrue(counts.Add(faces.Length));
                Assert.LessOrEqual(faces.Length,96);
                foreach (var f in faces)
                {
                    Assert.That(f.Shade,Is.InRange(0,5));
                    foreach (var v in new[] { f.A, f.B, f.C })
                        Assert.LessOrEqual(Math.Sqrt(v.X*v.X + v.Y*v.Y + v.Z*v.Z),
                            kind == Drone.Guardian ? .088 : .052);
                }
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void DeterministicClearWithinMeasuredArea(bool boss)
        {
            var r = Start(boss);
            var copy = Start(boss);
            int cleared = 0;
            for (int ms=0; ms<=120000 && r.Result == Outcome.Pending; ms+=100)
            {
                foreach (var game in new[] {r,copy})
                {
                    game.Tick(ms/1000.0);
                    if (game.Between || !game.CanFire || (boss && !game.Exposed)) continue;
                    for (int i=0; i<3; ++i)
                    {
                        var c = game.At(i);
                        if (!c.Alive) continue;
                        var p = game.Position(i,false);
                        Assert.LessOrEqual(Math.Sqrt(p.X*p.X+p.Z*p.Z)+c.Radius,.15);
                        var tool = c.Kind == Drone.Sentinel ? c.Required : Emitter.Prism;
                        while (game.Tool != tool) game.CycleTool();
                        if (game.Energy < game.Cost + 10 && game.CanSupport)
                        {
                            while (game.Ability != Support.EnergyBloom) game.CycleAbility();
                            game.Activate();
                        }
                        var outcome = game.Fire(i,game.Revision);
                        if (outcome == Shot.Cleared && game == r) cleared++;
                        break;
                    }
                }
                Assert.AreEqual(copy.Stage,r.Stage);
                Assert.AreEqual(copy.Score,r.Score);
                Assert.AreEqual(copy.Reactor,r.Reactor);
                Assert.AreEqual(copy.Result,r.Result);
                Assert.AreEqual(copy.Position(0,false),r.Position(0,false));
            }
            Assert.AreEqual(Outcome.Cleared,r.Result);
            Assert.AreEqual(boss ? 3 : 5,cleared);
            Assert.AreEqual(boss ? 1050 : 2750,r.Score);
            Assert.AreEqual(r.Score,r.Receipt.Score);
            Assert.AreEqual(Shot.Rejected,r.Fire(0,r.Revision));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IdlePlayLosesAndCannotResume(bool boss)
        {
            var r = Start(boss);
            Advance(r,0,110000);
            Assert.AreEqual(Outcome.ReactorLost,r.Result);
            Assert.Zero(r.Reactor);
            Assert.IsFalse(r.Start(111,.3));
            Assert.IsFalse(r.Activate());
        }

        [Test]
        public void DormantGuideIsBoundedByTimeLimit()
        {
            var r = Start(false,true);
            Advance(r,0,120000);
            Assert.AreEqual(Outcome.Timeout,r.Result);
            Assert.AreEqual(100,r.Reactor);
        }

        [Test]
        public void GuideRequiresThreeDifferentHitsAndOneAbility()
        {
            var r = Start(false,true);
            Assert.IsFalse(r.Activate());
            Assert.AreEqual(Shot.Miss,r.Fire(-1,r.Revision));
            for (int i=0; i<3; i++)
            {
                r.Tick((i+1)*.4);
                long token = r.Revision;
                Assert.AreNotEqual(Shot.Rejected,r.Fire(i,token));
                Assert.AreEqual(Shot.Rejected,r.Fire(i,token));
            }
            Assert.IsTrue(r.NeedsAbility);
            Assert.IsTrue(r.Activate());
            Assert.IsFalse(r.Guided);
            Assert.IsFalse(r.Activate());
            Advance(r,1200,3200);
            Assert.AreEqual(2,r.Stage);
            Assert.AreEqual(550,r.Score);
            var retry = Start(false,true);
            retry.Skip();
            Assert.IsFalse(retry.Guided);
            Assert.Zero(retry.Score);
        }

        [Test]
        public void ToolsShareCooldownAndLinkReleaseCostsOneSecond()
        {
            var r = Start();
            r.CycleTool();
            Assert.AreEqual(Shot.Hit,r.Fire(0,r.Revision));
            Assert.AreEqual(2,r.Kills);
            Assert.AreEqual(80,r.Energy);
            r.CycleTool();
            Assert.AreEqual(Shot.Rejected,r.Fire(2,r.Revision));
            Advance(r,0,800);
            for (int i=0;i<5;i++)
            {
                r.Tick(.8+i*.2);
                Assert.AreEqual(Shot.Miss,r.Fire(-1,r.Revision));
            }
            Assert.AreEqual(65,r.Energy);
            r.Release();
            Assert.AreEqual(1000,r.ReloadMs);
            r.CycleTool();
            Advance(r,1600,2600);
            Assert.AreEqual(Shot.Cleared,r.Fire(2,r.Revision));
            Assert.AreEqual(35,r.Energy);
            Assert.AreEqual(2000,r.ReloadMs);
            Advance(r,2600,4600);
            Assert.AreEqual(42,r.Energy);
        }

        [Test]
        public void CooldownsEffectsAndClockFreezeTogether()
        {
            var r = Start();
            r.CycleAbility();
            r.CycleAbility();
            Assert.IsTrue(r.Activate());
            Advance(r,0,1000);
            Assert.AreEqual(5500,r.HazardMs);
            long stale = r.Revision;
            r.Tick(2);
            Assert.AreEqual(LabPhase.Paused,r.Phase);
            r.Tick(40);
            Assert.AreEqual(4000,r.EffectMs);
            Assert.IsTrue(r.Start(40,.3));
            Assert.AreEqual(Shot.Rejected,r.Fire(0,stale));
            r.CycleAbility();
            Assert.IsFalse(r.Activate());
            Advance(r,40000,49000);
            Assert.IsTrue(r.Activate());
            Assert.IsTrue(r.Lens);
            Advance(r,49000,55000);
            Assert.IsFalse(r.Lens);
        }

        [Test]
        public void GuardianShieldAndGuardWindowAreEnforced()
        {
            var r = Start(true);
            Assert.AreEqual(Shot.Shield,r.Fire(0,r.Revision));
            Assert.AreEqual(4,r.At(0).Health);
            r.Activate();
            Advance(r,0,3000);
            Assert.IsTrue(r.Exposed);
            Assert.AreEqual(1,r.Blocks);
            Assert.AreEqual(100,r.Reactor);
            Assert.AreEqual(Shot.Hit,r.Fire(0,r.Revision));
            Advance(r,3000,10000);
            Assert.AreEqual(87,r.Reactor);
            r.CycleAbility();
            Assert.IsTrue(r.Activate());
            Assert.AreEqual(100,r.Reactor);
        }
    }
}
