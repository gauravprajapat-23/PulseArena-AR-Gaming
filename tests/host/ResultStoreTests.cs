using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;

namespace PulseArena.Tests
{
    public sealed class ResultStoreTests
    {
        string folder;
        ResultStore store;

        [SetUp]
        public void SetUp()
        {
            folder = Path.Combine(Path.GetTempPath(), "PulseArena-" + Guid.NewGuid().ToString("N"));
            store = new ResultStore(folder);
        }

        [TearDown]
        public void CleanUp()
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        static MatchReceipt Result(string id, int seed = 7) => new MatchReceipt(id, seed, 225, 2, 3, 2);
        string[] Files() => Directory.GetFiles(folder, "*.lab");

        [Test]
        public void CompletionPersistsExactlyOnceAcrossReopenAndReplay()
        {
            Assert.IsNull(store.Latest());
            var r = new LabRound();
            r.Reset("first", -23, .3);
            r.Start(0);
            r.Pulse(r.TargetId, true, 0);
            for (int frame = 1; frame <= 1800; frame++) r.Tick(frame / 30.0);
            Assert.IsTrue(store.Save(r.Receipt));
            var reopened = new ResultStore(folder);
            Assert.IsFalse(reopened.Save(r.ReplayReceipt()));
            var result = reopened.Latest();
            Assert.AreEqual("first", result.MatchId);
            Assert.AreEqual(-23, result.Seed);
            Assert.AreEqual(100, result.Score);
            Assert.AreEqual(1, result.Hits);
            Assert.AreEqual(1, result.Attempts);
            Assert.AreEqual(1, result.BestStreak);
            Assert.AreEqual(110, result.Xp);
            Assert.AreEqual(11, result.Credits);
            Assert.AreEqual(1, Files().Length);

            r.Reset("second", result.Seed, .3);
            Assert.AreEqual(LabPhase.Ready, r.Phase);
            Assert.IsNull(r.Receipt);
            r.Start(65);
            for (int frame = 1; frame <= 1800; frame++) r.Tick(65 + frame / 30.0);
            Assert.IsTrue(reopened.Save(r.Receipt));
            Assert.IsFalse(store.Save(result));
            Assert.AreEqual("second", store.Latest().MatchId);
            Assert.AreEqual(0, store.Latest().Score);
            Assert.AreEqual(2, Files().Length);
        }

        [Test]
        public void ConflictingRetryPreservesTheFirstRecord()
        {
            store.Save(Result("match"));
            byte[] before = File.ReadAllBytes(Files().Single());
            Assert.Throws<InvalidDataException>(() => store.Save(Result("match", 42)));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(Files().Single()));
            Assert.AreEqual(7, store.Latest().Seed);
        }

        [Test]
        public void CorruptionFallsBackWithoutOverwritingDamagedResult()
        {
            store.Save(Result("first"));
            store.Save(Result("second"));
            var path = Files().Single(p => p.EndsWith("_second.lab", StringComparison.Ordinal));
            string original = File.ReadAllText(path);
            foreach (var bad in new[] { "partial", new string('x', 513), original.Replace("|225|", "|200|") })
            {
                File.WriteAllText(path, bad);
                Assert.AreEqual("first", store.Latest().MatchId);
                Assert.IsTrue(store.HasUnreadableResults);
                Assert.Throws<InvalidDataException>(() => store.Save(Result("second")));
                Assert.AreEqual(bad, File.ReadAllText(path));
            }
            File.WriteAllText(path, original);
            Assert.AreEqual("second", store.Latest().MatchId);
            Assert.IsFalse(store.HasUnreadableResults);
        }

        [Test]
        public void InterruptedTemporaryWriteIsIgnoredAndCanRetry()
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "aborted.tmp"), "partial");
            Assert.IsNull(store.Latest());
            Assert.IsFalse(store.HasUnreadableResults);
            Assert.IsTrue(store.Save(Result("retry")));
            Assert.AreEqual("retry", new ResultStore(folder).Latest().MatchId);
            Assert.AreEqual(1, Files().Length);
        }

        [Test]
        public void ConcurrentStoresCommitOneCopy()
        {
            int writes = 0;
            Parallel.For(0, 8, index =>
            {
                if (new ResultStore(folder).Save(Result("concurrent")))
                    Interlocked.Increment(ref writes);
            });
            Assert.AreEqual(1, writes);
            Assert.AreEqual(1, Files().Length);
            Assert.AreEqual("concurrent", store.Latest().MatchId);
        }
    }
}
