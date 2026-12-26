using System;
using System.Collections.Generic;

namespace PulseArena
{
    public enum LabPhase { Ready, Playing, Paused, Finished, Cancelled }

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

    // Local input only. The caller resolves the ray against the current virtual target.
    // A remote peer must never be trusted to supply a hit flag.
    public readonly struct LabEvent
    {
        public readonly string MatchId, Member;
        public readonly long EventId, TargetId;
        public readonly bool Hit;

        public LabEvent(string matchId, string member, long eventId, long targetId, bool hit)
        {
            MatchId = matchId;
            Member = member;
            EventId = eventId;
            TargetId = targetId;
            Hit = hit;
        }
    }

    public sealed class MatchReceipt
    {
        public string MatchId { get; }
        public int Seed { get; }
        public int Score { get; }
        public int Hits { get; }
        public int Attempts { get; }
        public int BestStreak { get; }
        public SoloMode Mode { get; }
        public Outcome Result { get; }
        public int ClearedStages { get; }
        public int Defeated { get; }
        public int Xp => Mode == SoloMode.TargetLab ? 100 + 10 * Hits :
            100 + 10 * Defeated + 50 * ClearedStages;
        public int Credits => 10 + (Mode == SoloMode.TargetLab ? Hits : Defeated + 2 * ClearedStages);

        internal MatchReceipt(string id, int seed, SoloMode mode, Outcome result,
            int score, int hits, int attempts, int cleared, int defeated)
        {
            ValidateId(id);
            int stages = mode == SoloMode.Guardian ? 3 : 5;
            int perStage = mode == SoloMode.Guardian ? 1 : 3;
            if ((mode != SoloMode.DroneDefense && mode != SoloMode.Guardian) ||
                (result != Outcome.Cleared && result != Outcome.ReactorLost && result != Outcome.Timeout) ||
                cleared < 0 || cleared > stages || (result == Outcome.Cleared) != (cleared == stages) ||
                defeated < cleared * perStage || defeated > Math.Min((cleared+1)*perStage, stages*perStage) ||
                score != defeated * 100 + cleared * 250 || hits < 0 || hits > attempts ||
                attempts > 600 || defeated > 3 * hits)
                throw new ArgumentException("Invalid defense totals.");
            MatchId = id;
            Seed = seed;
            Mode = mode;
            Result = result;
            Score = score;
            Hits = hits;
            Attempts = attempts;
            ClearedStages = cleared;
            Defeated = defeated;
        }

