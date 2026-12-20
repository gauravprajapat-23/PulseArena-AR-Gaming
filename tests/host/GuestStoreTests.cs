using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace PulseArena.Tests
{
    public sealed class GuestStoreTests
    {
        string root, main;
        GuestData guest;

        [SetUp]
        public void Setup()
        {
            root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"))).FullName;
            main = Path.Combine(root,"guest.profile");
            guest = new GuestData {
                Id = Guid.NewGuid().ToString("N"), Alias = "Mira-7", Onboarded = true, PracticeOnly = true,
                ReducedMotion = true, HighContrast = true, LowEffects = true, ReducedFlash = false,
                Volume = 3, Haptics = true, Skin = 11, Trail = 7, Emblem = 5
            };
        }

        [TearDown]
        public void Cleanup() => Directory.Delete(root,true);

        [Test]
        public void MigratesLegacyGuestOnceAndKeepsAllLocalChoices()
        {
            Assert.IsNull(GuestStore.Load(root,null,out bool recovered));
            Assert.IsFalse(recovered);
            Assert.IsEmpty(Directory.GetFiles(root));
            GuestStore.Load(root,guest,out recovered);
            Assert.IsFalse(recovered);
            StringAssert.StartsWith("guest-v1|1|",File.ReadAllText(main));
            var loaded = GuestStore.Load(root,new GuestData(),out recovered);
            Assert.IsFalse(recovered);
            Assert.AreEqual(guest.Id,loaded.Id);
            Assert.AreEqual(guest.Alias,loaded.Alias);
            Assert.IsTrue(loaded.Onboarded && loaded.PracticeOnly && loaded.ReducedMotion &&
                loaded.HighContrast && loaded.LowEffects && loaded.Haptics && !loaded.ReducedFlash);
            Assert.AreEqual((3,11,7,5),(loaded.Volume,loaded.Skin,loaded.Trail,loaded.Emblem));
            loaded.Alias = "New alias";
            loaded.Skin = 12;
            loaded.Trail = 8;
            loaded.Emblem = 6;
            GuestStore.Save(root,loaded);
            GuestStore.Save(root,loaded);
            StringAssert.StartsWith("guest-v1|2|",File.ReadAllText(main));
            var reopened = GuestStore.Load(root,guest,out _);
            Assert.AreEqual("New alias",reopened.Alias);
            Assert.AreEqual((12,8,6),(reopened.Skin,reopened.Trail,reopened.Emblem));
        }

        [Test]
        public void InvalidMigrationAndInvalidEditsLeaveFilesUntouched()
        {
            var bad = new GuestData { Id = guest.Id, Alias = "A|B" };
            Assert.Throws<InvalidDataException>(() => GuestStore.Load(root,bad,out _));
            Assert.IsEmpty(Directory.GetFiles(root));
            GuestStore.Save(root,guest);
            string before = File.ReadAllText(main);
            foreach (Action<GuestData> invalidate in new Action<GuestData>[] {
                g => g.Id = Guid.Empty.ToString("N"), g => g.Id = Guid.NewGuid().ToString("N"),
                g => g.Alias = "  ", g => g.Volume = -1, g => g.Volume = 4, g => g.Skin = 13,
                g => g.Trail = 9, g => g.Emblem = 7 })
            {
                var changed = GuestStore.Load(root,null,out _);
                invalidate(changed);
                Assert.Throws<InvalidDataException>(() => GuestStore.Save(root,changed));
            }
            Assert.AreEqual(before,File.ReadAllText(main));
        }

        [Test]
        public void RestartPublishesFlushedFirstWriteEvenBeforeMigration()
        {
            GuestStore.Save(root,guest);
            File.Delete(main+".bak");
            File.Move(main,main+".tmp");
            var loaded = GuestStore.Load(root,new GuestData(),out bool recovered);
            Assert.IsTrue(recovered);
            Assert.AreEqual(guest.Id,loaded.Id);
            Assert.IsFalse(File.Exists(main+".tmp"));
            Assert.AreEqual(File.ReadAllText(main),File.ReadAllText(main+".bak"));
            GuestStore.Load(root,null,out recovered);
            Assert.IsFalse(recovered);
        }

        [Test]
        public void NewestCompleteStageWinsButPartialStageCannotEraseCommittedData()
        {
            GuestStore.Save(root,guest);
            guest.Alias = "Next";
            GuestStore.Save(root,guest);
            File.Move(main,main+".tmp");
            File.Copy(main+".bak",main);
            Assert.AreEqual("Next",GuestStore.Load(root,null,out bool recovered).Alias);
            Assert.IsTrue(recovered);
            File.WriteAllText(main+".tmp","guest-v1|3|partial");
            Assert.AreEqual("Next",GuestStore.Load(root,null,out recovered).Alias);
            Assert.IsTrue(recovered);
            Assert.AreEqual("guest-v1|3|partial",File.ReadAllText(Directory.GetFiles(root,"*.damaged").Single()));
        }

        [Test]
        public void ChecksumDamageRestoresPriorGenerationAndExplicitClearOwnsOnlyGuestFiles()
        {
            GuestStore.Save(root,guest);
            guest.Alias = "Next";
            GuestStore.Save(root,guest);
            string broken = File.ReadAllText(main).Replace("Next","Edited");
            File.WriteAllText(main,broken);
            var loaded = GuestStore.Load(root,null,out bool recovered);
            Assert.AreEqual("Mira-7",loaded.Alias);
            Assert.IsTrue(recovered);
            Assert.AreEqual(broken,File.ReadAllText(Directory.GetFiles(root,"*.damaged").Single()));
            GuestStore.Load(root,null,out recovered);
            Assert.IsFalse(recovered);
            File.WriteAllText(main+".notes.damaged","other");
            File.WriteAllText(main+".tmp","partial");
            GuestStore.Clear(root);
            GuestStore.Clear(root);
            Assert.AreEqual(main+".notes.damaged",Directory.GetFiles(root).Single());
            Assert.IsNull(GuestStore.Load(root,null,out _));
        }

        [TestCase("")]
        [TestCase(".bak")]
        [TestCase(".tmp")]
        public void UnknownSchemaInAnySlotBlocksDowngrade(string suffix)
        {
            GuestStore.Save(root,guest);
            File.WriteAllText(main+suffix,"guest-v2|updated");
            Assert.Throws<InvalidDataException>(() => GuestStore.Load(root,guest,out _));
            Assert.Throws<InvalidDataException>(() => GuestStore.Save(root,guest));
            Assert.AreEqual("guest-v2|updated",File.ReadAllText(main+suffix));
            Assert.IsEmpty(Directory.GetFiles(root,"*.damaged"));
        }

        [Test]
        public void ConflictingIdentitiesAreNeverMergedDuringRecovery()
        {
            GuestStore.Save(root,guest);
            string other = Path.Combine(root,"other");
            GuestStore.Save(other,new GuestData { Id=Guid.NewGuid().ToString("N"), Alias="Other" });
            File.Copy(Path.Combine(other,"guest.profile"),main+".tmp");
            Assert.Throws<InvalidDataException>(() => GuestStore.Load(root,null,out _));
            Assert.IsTrue(File.Exists(main+".tmp"));
            StringAssert.Contains(guest.Id,File.ReadAllText(main));
        }

        [Test]
        public void DamagedPairCannotSilentlyReimportLegacyIdentity()
        {
            File.WriteAllText(main,"bad");
            File.WriteAllText(main+".bak","also bad");
            Assert.Throws<InvalidDataException>(() => GuestStore.Load(root,guest,out _));
            Assert.Throws<InvalidDataException>(() => GuestStore.Save(root,guest));
            Assert.AreEqual("bad",File.ReadAllText(main));
            Assert.AreEqual("also bad",File.ReadAllText(main+".bak"));
        }

        [Test]
        public void RacingWritesProduceOneCompleteRecordAndOneIntactBackup()
        {
            GuestStore.Save(root,guest);
            Parallel.For(0,12,i => GuestStore.Save(root,new GuestData { Id=guest.Id, Alias="Pilot "+i }));
            var current = GuestStore.Load(root,null,out bool recovered);
            Assert.IsFalse(recovered);
            StringAssert.StartsWith("Pilot ",current.Alias);
            StringAssert.StartsWith("guest-v1|13|",File.ReadAllText(main));
            StringAssert.StartsWith("guest-v1|12|",File.ReadAllText(main+".bak"));
            Assert.IsFalse(File.Exists(main+".tmp"));
        }

        [Test,Platform("Linux")]
        public void LinkInBackupStopsLoadWriteAndResetBeforeMutation()
        {
            GuestStore.Save(root,guest);
            File.Delete(main+".bak");
            string notes = Path.Combine(root,"notes");
            File.WriteAllText(notes,"external");
            File.CreateSymbolicLink(main+".bak",notes);
            Assert.Throws<InvalidDataException>(() => GuestStore.Load(root,null,out _));
            Assert.Throws<InvalidDataException>(() => GuestStore.Save(root,guest));
            Assert.Throws<InvalidDataException>(() => GuestStore.ValidateClear(root));
            Assert.Throws<InvalidDataException>(() => GuestStore.Clear(root));
            Assert.IsTrue(File.Exists(main));
            Assert.AreEqual("external",File.ReadAllText(notes));
        }
    }
}
