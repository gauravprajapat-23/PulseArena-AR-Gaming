using System;
using NUnit.Framework;

namespace PulseArena.Tests
{
    public sealed class SharedFrameTests
    {
        static readonly LabPoint F = new LabPoint(0,0,.12), R = new LabPoint(.12,0,0);

        // Ground truth for four different gravity-aligned AR coordinate systems.
        static LabPoint Observe(LabPoint p, int phone)
        {
            double yaw = phone * 1.43, c = Math.Cos(yaw), s = Math.Sin(yaw);
            return new LabPoint(phone*.4 + c*p.X + s*p.Z, .7-phone*.2+p.Y,
                phone*.12 - s*p.X + c*p.Z);
        }

        static LabPoint Recover(LabPoint p, int phone)
        {
            double yaw = phone * 1.43, c = Math.Cos(yaw), s = Math.Sin(yaw);
            double x = p.X-phone*.4, z = p.Z-phone*.12;
            return new LabPoint(c*x-s*z,p.Y-.7+phone*.2,s*x+c*z);
        }

        static double Distance(LabPoint a,LabPoint b)
        {
            double x = a.X-b.X, y = a.Y-b.Y, z = a.Z-b.Z;
            return Math.Sqrt(x*x+y*y+z*z);
        }

        [Test]
        public void EveryCourseSlotAgreesAcrossUnrelatedDeviceFrames()
        {
            var course = new LabRound();
            course.Reset("sprint",1,.23);
            for (int phone = 0; phone < 4; phone++)
            {
                Assert.IsTrue(SharedFrame.TryCreate(Observe(default,phone), Observe(F,phone),
                    Observe(R,phone),out var frame));
                Assert.AreEqual(100,frame.Quality);
                for (int i=0; i<8; i++)
                {
                    var target = course.Slot(i);
                    Assert.Less(Distance(frame.ToWorld(target),Observe(target,phone)),1e-10);
                }
            }
        }

        [Test]
        public void RejectsDegenerateSwappedSkewedTiltedAndNonfiniteSamples()
        {
            Assert.IsFalse(SharedFrame.TryCreate(default,default,R,out _));
            Assert.IsFalse(SharedFrame.TryCreate(default,R,F,out _));
            Assert.IsFalse(SharedFrame.TryCreate(default,F,new LabPoint(.14,0,0),out _));
            Assert.IsFalse(SharedFrame.TryCreate(default,F,new LabPoint(.10,0,0),out _));
            Assert.IsFalse(SharedFrame.TryCreate(default,F,new LabPoint(.12,0,.02),out _));
            Assert.IsFalse(SharedFrame.TryCreate(default,F,new LabPoint(.12,.01,0),out _));
            Assert.IsFalse(SharedFrame.TryCreate(default,F,new LabPoint(double.NaN,0,0),out _));
            Assert.IsFalse(SharedFrame.TryCreate(default,new LabPoint(0,double.PositiveInfinity,.12),R,out _));
            Assert.IsTrue(SharedFrame.TryCreate(default,F,new LabPoint(.12,.008,0),out var edge));
            Assert.AreEqual(75,edge.Quality);
        }

        [Test]
        public void RecheckRejectsTranslationRotationOrChangedGeometry()
        {
            Assert.IsTrue(SharedFrame.TryCreate(default,F,R,out var frame));
            Assert.IsTrue(frame.Stable(new LabPoint(.01,0,0),new LabPoint(.01,0,.12),new LabPoint(.13,0,0)));
            Assert.IsFalse(frame.Stable(new LabPoint(.021,0,0),new LabPoint(.021,0,.12),new LabPoint(.141,0,0)));
            Assert.IsFalse(frame.Stable(default,new LabPoint(.012,0,.1194),new LabPoint(.1194,0,-.012)));
            Assert.IsFalse(frame.Stable(default,R,F));
        }

        [Test]
        public void NoisyFourPhonePlacementAndEndOfRoundDrift()
        {
            var random = new Random(530);
            double Noise() => (random.NextDouble()-.5)*.004;
            LabPoint Sample(LabPoint p,int phone,double drift)
            {
                var t = Observe(p,phone);
                return new LabPoint(t.X+Noise()+drift,t.Y+Noise(),t.Z+Noise());
            }
            var course = new LabRound();
            course.Reset("sprint",1,.23);
            var points = new LabPoint[2,4,8];
            double[] maxPair = new double[2];
            double maxChange = 0;
            for (int run=0; run<20; run++)
            for (int phone=0; phone<4; phone++)
            {
                SharedFrame initial = null;
                for (int pass=0; pass<2; pass++)
                {
                    double drift = pass*.009;
                    var o = Sample(default,phone,drift);
                    var f = Sample(F,phone,drift);
                    var r = Sample(R,phone,drift);
                    Assert.IsTrue(SharedFrame.TryCreate(o,f,r,out var frame));
                    if (pass==0) initial = frame;
                    else Assert.IsTrue(initial.Stable(o,f,r));
                    for (int slot=0; slot<8; slot++)
                    {
                        var hit = Recover(frame.ToWorld(course.Slot(slot)), phone);
                        points[pass,phone,slot] = hit;
                        for (int other=0; other<phone; other++)
                            maxPair[pass] = Math.Max(maxPair[pass],Distance(points[pass,other,slot],hit));
                        if (pass==1) maxChange = Math.Max(maxChange,Distance(points[0,phone,slot],hit));
                    }
                }
            }
            TestContext.Progress.WriteLine($"Synthetic 20 x 4 x 8, max pairwise start {maxPair[0]*1000:F2} mm, " +
                $"end {maxPair[1]*1000:F2} mm, max individual change {maxChange*1000:F2} mm.");
            Assert.Less(maxPair[0],.020);
            Assert.Less(maxPair[1],.040);
            Assert.Less(maxChange,.030);
        }
    }
}