        internal static void ValidateId(string id)
        {
            if (string.IsNullOrEmpty(id) || id.Length > 64)
                throw new ArgumentException("Invalid match identifier.", nameof(id));
            foreach (char c in id)
                if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' ||
                    c >= '0' && c <= '9' || c == '-' || c == '_'))
                    throw new ArgumentException("Invalid match identifier.", nameof(id));
        }

        public MatchReceipt(string matchId, int seed, int score, int hits, int attempts, int bestStreak)
        {
            ValidateId(matchId);
            if (attempts < 0 || attempts > 150 || hits < 0 || hits > attempts ||
                bestStreak < 0 || bestStreak > hits || (hits > 0 && bestStreak == 0) ||
                hits > bestStreak * (attempts - hits + 1) ||
                score < hits * 100 || score > hits * 200 || score % 25 != 0)
                throw new ArgumentException("Invalid Target Lab totals.");
            MatchId = matchId;
            Seed = seed;
            Score = score;
            Hits = hits;
            Attempts = attempts;
            BestStreak = bestStreak;
        }
    }

    /// <summary>Single-player Target Lab rules. Positions are in metres, clock inputs in monotonic seconds.</summary>
    public sealed class LabRound
    {
        public const string SoloMember = "guest";
        public const double MinimumClearance = .15;
        public const double DefaultClearance = .30;
        const double Footprint = .105; // Outer radius of the placement ring.

        public const double Radius = 0.074;
        public const float OrbitRadius = .093f;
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

        readonly LabPoint[] layout = new LabPoint[Slots.Length];
        readonly List<LabEvent> accepted = new List<LabEvent>();
        readonly HashSet<long> eventIds = new HashSet<long>();
        int sequence;
        long lastTick;
        long elapsed;
        long lastPulse;
        long energy;

        public LabPhase Phase { get; private set; }
        public double SecondsLeft => (Duration - elapsed) / (double)Units;
        public double Energy => energy / (double)Units;
        public bool CanPulse => Phase == LabPhase.Playing && energy >= PulseCost && elapsed - lastPulse >= Cooldown;
        public string MatchId { get; private set; }
        public int Seed { get; private set; }
        public MatchReceipt Receipt { get; private set; }
        public int BestStreak { get; private set; }
        public int Hits { get; private set; }
        public int Attempts { get; private set; }
        public int Score { get; private set; }
        public int Streak { get; private set; }
        public LabPoint Offset => Slot(Hits);
        internal LabPoint Slot(int index) => layout[index % layout.Length];

        // Bind input to a specific presentation, even when a miss or recalibration reuses the same slot.
        public long TargetId { get; private set; }

        public LabRound() => Reset();

        public void Reset() => Reset("lab-" + (++sequence), 0, DefaultClearance);

        public void Reset(string matchId, int seed, double clearanceMetres)
        {
            MatchReceipt.ValidateId(matchId);
            if (!ValidClearance(clearanceMetres))
                throw new ArgumentOutOfRangeException(nameof(clearanceMetres));
            MatchId = matchId;
            Seed = seed;
            Receipt = null;
            BestStreak = 0;
            accepted.Clear();
            eventIds.Clear();
            TargetId++;
            Phase = LabPhase.Ready;
            Hits = Attempts = Score = Streak = 0;
            elapsed = lastTick = 0;
            lastPulse = -Cooldown;
            energy = MaxEnergy;
            Calibrate(clearanceMetres);
        }

        static bool ValidClearance(double metres) => metres >= MinimumClearance && metres < double.PositiveInfinity;

        // The inscribed radius of the tracked surface must include the entire placement ring.
        // Keep the first target centred. Shuffle the remaining seven using a fixed algorithm
        // so identical seeds yield identical layouts on Mono and IL2CPP.
        public bool Calibrate(double clearanceMetres)
        {
            if ((Phase != LabPhase.Ready && Phase != LabPhase.Paused) || !ValidClearance(clearanceMetres))
                return false;
            double scale = Math.Min(1, (clearanceMetres - Footprint) / .19);
            for (int i = 0; i < Slots.Length; ++i)
            {
                LabPoint point = Slots[i];
                layout[i] = new LabPoint(point.X * scale, point.Y, point.Z * scale);
            }
            uint state = unchecked((uint)Seed);
            for (int i = layout.Length - 1; i > 1; --i)
            {
                state = unchecked(state * 1664525u + 1013904223u);
                int j = 1 + (int)((state >> 8) % (uint)i);
                LabPoint saved = layout[i];
                layout[i] = layout[j];
                layout[j] = saved;
            }
            return true;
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

        // Leaving an incomplete match is terminal and cannot create a completion award.
        public void Cancel()
        {
            if (Phase == LabPhase.Cancelled || Phase == LabPhase.Finished) return;
            Phase = LabPhase.Cancelled;
            TargetId++;
            accepted.Clear();
            eventIds.Clear();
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
            {
                Phase = LabPhase.Finished;
                Receipt = ReplayReceipt();
            }
        }

        /// <returns>-1 for rejected input, 0 for a miss, or the number of points earned.</returns>
        public int Pulse(long targetId, bool hit, double nowSeconds) =>
            Pulse(new LabEvent(MatchId, SoloMember, targetId, targetId, hit), nowSeconds);

        public int Pulse(LabEvent input, double nowSeconds)
        {
            if (Phase != LabPhase.Playing || input.MatchId != MatchId || input.Member != SoloMember ||
                input.EventId <= 0 || eventIds.Contains(input.EventId) || input.TargetId != TargetId)
                return -1;
            Tick(nowSeconds);
            if (!CanPulse)
                return -1;

            eventIds.Add(input.EventId);
            accepted.Add(input);
            lastPulse = elapsed;
            energy -= PulseCost;
            Attempts++;
            TargetId++;
            if (!input.Hit)
            {
                Streak = 0;
                return 0;
            }

            Hits++;
            Streak++;
            BestStreak = Math.Max(BestStreak, Streak);
            int points = Points(Streak);
            Score += points;
            return points;
        }

        static int Points(int streak) => Math.Min(200, 100 + 25 * (streak - 1));

        // Fold only events admitted by this round. Never read HUD totals or grant rewards here.
        public MatchReceipt ReplayReceipt()
        {
            if (Phase != LabPhase.Finished) return null;
            int score = 0, hits = 0, streak = 0, best = 0;
            foreach (LabEvent input in accepted)
            {
                if (!input.Hit) { streak = 0; continue; }
                hits++;
                score += Points(++streak);
                best = Math.Max(best, streak);
            }
            return new MatchReceipt(MatchId, Seed, score, hits, accepted.Count, best);
        }

        public static bool WithinStationaryLimit(LabPoint initial, LabPoint current)
        {
            double x = current.X - initial.X, y = current.Y - initial.Y, z = current.Z - initial.Z;
            return x * x + y * y + z * z <= MovementLimit * MovementLimit;
        }

        // The target must be ahead of the camera. Cross-product distance avoids cancellation at tangency.
        public static bool Intersects(LabPoint eye, LabPoint direction, LabPoint target, double radius = Radius)
        {
            double x = target.X - eye.X, y = target.Y - eye.Y, z = target.Z - eye.Z;
            double dx = direction.X, dy = direction.Y, dz = direction.Z;
            double lengthSquared = dx * dx + dy * dy + dz * dz;
            double dot = x * dx + y * dy + z * dz;
            if (!(dot > 0 && dot < double.PositiveInfinity && lengthSquared > 0 && lengthSquared < double.PositiveInfinity))
                return false;

            double cx = y * dz - z * dy, cy = z * dx - x * dz, cz = x * dy - y * dx;
            return cx * cx + cy * cy + cz * cz <= radius * radius * lengthSquared;
        }
    }
}
