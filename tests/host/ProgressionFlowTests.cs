using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        string GuestPath => Path.Combine(root,"guest.profile");
        string ResetPath => Path.Combine(root,"guest.reset.pending");
        string RewardsPath => Path.Combine(root,"local-rewards");

        [Test]
        public void AbandonedSetupCanBeErasedFromWelcomeWithoutCameraOrConsent()
        {
            ToCamera();
            Open(false);
            Advance(4);
            Tap("Help & privacy");
            Assert.IsFalse(GUI.Labels.ContainsKey("Copy summary"));
            Tap("Reset data");
            Tap("Erase local data");
            Assert.IsFalse(File.Exists(GuestPath));
            Assert.IsEmpty(PlayerPrefs.GetString("guestId"));
            Assert.IsFalse(room.IsRunning);
            Expect("Play as Guest");
        }

        [Test]
        public void ClaimWriteFailureAllowsRetryAndReturnsOneGrant()
        {
            SaveSoloExamples();
            ReturnHome();
            Tap("Progress");
            Tap("Daily missions");
            File.WriteAllText(RewardsPath,"storage is unavailable");
            Tap("Claim +20");
            Expect("Could not confirm reward");
            File.Delete(RewardsPath);
            Tap("Claim +20");
            Expect("71 local credits");
            Tap("Claimed +20");
            Assert.AreEqual(20,ResultStore.Summarize(root).BonusCredits);
        }

        [Test]
        public void LevelCapPreservesEveryCreditAndExcessXpAcrossRestarts()
        {
            var store = new ResultStore(Results);
            for (int i=0;i<15;i++)
                store.Save(new MatchReceipt("cap"+i,i,29750,150,150,150));
            var p = ResultStore.Summarize(root);
            Assert.AreEqual(20,p.Level);
            Assert.AreEqual(24000,p.Xp);
            Assert.AreEqual(2150,p.LevelXp);
            Assert.AreEqual(2400,p.Credits);
            Open(false);
            Advance(4);
            Tap("Progress");
            Expect("Level cap reached");
            Expect($"{2400:N0} credits");
        }

        [Test]
        public void AllFiveBonusesPersistOnceAndResetDoesNotLeakAcrossGuests()
        {
            var originalId = PlayerPrefs.GetString("guestId");
            SaveSoloExamples();
            Open(false);
            Advance(4);
            Tap("Progress");
            Expect("51 credits");
            Tap("Daily missions");
            Tap("Claim +20");
            Tap("Claimed +20");
            Tap("Claim +25");
            Expect("96 local credits");
            Tap("Back");
            Tap("Milestones");
            Tap("Claim +15");
            Tap("Claim +20");
            Tap("Claim +30");
            Expect("161 local credits");
            Tap("Back");
            Expect("161 credits");
            Tap("Equipment");
            Tap("Previous");
            Tap("Equip");
            Expect("Vesper");
            PlayerPrefs.DeleteAll();
            Open(false);
            Advance(4);
            Tap("Progress");
            Expect("161 credits");
            Expect("660 XP");
            Tap("Daily missions");
            Expect("110 from bonuses");
            Tap("Claimed +25");
            Tap("Back");
            Tap("Milestones");
            Assert.AreEqual(3,GUI.Labels.Keys.Count(t=>t.StartsWith("Claimed +")));
            Assert.AreEqual(5,Directory.GetFiles(RewardsPath,"*.claim").Length);
            Tap("Back");
            Tap("Back");
            Tap("Help & privacy");
            Tap("Copy summary");
            StringAssert.Contains("110 bonus credits",GUIUtility.systemCopyBuffer);
            StringAssert.Contains("Vesper",GUIUtility.systemCopyBuffer);
            StringAssert.DoesNotContain(originalId,GUIUtility.systemCopyBuffer);
            var exported = GUIUtility.systemCopyBuffer;
            Tap("Reset data");
            Tap("Cancel");
            Assert.AreEqual(161,ResultStore.Summarize(root).Credits);
            Tap("Reset data");
            Tap("Erase local data");
            Expect("Play as Guest");
            Assert.AreEqual(exported,GUIUtility.systemCopyBuffer);
            Assert.IsEmpty(Directory.GetFiles(root,"*",SearchOption.AllDirectories));
            Assert.IsEmpty(PlayerPrefs.Strings);
            Assert.IsEmpty(PlayerPrefs.Values);
            Onboard();
            Assert.AreNotEqual(originalId,PlayerPrefs.GetString("guestId"));
            Tap("Progress");
            Expect("0 credits");
            Expect("0 XP");
            Tap("Equipment");
            Expect("Tide · Ribbon · Summit");
            Tap("Previous");
            Expect("Locked");
        }

        [Test]
        public void LegacyPreferencesMigrateOnceAndStaleMirrorCannotRestoreOldState()
        {
            GuestStore.Clear(root);
            string id = PlayerPrefs.GetString("guestId");
            PlayerPrefs.SetString("alias","Legacy");
            PlayerPrefs.SetInt("highContrast",1);
            PlayerPrefs.SetInt("cueVolume",3);
            PlayerPrefs.SetInt("kit.skin",1);
            Open(false);
            Advance(4);
            Expect("Legacy");
            Tap("Settings");
            Expect("High contrast · On");
            Tap("Sound · 3/3");
            PlayerPrefs.SetString("alias","Stale");
            PlayerPrefs.SetInt("cueVolume",2);
            PlayerPrefs.SetInt("safety.v1",0);
            Open(false);
            Advance(4);
            Expect("Legacy");
            Tap("Settings");
            Expect("Sound · Off");
            Tap("Back");
            Tap("Equipment");
            Expect("Solar");
            Assert.AreEqual(id,GuestStore.Load(root,null,out _).Id);
        }

        [Test]
        public void RecoveryIsVisibleAndUnsupportedSaveCannotSilentlyRestart()
        {
            ReturnHome();
            Tap("Edit profile");
            GUI.NextText = "Changed";
            Tap("Save guest");
            File.WriteAllText(GuestPath,"damaged");
            Open(false);
            Advance(4);
            Expect("Save recovered");
            Tap("Continue");
            Advance();
            Expect("Pilot");
            Assert.AreEqual(1,Directory.GetFiles(root,"*.damaged").Length);
            File.WriteAllText(GuestPath,"guest-v99|future");
            Open(false);
            Advance(4);
            Expect("Local save unavailable");
            Tap("Retry");
            Tap("Reset data");
            Tap("Cancel");
            Assert.AreEqual("guest-v99|future",File.ReadAllText(GuestPath));
            Assert.IsFalse(room.IsRunning);
            Tap("Reset data");
            Tap("Erase local data");
            Assert.IsEmpty(Directory.GetFiles(root,"guest.*"));
            Expect("Play as Guest");
        }

        [Test]
        public void PendingResetRequiresExplicitCompletionAfterRestart()
        {
            SaveSoloExamples();
            File.WriteAllText(ResetPath,"");
            GuestStore.Clear(root);
            Open(false);
            Advance(4);
            Expect("reset was interrupted");
            Tap("Retry");
            Tap("Reset data");
            Tap("Cancel");
            Assert.AreEqual(3,ResultStore.Summarize(root).Matches);
            Assert.IsFalse(GUI.Labels.ContainsKey("Play as Guest"));
            Tap("Reset data");
            Tap("Erase local data");
            Assert.IsFalse(File.Exists(ResetPath));
            Assert.Zero(ResultStore.Summarize(root).Matches);
            Open(false);
            Advance(4);
            Expect("Play as Guest");
        }

        [Test]
        public void ResetChecksEveryPathBeforeErasingAndCanRetry()
        {
            SaveSoloExamples();
            ReturnHome();
            File.WriteAllText(RewardsPath,"unrelated");
            Tap("Help & privacy");
            Tap("Reset data");
            Tap("Erase local data");
            Expect("Reset incomplete");
            Assert.IsTrue(File.Exists(GuestPath));
            Assert.IsFalse(File.Exists(ResetPath));
            Assert.AreEqual("unrelated",File.ReadAllText(RewardsPath));
            Assert.AreEqual(1,Directory.GetFiles(Results,"*.lab").Length);
            File.Delete(RewardsPath);
            Tap("Retry");
            Advance(4);
            Tap("Progress");
            Expect("660 XP");
        }

        [Test]
        public void DiskFailureRestoresPreviousSettingsAndDoesNotAcceptUnsavedSafety()
        {
            ReturnHome();
            Tap("Settings");
            Directory.CreateDirectory(GuestPath+".tmp");
            Tap("Graphics · Standard");
            Expect("Settings could not be saved");
            Tap("Dismiss");
            Expect("Graphics · Standard");
            Directory.Delete(GuestPath+".tmp");
            Tap("Graphics · Standard");
            Expect("Graphics · Low");
            ToCamera();
            Tap("Screen practice");
            Tap("Space is clear");
            Directory.CreateDirectory(GuestPath+".tmp");
            Tap("Enter arena");
            Expect("Could not save your choice");
            Assert.Zero(PlayerPrefs.GetInt("safety.v1",0));
            Directory.Delete(GuestPath+".tmp");
            Tap("Enter arena");
            Expect("Tag 1");
        }

        [Test]
        public void IncompleteHistoryAndClockRollbackExplainDisabledClaims()
        {
            SaveSoloExamples();
            new ResultStore(Results).Save(new MatchReceipt("future",5,0,0,0,0),DateTime.Today.AddDays(2));
            ReturnHome();
            Tap("Progress");
            Tap("Daily missions");
            Expect("Daily claims paused");
            Tap("Claim +20");
            Assert.Zero(ResultStore.Summarize(root).BonusCredits);
            Tap("Back");
            Tap("Milestones");
            Tap("Claim +15");
            Expect("Claimed +15");
            File.WriteAllText(Directory.GetFiles(RewardsPath).Single(),"damaged");
            Tap("Back");
            Tap("Back");
            Tap("Progress");
            Expect("incomplete");
            Tap("Milestones");
            Expect("Claims paused");
            Tap("Claim +15");
            Assert.Zero(ResultStore.Summarize(root).BonusCredits);
        }
    }
}
