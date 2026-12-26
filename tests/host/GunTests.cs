using System;
using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        [Test]
        public void GunPairPersistsAndSwapsWithoutFiring()
        {
            ReturnHome();
            Tap("Guns");
            Tap("Nova");
            Expect("Nova Cannon");
            Tap("Test fire");
            Expect("7/10 HP");
            Tap("Test fire");
            Expect("7/10 HP");
            Tap("Set primary · Prism");
            Tap("Echo");
            Tap("Set backup · Arc");
            Expect("Set primary · Nova");
            Assert.False(room.IsRunning);
            Open();
            StartMode("Drone Defense");
            var gameRound = ArenaArt.Current;
            Assert.AreEqual(Emitter.Nova,gameRound.Tool);
            Tap("Swap\nEcho");
            Assert.AreEqual(Emitter.Echo,gameRound.Tool);
            Tap("Swap\nNova");
            Assert.Zero(gameRound.Attempts);
            AimAt(0);
            Tap("Fire");
            Expect("1 HP total");
            Assert.AreEqual(68,gameRound.Energy);
            Tap("Swap\nEcho");
            Assert.False(gameRound.CanFire);
            Tap("Pause");
            Tap("Clear to recalibrate");
            Place();
            Assert.AreEqual(Emitter.Echo,gameRound.Tool);
        }

        [Test]
        public void SameGunSwapsSlotsAndPracticeRemainsCameraFree()
        {
            ReturnHome();
            Tap("Guns");
            Tap("Arc");
            Tap("Set primary · Prism");
            Expect("Set backup · Prism");
            Tap("Back");
            Tap("Screen practice");
            Tap("Swap · Prism");
            Tap("Tag 1");
            Expect("Tag 2");
            Assert.False(room.IsRunning);
            Tap("Home");
            Tap("Play Solo");
            Tap("Target Lab");
            Tap("I’m 18+ and ready");
            Place();
            Tap("Swap\nPrism");
            Expect("Energy  100");
            Tap("Pulse");
            Advance();
            Expect("100 pts");
        }

        [Test]
        public void InvalidLocalGunsRecoverToDistinctDefaults()
        {
            PlayerPrefs.SetInt("controls.guns",44);
            Open(false);
            Advance(5);
            Tap("Guns");
            Expect("Set primary · Prism");
            Expect("Set backup · Arc");
        }

        [TestCase(Emitter.Prism,1)]
        [TestCase(Emitter.Arc,2)]
        [TestCase(Emitter.Halo,3)]
        [TestCase(Emitter.Echo,1)]
        [TestCase(Emitter.Nova,1)]
        public void ShotReportsOnlyActualEnemyHealthLoss(Emitter gun,int expected)
        {
            var r = new DefenseRound(false,11);
            Assert.True(r.SelectGun(gun));
            Assert.True(r.Start(0,.25));
            var revision = r.Revision;
            r.Fire(0,revision);
            Assert.AreEqual(expected,r.ShotDamage);
            Assert.AreEqual(expected,r.Kills);
            Assert.AreEqual(100-DefenseRound.GunCost(gun),r.Energy);
            Assert.AreEqual(Shot.Rejected,r.Fire(1,revision));
            Assert.AreEqual(1,r.Attempts);
        }

        [Test]
        public void NovaCannotBypassGuardianShieldOrItsOwnReload()
        {
            var r = new DefenseRound(true,11);
            Assert.False(r.SelectGun((Emitter)99));
            Assert.True(r.SelectGun(Emitter.Nova));
            Assert.True(r.Start(0,.25));
            Assert.AreEqual(Shot.Shield,r.Fire(0,r.Revision));
            Assert.Zero(r.ShotDamage);
            Assert.AreEqual(4,r.At(0).Health);
            for (int i=1;i<=60;i++) r.Tick(i*.05);
            Assert.True(r.Exposed);
            Assert.AreEqual(Shot.Hit,r.Fire(0,r.Revision));
            Assert.AreEqual(3,r.ShotDamage);
            Assert.AreEqual(1,r.At(0).Health);
            Assert.True(r.SelectGun(Emitter.Echo));
            Assert.AreEqual(1450,r.ReloadMs);
            Assert.AreEqual(Shot.Rejected,r.Fire(0,r.Revision));
            r.Pause();
            Assert.False(r.SelectGun(Emitter.Arc));
        }

        [Test]
        public void GunSelectionCannotBreakTheTutorial()
        {
            var r = new DefenseRound(false,11,true);
            Assert.False(r.SelectGun(Emitter.Nova));
            Assert.True(r.Start(0,.25));
            Assert.False(r.SelectGun(Emitter.Arc));
            Assert.AreEqual(Emitter.Prism,r.Tool);
            r.Skip();
            Assert.True(r.SelectGun(Emitter.Nova));
        }

        [Test]
        public void GunSoundsRespectMute()
        {
            using var effects = new DefenseSound(new GameObject());
            foreach (Emitter gun in Enum.GetValues(typeof(Emitter))) effects.PlayGun(gun,0);
            Assert.Zero(AudioSource.Played.Count);
            foreach (Emitter gun in Enum.GetValues(typeof(Emitter))) effects.PlayGun(gun,2);
            Assert.AreEqual(DefenseRound.GunCount,AudioSource.Played.Count);
        }
    }
}
