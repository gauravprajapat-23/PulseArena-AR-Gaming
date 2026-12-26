using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Party = PulseArena.Tests.LanRoomSocketTests.Party;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        // AR-P09-07 host dry run. Keep the same guest and disk across all 20 matches.
        // Synthetic camera and clocks, real TCP loopback. Device QA stays separate.
        [Test]
        public void TwentyMatchesAcrossSevenModesPreserveOneGuest()
        {
            string guest = PlayerPrefs.GetString("guestId");
            var ids = new HashSet<string>();
            int completed = 0;

            MatchReceipt CheckSaved(string path,SoloMode mode,int score)
            {
                Assert.False(room.IsRunning);
                var store = new ResultStore(path);
                var receipt = store.Latest();
                Assert.IsNotNull(receipt);
                Assert.AreEqual(mode,receipt.Mode);
                Assert.AreEqual(score,receipt.Score);
                Assert.True(ids.Add(receipt.MatchId));
                Assert.False(store.Save(receipt));
                Assert.AreEqual(ids.Count,ResultStore.Summarize(root).Matches);
                TestContext.Progress.WriteLine($"M{++completed:D2} {mode} saved once, {score} pts");
                return receipt;
            }

            void InterruptAndResume()
            {
                background.backgroundRenderingEnabled = false;
                Advance();
                Expect("Round paused");
                Assert.False(room.IsRunning);
                background.backgroundRenderingEnabled = true;
                Tap("Clear to recalibrate");
                Place();
            }

            // M01–04. Cooldown, repeated seed, tracking interruption and restart.
            int firstSeed = 0;
            for (int i = 0; i < 4; i++)
            {
                if (i == 3) Open();
                Tap(i == 1 ? "Repeat same course" : i == 2 ? "Play again" : "I’m 18+ and ready");
                Place();
                Expect("0 pts");
                Tap("Pulse");
                Advance();
                Tap("Pulse");
                if (i == 2) InterruptAndResume();
                Advance(600);
                var result = CheckSaved(Results,SoloMode.TargetLab,100);
                Assert.AreEqual(1,result.Attempts);
                if (i == 0) firstSeed = result.Seed;
                if (i == 1) Assert.AreEqual(firstSeed,result.Seed);
            }

            // M05–10. Lose each mode, clear the repeated formation, then lose
            // after tracking recovery. No prior reactor health or points carry over.
            foreach (bool boss in new[] { false, true })
            {
                string path = Path.Combine(root,boss ? "guardian" : "defense");
                var mode = boss ? SoloMode.Guardian : SoloMode.DroneDefense;
                Open();
                StartMode(boss ? "Core Guardian" : "Drone Defense");
                Advance(1100);
                var loss = CheckSaved(path,mode,0);
                Assert.AreEqual(Outcome.ReactorLost,loss.Result);
                Tap("Repeat formation");
                Place();
                Assert.AreEqual(loss.Seed,ArenaArt.Current.Seed);
                Expect("Core 100%");
                ClearFormation();
                Assert.AreEqual(Outcome.Cleared,CheckSaved(path,mode,boss ? 1050 : 2750).Result);
                Tap("Play again");
                Place();
                Expect("Core 100%");
                InterruptAndResume();
                Advance(1100);
                Assert.AreEqual(Outcome.ReactorLost,CheckSaved(path,mode,0).Result);
            }

            void CheckProgress()
            {
                var summary = ResultStore.Summarize(root);
                Assert.False(summary.Incomplete);
                Assert.AreEqual(10,summary.Matches);
                Assert.AreEqual(1620,summary.Xp);
                Assert.AreEqual(138,summary.Credits);
                Assert.AreEqual(guest,PlayerPrefs.GetString("guestId"));
            }

            Tap("Home");
            CheckProgress();
            // M11–20. Reuse each room for a second round, realigning every seat.
            foreach (var (mode,size) in new[] { (LanMode.Sprint,2), (LanMode.Duel,2),
                (LanMode.Circuit,3), (LanMode.Reactor,4), (LanMode.Reactor,2) })
            {
                using var party = new Party(mode);
                var host = party.Host;
                var members = party.Members;
                while (members.Count < size) party.Join();
                party.Until(() => members.All(m => m.Count == size));
                for (int round = 1; round <= 2; round++)
                {
                    if (round == 2)
                    {
                        Assert.True(host.Rematch());
                        party.Until(() => members.All(m => m.Round == 2));
                    }
                    Assert.False(host.Start());
                    foreach (var m in members)
                    {
                        Assert.Zero(m.TotalHits);
                        Assert.AreEqual(1,m.Objective);
                        Assert.AreEqual(100,m.Integrity);
                        Assert.False(m.Placed(m.Self));
                        Assert.False(m.SetReady(true));
                        Assert.True(m.Shared ? m.Align(round,90) : m.SetPlaced(true));
                    }
                    party.Until(() => members.All(m => m.Placed(m.Self)));
                    foreach (var m in members) Assert.True(m.SetReady(true));
                    party.Until(() => host.CanStart);
                    Assert.True(host.Start());
                    party.Until(() => members.All(m => m.CanPlay));
                    if (round == 2) RejoinDuringMatch(party);
                    bool victory = mode == LanMode.Reactor && round == 2;
                    int hits = victory ? 20 : size;
                    for (int i = 0; i < hits; i++)
                    {
                        int objective = host.Objective;
                        var shooter = members[i%size];
                        Assert.True(shooter.Hit(objective));
                        party.Until(() => members.All(m => m.TotalHits == i+1));
                        Assert.False(shooter.Hit(objective));
                        if (i+1 < hits) party.Advance(500);
                    }
                    party.AdvanceToFinish();
                    foreach (var m in members)
                    {
                        Assert.AreEqual(LanPhase.Finished,m.Phase);
                        Assert.AreEqual(victory,m.Won);
                        Assert.False(m.Hit(m.Objective));
                        for (int seat = 1; seat <= size; seat++)
                            Assert.AreEqual(hits/size*100,m.Score(seat));
                    }
                    CheckProgress();
                    TestContext.Progress.WriteLine($"M{++completed:D2} {mode} {size} seats, round {round}, {hits} hits");
                }
                host.Leave();
                party.Until(() => members.All(m => m.Phase == LanPhase.Closed));
                Assert.False(members.Any(m => m.CanReconnect));
            }
            Open(false);
            Advance(4);
            Tap("Progress");
            Expect("138 credits");
            CheckProgress();
            Assert.AreEqual(20,completed);
        }

        void ClearFormation()
        {
            var r = ArenaArt.Current;
            Tap("Next ability");
            for (int i = 0; i < 1200 && r.Result == Outcome.Pending; i++)
            {
                if (!r.Between && (!r.Boss || r.Exposed) && r.ReloadMs == 0)
                {
                    int index = Enumerable.Range(0,3).First(n => r.At(n).Alive);
                    var target = r.At(index);
                    var tool = target.Kind == Drone.Sentinel ? target.Required : Emitter.Prism;
                    for (int n = 0; n < DefenseRound.GunCount && r.Tool != tool; n++) Tap("Gun ›\n"+r.Tool);
                    if (r.Energy < r.Cost+10 && r.CanSupport) Tap("Energy Bloom");
                    if (r.CanFire) { AimAt(index); Tap("Fire"); }
                }
                Advance();
            }
            Expect("Core secured");
        }

        static void RejoinDuringMatch(Party party)
        {
            var peer = party.Members[1];
            int seat = peer.Self;
            party.Wires[1].Disconnect(1);
            party.Until(() => peer.CanReconnect && !party.Host.Online(seat));
            Assert.False(peer.Hit(peer.Objective));
            Assert.True(peer.Reconnect(party.Wires[1] = party.Dial()));
            party.Until(() => peer.Connected && party.Host.Online(seat));
            Assert.AreEqual(seat,peer.Self);
            Assert.False(peer.SetReady(true));
            Assert.True(peer.Shared ? peer.Align(peer.AlignmentRevision,90) : peer.SetPlaced(true));
            party.Until(() => peer.Placed(seat));
            Assert.True(peer.SetReady(true));
            party.Until(() => party.Members.All(m => m.CanPlay));
        }
    }
}
