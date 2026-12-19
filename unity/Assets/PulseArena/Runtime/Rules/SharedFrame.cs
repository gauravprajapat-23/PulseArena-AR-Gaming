using System;

namespace PulseArena
{
    /// <summary>Rigid tabletop coordinate frame inferred from three local plane hits, in metres.</summary>
    public sealed class SharedFrame
    {
        public const double Arm = .120;
        const double MaxLengthError = .012, MaxHeightSpread = .008;
        const double MaxDrift = .020, MaxSkew = 8 * Math.PI / 180, MaxYawDrift = 5 * Math.PI / 180;
        readonly LabPoint origin;
        readonly double cos, sin;

        // Geometric fit only. It cannot establish that all devices used the same sheet.
        public int Quality { get; }

        SharedFrame(LabPoint origin, double cos, double sin, int quality)
        {
            this.origin = origin;
            this.cos = cos;
            this.sin = sin;
            Quality = quality;
        }

        public static bool TryCreate(LabPoint origin, LabPoint forward, LabPoint right, out SharedFrame frame)
        {
            frame = null;
            if (!TryFit(origin, forward, right, out double c, out double s, out int quality)) return false;
            frame = new SharedFrame(origin, c, s, quality);
            return true;
        }

        static bool TryFit(LabPoint origin, LabPoint forward, LabPoint right,
            out double cos, out double sin, out int quality)
        {
            cos = sin = 0;
            quality = 0;
            double fx = forward.X - origin.X, fz = forward.Z - origin.Z;
            double rx = right.X - origin.X, rz = right.Z - origin.Z;
            double f = Math.Sqrt(fx*fx + fz*fz), r = Math.Sqrt(rx*rx + rz*rz);
            double height = Math.Max(origin.Y, Math.Max(forward.Y, right.Y)) -
                            Math.Min(origin.Y, Math.Min(forward.Y, right.Y));
            double lengthError = Math.Max(Math.Abs(f-Arm), Math.Abs(r-Arm));
            double cross = rx*fz - rz*fx;
            // Positive comparisons also reject NaN, infinities and degenerate samples.
            if (!(cross > 0 && lengthError <= MaxLengthError && height <= MaxHeightSpread)) return false;
            double skew = Math.Atan2(Math.Abs(rx*fx + rz*fz), cross);
            if (!(skew <= MaxSkew)) return false;

            // Average the two measured headings. Keep gravity vertical and the scale
            // exactly one metre per unit, regardless of local print or aiming errors.
            double c = rx/r + fz/f, s = fx/f - rz/r;
            double norm = Math.Sqrt(c*c + s*s);
            double error = Math.Max(lengthError/MaxLengthError, Math.Max(height/MaxHeightSpread, skew/MaxSkew));
            cos = c/norm;
            sin = s/norm;
            quality = 100 - (int)Math.Round(25*error);
            return true;
        }

        public LabPoint ToWorld(LabPoint local) => Transform(origin,cos,sin,local);

        static LabPoint Transform(LabPoint origin, double cos, double sin, LabPoint local) => new LabPoint(
            origin.X + cos*local.X + sin*local.Z, origin.Y + local.Y,
            origin.Z - sin*local.X + cos*local.Z);

        public bool Stable(LabPoint observedOrigin, LabPoint observedForward, LabPoint observedRight)
        {
            if (!TryFit(observedOrigin, observedForward, observedRight, out double c, out double s, out _))
                return false;
            var f = new LabPoint(0,0,Arm);
            var r = new LabPoint(Arm,0,0);
            return cos*c + sin*s >= Math.Cos(MaxYawDrift) && Near(origin,observedOrigin) &&
                Near(ToWorld(f),Transform(observedOrigin,c,s,f)) &&
                Near(ToWorld(r),Transform(observedOrigin,c,s,r));
        }

        static bool Near(LabPoint a, LabPoint b)
        {
            double dx = a.X-b.X, dy = a.Y-b.Y, dz = a.Z-b.Z;
            return dx*dx + dy*dy + dz*dz <= MaxDrift*MaxDrift;
        }
    }
}
