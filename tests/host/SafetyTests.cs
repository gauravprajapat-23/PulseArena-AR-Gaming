using System;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        [Test]
        public void RecalibrationTimeoutAllowsReturningToSavedProgress()
        {
            StartMode("Target Lab");
            Tap("Pulse");
            Advance();
            Tap("Pause");
            Tap("Clear to recalibrate");
            var rays = (ARRaycastManager)UnityEngine.Object.Scene[typeof(ARRaycastManager)];
            var hit = rays.hit;
            rays.hit = null;
            Advance(320);
            Tap("Back to pause");
            Expect("Round paused");
            rays.hit = hit;
            Tap("Clear to recalibrate");
            Place();
            Expect("100 pts");
        }

        [TestCase("Target Lab")]
        [TestCase("Drone Defense")]
        [TestCase("Core Guardian")]
        [TestCase("Guided defense")]
        public void CancelRecalibrationKeepsTheInterruptedRound(string mode)
        {
            StartMode(mode);
            if (mode == "Target Lab") { Tap("Pulse"); Advance(); Expect("100 pts"); }
            var original = ArenaArt.Current;
            Tap("Pause");
            Tap("Clear to recalibrate");
            Tap("Cancel");
            Expect("Round paused");
            Assert.False(room.IsRunning || frames.enabled || background.enabled);
            Tap("Clear to recalibrate");
            Place();
            if (mode == "Target Lab") Expect("100 pts");
            else Assert.AreSame(original,ArenaArt.Current);
        }

        [TestCase("Target Lab")]
        [TestCase("Drone Defense")]
        [TestCase("Guided defense")]
        [TestCase("Core Guardian")]
        public void MissingTableReturnsToRetryAndCanFinishPlacement(string mode)
        {
            Tap("Modes");
            Tap(mode);
            Tap("I’m 18+ and ready");
            var rays = (ARRaycastManager)UnityEngine.Object.Scene[typeof(ARRaycastManager)];
            var hit = rays.hit;
            rays.hit = null;
            ARSession.state = ARSessionState.SessionTracking;
            Advance(320);
            Expect("Setup paused");
            Expect("table");
            Assert.False(room.IsRunning || frames.enabled || background.enabled);
            rays.hit = hit;
            Tap("Retry");
            Place();
            Tap("Pause");
            Tap("End round");
            Assert.False(room.IsRunning);
        }

        [TestCase(LanMode.Sprint)]
        [TestCase(LanMode.Duel)]
        [TestCase(LanMode.Circuit)]
        [TestCase(LanMode.Reactor)]
        public void LanScanTimeoutPreservesRoomAndAllowsNewPlacement(LanMode mode)
        {
            Tap("Modes");
            Tap("LAN rooms");
            using var tcp = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(tcp,"018255",mode);
            game.AttachTestLan(host);
            Draw();
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            var rays = (ARRaycastManager)UnityEngine.Object.Scene[typeof(ARRaycastManager)];
            var hit = rays.hit;
            rays.hit = null;
            Advance(320);
            Assert.False(room.IsRunning || host.Placed(1) || host.Ready(1));
            Assert.True(host.Connected);
            Expect("table");
            rays.hit = hit;
            Tap("I’m 18+ · Scan table");
            if (host.Shared)
            {
                Mark("O",0,0);
                Mark("F",.12f,0);
                Mark("R",0,-.12f);
                Mark("O again",0,0);
            }
            else { Advance(6); Tap("Place"); }
            Advance();
            Tap("Ready");
            Assert.True(host.Ready(1));
            Tap("End room");
        }

        [Test]
        public void UndersizedSharedTableIsRejectedBeforeCapturingArms()
        {
            Tap("Modes");
            Tap("LAN rooms");
            using var tcp = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(tcp,"018255",LanMode.Duel);
            game.AttachTestLan(host);
            Draw();
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            var plane = ((ARPlaneManager)UnityEngine.Object.Scene[typeof(ARPlaneManager)]).plane;
            plane.transform.position = new Vector3(.26f,0,0);
            Advance(6);
            Assert.False(room.MarkerSteady);
            Tap("Mark O");
            Expect("wider table");
            plane.transform.position = new Vector3(0,0,0);
            Mark("O",0,0);
            Expect("Mark F");
            Tap("Cancel");
            Tap("End room");
        }

        [TestCase("Target Lab")]
        [TestCase("Drone Defense")]
        [TestCase("Guided defense")]
        [TestCase("Core Guardian")]
        public void ShiftedScanCanRecalibrateWithoutRestartingCamera(string mode)
        {
            Tap("Modes");
            Tap(mode);
            Tap("I’m 18+ and ready");
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            Assert.True(room.CanPlace);
            room.Camera.transform.position = new Vector3(.46f,.16f,-1);
            Advance(6);
            Expect("Recalibrate");
            Assert.False(room.HasCandidate || room.TryPlace());
            Assert.True(room.IsRunning && frames.enabled && background.enabled);
            Tap("Recalibrate");
            Advance(2);
            Assert.False(room.CanPlace);
            Place();
            Assert.False(room.CanRecalibrate);
        }

        [Test]
        public void SprintRecalibrationKeepsTheLobbyAndRequiresFreshPlacement()
        {
            Tap("Modes");
            Tap("LAN rooms");
            using var tcp = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(tcp,"018255",LanMode.Sprint);
            game.AttachTestLan(host);
            Draw();
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            room.Camera.transform.position = new Vector3(.46f,.16f,-1);
            Advance();
            Tap("Recalibrate");
            Assert.True(host.Connected && room.IsRunning);
            Assert.False(host.Placed(1) || host.Ready(1) || room.CanPlace);
            Advance(6);
            Tap("Place");
            Advance();
            Tap("Ready");
            Assert.True(host.Ready(1));
        }

        [Test]
        public void FailedScanOffersPracticeThenFreshSoloAttempt()
        {
            Tap("I’m 18+ and ready");
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            room.Camera.transform.position = new Vector3(.46f,.16f,-1);
            Advance();
            Advance(310);
            Expect("Stay in one spot");
            Tap("Screen practice");
            Tap("Tag 1");
            Assert.False(room.IsRunning || frames.enabled || background.enabled);
            Tap("Home");
            Tap("Play Solo");
            Tap("Target Lab");
            Tap("I’m 18+ and ready");
            Place();
        }

        [TestCase("Target Lab")]
        [TestCase("Drone Defense")]
        [TestCase("Core Guardian")]
        [TestCase("Guided defense")]
        public void StartupPoseCorrectionCanReachPlayWithoutRetry(string mode)
        {
            Tap("Modes");
            Tap(mode);
            Tap("I’m 18+ and ready");
            ARSession.state = ARSessionState.SessionTracking;
            room.Camera.transform.position = new Vector3(0,0,0);
            Advance(2);
            room.Camera.transform.position = new Vector3(0,.16f,-1);
            Advance();
            Assert.True(room.IsRunning);
            Assert.False(room.CanPlace);
            Place();
            Assert.IsNotNull(room.Anchor);
        }

        [Test]
        public void SafetyCheckExpiresWhenTheUserLeavesBeforeEntering()
        {
            ToCamera();
            Tap("Allow camera");
            Tap("Continue");
            Expect("clear private space");
            Expect("virtual game objects, not people");
            Tap("Space is clear");
            HostScene.Invoke(game,"OnApplicationFocus",false);
            Draw();
            Tap("Space is clear");
            HostScene.Invoke(game,"OnApplicationFocus",true);
            Draw();
            Tap("Enter arena");
            Expect("Play safely");
            Assert.IsFalse(room.IsRunning);
            Tap("Space is clear");
            Tap("Enter arena");
            Expect("Play Solo");
        }

        [Test]
        public void SafetyBlockedBackgroundRestartRequiresBothResumeAndFocus()
        {
            StartMode("Target Lab");
            var release = GUI.Labels["Pulse"].center;
            Draw(EventType.MouseDown,release);
            HostScene.Invoke(game,"OnApplicationFocus",false);
            HostScene.Invoke(game,"OnApplicationPause",true);
            HostScene.Invoke(room,"OnApplicationPause",true);
            Draw(EventType.MouseUp,release);
            Draw();
            Expect("Round paused");
            Assert.IsFalse(frames.enabled || background.enabled);
            Assert.IsNull(room.Anchor);
            Assert.AreEqual(SleepTimeout.SystemSetting,Screen.sleepTimeout);
            HostScene.Invoke(game,"OnApplicationFocus",true);
            Tap("Clear to recalibrate");
            Assert.IsFalse(room.IsRunning);
            HostScene.Invoke(room,"OnApplicationPause",false);
            HostScene.Invoke(game,"OnApplicationPause",false);
            Advance(10);
            Expect("Round paused");
            Tap("Clear to recalibrate");
            Place();
            Draw(EventType.MouseUp,release);
            Advance();
            Expect("0 pts");
            Expect("Energy  100");
        }

        [Test]
        public void SafetyInterruptedCameraPromptCannotResumeIntoScan()
        {
            Permission.granted = false;
            Tap("I’m 18+ and ready");
            Assert.IsTrue(room.IsStarting);
            HostScene.Invoke(game,"OnApplicationFocus",false);
            HostScene.Invoke(game,"OnApplicationFocus",true);
            Permission.granted = true;
            Permission.callbacks.PermissionGranted(Permission.Camera);
            room.Step();
            Advance();
            Expect("Round paused");
            Assert.IsFalse(room.IsStarting || room.IsRunning || frames.enabled);
            Tap("Clear to recalibrate");
            Place();
        }

        [Test]
        public void SafetyMovementWhileAwaitingAnchorRejectsLatePlacement()
        {
            Tap("I’m 18+ and ready");
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            var anchors = (ARAnchorManager)UnityEngine.Object.Scene[typeof(ARAnchorManager)];
            anchors.deferred = new TaskCompletionSource<Result>();
            Tap("Place");
            Assert.True(room.IsPlacing);
            room.Camera.transform.position = new Vector3(.46f,.16f,-1f);
            Advance();
            Expect("Stay in one spot");
            Assert.True(room.IsRunning && frames.enabled);
            Assert.IsNull(room.Anchor);
            Tap("Recalibrate");
            Advance();
            // The old request completes during a new scan in the same session.
            anchors.deferred.SetResult(anchors.result);
            Advance();
            Assert.IsTrue(room.IsRunning);
            Assert.IsNull(room.Anchor);
            Assert.AreEqual(1,anchors.removed);
        }

        [Test]
        public void SafetyScanOriginStillCountsAfterPlacement()
        {
            Tap("I’m 18+ and ready");
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            room.Camera.transform.position = new Vector3(.30f,.16f,-1f);
            Tap("Place");
            Advance();
            Expect("Pulse");
            room.Camera.transform.position = new Vector3(.46f,.16f,-1f);
            Tap("Pulse");
            Expect("Stay in one spot");
            Assert.IsFalse(room.IsRunning);
            Tap("Clear to recalibrate");
            Place();
            Expect("Energy  100");
        }

        [Test]
        public void SafetyRegressingSensorTimestampsCannotKeepCameraFresh()
        {
            StartMode("Target Lab");
            for (int i=0; i<6; ++i)
            {
                Time.realtimeSinceStartupAsDouble += .1;
                frames.Frame(100-i);
                HostScene.Invoke(room,"Update");
                HostScene.Invoke(game,"Update");
            }
            Draw();
            Expect("fresh camera frames");
            Assert.IsFalse(room.IsRunning);
        }

        [TestCase("Drone Defense",NotTrackingReason.InsufficientLight,"Too dark")]
        [TestCase("Core Guardian",NotTrackingReason.ExcessiveMotion,"Hold your phone steady")]
        [TestCase("Drone Defense",NotTrackingReason.CameraUnavailable,"Camera busy")]
        public void SafetyDefenseBlocksInputBeforeNextFrame(string name,NotTrackingReason reason,string warning)
        {
            StartMode(name);
            var round = ArenaArt.Current;
            int attempts = round.Attempts;
            ARSession.notTrackingReason = reason;
            ARSession.state = ARSessionState.SessionInitializing;
            try
            {
                Tap("Fire");
                Expect(warning);
                Assert.AreEqual(attempts,round.Attempts);
                Assert.IsFalse(frames.enabled);
                Assert.AreEqual(LabPhase.Paused,round.Phase);
            }
            finally { ARSession.notTrackingReason = NotTrackingReason.None; }
        }

        [TestCase("Target Lab", "Pulse")]
        [TestCase("Drone Defense", "Fire")]
        [TestCase("Core Guardian", "Fire")]
        public void SafetyMissingCameraBetweenRepaintAndInputPausesWithoutCrash(string name,string button)
        {
            StartMode(name);
            typeof(RoomProvider).GetProperty(nameof(RoomProvider.Camera)).SetValue(room,null);
            Tap(button);
            Expect("AR components unavailable");
            Assert.IsFalse(room.IsRunning || frames.enabled);
            Assert.IsNull(room.Anchor);
        }

        [Test]
        public void SafetyLanHeatWarningTakesPriorityOverInviteNotice()
        {
            Tap("Modes");
            Tap("LAN rooms");
            using var tcp = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(tcp,"018255");
            game.AttachTestLan(host);
            Draw();
            Tap("Copy invite");
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            Tap("Place");
            Advance();
            Tap("Ready");
            AndroidJavaObject.thermal = 3;
            Advance(6);
            Expect("too warm");
            Assert.IsFalse(room.IsRunning || host.Ready(1) || host.Placed(1));
            Tap("I’m 18+ · Scan table");
            Assert.IsFalse(room.IsRunning);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void SafetyReactorLosesPlacementBeforeSquadChangeOrUntrackedGuard(bool squads)
        {
            Tap("Modes");
            Tap("LAN rooms");
            using var tcp = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(tcp,"018255",LanMode.Reactor);
            game.AttachTestLan(host);
            Draw();
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            Mark("O",0,0);
            Mark("F",.12f,0);
            Mark("R",0,-.12f);
            Mark("O again",0,0);
            Advance();
            Tap("Ready");
            Assert.True(host.Ready(1));
            if (squads)
            {
                Tap("Teams");
                Expect("Reactor squads");
            }
            else
            {
                using var peer = LanRoom.Join(TcpLanTransport.Connect("127.0.0.1",tcp.HostPin,tcp.Port),"018255");
                void Pump(Func<bool> ready)
                {
                    for (int i=0; i<500 && !ready(); i++)
                    {
                        peer.Poll((long)(Time.realtimeSinceStartupAsDouble*1000));
                        HostScene.Invoke(game,"Update");
                        System.Threading.Thread.Sleep(1);
                    }
                    Assert.IsTrue(ready());
                    Draw();
                }
                Pump(() => peer.Connected);
                Assert.True(peer.Align(host.AlignmentRevision,90));
                Pump(() => peer.Placed(2));
                Assert.True(peer.SetReady(true));
                Pump(() => host.CanStart);
                Tap("Start match");
                Advance();
                Assert.True(host.CanGuard);
                background.backgroundRenderingEnabled = false;
                Tap("Guard");
                Assert.False(host.GuardArmed);
                Expect("Tracking interrupted");
            }
            Assert.False(host.Ready(1) || host.Placed(1) || room.IsRunning);
        }
    }
}
