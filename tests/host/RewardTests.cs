using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace PulseArena.Tests
{
    public sealed class RewardTests
    {
        static readonly DateTime Day = new DateTime(2026,12,31);
        const string Today = "2026-12-31";
        string root;
        string Labs => Path.Combine(root,"target-lab");
        string Claims => Path.Combine(root,"local-rewards");
        ResultStore store;

        [SetUp]
        public void Setup()
        {
            root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
            store = new ResultStore(Labs);
        }

        [TearDown]
        public void Cleanup() => Directory.Delete(root,true);

        static MatchReceipt Lab(string id) => new MatchReceipt(id,7,225,2,3,2);
        static MatchReceipt TwoWaves(string id) =>
            new MatchReceipt(id,2,SoloMode.DroneDefense,Outcome.Timeout,1100,6,8,2,6);
        static MatchReceipt Guardian(string id) =>
            new MatchReceipt(id,3,SoloMode.Guardian,Outcome.Cleared,1050,8,9,3,3);

        ResultStore.Progress Summary(int offset=0) => ResultStore.Summarize(root,Day.AddDays(offset));
        bool Claim(string id,int offset=0) => ResultStore.Claim(root,id,
            Day.AddDays(offset).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),Day.AddDays(offset));
        static ResultStore.Mission Goal(ResultStore.Progress p,string id) => p.Missions.Single(m => m.Id == id);

        static string Legacy(string payload)
        {
            using var sha = SHA256.Create();
            return payload + "|" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(payload)));
        }

        [Test]
        public void LegacyResultsRetainTotalsAndCannotBeRedatedByRetries()
        {
            Directory.CreateDirectory(Labs);
            string defense = Directory.CreateDirectory(Path.Combine(root,"defense")).FullName;
            string lab = Path.Combine(Labs,"0000000000000000001_l.lab");
            string wave = Path.Combine(defense,"0000000000000000001_w.lab");
            string original = Legacy("local-lab-v1|1|l|7|225|2|3|2|120|12");
            File.WriteAllText(lab,original);
            File.WriteAllText(wave,Legacy($"defense-v1|1|w|2|1100|6|8|{(int)SoloMode.DroneDefense}|{(int)Outcome.Timeout}|2|6|260|20"));
            Assert.IsFalse(store.Save(Lab("l"),Day));
            Assert.IsFalse(new ResultStore(defense).Save(TwoWaves("w"),Day));
            Assert.AreEqual(original,File.ReadAllText(lab));
            var p = Summary();
            Assert.IsFalse(p.Incomplete);
            Assert.AreEqual(380,p.Xp);
            Assert.AreEqual(32,p.Credits);
            Assert.Zero(p.Missions.Where(m => m.Daily).Sum(m => m.Value));
            Assert.IsFalse(Claim("lab-day"));
            Assert.IsTrue(Claim("first-lab"));
            Assert.IsTrue(Claim("two-waves"));
            Assert.AreEqual(67,Summary().Credits);
        }

        [Test]
        public void LocalCalendarRolloverRequiresFreshPlayAndRejectsStaleUi()
        {
            store.Save(Lab("first"),Day);
            Assert.IsTrue(Claim("lab-day"));
            Assert.IsTrue(Claim("first-lab"));
            var p = Summary(1);
            Assert.AreEqual("2027-01-01",p.Day);
            Assert.IsTrue(Goal(p,"first-lab").Claimed);
            Assert.IsFalse(Goal(p,"lab-day").Claimed);
            Assert.IsFalse(Claim("first-lab",1));
            Assert.IsFalse(Claim("lab-day",1));
            Assert.IsFalse(store.Save(Lab("first"),Day.AddDays(1)));
            Assert.Zero(Goal(Summary(1),"lab-day").Value);
            store.Save(Lab("second"),Day.AddDays(1));
            Assert.IsFalse(ResultStore.Claim(root,"lab-day",Today,Day.AddDays(1)));
            Assert.IsTrue(Claim("lab-day",1));
            Assert.IsFalse(Claim("lab-day",1));
            Assert.AreEqual(55,Summary(1).BonusCredits);
            Assert.AreEqual(79,Summary(1).Credits);
            Assert.AreEqual(240,Summary(1).Xp);
            Assert.IsTrue(Summary().ClockRollback);
            Assert.IsFalse(Claim("lab-day"));
        }

        [Test]
        public void BackdatedDailyCannotBeMintedEvenIfNeverClaimed()
        {
            store.Save(Lab("future"),Day.AddDays(1));
            store.Save(Lab("earlier"),Day);
            Assert.IsTrue(Summary().ClockRollback);
            Assert.IsFalse(Claim("lab-day"));
            Assert.IsTrue(Claim("first-lab"));
            Assert.IsTrue(Claim("lab-day",1));
            Assert.IsFalse(Summary(1).ClockRollback);
            Assert.AreEqual(35,Summary().BonusCredits);
        }

        [Test]
        public void ClaimsRecheckCurrentStateAndIgnoreTamperedView()
        {
            var first = Summary();
            Assert.IsFalse(Claim("first-lab"));
            Assert.IsFalse(Claim("../first-lab"));
            Assert.IsFalse(Claim(null));
            Assert.IsFalse(Directory.Exists(Claims));
            first.Missions[0] = first.Missions[2];
            first.Credits = int.MaxValue;
            Assert.IsFalse(Claim("lab-day"));
            new ResultStore(Path.Combine(root,"defense")).Save(TwoWaves("d"),Day);
            new ResultStore(Path.Combine(root,"guardian")).Save(Guardian("g"),Day);
            Assert.AreEqual(2,Goal(Summary(),"waves-day").Value);
            Assert.IsTrue(Claim("waves-day"));
            Assert.IsTrue(Claim("two-waves"));
            Assert.IsTrue(Claim("guardian"));
            Assert.IsFalse(Claim("guardian",1));
            Assert.AreEqual(75,Summary(1).BonusCredits);
            Assert.AreEqual(3,Directory.GetFiles(Claims).Length);
        }

        [Test]
        public void ParallelRetriesIssueOneMatchAndOneClaim()
        {
            int matches = 0, awards = 0;
            Parallel.For(0,12,i =>
            {
                if (new ResultStore(Labs).Save(Lab("single"),Day)) Interlocked.Increment(ref matches);
                if (Claim("lab-day")) Interlocked.Increment(ref awards);
            });
            Assert.AreEqual(1,matches);
            Assert.AreEqual(1,awards);
            var p = Summary();
            Assert.AreEqual(120,p.Xp);
            Assert.AreEqual(32,p.Credits);
            Assert.AreEqual(1,p.Matches);
        }

        [Test]
        public void InterruptedPublishRecoversValidStagedResultAndClaimOnce()
        {
            store.Save(Lab("one"),Day);
            Assert.IsTrue(Claim("lab-day"));
            var result = Directory.GetFiles(Labs).Single();
            var claim = Directory.GetFiles(Claims).Single();
            File.Move(result,result+".pending");
            File.Move(claim,claim+".pending");
            Assert.AreEqual(32,Summary().Credits);
            Assert.IsTrue(File.Exists(result) && File.Exists(claim));
            Assert.IsFalse(new ResultStore(Labs).Save(Lab("one"),Day));
            Assert.IsFalse(Claim("lab-day"));
            File.Copy(result,result+".pending");
            File.Copy(claim,claim+".pending");
            Assert.AreEqual(32,Summary().Credits);
            Assert.AreEqual(1,Directory.GetFiles(Claims).Length);
            Assert.AreEqual(1,Directory.GetFiles(Labs).Length);
        }

        [Test]
        public void TornStagesDoNotPublishAndCanBeRetried()
        {
            store.Save(Lab("one"),Day);
            Assert.IsTrue(Claim("lab-day"));
            foreach (var path in new[] { Directory.GetFiles(Labs).Single(),Directory.GetFiles(Claims).Single() })
            {
                File.Move(path,path+".pending");
                File.WriteAllText(path+".pending","partial");
            }
            Assert.Zero(Summary().Credits);
            Assert.IsTrue(store.Save(Lab("one"),Day));
            Assert.IsTrue(Claim("lab-day"));
            Assert.AreEqual(32,Summary().Credits);
        }

        [Test]
        public void CorruptClaimIsPreservedAndCannotBeReissued()
        {
            store.Save(Lab("one"),Day);
            Assert.IsTrue(Claim("lab-day"));
            var path = Directory.GetFiles(Claims).Single();
            var damaged = File.ReadAllText(path).Replace("|20|","|200|");
            File.WriteAllText(path,damaged);
            Assert.IsTrue(Summary().Incomplete);
            Assert.AreEqual(12,Summary().Credits);
            Assert.IsFalse(Claim("lab-day"));
            Assert.AreEqual(damaged,File.ReadAllText(path));
        }

        [Test]
        public void DuplicateMatchIdsAcrossModesDoNotDoubleCredit()
        {
            store.Save(Lab("same"),Day);
            var defense = Path.Combine(root,"defense");
            Assert.Throws<InvalidDataException>(() => new ResultStore(defense).Save(TwoWaves("same"),Day));
            Assert.IsFalse(Summary().Incomplete);
            // A copied legacy directory can still introduce a conflict during migration.
            var other = Path.Combine(root,"old");
            new ResultStore(other).Save(TwoWaves("same"),Day);
            Directory.Move(other,defense);
            var p = Summary();
            Assert.IsTrue(p.Incomplete);
            Assert.AreEqual(1,p.Matches);
            Assert.AreEqual(12,p.Credits);
            Assert.IsFalse(Claim("lab-day"));
        }

        [Test]
        public void ResetPreflightKeepsRecordsThenDeletesOwnedStagesAndBonuses()
        {
            store.Save(Lab("one"),Day);
            Assert.IsTrue(Claim("lab-day"));
            File.WriteAllText(Path.Combine(Claims,"other.claim"),"foreign");
            File.WriteAllText(Path.Combine(Claims,"guardian.claim.pending"),"interrupted");
            ResultStore.ValidateClear(root);
            Assert.AreEqual(3,Directory.GetFiles(Claims).Length);
            Assert.AreEqual(1,Directory.GetFiles(Labs).Length);
            ResultStore.ClearSoloHistory(root);
            Assert.Zero(Summary().Credits);
            Assert.IsEmpty(Directory.GetFiles(Labs));
            Assert.AreEqual("foreign",File.ReadAllText(Directory.GetFiles(Claims).Single()));
        }

        [Test,Platform("Linux")]
        public void LinkedRewardsFailBeforeDeletingAnyHistory()
        {
            store.Save(Lab("one"),Day);
            Directory.CreateSymbolicLink(Claims,Labs);
            Assert.Throws<InvalidDataException>(() => Summary());
            Assert.Throws<InvalidDataException>(() => ResultStore.ValidateClear(root));
            Assert.Throws<InvalidDataException>(() => ResultStore.ClearSoloHistory(root));
            Assert.AreEqual("one",store.Latest().MatchId);
        }
    }
}
