using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace PulseArena
{
    public sealed partial class ResultStore
    {
        const string ClaimFolder = "local-rewards";

        internal sealed class Progress
        {
            public long Matches, Xp, Credits, BonusCredits, Hits, Attempts, Labs, Waves, Guardians;
            public int Level = 1;
            public long LevelXp, Goal = 250;
            public bool Incomplete, ClockRollback;
            public string Day;
            public Mission[] Missions;
        }

        internal sealed class Mission
        {
            public readonly string Id, Title;
            public readonly long Value;
            public readonly int Target, Reward;
            public readonly bool Daily;
            public bool Claimed;

            internal Mission(string id,string title,long value,int target,int reward,bool daily = false)
            {
                Id = id;
                Title = title;
                Value = value;
                Target = target;
                Reward = reward;
                Daily = daily;
            }

            public string FileName(string day) => Id + (Daily ? "_" + day : "") + ".claim";

            public string Receipt(string day) =>
                Checked(FormattableString.Invariant($"local-claim-v1|{Id}|{day}|{Reward}"));
        }

        sealed class DayTotals { public long Labs, Waves; }

        // Stable reward IDs are independent of UI text and order. Future changes to the
        // thresholds or values require a new version and migration for existing receipts.
        static Mission[] Goals(Progress p,DayTotals today) => new[]
        {
            new Mission("lab-day","Finish Target Lab",today.Labs,1,20,true),
            new Mission("waves-day","Clear defense waves",today.Waves,2,25,true),
            new Mission("first-lab","First Target Lab",p.Labs,1,15),
            new Mission("two-waves","Defense veteran",p.Waves,2,20),
            new Mission("guardian","Defeat the Guardian",p.Guardians,1,30)
        };

        static readonly Mission[] Catalog = Goals(new Progress(),new DayTotals());

        static bool ClaimName(string name)
        {
            if (!name.EndsWith(".claim",StringComparison.Ordinal)) return false;
            foreach (var goal in Catalog)
            {
                if (!goal.Daily && name == goal.FileName(null)) return true;
                if (goal.Daily && name.Length == goal.Id.Length + 17 &&
                    name.StartsWith(goal.Id + "_",StringComparison.Ordinal) &&
                    ValidDay(name.Substring(goal.Id.Length+1,10))) return true;
            }
            return false;
        }

        static string[] ReadClaim(string path)
        {
            if (new FileInfo(path).Length > 256) return null;
            string text = File.ReadAllText(path,Encoding.UTF8);
            var fields = text.Split('|');
            if (fields.Length != 5 || !ValidDay(fields[2])) return null;
            var goal = Array.Find(Catalog,m => m.Id == fields[1]);
            return goal != null && PublishedName(Path.GetFileName(path)) == goal.FileName(fields[2])
                && goal.Receipt(fields[2]) == text ? fields : null;
        }

        internal static Progress Summarize(string root) => Summarize(root,DateTime.Today);

        // Totals are always recomputed from committed events. A claim and a balance
        // cannot be torn apart by an interrupted write because there is no balance file.
        internal static Progress Summarize(string root,DateTime localDay)
        {
            lock (Gate)
            {
                CheckRoot(root);
                var p = new Progress { Day = DateKey(localDay) };
                var days = new Dictionary<string,DayTotals>(StringComparer.Ordinal);
                var ids = new HashSet<string>(StringComparer.Ordinal);
                for (int i=0;i<SoloFolders.Length;i++)
                {
                    foreach (string file in Recover(Path.Combine(root,SoloFolders[i])))
                    {
                        var r = Read(file,out string day);
                        if (r == null || (int)r.Mode != i || !ids.Add(r.MatchId))
                        {
                            p.Incomplete = true;
                            continue;
                        }
                        p.Matches++;
                        p.Xp += r.Xp;
                        p.Credits += r.Credits;
                        p.Hits += r.Hits;
                        p.Attempts += r.Attempts;
                        if (r.Mode == SoloMode.TargetLab) p.Labs++;
                        if (r.Mode == SoloMode.DroneDefense) p.Waves += r.ClearedStages;
                        if (r.Mode == SoloMode.Guardian && r.Result == Outcome.Cleared) p.Guardians++;
                        if (day == null) continue;
                        if (string.CompareOrdinal(day,p.Day)>0) p.ClockRollback = true;
                        if (!days.TryGetValue(day,out var totals)) days[day] = totals = new DayTotals();
                        if (r.Mode == SoloMode.TargetLab) totals.Labs++;
                        if (r.Mode == SoloMode.DroneDefense) totals.Waves += r.ClearedStages;
                    }
                }
                p.LevelXp = p.Xp;
                while (p.Level < 20 && p.LevelXp >= p.Goal)
                {
                    p.LevelXp -= p.Goal;
                    p.Level++;
                    p.Goal += 100;
                }
                days.TryGetValue(p.Day,out var today);
                p.Missions = Goals(p,today ?? new DayTotals());
                foreach (string file in Recover(Path.Combine(root,ClaimFolder),true))
                {
                    var fields = ReadClaim(file);
                    if (fields == null) { p.Incomplete = true; continue; }
                    string day = fields[2];
                    if (string.CompareOrdinal(day,p.Day)>0) p.ClockRollback = true;
                    var goal = Array.Find(p.Missions,m => m.Id == fields[1]);
                    // Recheck historical eligibility using the date in the immutable claim.
                    long value = goal.Value;
                    if (goal.Daily)
                    {
                        days.TryGetValue(day,out var totals);
                        value = totals == null ? 0 : goal.Id == "lab-day" ? totals.Labs : totals.Waves;
                    }
                    if (value < goal.Target) { p.Incomplete = true; continue; }
                    p.BonusCredits += goal.Reward;
                    if (!goal.Daily || day == p.Day) goal.Claimed = true;
                }
                p.Credits += p.BonusCredits;
                return p;
            }
        }

        internal static bool Claim(string root,string id,string day) => Claim(root,id,day,DateTime.Today);

        internal static bool Claim(string root,string id,string day,DateTime localDay)
        {
            lock (Gate)
            {
                // Never trust the displayed progress, date or caller for the reward value.
                if (day != DateKey(localDay)) return false;
                var p = Summarize(root,localDay);
                var goal = Array.Find(p.Missions,m => m.Id == id);
                if (p.Incomplete || goal == null || goal.Claimed || goal.Value < goal.Target ||
                    (goal.Daily && p.ClockRollback)) return false;
                string folder = Path.Combine(root,ClaimFolder);
                Directory.CreateDirectory(folder);
                Publish(Path.Combine(folder,goal.FileName(day)),goal.Receipt(day));
                return true;
            }
        }
    }
}
