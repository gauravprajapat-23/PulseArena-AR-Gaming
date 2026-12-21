using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        void SaveSoloExamples()
        {
            new ResultStore(Results).Save(new MatchReceipt("session",1,225,2,3,2));
            new ResultStore(Path.Combine(root,"defense")).Save(
                new MatchReceipt("wave",2,SoloMode.DroneDefense,Outcome.Timeout,1100,6,8,2,6));
            new ResultStore(Path.Combine(root,"guardian")).Save(
                new MatchReceipt("boss",3,SoloMode.Guardian,Outcome.Cleared,1050,8,9,3,3));
        }

        [Test]
        public void ProgressReadsOnlyUniqueVerifiedResultsAcrossModes()
        {
            SaveSoloExamples();
            var p = ResultStore.Summarize(root);
            Assert.AreEqual(3,p.Matches);
            Assert.AreEqual(660,p.Xp);
            Assert.AreEqual(51,p.Credits);
            Assert.AreEqual(3,p.Level);
            Assert.AreEqual(60,p.LevelXp);
            Assert.AreEqual(450,p.Goal);
            Assert.AreEqual(16,p.Hits);
            Assert.AreEqual(20,p.Attempts);
            Assert.IsFalse(p.Incomplete);
            new ResultStore(Path.Combine(root,"guardian")).Save(new MatchReceipt("misfiled",1,0,0,0,0));
            File.WriteAllText(Path.Combine(Results,"0000000000000000002_broken.lab"),"bad");
            p = ResultStore.Summarize(root);
            Assert.IsTrue(p.Incomplete);
            Assert.AreEqual(3,p.Matches);
            Assert.AreEqual(660,p.Xp);
            Assert.AreEqual(51,p.Credits);
        }

        [Test]
        public void ProfileTotalsMilestonesAndExportStayLocal()
        {
            ReturnHome();
            Tap("Progress");
            Expect("Finish a solo round");
            Tap("Back");
            SaveSoloExamples();
            Tap("Progress");
            Expect("Level 3");
            Expect("660 XP");
            Expect("51 credits");
            Tap("Milestones");
            Assert.AreEqual(3,GUI.Labels.Keys.Count(t => t.EndsWith("Earned")));
            Tap("Back");
            Expect("Level 3");
            Tap("Back");
            Tap("Settings");
            Tap("Help & privacy");
            Tap("Copy summary");
            StringAssert.Contains("16 hits from 20 attempts",GUIUtility.systemCopyBuffer);
            StringAssert.Contains("660 XP",GUIUtility.systemCopyBuffer);
            StringAssert.DoesNotContain(root,GUIUtility.systemCopyBuffer);
            StringAssert.DoesNotContain("misfiled",GUIUtility.systemCopyBuffer);
            Tap("Safety & setup");
            Expect("textured table");
            Tap("Back");
            Expect("Reset data");
            Assert.IsFalse(room.IsRunning);
        }

        [Test]
        public void SettingsPersistAndDefaultsPreserveResults()
        {
            SaveSoloExamples();
            ReturnHome();
            Tap("Settings");
            Tap("Haptics · Off");
            Tap("Graphics · Standard");
            Expect("Haptics · Muted");
            Tap("Low flash · On");
            Tap("Sound · 2/3");
            Tap("Reduced motion · Off");
            Expect("Haptics · Muted");
            Open();
            ReturnHome();
            Tap("Settings");
            Expect("Sound · 3/3");
            Expect("Graphics · Low");
            Expect("Low flash · Off");
            Expect("Haptics · Muted");
            Tap("Defaults");
            Expect("Graphics · Standard");
            Expect("Low flash · On");
            Expect("Haptics · Off");
            Assert.AreEqual(3,ResultStore.Summarize(root).Matches);
        }

        [Test]
        public void ResetRequiresExplicitConfirmationAndKeepsUnrelatedFiles()
        {
            SaveSoloExamples();
            string notes = Path.Combine(Results,"notes.lab");
            string temp = Path.Combine(Results,Guid.NewGuid().ToString("N")+".tmp");
            File.WriteAllText(notes,"preserve");
            File.WriteAllText(temp,"interrupted receipt");
            ReturnHome();
            Tap("Settings");
            Tap("Help & privacy");
            Tap("Reset data");
            Tap("Cancel");
            Tap("Reset data");
            Tap("Back");
            Assert.AreEqual(3,ResultStore.Summarize(root).Matches);
            Tap("Reset data");
            Tap("Erase local data");
            Assert.AreEqual(0,ResultStore.Summarize(root).Matches);
            Assert.IsFalse(File.Exists(temp));
            Assert.AreEqual("preserve",File.ReadAllText(notes));
            Advance(4);
            Expect("Play as Guest");
        }

        [Test]
        public void ResetRejectsInvalidPathsBeforeDeletingAnyResults()
        {
            new ResultStore(Results).Save(new MatchReceipt("keep",1,0,0,0,0));
            File.WriteAllText(Path.Combine(root,"guardian"),"foreign file");
            Assert.Throws<InvalidDataException>(() => ResultStore.ClearSoloHistory(root));
            Assert.AreEqual("keep",new ResultStore(Results).Latest().MatchId);
            Assert.Throws<InvalidDataException>(() => ResultStore.ClearSoloHistory(""));
        }

        [Test, Platform("Linux")]
        public void ResetDoesNotFollowLinkedDirectories()
        {
            string other = Directory.CreateDirectory(Path.Combine(root,"unrelated")).FullName;
            new ResultStore(other).Save(new MatchReceipt("outside",1,0,0,0,0));
            Directory.CreateSymbolicLink(Path.Combine(root,"defense"),other);
            Assert.Throws<InvalidDataException>(() => ResultStore.ClearSoloHistory(root));
            Assert.AreEqual("outside",new ResultStore(other).Latest().MatchId);
        }

        [Test]
        public void StoreHasNoPurchaseActions()
        {
            ReturnHome();
            Tap("Shop");
            Expect("Purchases unavailable");
            Assert.IsFalse(GUI.Labels.ContainsKey("Buy"));
            Assert.IsFalse(GUI.Labels.ContainsKey("Restore"));
            Tap("Browse equipment");
            Expect("Shop");
            Assert.IsFalse(room.IsRunning);
        }
    }
}
