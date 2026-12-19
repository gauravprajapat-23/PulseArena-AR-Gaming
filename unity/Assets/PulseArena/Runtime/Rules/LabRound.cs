using System;

namespace PulseArena
{
    public enum LabPhase { Ready, Playing, Paused, Finished }

    public readonly struct LabPoint
    {
        public readonly double X, Y, Z;

        public LabPoint(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>Single-player Target Lab rules. Positions are in metres, clock inputs in monotonic seconds.</summary>
    public sealed class LabRound
    {
        public const double Radius = 0.074;
        public const double MovementLimit = 0.45;

        // Use the same precision for the active clock and energy to avoid frame-rate dependent rounding.
        const long Units = 1_000_000;
        const long Duration = 60 * Units;
        const long GapLimit = 500_000;
        const long Cooldown = 400_000;
        const long RecoveryDelay = 1_500_000;
        const long MaxEnergy = 100 * Units;
        const long PulseCost = 10 * Units;
        const long RechargePerSecond = 15;

        static readonly LabPoint[] Slots =
        {
            new LabPoint(0, .16, 0), new LabPoint(-.15, .21, .02),
            new LabPoint(.16, .13, -.02), new LabPoint(-.09, .12, -.04),
            new LabPoint(.095, .22, .01), new LabPoint(0, .13, .04),
            new LabPoint(.18, .17, -.02), new LabPoint(-.17, .14, .01)
        };

        long lastTick;
        long elapsed;
        long lastPulse;
        long energy;

        public LabPhase Phase { get; private set; }
        public double SecondsLeft => (Duration - elapsed) / (double)Units;
        public double Energy => energy / (double)Units;
        public bool CanPulse => Phase == LabPhase.Playing && energy >= PulseCost && elapsed - lastPulse >= Cooldown;
        public int Hits { get; private set; }
        public int Attempts { get; private set; }
        public int Score { get; private set; }
        public int Streak { get; private set; }
        public LabPoint Offset => Slots[Hits % Slots.Length];

        // Bind input to a specific presentation, even when a miss or recalibration reuses the same slot.
        public long TargetId { get; private set; }

        public LabRound() => Reset();

        public void Reset()
        {
            TargetId++;
            Phase = LabPhase.Ready;
            Hits = Attempts = Score = Streak = 0;
            elapsed = lastTick = 0;
            lastPulse = -Cooldown;
            energy = MaxEnergy;
        }

        static bool TryClock(double nowSeconds, out long timestamp)
        {
            timestamp = 0;
            if (!(nowSeconds >= 0 && nowSeconds < long.MaxValue / Units))
                return false;

            timestamp = (long)Math.Round(nowSeconds * Units, MidpointRounding.AwayFromZero);
            return true;
        }

        /// <summary>Call only after safety confirmation, valid tracking and physical placement.</summary>
        public bool Start(double nowSeconds)
        {
            if (Phase != LabPhase.Ready && Phase != LabPhase.Paused)
                return false;
            if (!TryClock(nowSeconds, out long now) || now < lastTick)
                return false;
            lastTick = now;
            Phase = LabPhase.Playing;
            return true;
        }

        public void Pause()
        {
            if (Phase != LabPhase.Playing)
                return;
            Phase = LabPhase.Paused;
            TargetId++;
        }

        public void Tick(double nowSeconds)
        {
            if (Phase != LabPhase.Playing)
                return;
            if (!TryClock(nowSeconds, out long now) || now < lastTick || now - lastTick > GapLimit)
            {
                Pause();
                return;
            }

            long previous = elapsed;
            elapsed = Math.Min(Duration, elapsed + (now - lastTick));
            lastTick = now;
            long regenStart = Math.Max(previous, lastPulse + RecoveryDelay);
            long regenTime = Math.Max(0, elapsed - regenStart);
            energy = Math.Min(MaxEnergy, energy + regenTime * RechargePerSecond);
            if (elapsed == Duration)
                Phase = LabPhase.Finished;
        }

        /// <returns>-1 for rejected input, 0 for a miss, or the number of points earned.</returns>
        public int Pulse(long targetId, bool hit, double nowSeconds)
        {
            if (targetId != TargetId)
                return -1;
            Tick(nowSeconds);
            if (!CanPulse)
                return -1;

            lastPulse = elapsed;
            energy -= PulseCost;
            Attempts++;
            TargetId++;
            if (!hit)
            {
                Streak = 0;
                return 0;
            }

            Hits++;
            Streak++;
            int points = Math.Min(200, 100 + 25 * (Streak - 1));
            Score += points;
            return points;
        }

        public static bool WithinStationaryLimit(LabPoint initial, LabPoint current)
        {
            double x = current.X - initial.X, y = current.Y - initial.Y, z = current.Z - initial.Z;
            return x * x + y * y + z * z <= MovementLimit * MovementLimit;
        }

        // The target must be ahead of the camera. Cross-product distance avoids cancellation at tangency.
        public static bool Intersects(LabPoint eye, LabPoint direction, LabPoint target)
        {
            double x = target.X - eye.X, y = target.Y - eye.Y, z = target.Z - eye.Z;
            double dx = direction.X, dy = direction.Y, dz = direction.Z;
            double lengthSquared = dx * dx + dy * dy + dz * dz;
            double dot = x * dx + y * dy + z * dz;
            if (!(dot > 0 && dot < double.PositiveInfinity && lengthSquared > 0 && lengthSquared < double.PositiveInfinity))
                return false;

            double cx = y * dz - z * dy, cy = z * dx - x * dz, cz = x * dy - y * dx;
            return cx * cx + cy * cy + cz * cz <= Radius * Radius * lengthSquared;
        }
    }
}
