using System;
using System.Collections.Generic;

namespace PulseArena
{
    // Faceted forms authored in millimetres. The palette index varies by face, avoiding
    // per-pixel lighting and texture fetches on mobile. Local -Z faces the player.
    public static class DroneShape
    {
        public readonly struct Face
        {
            public readonly LabPoint A, B, C;
            public readonly int Shade;
            public Face(LabPoint a, LabPoint b, LabPoint c, int shade)
            {
                A = a; B = b; C = c; Shade = shade;
            }
        }

        public static Face[] Build(Drone kind)
        {
            var result = new List<Face>();
            void Hull(double x, double y, double z, double w, double h, double depth,
                int sides, double angle, int shade)
            {
                LabPoint Point(double u, double v, double d) => new LabPoint(
                    (x + u * Math.Cos(angle) - v * Math.Sin(angle)) * .001,
                    (y + u * Math.Sin(angle) + v * Math.Cos(angle)) * .001, (z + d) * .001);
                LabPoint Rim(int i) => Point(w * Math.Cos(i * 2 * Math.PI / sides),
                    h * Math.Sin(i * 2 * Math.PI / sides), 0);
                for (int i = 0; i < sides; i++)
                {
                    var a = Rim(i);
                    var b = Rim((i+1) % sides);
                    result.Add(new Face(a, b, Point(0,0,-depth), shade + i % 2));
                    result.Add(new Face(b, a, Point(0,0,depth), shade + 1));
                }
            }

            switch (kind)
            {
                case Drone.Mite:
                    Hull(0,0,0,22,31,17,4,0,0);
                    for (int sign=-1; sign<=1; sign+=2)
                        Hull(28*sign,9,0,10,23,6,3,-sign*.65,2);
                    break;
                case Drone.Orbiter:
                    Hull(0,0,0,24,21,20,8,0,0);
                    for (int i=0; i<6; i++)
                    {
                        double a = i*Math.PI/3;
                        Hull(36*Math.Cos(a),36*Math.Sin(a),0,9,17,8,4,a,2);
                    }
                    break;
                case Drone.Sentinel:
                    Hull(0,0,0,31,38,20,6,Math.PI/2,0);
                    for (int sign=-1; sign<=1; sign+=2)
                        Hull(34*sign,0,0,10,32,10,4,sign*.15,2);
                    break;
                case Drone.Guardian:
                    Hull(0,0,0,45,45,27,8,0,0);
                    for (int i=0; i<8; i++)
                    {
                        double a = i*Math.PI/4;
                        Hull(61*Math.Cos(a),61*Math.Sin(a),0,22,14,16,4,a,2);
                    }
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(kind));
            }
            Hull(0,0,kind == Drone.Guardian ? -29 : -20,13,8,6,6,0,4);
            return result.ToArray();
        }
    }
}
