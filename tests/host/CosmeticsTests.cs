using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        [Test]
        public void StarterAndEarnedCollectionHaveDistinctProfilesAndNames()
        {
            var groups = CosmeticCatalog.Names;
            CollectionAssert.AreEqual(new[] { 12,8,6 },CosmeticCatalog.StarterCount);
            CollectionAssert.AreEqual(new[] { 13,9,7 },groups.Select(items => items.Length));
            Assert.AreEqual(29,groups.SelectMany(items => items).Distinct().Count());
            Assert.AreEqual(13,CosmeticCatalog.Inks.Length);
            Assert.AreEqual(7,CosmeticCatalog.Icons.Select(icon => string.Join(",",icon)).Distinct().Count());
            Assert.IsTrue(CosmeticCatalog.Icons.All(icon => icon.Length == 7 && icon.All(row => row < 128)));
            var traces = Enumerable.Range(0,9).Select(style =>
                Enumerable.Range(0,12).Select(i => CosmeticCatalog.Trace(style,i,0)).ToArray()).ToArray();
            Assert.AreEqual(9,traces.Select(trace => string.Join(",",trace)).Distinct().Count());
            Assert.IsTrue(traces.SelectMany(trace => trace).All(x => x >= -1 && x <= 6));
            Assert.IsFalse(CosmeticCatalog.Valid(-1,0));
            Assert.IsFalse(CosmeticCatalog.Valid(3,0));
            Assert.IsFalse(CosmeticCatalog.Valid(0,13));
        }

        [Test]
        public void EquipmentInspectsAllSlotsAndCommitsOnlyOnEquip()
        {
            ReturnHome();
            Tap("Equipment");
            for (int slot=0;slot<3;slot++)
            {
                Tap(CosmeticCatalog.Slots[slot]);
                var names = CosmeticCatalog.Names[slot];
                string key = CosmeticCatalog.Keys[slot];
                for (int i=0;i<names.Length;i++)
                {
                    Expect(names[i]);
                    Tap("Next");
                }
                Expect("Equipped");
                Tap("Previous");
                Expect(names.Last());
                Expect(CosmeticCatalog.Goals[slot]);
                Tap("Locked");
                Assert.IsFalse(GUI.Labels.ContainsKey("Equip"));
                Tap("Previous");
                Assert.Zero(PlayerPrefs.GetInt(key,0));
                Tap("Equip");
                Expect("Equipped");
                Assert.AreEqual(CosmeticCatalog.StarterCount[slot]-1,PlayerPrefs.GetInt(key,0));
            }
            Tap("Back");
            Tap("Equipment");
            Tap("Skins");
            Expect("Pearl");
            HostScene.Invoke(game,"ResetCosmetics");
            Draw();
            Expect("Tide");
            foreach (var key in CosmeticCatalog.Keys) Assert.Zero(PlayerPrefs.GetInt(key,0));
        }

        [Test]
        public void VerifiedHistoryUnlocksAllThreeItemsAndRestoresEquippedKit()
        {
            SaveSoloExamples();
            Open();
            ReturnHome();
            Tap("Equipment");
            for (int slot=0;slot<3;slot++)
            {
                Tap(CosmeticCatalog.Slots[slot]);
                Tap("Previous");
                Expect("Earned");
                Expect(CosmeticCatalog.Names[slot].Last());
                Tap("Equip");
                Expect("Equipped");
            }
            Expect("Vesper · Orbit · Nova");
            var totals = ResultStore.Summarize(root);
            Assert.AreEqual(51,totals.Credits);
            Assert.AreEqual(660,totals.Xp);
            PlayerPrefs.DeleteAll();
            Open();
            Expect("Gear · Vesper");
            Tap("Gear · Vesper");
            Expect("Vesper · Orbit · Nova");
            ResultStore.ClearSoloHistory(root);
            HostScene.Invoke(game,"RefreshOwnership");
            Draw();
            Expect("Tide · Ribbon · Summit");
            Tap("Previous");
            Expect("Locked");
        }

        [Test]
        public void CompletingLabImmediatelyUnlocksOnlyItsSkin()
        {
            Tap("I’m 18+ and ready");
            Place();
            Advance(601);
            Expect("Saved locally");
            Tap("Home");
            Tap("Equipment");
            Tap("Previous");
            Expect("Vesper");
            Tap("Equip");
            Expect("Equipped");
            Tap("Trails");
            Tap("Previous");
            Expect("Locked");
            Tap("Emblems");
            Tap("Previous");
            Expect("Locked");
        }

        [Test]
        public void LockedSelectionsCannotBeForgedViaLegacyPrefsOrProfile()
        {
            for (int i=0;i<3;i++) PlayerPrefs.SetInt(CosmeticCatalog.Keys[i],CosmeticCatalog.StarterCount[i]);
            HostScene.Invoke(game,"LoadCosmetics");
            HostScene.Invoke(game,"RefreshOwnership");
            ReturnHome();
            Tap("Equipment");
            Expect("Tide · Ribbon · Summit");
            Tap("Back");
            Tap("Edit profile");
            for (int i=0;i<6;i++) Tap("Next emblem");
            Tap("Save guest");
            HostScene.Invoke(game,"EquipCosmetic",2,6);
            Tap("Equipment");
            Expect("Tide · Ribbon · Summit");
        }

        [Test]
        public void FailedEquipRollsBackWithoutChangingMirrorsOrPlayingAudio()
        {
            ReturnHome();
            Tap("Equipment");
            Tap("Next");
            string occupied = Directory.CreateDirectory(Path.Combine(root,"guest.profile.tmp")).FullName;
            AudioSource.Played.Clear();
            Tap("Equip");
            Expect("Could not save");
            Expect("Tide · Ribbon · Summit");
            Assert.Zero(PlayerPrefs.GetInt("kit.skin",0));
            Assert.IsEmpty(AudioSource.Played);
            Directory.Delete(occupied);
            Tap("Equip");
            Expect("Solar · Ribbon · Summit");
            Assert.AreEqual(1,PlayerPrefs.GetInt("kit.skin",0));
            Assert.AreEqual(1,AudioSource.Played.Count);
            Open();
            Expect("Gear · Solar");
        }

        [Test]
        public void WaveUnlockCountsDistinctRoundsAndRequiresTwoWaves()
        {
            var store = new ResultStore(Path.Combine(root,"defense"));
            MatchReceipt Wave(string id) => new MatchReceipt(id,14,SoloMode.DroneDefense,
                Outcome.Timeout,550,3,3,1,3);
            Assert.IsTrue(store.Save(Wave("one")));
            Assert.IsFalse(store.Save(Wave("one")));
            HostScene.Invoke(game,"RefreshOwnership");
            ReturnHome();
            Tap("Equipment");
            Tap("Trails");
            Tap("Previous");
            Expect("Locked");
            Assert.IsTrue(store.Save(Wave("two")));
            HostScene.Invoke(game,"RefreshOwnership");
            Draw();
            Tap("Previous");
            Expect("Earned");
            Tap("Equip");
            Expect("Tide · Orbit · Summit");
        }

        [Test]
        public void DamagedHistoryDoesNotUnlockGear()
        {
            Directory.CreateDirectory(Results);
            File.WriteAllText(Path.Combine(Results,"0000000000000000001_bad.lab"),"broken");
            HostScene.Invoke(game,"RefreshOwnership");
            ReturnHome();
            Tap("Equipment");
            Tap("Previous");
            Expect("Check missing solo results");
            Tap("Locked");
            Expect("Tide · Ribbon · Summit");
        }

        [Test]
        public void ActiveRoomBlocksAllSlotChanges()
        {
            ReturnHome();
            using var socket = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(socket,"011427");
            game.AttachTestLan(host);
            for (int slot=0;slot<3;slot++)
            {
                HostScene.Invoke(game,"EquipCosmetic",slot,1);
                Assert.Zero(PlayerPrefs.GetInt(CosmeticCatalog.Keys[slot],0));
            }
            HostScene.Invoke(game,"CloseLan");
            Tap("Equipment");
            Expect("Tide · Ribbon · Summit");
        }

        [Test]
        public void EquipmentRejectsBadSavedIndicesAndMidRoundEdits()
        {
            PlayerPrefs.SetInt(CosmeticCatalog.Keys[0],-1);
            PlayerPrefs.SetInt(CosmeticCatalog.Keys[1],99);
            PlayerPrefs.SetInt(CosmeticCatalog.Keys[2],5);
            HostScene.Invoke(game,"LoadCosmetics");
            ReturnHome();
            Tap("Equipment");
            Expect("Tide");
            Tap("Trails");
            Expect("Ribbon");
            Tap("Emblems");
            Expect("Crown");
            Tap("Back");
            Tap("Play Solo");
            Tap("Target Lab");
            Tap("I’m 18+ and ready");
            Place();
            HostScene.Invoke(game,"EquipCosmetic",2,1);
            Assert.AreEqual(5,PlayerPrefs.GetInt(CosmeticCatalog.Keys[2],0));
        }

        [Test]
        public void SixOriginalCuesHaveDistinctBoundedSignalsAndSilentEndpoints()
        {
            AudioSource.Played.Clear();
            using var audio = new DefenseSound(new GameObject());
            audio.PlayEquip(0);
            Assert.IsEmpty(AudioSource.Played);
            audio.PlayEquip(2);
            foreach (Cue cue in Enum.GetValues(typeof(Cue))) audio.Play(cue,2,false);
            Assert.AreEqual(6,AudioSource.Played.Count);
            for (int i=0;i<6;i++)
            {
                float[] signal = AudioSource.Played[i].Samples;
                Assert.AreEqual(4410,signal.Length);
                Assert.Zero(signal[0]);
                Assert.Less(Math.Abs(signal.Last()),.001f);
                Assert.IsTrue(signal.All(x => x >= -1 && x <= 1));
                Assert.IsTrue(signal.Any(x => x > .1f));
                for (int other=0;other<i;other++)
                    Assert.IsFalse(signal.SequenceEqual(AudioSource.Played[other].Samples));
            }
        }
    }
}
