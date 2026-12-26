using System;

namespace PulseArena
{
    public enum SoloMode { TargetLab, DroneDefense, Guardian }
    public enum Emitter { Prism, Arc, Echo, Halo, Nova }
    public enum Support { PhaseGuard, EnergyBloom, TimeRipple, SignalLens }
    public enum Drone { Mite, Orbiter, Sentinel, Guardian }
    public enum Outcome { Pending, Cleared, ReactorLost, Timeout, Cancelled }
    public enum Shot { Rejected, Miss, Shield, Hit, Cleared }

    // All timings are active milliseconds. Each step advances 50 ms, including on slow frames.
    public sealed class DefenseRound
    {
        public sealed class Contact
        {
            public Drone Kind { get; internal set; }
            public int Health { get; internal set; }
            public int MaxHealth { get; internal set; }
            public bool Alive => Health > 0;
            public Emitter Required => (MaxHealth - Health) % 2 == 0 ? Emitter.Prism : Emitter.Arc;
            public double Radius => Kind == Drone.Guardian ? .088 : .052;
            public const float Rim = .059f;
            public float RimScale(bool lens) => Kind == Drone.Guardian ? 1.65f : lens ? 1.10f : 1;
            public double HitRadius(bool lens) => Math.Max(Rim*RimScale(lens),Radius*(lens?1.25:1));
        }

        readonly Contact[] contacts = { new Contact(), new Contact(), new Contact() };
        static readonly Drone[,] Waves =
        {
            { Drone.Mite, Drone.Mite, Drone.Mite },
            { Drone.Orbiter, Drone.Mite, Drone.Orbiter },
            { Drone.Mite, Drone.Sentinel, Drone.Orbiter },
            { Drone.Orbiter, Drone.Sentinel, Drone.Orbiter },
            { Drone.Sentinel, Drone.Orbiter, Drone.Sentinel }
        };
        static readonly int[] Costs = { 10, 20, 3, 30, 32 };
        static readonly int[] Delays = { 400, 800, 200, 2000, 1450 };
        static readonly int[] Durations = { 4000, 0, 5000, 6000 };
        const int Step = 50;
        long previous;
        int remainder, elapsed, energy = 100000, lastFire = -2000, nextFire;
        int nextAbility, effectEnd, hazard, recovery, breakTime, volley, motion;
        double radius;
        bool linked;
        public bool Boss { get; }
        public int Seed { get; }
        public int Stage { get; private set; } = 1;
        public int StageCount => Boss ? 3 : 5;
        public int Reactor { get; private set; } = 100;
        public int Energy => energy / 1000;
        public int Score { get; private set; }
        public int Hits { get; private set; }
        public int Attempts { get; private set; }
        public int Kills { get; private set; }
        public int Strikes { get; private set; }
        public int Blocks { get; private set; }
        // Effective damage excludes overkill, misses and shielded contacts.
        public int ShotDamage { get; private set; }
        public static int GunCount => Costs.Length;
        public static int GunCost(Emitter gun) => Costs[(int)gun];
        public static int Interval(Emitter gun) => Delays[(int)gun];
        public static int Power(Emitter gun) => gun == Emitter.Nova ? 3 : gun == Emitter.Arc ? 2 : 1;
        public int LastDamage { get; private set; }
        public LabPhase Phase { get; private set; } = LabPhase.Ready;
        public Outcome Result { get; private set; }
        public string MatchId { get; }
        public MatchReceipt Receipt { get; private set; }
        public int StrikesLeft => Stage - volley;
        public Emitter Tool { get; private set; }
        public Support Ability { get; private set; }
        public Support ActiveEffect { get; private set; }
        public bool Guided { get; private set; }
        public bool NeedsAbility => Guided && Kills == 3;
        public bool Between => breakTime > 0;
        public bool Exposed => recovery > 0;
        public bool Linking => linked;
        public int SecondsLeft => (Limit - elapsed + 999) / 1000;
        public int HazardMs => hazard;
        public int RecoveryMs => recovery;
        public int EffectMs => Math.Max(0, effectEnd - elapsed);
        public int AbilityMs => Math.Max(0, nextAbility - elapsed);
        public int ReloadMs => Math.Max(0, nextFire - elapsed);
        public int Cost => Costs[(int)Tool];
        public bool Lens => EffectMs > 0 && ActiveEffect == Support.SignalLens;
        public bool Guard => EffectMs > 0 && ActiveEffect == Support.PhaseGuard;
        public int Limit => Boss ? 90000 : 120000;
        public double MotionSeconds => motion / 1000.0;
        public bool CanFire => Phase == LabPhase.Playing && !Between && !NeedsAbility &&
            ReloadMs == 0 && Energy >= Cost;
        public bool CanSupport => Phase == LabPhase.Playing && !Between && AbilityMs == 0 &&
            (!Guided || NeedsAbility);
        public long Revision { get; private set; }
        public Contact At(int index) => contacts[index];

