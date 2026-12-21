using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        [TestCase("completed")]
        [TestCase("pending")]
        [TestCase("claim")]
        public void OrphanedProgressNeverBecomesAnotherGuestsHistory(string kind)
        {
            var receipt = new MatchReceipt("privateRound",10,100,1,1,1);
            new ResultStore(Results).Save(receipt);
            string file = Directory.GetFiles(Results).Single();
            if (kind == "pending")
            {
                File.Move(file,file+".pending");
                file += ".pending";
            }
            if (kind == "claim")
            {
                Assert.True(ResultStore.Claim(root,"first-lab",ResultStore.Summarize(root).Day));
                File.Delete(file);
                file = Directory.GetFiles(RewardsPath).Single();
            }
            GuestStore.Clear(root);
            PlayerPrefs.DeleteAll();
            Open(false);
            Advance(4);
            Expect("Local save unavailable");
            Assert.False(GUI.Labels.ContainsKey("Play as Guest"));
            Tap("Retry");
            Tap("Reset data");
            Tap("Cancel");
            Assert.True(File.Exists(file));
            Assert.False(room.IsRunning);
            Tap("Reset data");
            Tap("Erase local data");
            Assert.False(File.Exists(file));
            Onboard();
            Tap("Progress");
            Expect("0 XP");
            Expect("0 credits");
        }

        [Test]
        public void OrphanRecoveryCanRetryWithoutLosingRestoredIdentityOrData()
        {
            SaveSoloExamples();
            byte[] guest = File.ReadAllBytes(GuestPath);
            GuestStore.Clear(root);
            PlayerPrefs.DeleteAll();
            Open(false);
            Advance(4);
            Expect("Local save unavailable");
            File.WriteAllBytes(GuestPath,guest);
            Tap("Retry");
            Advance(4);
            Tap("Progress");
            Expect("660 XP");
        }

        [Test]
        public void UnrelatedFilesDoNotBlockFirstGuestOrGetRemoved()
        {
            GuestStore.Clear(root);
            PlayerPrefs.DeleteAll();
            Directory.CreateDirectory(Results);
            string unrelated = Path.Combine(Results,"notes.lab");
            File.WriteAllText(unrelated,"preserve");
            Open(false);
            Advance(4);
            Onboard();
            Tap("Help & privacy");
            Tap("Reset data");
            Tap("Erase local data");
            Assert.AreEqual("preserve",File.ReadAllText(unrelated));
        }

        // Inspect only synthetic in-memory application messages. Never print or
        // retain join proofs, tickets, coordinates or clipboard contents in evidence.
        sealed class AuditedLink : ILanTransport
        {
            readonly Queue<LanEvent> events = new Queue<LanEvent>();
            public readonly HashSet<string> Observed = new HashSet<string>();
            public AuditedLink Other;

            public AuditedLink()
            {
                events.Enqueue(new LanEvent(LanEventKind.Connected,1));
            }

            public void Poll() {}
            public bool TryRead(out LanEvent item) => events.TryDequeue(out item);
            public void Disconnect(int connection) {}
            public void Dispose() {}

            public bool Send(int connection,string payload)
            {
                Assert.False(payload.Contains(PlayerPrefs.GetString("alias")));
                Assert.False(payload.Contains(PlayerPrefs.GetString("guestId"),StringComparison.OrdinalIgnoreCase));
                Assert.False(payload.Contains(Application.persistentDataPath));
                var f = LanProtocol.Fields(payload);
                Assert.NotNull(f);
                Observed.Add(f[1]);
                switch (f[1])
                {
                    case "H":
                        Assert.True(f.Length == 4 && LanProtocol.Hex(f[2]) && LanProtocol.Hex(f[3]));
                        break;
                    case "J":
                        Assert.True(f.Length == 4 && f[2] == "0" && LanProtocol.Hex(f[3],64));
                        break;
                    case "W":
                        Assert.True(f.Length == 4 && f[2] == "2" && LanProtocol.Hex(f[3]));
                        break;
                    case "S":
                        Assert.True(f.Length == 32 && LanProtocol.Decode(f,new int[29]));
                        break;
                    case "C":
                        Assert.True(f.Length == 8 && LanProtocol.Hex(f[2]) &&
                            LanProtocol.Number(f[3],int.MaxValue,out _) && f[4] == "1" &&
                            new[] {"P","A","R","T","L"}.Contains(f[5]) &&
                            LanProtocol.Number(f[6],int.MaxValue,out _) &&
                            LanProtocol.Number(f[7],int.MaxValue,out _));
                        Observed.Add(f[5]);
                        break;
                    case "X": Assert.AreEqual(2,f.Length); break;
                    default: Assert.Fail("Unexpected message class."); break;
                }
                Other.events.Enqueue(new LanEvent(LanEventKind.Message,connection,payload));
                return true;
            }
        }

        [Test]
        public void SimulatedCameraAndLanExchangeOnlyExpectedProtocolFields()
        {
            Tap("Modes");
            Tap("LAN rooms");
            var server = new AuditedLink();
            var client = new AuditedLink { Other = server };
            server.Other = client;
            using var host = LanRoom.Host(server,"558800");
            using var peer = LanRoom.Join(client,"558800");
            game.AttachTestLan(peer);
            void Pump()
            {
                for (int i=0;i<4;i++)
                {
                    host.Poll((long)(Time.realtimeSinceStartupAsDouble*1000));
                    HostScene.Invoke(game,"Update");
                }
                Draw();
            }
            var files = Directory.GetFiles(root,"*",SearchOption.AllDirectories);
            Pump();
            Assert.True(host.SetPlaced(true) && host.SetReady(true));
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            Tap("Place");
            Advance();
            Pump();
            Tap("Ready");
            Pump();
            Assert.True(host.Start());
            Pump();
            Tap("Pulse");
            Pump();
            Assert.AreEqual(100,peer.Score(2));
            HostScene.Invoke(game,"OnApplicationFocus",false);
            Pump();
            Assert.False(host.Placed(2));
            Assert.False(room.IsRunning);
            Assert.True(server.Observed.IsSupersetOf(new[] {"H","W","S"}));
            Assert.True(client.Observed.IsSupersetOf(new[] {"J","A","R","T"}));
            CollectionAssert.AreEquivalent(files,Directory.GetFiles(root,"*",SearchOption.AllDirectories));
        }
    }
}
