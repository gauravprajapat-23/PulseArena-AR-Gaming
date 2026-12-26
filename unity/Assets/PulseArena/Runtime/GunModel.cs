using System;
using System.Collections.Generic;
using V = System.Numerics.Vector3;

namespace PulseArena
{
    // Local +Z points down the bore. All pieces are closed solids except
    // the hollow field rings, which have both inside and outside walls.
    internal sealed class GunModel
    {
        internal enum Joint { Frame, Slide, Cell, Flash }
        internal readonly struct Face
        {
            internal readonly V A,B,C,Normal;
            internal readonly int Paint;
            internal readonly Joint Part;
            internal Face(V a,V b,V c,int paint,Joint part)
            {
                A=a; B=b; C=c; Paint=paint; Part=part;
                Normal=V.Normalize(V.Cross(b-a,c-a));
            }
        }
        internal readonly Face[] Faces;
        readonly List<Face> build = new List<Face>();
        const int Black=0x192239, Steel=0x536887, Ceramic=0xd9e5ef, Edge=0x94aaca;
        readonly int neon;
        Joint joint;

        void Quad(V a,V b,V c,V d,int ink)
        {
            build.Add(new Face(a,b,c,ink,joint));
            build.Add(new Face(a,c,d,ink,joint));
        }

        // Sweep a chamfered rectangular or circular cross-section along Z.
        void Hull(float x,float y,float z,float w,float h,float length,int ink,
            int sides=0,float taper=1,float bore=0,float rake=0)
        {
            int n=sides==0 ? 8 : sides;
            V Point(int i,float end,float radius)
            {
                double angle=2*Math.PI*(i+.5)/n;
                float a=(float)Math.Cos(angle), b=(float)Math.Sin(angle);
                if(sides==0) { a=Math.Sign(a)*(Math.Abs(a)>.6f?1:.69f); b=Math.Sign(b)*(Math.Abs(b)>.6f?1:.69f); }
                float k=radius*(end>0?taper:1);
                return new V(x+a*w*.5f*k,y+b*h*.5f*k,z+length*end*.5f+rake*b*k);
            }
            for(int i=0;i<n;i++)
            {
                var a=Point(i,-1,1); var b=Point(i+1,-1,1);
                var c=Point(i+1,1,1); var d=Point(i,1,1);
                Quad(a,b,c,d,ink);
                if(bore>0)
                {
                    var e=Point(i,-1,bore); var f=Point(i+1,-1,bore);
                    var g=Point(i+1,1,bore); var j=Point(i,1,bore);
                    Quad(e,j,g,f,Black); Quad(b,a,e,f,ink); Quad(d,c,g,j,ink);
                }
                else
                {
                    build.Add(new Face(b,a,Point(0,-1,0),ink,joint));
                    build.Add(new Face(d,c,Point(0,1,0),ink,joint));
                }
            }
        }
        void Tube(float x,float y,float z,float diameter,float length,int ink,float bore=0) =>
            Hull(x,y,z,diameter,diameter,length,ink,12,1,bore);

