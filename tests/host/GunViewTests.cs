using System;
using System.Linq;
using NUnit.Framework;

namespace PulseArena.Tests
{
    public class GunViewTests
    {
        [Test]
        public void SwitchLowersOldAndRaisesNewGunWithoutSuppressingFire()
        {
            var v=new GunView();
            v.Sample(Emitter.Arc,0,false,false,false);
            v.Sample(Emitter.Halo,1,false,false,false);
            var outgoing=v.Sample(Emitter.Halo,1.08,false,false,false);
            Assert.AreEqual(Emitter.Arc,outgoing.gun);
            Assert.Greater(outgoing.lower,.5);
            Assert.AreEqual(Emitter.Halo,v.Sample(Emitter.Halo,1.17,false,false,false).gun);
            Assert.Zero(v.Sample(Emitter.Halo,1.3,false,false,false).lower);
            v.Sample(Emitter.Nova,2,false,false,false);
            v.Fire(Emitter.Nova,2.01,1.45);
            var shot=v.Sample(Emitter.Nova,2.02,false,false,false);
            Assert.AreEqual(Emitter.Nova,shot.gun);
            Assert.True(shot.flash);
            Assert.Zero(shot.lower);
        }

        [Test]
        public void EchoReleaseAndAccessibility()
        {
            var v=new GunView();
            v.Fire(Emitter.Echo,2,.2);
            var quiet=v.Sample(Emitter.Echo,2.01,false,false,true);
            Assert.False(quiet.flash);
            Assert.Positive(quiet.kick);
            var still=v.Sample(Emitter.Echo,2.02,false,true,false);
            Assert.False(still.flash);
            Assert.Zero(still.kick);
            v.Reload(2.2,1);
            Assert.Positive(v.Sample(Emitter.Echo,2.65,false,false,false).charge);
            Assert.Zero(v.Sample(Emitter.Echo,3.3,false,false,false).charge);
            v.Reset();
            Assert.Zero(v.Sample(Emitter.Arc,3.4,false,false,false).lower);
        }

        [Test]
        public void GeometryAndPoses()
        {
            var view=new GunView();
            for(int i=0;i<DefenseRound.GunCount;i++)
            {
                var gun=(Emitter)i;
                var model=new GunModel(gun);
                Assert.True(model.Faces.All(f=>Math.Abs(f.Normal.Length()-1)<.001f));
                double now=10*i+1;
                view.Sample(gun,now,false,false,false);
                view.Fire(gun,now+.4,1);
                int j=0;
                foreach(double instant in new[]{now+.4,now+.975,now+2,now+3})
                {
                    var pose=view.Sample(gun,instant,j==3,false,false);
                    Assert.AreEqual(j==0,pose.flash);
                    Assert.AreEqual(j==0,pose.kick>0);
                    Assert.AreEqual(j==1,pose.charge>0);
                    var image=view.Render(pose);
                    Assert.Greater(image.Count(p=>p.a!=0),3000);
                    var dir=Environment.GetEnvironmentVariable("PULSE_PREVIEW");
                    if(dir!=null) System.IO.File.WriteAllBytes($"{dir}/{i}_{j}.rgba",
                        image.SelectMany(c=>new[]{c.r,c.g,c.b,c.a}).ToArray());
                    j++;
                }
            }
        }
    }
}
