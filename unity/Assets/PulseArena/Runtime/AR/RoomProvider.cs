using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace PulseArena
{
    /// <summary>Local ARCore session. Call StartRoom only after the player confirms the safety briefing.</summary>
    [DefaultExecutionOrder(-30)]
    [DisallowMultipleComponent]
    public sealed class RoomProvider : MonoBehaviour
    {
        ARSession session;
        ARPlaneManager planes;
        ARRaycastManager rays;
        ARAnchorManager anchors;
        ARCameraManager frames;
        ARCameraBackground background;
        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>(8);
        ARAnchor anchor;
        bool placed;
        bool suspended;
        int startupId, placementId;
        double startDeadline, frameTime, checkAt, anchorDeadline, nextScan;
        long? sensorStamp;
        Vector3 initialAnchor;
        LabPoint? scanOrigin;
        Vector3 settlingPosition;
        double settlingSince, lastSampleTime;
        int settlingFrames;
        bool freshPose;
        const string MovementAlert = "Stay in one spot. Hold the phone steady, then recalibrate.";
        const string SettleHint = "Hold steady in one spot while the camera settles.";

        // The camera can still have its previous transform on the first tracking
        // frame. Qualify the initial position while the table sample settles.
        // After that never rebase on loss, marker changes, placement or gameplay.
        void SampleOrigin()
        {
            var p = Camera.transform.position;
            if (settlingFrames == 0 || frameTime - lastSampleTime > .2 ||
                Vector3.Distance(p,settlingPosition) > .04f)
            {
                settlingPosition = p;
                settlingSince = frameTime;
                settlingFrames = 0;
                HasCandidate = false;
            }
            lastSampleTime = frameTime;
            if (++settlingFrames >= 4 && frameTime - settlingSince >= .3)
                scanOrigin = new LabPoint(settlingPosition.x,settlingPosition.y,settlingPosition.z);
        }

        internal bool MovementDetected
        {
            get
            {
                if (!IsRunning || !Camera) return false;
                var p = Camera.transform.position;
                var here = new LabPoint(p.x,p.y,p.z);
                return !LabRound.WithinStationaryLimit(scanOrigin ?? here,here);
            }
        }
        // A scan can outlive the initial AR pose estimate. Never follow a
        // moving phone. Only an explicit action can replace a settled origin.
        public bool CanRecalibrate => !sharedScan && !placed && !IsPlacing &&
            IsRunning && CameraIssue.Length == 0 && MovementDetected;

        public void Recalibrate()
        {
            if (!CanRecalibrate) return;
            ClearPlacement();
            scanOrigin = null;
            settlingFrames = 0;
            freshPose = false;
            startDeadline = Now + 15;
            scanDeadline = Now + ScanTimeout;
            Hint = SettleHint;
        }

        TrackableId surface;
        double firstHitTime, lastHitTime;
        Vector3 firstHit, markerSample;
        double markerSince, candidateRadius;
        bool markerArmSample, sharedScan;
        const double ScanTimeout = 30;
        double scanDeadline;
        internal const double SharedClearance = .25;
        double RequiredRadius => (sharedScan ? SharedClearance : LabRound.MinimumClearance) + PlacementInset;
        public TrackableId CandidateSurface => surface;
        // F/R reference points are samples, not arena placements. The first
        // and final O still require the normal placement clearance.
        public bool MarkerSteady => SampleReady && (markerArmSample || CanPlace) &&
            lastHitTime-markerSince >= .35;
        public void RestartSample(bool arm = false)
        {
            markerArmSample = arm;
            scanDeadline = Now + ScanTimeout;
            HasCandidate = false;
            candidateRadius = 0;
        }

        public Camera Camera { get; private set; }
        public string Hint { get; private set; } = "Check your play space before starting.";
        public bool IsStarting { get; private set; }
        public bool IsRunning { get; private set; }
        public bool IsPlacing { get; private set; }
        public bool IsUnsupported { get; private set; }
        public bool NeedsInstall => ARSession.state == ARSessionState.NeedsInstall ||
            ARSession.state == ARSessionState.Installing;
        public bool NeedsSettings { get; private set; }
        public bool HasCandidate { get; private set; }
        public Pose Candidate { get; private set; }
        public Transform Anchor => placed && anchor != null ? anchor.transform : null;
        public double ClearanceMetres { get; private set; }
        const double PlacementInset = .03;
        const double DriftInset = .01;
        const double MarkerSampleInset = .005;
        public int ThermalStatus { get; private set; } = -1;
        public bool IsTooHot => ThermalStatus >= 3;
        public bool IsTracking => IsRunning && PauseReason.Length == 0;
        bool SampleReady => scanOrigin.HasValue && HasCandidate && !IsPlacing && !placed && IsTracking &&
            lastHitTime - firstHitTime >= .35 && Now - lastHitTime <= .2;
        public bool CanPlace => !markerArmSample && SampleReady &&
            candidateRadius >= RequiredRadius;
        bool SceneReady => session && planes && rays && anchors && frames && background && Camera;
        static double Now => Time.realtimeSinceStartupAsDouble;

        string CameraIssue
        {
            get
            {
                if (IsTooHot) return "Phone is too warm. Let it cool before resuming.";
                if (!IsRunning) return Hint;
                if (suspended || !Application.isFocused) return "Session interrupted.";
                if (!SceneReady) return "AR components unavailable. Reopen the arena and retry.";
                if (ARSession.state != ARSessionState.SessionTracking)
                {
                    switch (ARSession.notTrackingReason)
                    {
                        case NotTrackingReason.CameraUnavailable: return "Camera busy. Close other camera apps.";
                        case NotTrackingReason.InsufficientLight: return "Too dark. Use a well-lit space.";
                        case NotTrackingReason.ExcessiveMotion: return "Hold your phone steady.";
                        case NotTrackingReason.InsufficientFeatures: return "Use a textured tabletop.";
                        default: return "Waiting for room tracking.";
                    }
                }
                if (!Camera.isActiveAndEnabled || !frames.isActiveAndEnabled ||
                    frames.currentFacingDirection != CameraFacingDirection.World ||
                    !background.backgroundRenderingEnabled || Now - frameTime > .5)
                    return "Waiting for fresh camera frames.";
                return string.Empty;
            }
        }

        public string PauseReason
        {
            get
            {
                string issue = CameraIssue;
                if (issue.Length != 0) return issue;
                if (MovementDetected) return MovementAlert;
                if (placed && (anchor == null || anchor.trackingState != TrackingState.Tracking ||
                    !((anchor.transform.position - initialAnchor).sqrMagnitude <= .15f * .15f)))
                    return "Room alignment changed. Place the arena again.";
                if (placed && PlaneRadius(planes.GetPlane(surface), anchor.transform.position) <
                    ClearanceMetres + DriftInset)
                    return "The tracked table area changed. Place closer to its centre.";
                return string.Empty;
            }
        }

        void Awake()
        {
            session = FindFirstObjectByType<ARSession>();
            planes = FindFirstObjectByType<ARPlaneManager>();
            rays = FindFirstObjectByType<ARRaycastManager>();
            anchors = FindFirstObjectByType<ARAnchorManager>();
            frames = FindFirstObjectByType<ARCameraManager>();
            if (frames != null)
            {
                background = frames.GetComponent<ARCameraBackground>();
                Camera = frames.GetComponent<Camera>();
            }
            StopRoom();
        }

        public void StartRoom(bool shared = false)
        {
            if (IsStarting || IsRunning || !isActiveAndEnabled) return;
            sharedScan = shared;
            NeedsSettings = IsUnsupported = false;
            ThermalStatus = AndroidRoomServices.ThermalStatus(ThermalStatus);
            if (IsTooHot) { Hint = PauseReason; return; }
            if (!SceneReady)
            {
                Hint = "AR scene incomplete. Run the project setup in Unity.";
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            IsStarting = true;
            Hint = "Checking support for room AR…";
            startDeadline = Now + 90;
            StartCoroutine(Begin(++startupId));
#else
            IsUnsupported = true;
            Hint = "Room AR requires an ARCore-supported Android phone.";
#endif
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        IEnumerator Begin(int ticket)
        {
            // Leave AR Foundation's own availability/install coroutine running to completion.
            // A cancelled request must never enable the camera when its result arrives.
            yield return ARSession.CheckAvailability();
            if (ticket != startupId) yield break;
            if (NeedsInstall)
            {
                Hint = "Install or update Google Play Services for AR to continue.";
                yield return ARSession.Install();
                if (ticket != startupId) yield break;
            }

            if (ARSession.state != ARSessionState.Ready &&
                ARSession.state != ARSessionState.SessionInitializing &&
                ARSession.state != ARSessionState.SessionTracking)
            {
                IsUnsupported = ARSession.state == ARSessionState.Unsupported;
                Fail(IsUnsupported ? "Room AR is unavailable on this device." :
                    NeedsInstall ? "Google Play Services for AR requires an update. Retry to install it." :
                    "AR service unavailable. Check Google Play Services for AR and retry.");
                yield break;
            }

            while (ticket == startupId && (suspended || !Application.isFocused)) yield return null;
            if (ticket != startupId) yield break;
            if (!AndroidRoomServices.CameraAllowed)
            {
                Hint = "Allow the camera to see the tabletop.";
                bool answered = false;
                var callbacks = new PermissionCallbacks();
                callbacks.PermissionGranted += _ => answered = true;
                callbacks.PermissionDenied += _ => answered = true;
                callbacks.PermissionRequestDismissed += _ => answered = true;
                // Unity sends permanent denials through PermissionDenied when no special handler is registered.
                Permission.RequestUserPermission(Permission.Camera, callbacks);
                while (ticket == startupId && (!answered || suspended || !Application.isFocused))
                    yield return null;
                if (ticket != startupId) yield break;
            }
            if (!AndroidRoomServices.CameraAllowed)
            {
                NeedsSettings = true;
                Fail("Camera access denied. Retry or allow Camera in app settings.");
                yield break;
            }
            if (IsTooHot) { Fail(PauseReason); yield break; }
            if (!SceneReady)
            {
                Fail("AR scene incomplete. Run the project setup in Unity.");
                yield break;
            }

            IsStarting = false;
            IsRunning = true;
            sensorStamp = null;
            frameTime = double.NegativeInfinity;
            startDeadline = Now + 15;
            scanDeadline = Now + ScanTimeout;
            Hint = "Starting the rear camera…";
            session.attemptUpdate = false;
            session.enabled = true;
            frames.requestedFacingDirection = CameraFacingDirection.World;
            frames.frameReceived += OnFrame;
            frames.enabled = true;
            background.enabled = true;
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            planes.enabled = true;
            rays.enabled = true;
            anchors.enabled = true;
        }
#endif

        void OnFrame(ARCameraFrameEventArgs args)
        {
            // A late frame must not extend the freshness of an older image.
            if (sensorStamp.HasValue && (!args.timestampNs.HasValue || args.timestampNs.Value <= sensorStamp.Value)) return;
            sensorStamp = args.timestampNs;
            frameTime = Now;
            freshPose = true;
        }

        public void OpenSettings()
        {
            if (!AndroidRoomServices.OpenSettings())
                Hint = "Open Android Settings, choose this app and allow Camera.";
        }

        void Update()
        {
            if (Now >= checkAt && (IsRunning || IsStarting || IsTooHot))
            {
                checkAt = Now + 1;
                ThermalStatus = AndroidRoomServices.ThermalStatus(ThermalStatus);
                if (IsRunning && !AndroidRoomServices.CameraAllowed)
                {
                    NeedsSettings = true;
                    Fail("Camera permission was removed. Check app settings.");
                    return;
                }
            }
            if (IsStarting && Now > startDeadline)
            {
                Fail("AR setup timed out. Check camera permission and AR services.");
                return;
            }
            if (!IsRunning) return;
            if (IsTooHot) { Fail(PauseReason); return; }
            if (!SceneReady) { Fail("AR components unavailable. Reopen the arena and retry."); return; }
            if (!planes.isActiveAndEnabled || !rays.isActiveAndEnabled || !anchors.isActiveAndEnabled)
            {
                Fail("Plane or anchor tracking unavailable. Check AR services and retry.");
                return;
            }
            bool sample = freshPose;
            freshPose = false;
            // Ignore transforms while the tracker reports an invalid pose. Never
            // replace an established origin, even if tracking later recovers.
            string issue = CameraIssue;
            if (issue.Length == 0 && !placed && MovementDetected)
            {
                // Shared marker coordinates must all come from the same scan.
                if (sharedScan || Now >= scanDeadline) { Fail(MovementAlert); return; }
                // Reject even a late async anchor before showing the live prompt.
                if (IsPlacing) ClearPlacement();
                HasCandidate = false;
                candidateRadius = 0;
                Hint = "Stay in one spot. Return phone to start or tap Recalibrate.";
                return;
            }
            if (issue.Length != 0)
            {
                settlingFrames = 0;
                HasCandidate = false;
                if (IsPlacing) ClearPlacement();
                Hint = issue;
                if (!placed && Now > startDeadline)
                    Fail(Hint + " Check AR services and retry.");
                return;
            }
            if (!scanOrigin.HasValue)
            {
                if (Now > startDeadline) { Fail("Hold steady in one spot and retry calibration."); return; }
                if (!sample) { Hint = SettleHint; return; }
                SampleOrigin();
            }
            if (scanOrigin.HasValue) startDeadline = Now + 15;
            if (placed) return;
            if (IsPlacing)
            {
                if (Now >= anchorDeadline) { PlacementFailed(); return; }
                if (anchor != null && anchor.trackingState == TrackingState.Tracking)
                {
                    initialAnchor = anchor.transform.position;
                    if (!((initialAnchor - Candidate.position).sqrMagnitude <= .15f * .15f))
                    {
                        PlacementFailed();
                        return;
                    }
                    // The anchor may resolve away from the raycast, or the boundary may have changed.
                    double radius = PlaneRadius(planes.GetPlane(surface), initialAnchor);
                    if (radius < RequiredRadius)
                    {
                        PlacementFailed();
                        return;
                    }
                    ClearanceMetres = Math.Min(LabRound.DefaultClearance, radius - PlacementInset);
                    placed = true;
                    IsPlacing = false;
                    Hint = "Arena placed.";
                }
                return;
            }
            // Repainting an old image cannot mature a table or marker sample.
            if (sample && Now >= nextScan) ScanSurface();
            if (!scanOrigin.HasValue) Hint = SettleHint;
            // Distinguish camera health from actual progress on the table.
            // Never interrupt someone reading the instructions at a valid point.
            if (sharedScan ? MarkerSteady : CanPlace) scanDeadline = Now + ScanTimeout;
            else if (Now >= scanDeadline)
                Fail(sharedScan ? "No stable marker. Centre the sheet on a wider table and scan again." :
                    "No stable table. Use a well-lit, textured table and retry.");
        }

        // AR Foundation reports the boundary in plane-local X/Z metres. Borrow the array only
        // for this call. An interior test also rejects anchors just outside a concave boundary.
        static double PlaneRadius(ARPlane plane, Vector3 point)
        {
            if (!plane || plane.subsumedBy || plane.trackingState != TrackingState.Tracking ||
                plane.alignment != PlaneAlignment.HorizontalUp ||
                !(Vector3.Dot(plane.transform.up, Vector3.up) >= .94f)) return 0;
            var polygon = plane.boundary;
            if (polygon.Length < 3) return 0;
            Vector3 local = plane.transform.InverseTransformPoint(point);
            if (!(Math.Abs(local.y) <= .05f)) return 0;
            double x = local.x, z = local.z;
            bool inside = false;
            double nearest = double.PositiveInfinity;
            var a = polygon[polygon.Length - 1];
            for (int i = 0; i < polygon.Length; i++)
            {
                var b = polygon[i];
                double dx = (double)b.x - a.x, dz = (double)b.y - a.y;
                if ((a.y > z) != (b.y > z) && x < a.x + (z - a.y) * dx / dz)
                    inside = !inside;
                double px = x - a.x, pz = z - a.y;
                double lengthSquared = dx * dx + dz * dz;
                double t = lengthSquared == 0 ? 0 :
                    Math.Max(0, Math.Min(1, (px * dx + pz * dz) / lengthSquared));
                px -= dx * t;
                pz -= dz * t;
                nearest = Math.Min(nearest, px * px + pz * pz);
                a = b;
            }
            return inside && nearest < double.PositiveInfinity ? Math.Sqrt(nearest) : 0;
        }

        void ScanSurface()
        {
            bool nearEdge = false;
            var centre = Camera.pixelRect.center;
            if (rays.Raycast(centre, hits, TrackableType.PlaneWithinPolygon))
            {
                foreach (var hit in hits)
                {
                    ARPlane plane = planes.GetPlane(hit.trackableId);
                    if (!(hit.distance >= .65f && hit.distance <= 2.25f)) continue;
                    Vector3 point = hit.pose.position;
                    double radius = PlaneRadius(plane, point);
                    double minimum = markerArmSample ? MarkerSampleInset :
                        RequiredRadius;
                    if (radius < minimum)
                    {
                        nearEdge |= radius > 0;
                        continue;
                    }
                    Vector3 facing = Vector3.ProjectOnPlane(Camera.transform.forward, Vector3.up);
                    float horizontal = facing.sqrMagnitude;
                    if (!(horizontal >= 0 && horizontal < float.PositiveInfinity)) continue;
                    // A straight-down camera has no horizontal forward vector.
                    // Use the image's top direction for the virtual arena yaw.
                    // This accepts an otherwise valid raycast, never invents a plane.
                    if (horizontal <= .01f)
                        facing = Vector3.ProjectOnPlane(Camera.transform.up, Vector3.up);
                    if (!(facing.sqrMagnitude > .01f && facing.sqrMagnitude < float.PositiveInfinity) ||
                        !(point.sqrMagnitude < float.PositiveInfinity)) continue;
                    double now = Now;
                    if (!HasCandidate || surface != hit.trackableId || now-lastHitTime > .2 ||
                        Vector3.Distance(markerSample, point) > .008f)
                    {
                        markerSample = point;
                        markerSince = now;
                    }
                    if (!HasCandidate || surface != hit.trackableId || now - lastHitTime > .2 ||
                        Vector3.Distance(firstHit, point) > .04f)
                    {
                        firstHit = point;
                        firstHitTime = now;
                        surface = hit.trackableId;
                    }
                    Candidate = new Pose(point, Quaternion.LookRotation(facing, Vector3.up));
                    candidateRadius = radius;
                    HasCandidate = true;
                    lastHitTime = now;
                    Hint = markerArmSample ? "Hold steady over the reference point." :
                        CanPlace ? "Table found. Place the arena." : "Hold steady over the table.";
                    return;
                }
            }
            HasCandidate = false;
            candidateRadius = 0;
            Hint = nearEdge ? markerArmSample ? "Keep the reference point inside the tracked table." :
                "Aim nearer the centre of a wider table." :
                "Scan a flat, textured table from 0.65 to 2.25 m away.";
        }

        public bool TryPlace()
        {
            if (!CanPlace) return false;
            HasCandidate = false;
            IsPlacing = true;
            Hint = "Anchoring the arena…";
            anchorDeadline = Now + 5;
            AddAnchor(Candidate, ++placementId);
            return true;
        }

        async void AddAnchor(Pose pose, int ticket)
        {
            try
            {
                var result = await anchors.TryAddAnchorAsync(pose);
                var created = result.status.IsSuccess() ? result.value : null;
                if (this == null || ticket != placementId || !IsTracking)
                {
                    RemoveAnchor(created);
                    return;
                }
                if (created == null) PlacementFailed();
                else anchor = created;
            }
            catch (Exception error)
            {
                if (this == null || ticket != placementId) return;
                Debug.LogWarning("AR anchor unavailable (" + error.GetType().Name + ").");
                PlacementFailed();
            }
        }

        void PlacementFailed()
        {
            ClearPlacement();
            scanDeadline = Now + ScanTimeout;
            Hint = "Could not anchor. Hold the phone steady and retry.";
            nextScan = Now + 1;
        }

        void RemoveAnchor(ARAnchor tracked)
        {
            if (tracked == null) return;
            if (anchors && anchors.isActiveAndEnabled && anchors.TryRemoveAnchor(tracked)) return;
            Destroy(tracked.gameObject);
        }

        public void ClearPlacement()
        {
            placementId++;
            IsPlacing = placed = HasCandidate = false;
            markerArmSample = false;
            candidateRadius = 0;
            ClearanceMetres = 0;
            RemoveAnchor(anchor);
            anchor = null;
            nextScan = 0;
        }

        void Fail(string message)
        {
            StopRoom();
            Hint = message;
        }

        public void StopRoom()
        {
            startupId++;
            IsStarting = IsRunning = false;
            scanOrigin = null;
            settlingFrames = 0;
            freshPose = false;
            sensorStamp = null;
            frameTime = double.NegativeInfinity;
            ClearPlacement();
            if (frames) frames.frameReceived -= OnFrame;
            if (anchors) anchors.enabled = false;
            if (rays) rays.enabled = false;
            if (planes) planes.enabled = false;
            if (background) background.enabled = false;
            if (frames) frames.enabled = false;
            if (session) session.enabled = false;
        }

        void OnApplicationPause(bool paused)
        {
            suspended = paused;
            if (paused && (IsStarting || IsRunning)) Fail("Session interrupted. Check your space before restarting.");
        }

        void OnDisable() => StopRoom();
    }
}
