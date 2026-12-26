using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        void EquipForAim(Emitter gun, string mode)
        {
            StartMode(mode);
            for(int i=0;i<(int)gun;i++) Tap("Gun ›\n"+ArenaArt.Current.Tool);
            Assert.AreEqual(gun,ArenaArt.Current.Tool);
        }

        [TestCase(Emitter.Prism,1)]
        [TestCase(Emitter.Arc,2)]
        [TestCase(Emitter.Echo,1)]
        [TestCase(Emitter.Halo,1)]
        [TestCase(Emitter.Nova,3)]
        public void MovingGuardianShieldThenExposedDamage(Emitter gun,int damage)
        {
            EquipForAim(gun,"Core Guardian");
            var r=ArenaArt.Current;
            string button=gun==Emitter.Echo ? "Hold Echo" : "Fire";
            AimAt(0);
            Tap(button);
            Expect("Shielded");
            Assert.Zero(r.ShotDamage);
            Assert.AreEqual(4,r.At(0).Health);
            Advance(31);
            Assert.True(r.Exposed);
            AimAt(0);
            var direction=HostScene.Aim.Value;
            HostScene.Aim=new Vector3(direction.x+.094f,direction.y,direction.z);
            Draw();
            Expect("Locked");
            Tap(button);
            Assert.AreEqual(damage,r.ShotDamage);
            Assert.AreEqual(4-damage,r.At(0).Health);
            Assert.AreEqual(1,r.Hits);
            Assert.AreEqual(2,r.Attempts);
        }

        [TestCase(Emitter.Prism,1)]
        [TestCase(Emitter.Arc,2)]
        [TestCase(Emitter.Echo,1)]
        [TestCase(Emitter.Halo,3)]
        [TestCase(Emitter.Nova,1)]
        public void DroneRimDirectTapUsesVisibleDamage(Emitter gun,int loss)
        {
            EquipForAim(gun,"Drone Defense");
            var r=ArenaArt.Current;
            AimAt(0);
            var direction=HostScene.Aim.Value;
            HostScene.Aim=new Vector3(direction.x+.057f,direction.y,direction.z);
            Draw(EventType.MouseDown,new Vector2(303,154));
            Assert.False(r.At(0).Alive);
            Assert.AreEqual(loss,r.ShotDamage);
            Assert.AreEqual(1,r.Attempts);
            Assert.AreEqual(loss*100+(loss==3?250:0),r.Score);
        }

        [TestCase(.05,.064f,true)]
        [TestCase(.15,.064f,false)]
        [TestCase(.05,.10f,false)]
        public void OnlyRecentNearEdgeTriggerKeepsPaintedContact(double delay,float offset,bool hit)
        {
            StartMode("Drone Defense");
            var r=ArenaArt.Current;
            AimAt(0);
            Draw();
            var direction=HostScene.Aim.Value;
            HostScene.Aim=new Vector3(direction.x+offset,direction.y,direction.z);
            Time.realtimeSinceStartupAsDouble+=delay;
            Tap("Fire");
            Assert.AreEqual(hit?1:0,r.Hits);
            Assert.AreEqual(hit?1:0,r.ShotDamage);
            Assert.AreEqual(1,r.Attempts);
            if(!hit)
            {
                Expect("Miss");
                AimAt(0);
                Advance();
                Expect("Locked");
            }
        }

        [TestCase(.1,true)]
        [TestCase(.3,false)]
        public void PulseUsesShortPressLockAndDiscardsOldMiss(double delay,bool hit)
        {
            StartMode("Target Lab");
            HostScene.Aim=new Vector3(.088f,0,1);
            Draw();
            Expect("Locked");
            var button=GUI.Labels["Pulse"].center;
            Draw(EventType.MouseDown,button);
            HostScene.Aim=new Vector3(1,0,0);
            Time.realtimeSinceStartupAsDouble+=delay;
            Draw(EventType.MouseUp,button);
            Advance();
            Expect(hit?"100 pts":"Miss");
            if(!hit)
            {
                HostScene.Aim=new Vector3(0,0,1);
                Advance();
                Expect("Locked");
            }
        }
    }
}
