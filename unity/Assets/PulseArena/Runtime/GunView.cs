using System;
using UnityEngine;
using V = System.Numerics.Vector3;
using Matrix = System.Numerics.Matrix4x4;

namespace PulseArena
{
    // Small transparent viewmodel surface. Works without an AR camera (range,
    // practice), a second render pipeline camera, or a player shader variant.
    internal sealed class GunView
    {
        internal const int W=352,H=200;
        readonly Color32[] pixels=new Color32[W*H];
        readonly float[] depth=new float[W*H];
        readonly GunModel[] models=new GunModel[DefenseRound.GunCount];
        Texture2D texture;
        Emitter current, previous, fired;
        double switched=-10, shot=-10, reload=-10, duration=.4, nextFrame;
        bool started;
        Pose last;
        internal struct Pose
        {
            internal Emitter gun;
            internal float kick, charge, lower;
            internal bool flash, preview;
        }

        internal void Reset()
        {
            started=false;
            switched=shot=reload=-10;
            nextFrame=0;
        }

        internal void Fire(Emitter gun,double now,double seconds)
        {
            current=fired=gun;
            started=true;
            shot=now;
            Reload(now,seconds);
            // Never hide a valid shot behind the holster transition.
            switched=-10;
        }
        internal void Reload(double now,double seconds)
        {
            reload=now;
            duration=seconds;
            nextFrame=0;
        }

        internal Pose Sample(Emitter gun,double now,bool preview,bool still,bool quiet)
        {
            if(!started || gun!=current)
            {
                previous=current;
                current=gun;
                switched=started ? now : -10;
                started=true;
                nextFrame=0;
            }
            var p=new Pose {gun=gun,preview=preview};
            if(still) { switched=-10; return p; }
            double swap=(now-switched)/.26;
            if(swap>=0 && swap<1)
            {
                p.lower=(float)Math.Sin(Math.PI*swap);
                if(swap<.5) p.gun=previous;
            }
            double age=now-shot;
            if(p.gun==fired && age>=0)
            {
                p.flash=!quiet && age<.085;
                float strength=fired==Emitter.Nova?1.32f:fired==Emitter.Echo?.48f:.87f;
                p.kick=strength*(float)Math.Max(0,1-age/.19);
                double t=(now-reload)/duration;
                if(t>.15 && t<1) p.charge=(float)Math.Sin(Math.PI*(t-.15)/.85);
            }
            return p;
        }

        internal void Draw(Rect rect,Emitter gun,double now,bool preview,bool still,bool quiet)
        {
            if(Event.current.type!=EventType.Repaint) return;
            var pose=Sample(gun,now,preview,still,quiet);
            bool changed=last.gun!=pose.gun || last.preview!=preview || last.flash!=pose.flash;
            if(!texture || changed || (now>=nextFrame &&
                (last.lower!=pose.lower || last.kick!=pose.kick || last.charge!=pose.charge)))
            {
                if(!texture) texture=new Texture2D(W,H,TextureFormat.RGBA32,false);
                texture.SetPixels32(Render(pose));
                texture.Apply(false);
                nextFrame=now+1.0/30;
                last=pose;
            }
            GUI.DrawTexture(rect,texture);
        }

        internal void Dispose()
        {
            if(texture) UnityEngine.Object.Destroy(texture);
            texture=null;
        }

        // Fixed perspective, independent of the room projection and aim rays.
        internal Color32[] Render(Pose p)
        {
            Array.Clear(depth,0,depth.Length);
            Array.Clear(pixels,0,pixels.Length);
            var model=models[(int)p.gun] ??= new GunModel(p.gun);
            var frame=Matrix.CreateRotationZ(-.36f*p.charge+.27f*p.lower) *
                Matrix.CreateRotationY((p.preview?-1.12f:-.49f)+.16f*p.charge) *
                Matrix.CreateRotationX(-.32f-.105f*p.kick+.4f*p.lower) *
                Matrix.CreateTranslation(.065f,-.035f-.96f*p.lower+.014f*p.kick, (p.preview?2.11f:1.68f)-.09f*p.kick);
            var slide=Matrix.CreateTranslation(0,0,-.11f*p.kick-.045f*p.charge)*frame;
            var cell=Matrix.CreateTranslation(0,.122f*p.charge,-.037f*p.charge)*frame;
            foreach(var f in model.Faces)
            {
                if(f.Part==GunModel.Joint.Flash && !p.flash) continue;
                var transform=f.Part==GunModel.Joint.Slide?slide:f.Part==GunModel.Joint.Cell?cell:frame;
                V a=V.Transform(f.A,transform), normal=V.TransformNormal(f.Normal,frame);
                if(V.Dot(a,normal)>=0) continue;
                float light=(f.Paint&255)==255 || (f.Paint>>16)==255 || f.Paint==0x33ffda ?
                    1 : .61f+.44f*Math.Max(0,V.Dot(normal,new V(-.49f,.78f,-.38f)));
                var color=new Color32((byte)((f.Paint>>16)*light),(byte)(((f.Paint>>8)&255)*light),
                    (byte)((f.Paint&255)*light),255);
                Triangle(Project(a),Project(V.Transform(f.B,transform)),Project(V.Transform(f.C,transform)),color);
            }
            return pixels;
        }
        static V Project(V a) => new V(W*.50f+W*.98f*a.X/a.Z,H*.57f+W*.98f*a.Y/a.Z,1/a.Z);

        // Incremental edge tests and reciprocal depth. No allocations per face.
        void Triangle(V a,V b,V c,Color32 ink)
        {
            int left=Math.Max(0,(int)Math.Min(a.X,Math.Min(b.X,c.X)));
            int right=Math.Min(W-1,(int)Math.Max(a.X,Math.Max(b.X,c.X)));
            int bottom=Math.Max(0,(int)Math.Min(a.Y,Math.Min(b.Y,c.Y)));
            int top=Math.Min(H-1,(int)Math.Max(a.Y,Math.Max(b.Y,c.Y)));
            V u=b-a,v=c-a;
            float area=u.Y*v.X-u.X*v.Y;
            if(area<.001f) return;
            for(int y=bottom;y<=top;y++)
            {
                float s=(y-a.Y)*v.X-(left-a.X)*v.Y, t=(left-a.X)*u.Y-(y-a.Y)*u.X;
                for(int x=left;x<=right;x++,s-=v.Y,t+=u.Y)
                {
                    if(s<0 || t<0 || s+t>area) continue;
                    float z=a.Z+(u.Z*s+v.Z*t)/area;
                    int index=y*W+x;
                    if(z<=depth[index]) continue;
                    depth[index]=z;
                    pixels[index]=ink;
                }
            }
        }
    }
}
