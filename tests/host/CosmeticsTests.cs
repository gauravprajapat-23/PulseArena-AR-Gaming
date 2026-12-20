using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        [Test]
        public void StarterCollectionHasDistinctProfilesAndNames()
        {
            var groups = CosmeticCatalog.Names;
            CollectionAssert.AreEqual(new[] { 12,8,6 },groups.Select(items => items.Length));
            Assert.AreEqual(26,groups.SelectMany(items => items).Distinct().Count());
            Assert.AreEqual(12,CosmeticCatalog.Inks.Length);
            Assert.AreEqual(6,CosmeticCatalog.Icons.Select(icon => string.Join(",",icon)).Distinct().Count());
            Assert.IsTrue(CosmeticCatalog.Icons.All(icon => icon.Length == 7 && icon.All(row => row < 128)));
            var traces = Enumerable.Range(0,8).Select(style =>
                Enumerable.Range(0,12).Select(i => CosmeticCatalog.Trace(style,i,0)).ToArray()).ToArray();
            Assert.AreEqual(8,traces.Select(trace => string.Join(",",trace)).Distinct().Count());
            Assert.IsTrue(traces.SelectMany(trace => trace).All(x => x >= -1 && x <= 6));
            Assert.IsFalse(CosmeticCatalog.Valid(-1,0));
            Assert.IsFalse(CosmeticCatalog.Valid(3,0));
            Assert.IsFalse(CosmeticCatalog.Valid(0,12));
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
                Assert.Zero(PlayerPrefs.GetInt(key,0));
                Tap("Equip");
                Expect("Equipped");
                Assert.AreEqual(names.Length-1,PlayerPrefs.GetInt(key,0));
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
            HostScene.Invoke(game,"ChooseEmblem",1);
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
