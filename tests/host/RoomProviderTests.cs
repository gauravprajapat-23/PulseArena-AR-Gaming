using System.Reflection;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace PulseArena.Tests
{
    [NonParallelizable]
    public sealed class RoomProviderTests
    {
        RoomProvider room;

        static void Add(MonoBehaviour component) => UnityEngine.Object.Scene[component.GetType()] = component;

        static T Locate<T>()
            where T : UnityEngine.Object => (T)UnityEngine.Object.Scene[typeof(T)];

        // Unity normally invokes these private lifecycle methods on the main thread.
        void Invoke(string method, params object[] args)
        {
            var callback = room.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(callback, method);
            callback.Invoke(room, args);
        }

        [SetUp]
        public void Init()
        {
            UnityEngine.Object.Scene.Clear();
            Permission.callbacks = null;
            Application.isFocused = true;
            Add(new ARSession());
            Add(new Camera());
            Add(new ARCameraManager());
            Add(new ARPlaneManager());
            Add(new ARRaycastManager());
            Add(new ARAnchorManager());
            Add(new ARCameraBackground());
            room = new RoomProvider();
            ARSession.notTrackingReason = NotTrackingReason.None;
            ARSession.state = ARSessionState.Ready;
            ARSession.doInstall = false;
            AndroidJavaObject.thermal = 0;
            Time.realtimeSinceStartupAsDouble = 0;
            Permission.granted = true;
            Invoke("Awake");
        }

        void Advance(double delta = .1)
        {
            Time.realtimeSinceStartupAsDouble += delta;
            Locate<ARCameraManager>().Frame((long)(Time.realtimeSinceStartupAsDouble * 1e9));
            Invoke("Update");
        }

        void Scan()
        {
            room.StartRoom();
            ARSession.state = ARSessionState.SessionTracking;
            for (int i = 0; i < 5; i++)
                Advance();
        }

        [Test]
        public void LateAnchorCannotWinWhenUpdateWasDelayed()
        {
            Scan();
            var manager = Locate<ARAnchorManager>();
            manager.deferred = new TaskCompletionSource<Result>();
            Assert.True(room.TryPlace());
            Time.realtimeSinceStartupAsDouble += 5.1;
            Locate<ARCameraManager>().Frame(6000000000L);
            manager.deferred.SetResult(manager.result);
            Invoke("Update");
            Assert.IsNull(room.Anchor);
            Assert.False(room.IsPlacing);
            Assert.AreEqual(1,manager.removed);
            for (int i=0;i<20;i++) Advance();
            Assert.True(room.CanPlace);
        }

        [Test]
        public void StableTableCanWaitForUserBeyondScanTimeout()
        {
            Scan();
            for (int i=0;i<350;i++) Advance();
            Assert.True(room.TryPlace());
        }

        [Test]
        public void OneSensorFrameCannotCalibrateOrEnablePlace()
        {
            room.StartRoom();
            ARSession.state = ARSessionState.SessionTracking;
            Advance();
            for (int i=0;i<4;i++)
            {
                Time.realtimeSinceStartupAsDouble += .1;
                Locate<ARCameraManager>().Frame(1);
                Invoke("Update");
            }
            Assert.False(room.CanPlace || room.MarkerSteady || room.TryPlace());
            for (int i=0;i<6;i++) Advance();
            Assert.True(room.CanPlace);
        }

        [Test]
        public void TrackingLossDuringWarmupDiscardsOnlyProvisionalPosition()
        {
            room.StartRoom();
            ARSession.state = ARSessionState.SessionTracking;
            Advance();
            Advance();
            ARSession.state = ARSessionState.SessionInitializing;
            room.Camera.transform.position = new Vector3(0,0,1);
            Advance();
            Assert.True(room.IsRunning);
            ARSession.state = ARSessionState.SessionTracking;
            for (int i=0;i<6;i++) Advance();
            Assert.True(room.CanPlace);
            ARSession.state = ARSessionState.SessionInitializing;
            Advance();
            ARSession.state = ARSessionState.SessionTracking;
            room.Camera.transform.position = new Vector3(.46f,0,1);
            Advance();
            Assert.True(room.IsRunning && room.CanRecalibrate);
            Assert.False(room.TryPlace());
            StringAssert.Contains("Stay in one spot",room.Hint);
            room.Camera.transform.position = new Vector3(0,0,1);
            Advance();
            Assert.False(room.CanPlace || room.CanRecalibrate);
            for (int i=0;i<5;i++) Advance();
            Assert.True(room.CanPlace);
        }

        [Test]
        public void SharedMarkerCannotRebaseOnMovement()
        {
            room.StartRoom(true);
            ARSession.state = ARSessionState.SessionTracking;
            for (int i=0;i<6;i++) Advance();
            room.Camera.transform.position = new Vector3(.9f,0,0);
            Advance();
            Assert.False(room.IsRunning || room.CanRecalibrate);
            StringAssert.Contains("Stay in one spot",room.Hint);
        }

        [Test]
        public void ContinuousUnstableStartupTimesOutAndRetryClearsSamples()
        {
            room.StartRoom();
            ARSession.state = ARSessionState.SessionTracking;
            for (int i=0;i<155;i++)
            {
                room.Camera.transform.position = new Vector3(i%2*.1f,0,0);
                Advance();
                Assert.False(room.CanPlace);
            }
            Assert.False(room.IsRunning);
            StringAssert.Contains("steady",room.Hint);
            room.Camera.transform.position = new Vector3(0,0,-1);
            Scan();
            Assert.True(room.CanPlace);
        }

        [Test]
        public void OffUntilExplicitStartup()
        {
            Assert.IsFalse(Locate<ARSession>().enabled);
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
        }

        [Test]
        public void UnsupportedNeverEnablesCamera()
        {
            ARSession.state = ARSessionState.Unsupported;
            room.StartRoom();
            Assert.IsTrue(room.IsUnsupported);
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
        }

        [Test]
        public void UpdateDeclinedThenRetry()
        {
            ARSession.state = ARSessionState.NeedsInstall;
            room.StartRoom();
            Assert.IsTrue(room.NeedsInstall);
            Assert.IsFalse(room.IsRunning);
            ARSession.doInstall = true;
            room.StartRoom();
            Assert.IsTrue(room.IsRunning);
        }

        [Test]
        public void CameraDeniedThenRetry()
        {
            Permission.granted = false;
            room.StartRoom();
            Assert.IsTrue(room.IsStarting);
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
            Permission.callbacks.PermissionDenied(Permission.Camera);
            room.Step();
            Assert.IsTrue(room.NeedsSettings);
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
            Permission.granted = true;
            room.StartRoom();
            Assert.IsTrue(Locate<ARCameraManager>().enabled);
        }

        [Test]
        public void StalePermissionCannotRestart()
        {
            Permission.granted = false;
            room.StartRoom();
            room.StopRoom();
            Permission.granted = true;
            Permission.callbacks.PermissionGranted(Permission.Camera);
            room.Step();
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
        }

        [Test]
        public void MovementAndPlaneChangeInvalidateCandidate()
        {
            Scan();
            Assert.IsTrue(room.CanPlace);
            var hit = Locate<ARRaycastManager>().hit;
            hit.trackableId = TrackableId.B;
            Advance();
            Assert.IsFalse(room.CanPlace);
            for (int i = 0; i < 5; i++)
                Advance();
            Assert.IsTrue(room.CanPlace);
            hit.pose = new Pose(new Vector3 { x = .08f }, default);
            Advance();
            Assert.IsFalse(room.CanPlace);
        }

        [Test]
        public void OverheadViewCanPlaceOnTrackedHorizontalTable()
        {
            var camera = Locate<Camera>();
            camera.transform.forward = new Vector3(0,-1,0);
            camera.transform.up = new Vector3(0,0,1);
            Scan();
            Assert.IsTrue(room.HasCandidate, "A straight-down view is valid for a tabletop.");
            Assert.IsTrue(room.CanPlace);
            Assert.IsTrue(room.TryPlace());
            Advance();
            Assert.IsNotNull(room.Anchor);
            Assert.IsTrue(room.IsTracking);
        }

        [Test]
        public void ReferenceArmSampleCannotCreateAnArenaPlacement()
        {
            Scan();
            var hit = Locate<ARRaycastManager>().hit;
            hit.pose = new Pose(new Vector3(.4f,0,0),Quaternion.identity);
            room.RestartSample(true);
            for (int i=0;i<6;i++) Advance();
            Assert.IsTrue(room.MarkerSteady);
            Assert.IsFalse(room.CanPlace);
            Assert.IsFalse(room.TryPlace());
            Assert.IsNull(room.Anchor);
            room.RestartSample();
            for (int i=0;i<6;i++) Advance();
            Assert.IsFalse(room.HasCandidate);
            hit.pose = new Pose(default,Quaternion.identity);
            for (int i=0;i<6;i++) Advance();
            Assert.IsTrue(room.TryPlace());
            Advance();
            Assert.IsTrue(room.IsTracking);
        }

        [Test]
        public void MissingManagerRevokesRoomWithoutNullDereference()
        {
            Scan();
            typeof(RoomProvider).GetField("planes",BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(room,null);
            Assert.IsFalse(room.IsTracking);
            Assert.IsFalse(room.CanPlace);
            Advance();
            Assert.IsFalse(room.IsRunning);
            StringAssert.Contains("AR components unavailable",room.Hint);
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
        }

        [Test]
        public void TrackingTimeoutPreservesSpecificFailureReason()
        {
            room.StartRoom();
            ARSession.state = ARSessionState.SessionInitializing;
            ARSession.notTrackingReason = NotTrackingReason.InsufficientLight;
            Advance(15.1);
            Assert.IsFalse(room.IsRunning);
            StringAssert.Contains("Too dark",room.Hint);
            Assert.IsFalse(Locate<ARCameraBackground>().enabled);
        }

        [Test]
        public void VerticalOrDistantHitsRejected()
        {
            Scan();
            Locate<ARPlaneManager>().plane.alignment = PlaneAlignment.Vertical;
            Advance();
            Assert.IsFalse(room.CanPlace);
            Locate<ARPlaneManager>().plane.alignment = PlaneAlignment.HorizontalUp;
            Locate<ARRaycastManager>().hit.distance = 3;
            Advance();
            Assert.IsFalse(room.HasCandidate);
        }

        [Test]
        public void MissingOrInvalidBoundaryBlocksPlacement()
        {
            var plane = Locate<ARPlaneManager>().plane;
            plane.boundary = new Vector2[0];
            Scan();
            Assert.IsFalse(room.HasCandidate);
            plane.boundary = new[] { new Vector2(float.NaN, 0), new Vector2(1, 1), new Vector2(0, -1) };
            Advance();
            Assert.IsFalse(room.HasCandidate);
        }

        [Test]
        public void DiagonalEdgeUsesPerpendicularDistanceInPlaneSpace()
        {
            var plane = Locate<ARPlaneManager>().plane;
            plane.transform.position = new Vector3 { x = 2, z = -1 };
            plane.boundary = new[] { new Vector2(-.3f, 0), new Vector2(0, .3f),
                new Vector2(.3f, 0), new Vector2(0, -.3f) };
            var hit = Locate<ARRaycastManager>().hit;
            hit.pose = new Pose(new Vector3 { x = 2.08f, z = -1 }, default);
            Scan();
            Assert.IsFalse(room.HasCandidate);
            hit.pose = new Pose(plane.transform.position, default);
            for (int i = 0; i < 5; ++i) Advance();
            Locate<ARAnchorManager>().result.value.transform.position = plane.transform.position;
            Assert.IsTrue(room.TryPlace());
            Advance();
            Assert.AreEqual(.3 / System.Math.Sqrt(2) - .03, room.ClearanceMetres, 1e-6);
        }

        [Test]
        public void AnchorOffsetResizesCourseAndFurtherDriftBlocksPlay()
        {
            Locate<ARPlaneManager>().plane.transform.position = new Vector3 { x = -.20f };
            Scan();
            Locate<ARAnchorManager>().result.value.transform.position = new Vector3 { x = .06f };
            Assert.IsTrue(room.TryPlace());
            Advance();
            Assert.AreEqual(.21, room.ClearanceMetres, 1e-6);
            room.Anchor.position = new Vector3 { x = .07f };
            Assert.IsTrue(room.IsTracking);
            room.Anchor.position = new Vector3 { x = .09f };
            Assert.IsFalse(room.IsTracking);
            room.ClearPlacement();
            Assert.Zero(room.ClearanceMetres);
        }

        [Test]
        public void AnchorNearEdgeFailsEvenWhenRayWasValid()
        {
            Locate<ARPlaneManager>().plane.transform.position = new Vector3 { x = -.30f };
            Scan();
            Assert.IsTrue(room.TryPlace());
            Locate<ARAnchorManager>().result.value.transform.position = new Vector3 { x = .04f };
            Advance();
            Assert.IsNull(room.Anchor);
            Assert.IsFalse(room.IsPlacing);
            Assert.Zero(room.ClearanceMetres);
        }

        [Test]
        public void LargeTableCapsRadiusAndBoundaryChangesInvalidatePlacement()
        {
            Scan();
            Assert.IsTrue(room.TryPlace());
            Advance();
            Assert.AreEqual(.30, room.ClearanceMetres);
            var plane = Locate<ARPlaneManager>().plane;
            plane.transform.position = new Vector3 { x = .92f };
            Assert.IsFalse(room.IsTracking);
            plane.transform.position = default;
            plane.subsumedBy = new ARPlane();
            Assert.IsFalse(room.IsTracking);
        }

        [Test]
        public void StaleFramesImmediatelyBlockInput()
        {
            Scan();
            Assert.IsTrue(room.CanPlace);
            // Repeating the last sensor timestamp must not keep the stream alive.
            long lastTimestamp = (long)(Time.realtimeSinceStartupAsDouble * 1e9);
            Time.realtimeSinceStartupAsDouble += .6;
            Locate<ARCameraManager>().Frame(lastTimestamp);
            Invoke("Update");
            Assert.IsFalse(room.IsTracking);
            Assert.IsFalse(room.TryPlace());
        }

        [Test]
        public void AnchorLossStopsTracking()
        {
            Scan();
            Assert.IsTrue(room.TryPlace());
            Assert.IsFalse(room.TryPlace());
            Advance();
            Assert.IsNotNull(room.Anchor);
            Locate<ARAnchorManager>().result.value.trackingState = TrackingState.Limited;
            Assert.IsFalse(room.IsTracking);
        }

        [Test]
        public void LateAnchorResultCannotResume()
        {
            Scan();
            var manager = Locate<ARAnchorManager>();
            manager.deferred = new TaskCompletionSource<Result>();
            Assert.IsTrue(room.TryPlace());
            Assert.IsTrue(room.IsPlacing);
            room.ClearPlacement();
            manager.deferred.SetResult(manager.result);
            Advance();
            Assert.IsNull(room.Anchor);
            Assert.AreEqual(1, manager.removed);
        }

        [Test]
        public void CameraRevocationStopsAnActiveSession()
        {
            Scan();
            Permission.granted = false;
            Advance(1.1);
            Assert.IsFalse(room.IsRunning);
            Assert.IsTrue(room.NeedsSettings);
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
        }

        [Test]
        public void PendingPermissionExpiresAndCannotEnableCamera()
        {
            Permission.granted = false;
            room.StartRoom();
            Advance(91);
            Assert.IsFalse(room.IsStarting);
            Permission.granted = true;
            Permission.callbacks.PermissionGranted(Permission.Camera);
            room.Step();
            Assert.IsFalse(room.IsRunning);
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
        }

        [Test]
        public void AnchorJumpInvalidatesTrackingEvenWithFreshFrames()
        {
            Scan();
            Assert.IsTrue(room.TryPlace());
            Advance();
            Assert.IsTrue(room.IsTracking);
            room.Anchor.position = new Vector3 { x = .16f };
            Advance();
            Assert.IsFalse(room.IsTracking);
        }

        [Test]
        public void MissingBackgroundOrWrongCameraBlocksPlacement()
        {
            Scan();
            Locate<ARCameraBackground>().backgroundRenderingEnabled = false;
            Assert.IsFalse(room.TryPlace());
            Locate<ARCameraBackground>().backgroundRenderingEnabled = true;
            Locate<ARCameraManager>().currentFacingDirection = CameraFacingDirection.None;
            Assert.IsFalse(room.TryPlace());
            Locate<ARCameraManager>().currentFacingDirection = CameraFacingDirection.User;
            Assert.IsFalse(room.TryPlace());
        }

        [Test]
        public void ThermalLimitReleasesCamera()
        {
            Scan();
            AndroidJavaObject.thermal = 3;
            Advance(1.1);
            Assert.IsTrue(room.IsTooHot);
            Assert.IsFalse(room.IsRunning);
            Assert.IsFalse(Locate<ARCameraBackground>().enabled);
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
            Assert.IsFalse(Locate<ARSession>().enabled);
        }

        [Test]
        public void PauseReleasesCameraAndPlacement()
        {
            Scan();
            Assert.IsTrue(room.TryPlace());
            Advance();
            Assert.IsNotNull(room.Anchor);
            Invoke("OnApplicationPause", true);
            Assert.IsFalse(room.IsRunning);
            Assert.IsFalse(Locate<ARCameraManager>().enabled);
            Assert.IsNull(room.Anchor);
        }
    }
}
