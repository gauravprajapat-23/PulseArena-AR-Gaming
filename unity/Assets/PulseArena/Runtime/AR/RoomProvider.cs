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
        TrackableId surface;
        double firstHitTime, lastHitTime;
        Vector3 firstHit;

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
        public int ThermalStatus { get; private set; } = -1;
        public bool IsTooHot => ThermalStatus >= 3;
        public bool IsTracking => IsRunning && PauseReason.Length == 0;
        public bool CanPlace => HasCandidate && !IsPlacing && !placed && IsTracking &&
            lastHitTime - firstHitTime >= .35 && Now - lastHitTime <= .2;
        static double Now => Time.realtimeSinceStartupAsDouble;

        public string PauseReason
        {
            get
            {
                if (IsTooHot) return "Phone is too warm. Let it cool before resuming.";
                if (!IsRunning) return Hint;
                if (suspended || !Application.isFocused) return "Session interrupted.";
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
                if (placed && (anchor == null || anchor.trackingState != TrackingState.Tracking ||
                    !((anchor.transform.position - initialAnchor).sqrMagnitude <= .15f * .15f)))
                    return "Room alignment changed. Place the arena again.";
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

        public void StartRoom()
        {
            if (IsStarting || IsRunning || !isActiveAndEnabled) return;
            NeedsSettings = IsUnsupported = false;
            ThermalStatus = AndroidRoomServices.ThermalStatus(ThermalStatus);
            if (IsTooHot) { Hint = PauseReason; return; }
            if (!session || !planes || !rays || !anchors || !frames || !background || !Camera)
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

            IsStarting = false;
            IsRunning = true;
            sensorStamp = null;
            frameTime = double.NegativeInfinity;
            startDeadline = Now + 15;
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
            if (args.timestampNs.HasValue && sensorStamp == args.timestampNs) return;
            sensorStamp = args.timestampNs;
            frameTime = Now;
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
            if (!planes.isActiveAndEnabled || !rays.isActiveAndEnabled || !anchors.isActiveAndEnabled)
            {
                Fail("Plane or anchor tracking unavailable. Check AR services and retry.");
                return;
            }
            if (!IsTracking)
            {
                HasCandidate = false;
                if (IsPlacing) ClearPlacement();
                Hint = PauseReason;
                if (!placed && Now > startDeadline)
                    Fail("Cannot track this space. Check lighting, AR services and camera access, then retry.");
                return;
            }
            startDeadline = Now + 15;
            if (placed) return;
            if (IsPlacing)
            {
                if (anchor != null && anchor.trackingState == TrackingState.Tracking)
                {
                    initialAnchor = anchor.transform.position;
                    if (!((initialAnchor - Candidate.position).sqrMagnitude <= .15f * .15f))
                    {
                        PlacementFailed();
                        return;
                    }
                    placed = true;
                    IsPlacing = false;
                    Hint = "Arena placed.";
                }
                else if (Now >= anchorDeadline) PlacementFailed();
                return;
            }
            if (Now >= nextScan) ScanSurface();
        }

        void ScanSurface()
        {
            var centre = Camera.pixelRect.center;
            if (rays.Raycast(centre, hits, TrackableType.PlaneWithinPolygon))
            {
                foreach (var hit in hits)
                {
                    ARPlane plane = planes.GetPlane(hit.trackableId);
                    if (!plane || plane.subsumedBy || plane.trackingState != TrackingState.Tracking ||
                        plane.alignment != PlaneAlignment.HorizontalUp ||
                        !(Vector3.Dot(plane.transform.up, Vector3.up) >= .94f) ||
                        !(hit.distance >= .65f && hit.distance <= 2.25f)) continue;
                    Vector3 point = hit.pose.position;
                    Vector3 facing = Vector3.ProjectOnPlane(Camera.transform.forward, Vector3.up);
                    if (!(facing.sqrMagnitude > .01f) || !(point.sqrMagnitude < float.PositiveInfinity)) continue;
                    double now = Now;
                    if (!HasCandidate || surface != hit.trackableId || now - lastHitTime > .2 ||
                        Vector3.Distance(firstHit, point) > .04f)
                    {
                        firstHit = point;
                        firstHitTime = now;
                        surface = hit.trackableId;
                    }
                    Candidate = new Pose(point, Quaternion.LookRotation(facing, Vector3.up));
                    HasCandidate = true;
                    lastHitTime = now;
                    Hint = CanPlace ? "Table found. Place the arena." : "Hold steady over the table.";
                    return;
                }
            }
            HasCandidate = false;
            Hint = "Scan a flat, textured table from 0.65 to 2.25 m away.";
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
            if (paused && IsRunning) Fail("Session interrupted. Check your space before restarting.");
        }

        void OnDisable() => StopRoom();
    }
}