        public DefenseRound(bool boss, int seed, bool guided = false, string matchId = null)
        {
            MatchId = matchId ?? Guid.NewGuid().ToString("N");
            MatchReceipt.ValidateId(MatchId);
            Boss = boss;
            Seed = seed;
            Guided = guided && !boss;
            Spawn();
        }

        void Spawn()
        {
            Revision++;
            volley = recovery = 0;
            hazard = Boss ? 3500 - Stage * 500 : 6500 - Stage * 500;
            for (int i = 0; i < 3; i++)
            {
                var c = contacts[i];
                c.Kind = Boss ? Drone.Guardian : Waves[Stage - 1, i];
                c.MaxHealth = c.Health = Boss ? (i == 0 ? 2 + Stage * 2 : 0) :
                    c.Kind == Drone.Sentinel ? 2 : c.Kind == Drone.Orbiter ? (Stage >= 4 ? 3 : 2) : 1;
            }
        }

        // Positions stay within the inset radius computed at placement. Orbiters oscillate
        // within their lane so the near edge and adjacent slots stay clear.
        public LabPoint Position(int index, bool still)
        {
            var c = contacts[index];
            double wave = still ? 0 : Math.Sin(motion * .0016 + (Seed & 255) + index);
            if (Boss) return new LabPoint((radius - .107) * .45 * wave, .18, 0);
            int lane = ((index + (int)((uint)Seed % 3) + Stage - 1) % 3) - 1;
            double distance = radius - .066;
            double drift = c.Kind == Drone.Orbiter ? wave : 0;
            return new LabPoint(lane * distance * .93, (lane == 0 ? .235 : .128) + drift * .025,
                distance * .32 * drift);
        }

        static bool Clock(double now) => now >= 0 && now < 1e12;
        public bool Start(double now, double clearance)
        {
            if ((Phase != LabPhase.Ready && Phase != LabPhase.Paused) || !Clock(now) ||
                !(clearance >= LabRound.MinimumClearance && clearance <= LabRound.DefaultClearance) ||
                Math.Round(now * 1000) < previous) return false;
            previous = (long)Math.Round(now * 1000);
            radius = clearance;
            Phase = LabPhase.Playing;
            return true;
        }

        public void Pause()
        {
            if (Phase != LabPhase.Playing) return;
            Release();
            Revision++;
            Phase = LabPhase.Paused;
        }

        public void Cancel()
        {
            if (Result == Outcome.Pending) Finish(Outcome.Cancelled);
        }

        void Finish(Outcome outcome)
        {
            if (outcome != Outcome.Cancelled)
                Receipt = new MatchReceipt(MatchId,Seed,Boss ? SoloMode.Guardian : SoloMode.DroneDefense,
                    outcome,Score,Hits,Attempts,(Score-Kills*100)/250,Kills);
            Result = outcome;
            Phase = outcome == Outcome.Cancelled ? LabPhase.Cancelled : LabPhase.Finished;
            Release();
            Revision++;
        }

        public void Tick(double now)
        {
            if (Phase != LabPhase.Playing) return;
            if (!Clock(now)) { Pause(); return; }
            long stamp = (long)Math.Round(now * 1000);
            if (stamp < previous || stamp - previous > 500) { Pause(); return; }
            remainder += (int)(stamp - previous);
            previous = stamp;
            while (remainder >= Step && Phase == LabPhase.Playing)
            {
                remainder -= Step;
                elapsed += Step;
                if (elapsed >= Limit) { Finish(Outcome.Timeout); return; }
                if (elapsed - lastFire > 1500) energy = Math.Min(100000, energy + 15 * Step);
                if (Between)
                {
                    breakTime -= Step;
                    if (!Between) { Stage++; Spawn(); }
                    continue;
                }
                int advance = EffectMs > 0 && ActiveEffect == Support.TimeRipple ? Step / 2 : Step;
                motion += advance;
                if (Guided) continue;
                if (Exposed)
                {
                    recovery = Math.Max(0, recovery - advance);
                    if (!Exposed) { hazard = 3500 - Stage * 500; Revision++; }
                    continue;
                }
                hazard -= advance;
                if (hazard <= 0) Strike();
            }
        }