        internal GunModel(Emitter gun)
        {
            neon=new[]{0x33ffda,0xc678ff,0x52bcff,0xffce45,0xff6944}[(int)gun];
            bool heavy=gun==Emitter.Nova, compact=gun==Emitter.Echo;
            float w=heavy?.39f:compact?.235f:.30f;
            float nose=compact?.55f:heavy?.86f:.94f;
            // Stock, butt plate, grip, trigger guard and rear charge meter.
            Hull(0,-.045f,-.42f,w*.8f,.21f,.36f,Steel,0,.87f);
            Hull(0,-.045f,-.6f,w*.87f,.23f,.07f,Black);
            Hull(0,-.24f,-.23f,.125f,.35f,.17f,Black,0,1,0,.055f);
            Hull(0,-.23f,-.066f,.066f,.035f,.22f,Steel);
            Hull(0,-.17f,.025f,.066f,.145f,.035f,Steel);
            Hull(0,-.15f,-.105f,.04f,.10f,.032f,Edge);
            Hull(0,0,-.04f,w,.29f,.72f,Black);
            Hull(0,.04f,-.16f,w+.025f,.20f,.466f,heavy?Steel:Ceramic);
            Hull(0,.062f,-.414f,.19f,.116f,.04f,Black);
            for(int i=-1;i<=1;i++) Hull(i*.046f,.06f,-.435f,.032f,.054f,.012f,neon);
            for(int s=-1;s<=1;s+=2)
            {
                Hull(s*(w/2+.017f),.036f,-.185f,.019f,.08f,.34f,Steel);
                Hull(s*(w/2+.029f),.036f,-.187f,.01f,.022f,.28f,neon);
                for(int i=0;i<4;i++)
                    Hull(s*w*.50f,-.033f,.11f+i*.055f,.028f,.125f,.03f,Edge,0,1,0,.024f);
            }
            // Recessed rear plate, contrasting stock pad and segmented trim.
            Hull(0,-.045f,-.641f,w*.69f,.18f,.016f,Steel);
            for(int i=-2;i<=2;i++) Hull(0,-.045f+i*.029f,-.653f,w*.48f,.015f,.013f,i==2?neon:Black);
            for(int s=-1;s<=1;s+=2)
                Hull(s*w*.404f,-.008f,-.505f,.019f,.036f,.117f,neon);
            // Keep the grip-side battery seated while the upper cell cycles.
            Hull(0,-.194f,.158f,w*.64f,.31f,.195f,Steel,0,1,0,-.04f);
            Hull(0,-.313f,.187f,w*.72f,.041f,.213f,neon);
            Hull(0,-.356f,.19f,w*.77f,.06f,.23f,Black);
            // Top-access power cartridge stays visible from behind.
            joint=Joint.Cell;
            Hull(0,.065f,-.192f,w*.40f,.16f,.139f,Black);
            Hull(0,.103f,-.195f,w*.42f,.025f,.143f,neon);
            Hull(0,.146f,-.208f,w*.66f,.064f,.29f,Steel);
            for(int i=0;i<3;i++) Hull(0,.18f,-.288f+.077f*i,w*.43f,.012f,.045f,neon);
            joint=Joint.Slide;
            Tube(0,0,(nose+.25f)/2,.15f,nose-.23f,Steel);
            if(gun==Emitter.Prism)
            {
                Hull(0,.16f,.21f,.085f,.135f,.25f,Black);
                Tube(0,.226f,.16f,.152f,.51f,Steel);
                Tube(0,.226f,-.09f,.19f,.085f,Black,.71f);
                Tube(0,.226f,-.10f,.124f,.012f,neon);
                Tube(0,.226f,.393f,.181f,.067f,Ceramic);
                for(int s=-1;s<=1;s+=2) Hull(.098f*s,.01f,.485f,.061f,.153f,.47f,Ceramic,0,.57f);
            }
            else if(gun==Emitter.Arc)
            {
                for(int s=-1;s<=1;s+=2)
                {
                    Hull(.169f*s,.046f,.54f,.089f,.189f,.68f,Steel,0,.55f);
                    Hull(.166f*s,.135f,.50f,.047f,.023f,.56f,neon,0,.42f);
                    Tube(.151f*s,.04f,.84f,.083f,.142f,neon);
                    Hull(.15f*s,.167f,.157f,.056f,.23f,.168f,Steel,0,.73f,0,.049f);
                    Hull(.15f*s,.264f,.184f,.044f,.052f,.171f,neon);
                }
                for(int i=0;i<5;i++) Tube(0,0,.35f+i*.097f,.211f,.035f,neon);
            }
            else if(compact)
            {
                Hull(0,.03f,.326f,.236f,.207f,.31f,Ceramic);
                for(int i=0;i<6;i++) Hull(0,.147f,.015f+i*.077f,.183f,.041f,.043f,Black);
                for(int s=-1;s<=1;s+=2) Hull(.076f*s,.184f,.02f,.028f,.12f,.079f,neon);
            }
            else if(gun==Emitter.Halo)
            {
                for(int i=0;i<3;i++)
                {
                    float d=.63f-i*.11f, z=.37f+i*.22f;
                    Tube(0,0,z,d,.072f,Ceramic,.81f);
                    Tube(0,0,z-.043f,d*.95f,.022f,neon,.89f);
                    Hull(0,-d*.25f,z,.071f,d*.48f,.051f,Steel);
                }
            }
            else
            {
                Tube(0,0,.445f,.434f,.54f,Black);
                for(int s=-1;s<=1;s+=2)
                {
                    Tube(.224f*s,.014f,-.033f,.17f,.49f,Steel);
                    Tube(.224f*s,.014f,-.28f,.14f,.045f,Black);
                    Tube(.224f*s,.014f,-.309f,.085f,.022f,neon);
                }
                for(int i=0;i<4;i++)
                {
                    Tube(0,0,.276f+i*.114f,.464f,.064f,Steel);
                    Tube(0,0,.31f+i*.114f,.451f,.024f,neon);
                }
                for(int s=-1;s<=1;s+=2) Hull(.173f*s,.131f,.357f,.15f,.192f,.6f,Ceramic,0,.6f);
            }
            float muzzle=heavy?.368f:.19f;
            Tube(0,0,nose-.034f,muzzle,.144f,Black,.59f);
            Tube(0,0,nose+.012f,muzzle*1.04f,.024f,neon,.61f);
            joint=Joint.Flash;
            Hull(0,0,nose+.17f,.39f,.39f,.33f,neon,8,.04f);
            Hull(0,0,nose+.094f,.63f,.073f,.071f,0xffffff,6,.1f);
            Hull(0,0,nose+.095f,.067f,.58f,.072f,0xffffff,6,.1f);
            Faces=build.ToArray();
            build=null;
        }
    }
}
