using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine.XR.ARSubsystems;

namespace UnityEngine.XR.ARSubsystems
{
    public enum NotTrackingReason
    {
        None,
        InsufficientLight,
        ExcessiveMotion,
        InsufficientFeatures,
        CameraUnavailable
    }

    public enum TrackingState
    {
        Tracking,
        Limited,
        None
    }

    public enum PlaneDetectionMode
    {
        Horizontal
    }

    public enum PlaneAlignment
    {
        HorizontalUp,
        Vertical
    }

    public enum TrackableType
    {
        PlaneWithinPolygon
    }

    public enum TrackableId
    {
        A,
        B
    }
}

namespace UnityEngine.XR.ARFoundation
{
    public enum ARSessionState
    {
        Ready,
        NeedsInstall,
        Installing,
        Unsupported,
        SessionInitializing,
        SessionTracking
    }

    public class ARSession : MonoBehaviour
    {
        public static ARSessionState state;
        public bool attemptUpdate;
        public static NotTrackingReason notTrackingReason;
        public static IEnumerator CheckAvailability()
        {
            yield break;
        }

        public static bool doInstall;
        public static IEnumerator Install()
        {
            if (doInstall)
                state = ARSessionState.Ready;
            yield break;
        }
    }

    public class ARPlane : MonoBehaviour
    {
        public Vector2[] boundary =
        {
            new Vector2(-.5f, -.5f), new Vector2(.5f, -.5f),
            new Vector2(.5f, .5f), new Vector2(-.5f, .5f)
        };
        public ARPlane subsumedBy;
        public PlaneAlignment alignment;
        public TrackingState trackingState;
    }

    public class ARPlaneManager : MonoBehaviour
    {
        public PlaneDetectionMode requestedDetectionMode;
        public ARPlane plane = new ARPlane();
        public ARPlane GetPlane(TrackableId id) => plane;
    }

    public class ARRaycastHit
    {
        public Pose pose;
        public float distance = 1;
        public TrackableId trackableId;
    }

    public class ARRaycastManager : MonoBehaviour
    {
        public ARRaycastHit hit = new ARRaycastHit();
        public bool Raycast(Vector2 p, List<ARRaycastHit> hits, TrackableType type)
        {
            hits.Clear();
            if (type != TrackableType.PlaneWithinPolygon || hit == null)
                return false;
            hits.Add(hit);
            return true;
        }
    }

    public class ARAnchor : MonoBehaviour
    {
        public TrackingState trackingState;
    }

    public class Status
    {
        public bool IsSuccess() => true;
    }

    public class Result
    {
        public Status status = new Status();
        public ARAnchor value = new ARAnchor();
    }

    public class ARAnchorManager : MonoBehaviour
    {
        public Result result = new Result();
        // Tests can hold back a native response until after cancellation.
        public TaskCompletionSource<Result> deferred;
        public Task<Result> TryAddAnchorAsync(Pose p) => deferred?.Task ?? Task.FromResult(result);
        public int removed;
        public bool TryRemoveAnchor(ARAnchor a)
        {
            removed++;
            return true;
        }
    }

    public enum CameraFacingDirection
    {
        None,
        World,
        User
    }

    public class ARCameraFrameEventArgs
    {
        public long? timestampNs;
    }

    public class ARCameraManager : MonoBehaviour
    {
        public CameraFacingDirection currentFacingDirection = CameraFacingDirection.World, requestedFacingDirection;
        public event Action<ARCameraFrameEventArgs> frameReceived;
        public void Frame(long t) => frameReceived?.Invoke(new ARCameraFrameEventArgs { timestampNs = t });
    }

    public class ARCameraBackground : MonoBehaviour
    {
        public bool backgroundRenderingEnabled = true;
    }
}