        void Strike()
        {
            Strikes++;
            int damage = Boss ? 13 : 0;
            if (!Boss)
                foreach (var c in contacts)
                    if (c.Alive) damage += c.Kind == Drone.Sentinel ? 10 : 6;
            if (Guard) Blocks++;
            LastDamage = Guard ? 0 : damage;
            Reactor = Math.Max(0, Reactor - LastDamage);
            if (Reactor == 0) { Finish(Outcome.ReactorLost); return; }
            if (!Boss) hazard = 6500 - Stage * 500;
            else if (++volley < Stage) hazard = 600;
            else
            {
                recovery = 3500;
                volley = 0;
                Revision++;
            }
        }

        public void CycleTool() => SelectGun((Emitter)(((int)Tool + 1) % GunCount));

        public bool SelectGun(Emitter gun)
        {
            if (Guided || (uint)gun >= GunCount ||
                (Phase != LabPhase.Ready && Phase != LabPhase.Playing)) return false;
            if (Tool == gun) return true;
            // Keep energy, reload and Echo release cost across swaps.
            Release();
            Tool = gun;
            Revision++;
            return true;
        }

        public void CycleAbility()
        {
            if (!Guided && Phase == LabPhase.Playing)
                Ability = (Support)(((int)Ability + 1) % 4);
        }

        public bool Activate()
        {
            if (!CanSupport) return false;
            ActiveEffect = Ability;
            effectEnd = elapsed + Durations[(int)Ability];
            nextAbility = elapsed + 10000;
            if (Ability == Support.EnergyBloom)
            {
                Reactor = Math.Min(100, Reactor + 20);
                energy = Math.Min(100000, energy + 40000);
            }
            if (NeedsAbility) { Guided = false; CompleteStage(); }
            return true;
        }

        public void Skip()
        {
            if (!Guided || Phase != LabPhase.Playing) return;
            Guided = false;
            if (Kills == 3) CompleteStage();
        }

        public void Release()
        {
            if (!linked) return;
            linked = false;
            nextFire = elapsed + 1000;
        }

        internal bool Protected(Contact c) => (Boss && !Exposed) ||
            (c.Kind == Drone.Sentinel && c.Required != Tool);

        // -1 is a legitimate miss. The controller supplies a local ray result and the
        // revision of the visible formation, never a caller-supplied damage amount.
        public Shot Fire(int index, long revision)
        {
            if (!CanFire || revision != Revision || index < -1 || index >= 3 ||
                (index >= 0 && !contacts[index].Alive)) return Shot.Rejected;
            Revision++;
            ShotDamage = 0;
            Attempts++;
            lastFire = elapsed;
            nextFire = elapsed + Delays[(int)Tool];
            linked = Tool == Emitter.Echo;
            energy -= Cost * 1000;
            if (index == -1) return Shot.Miss;
            if (Protected(contacts[index])) return Shot.Shield;
            Hits++;
            Damage(index, Power(Tool));
            if (Tool == Emitter.Halo || Tool == Emitter.Arc)
            {
                for (int i = 0; i < 3; i++)
                {
                    if (i == index || !contacts[i].Alive || Protected(contacts[i])) continue;
                    Damage(i, 1);
                    if (Tool == Emitter.Arc) break;
                }
            }
            foreach (var c in contacts) if (c.Alive) return Shot.Hit;
            Release();
            if (!NeedsAbility) CompleteStage();
            return Shot.Cleared;
        }

        void Damage(int index, int damage)
        {
            var c = contacts[index];
            int applied = Math.Min(c.Health,c.Kind == Drone.Sentinel ? 1 : damage);
            c.Health -= applied;
            ShotDamage += applied;
            if (!c.Alive) { Score += 100; Kills++; }
        }

        void CompleteStage()
        {
            Score += 250;
            if (Stage == StageCount) Finish(Outcome.Cleared);
            else breakTime = 2000;
        }
    }
}
