// Selected Unity and Android services for the offline host suite.
// These doubles exercise state transitions. Camera rendering and JNI require a device.
using System;
using System.Collections;
using System.Collections.Generic;

namespace UnityEngine
{
    public class DefaultExecutionOrderAttribute : Attribute
    {
        public DefaultExecutionOrderAttribute(int i)
        {
        }
    }

    public class DisallowMultipleComponentAttribute : Attribute
    {
    }

    public class Object
    {
        public static readonly Dictionary<Type, Object> Scene = new Dictionary<Type, Object>();
        public static implicit operator bool (Object o) => o != null;
        protected static T FindFirstObjectByType<T>()
            where T : Object => Scene.TryGetValue(typeof(T), out var o) ? (T)o : null;
        public static void Destroy(Object o)
        {
        }
    }

    public class MonoBehaviour : Object
    {
        public bool enabled = true;
        public bool isActiveAndEnabled => enabled;

        public GameObject gameObject = new GameObject();
        public Transform transform = new Transform();
        public T GetComponent<T>()
            where T : Object => FindFirstObjectByType<T>();
        // Permission prompts suspend the room coroutine until the test supplies an answer.
        // Availability and installation finish synchronously in these doubles.
        IEnumerator active;
        public void StartCoroutine(IEnumerator operation)
        {
            active = operation;
            Step();
        }

        public void Step()
        {
            while (active.MoveNext())
            {
                if (active.Current == null)
                    return;
                if (active.Current is IEnumerator sub && sub.MoveNext())
                    throw new NotSupportedException("This host expects synchronous AR service checks.");
            }
        }
    }

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static implicit operator Vector3(Vector2 a) => new Vector3(a.x, a.y, 0);
    }

    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float w, float h)
        {
            this.x = x;
            this.y = y;
            width = w;
            height = h;
        }
        public float yMax => y + height;
        public Vector2 center => new Vector2(x + width/2, y + height/2);
        public bool Contains(Vector2 p) => p.x >= x && p.y >= y && p.x < x + width && p.y < yMax;
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 up => new Vector3
        {
            y = 1
        };

        public static Vector3 operator +(Vector3 a,Vector3 b) => new Vector3(a.x+b.x,a.y+b.y,a.z+b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3
        {
            x = a.x - b.x,
            y = a.y - b.y,
            z = a.z - b.z
        };
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public float sqrMagnitude => Dot(this, this);

        public static float Distance(Vector3 a, Vector3 b) => (float)Math.Sqrt((a - b).sqrMagnitude);
        public static Vector3 ProjectOnPlane(Vector3 point, Vector3 normal)
        {
            var scale = Dot(point, normal) / normal.sqrMagnitude;
            return point - new Vector3
            {
                x = normal.x * scale,
                y = normal.y * scale,
                z = normal.z * scale
            };
        }
    }

    public struct Quaternion
    {
        public static Quaternion identity => default;
        public static Quaternion LookRotation(Vector3 a, Vector3 b) => default;
    }

    public struct Pose
    {
        public Vector3 position;
        public Pose(Vector3 p, Quaternion q)
        {
            position = p;
        }
    }

    public class Transform : Object
    {
        public Vector3 TransformPoint(Vector3 p) => position+p;
        public Vector3 InverseTransformPoint(Vector3 p) => p - position;
        public Vector3 position, up = Vector3.up, forward = new Vector3
        {
            z = 1
        };
    }

    public class Camera : MonoBehaviour
    {
        public Rect pixelRect;
    }

    public static class Time
    {
        public static double realtimeSinceStartupAsDouble;
    }

    public static class Application
    {
        public static int targetFrameRate;
        public static string persistentDataPath;
        public static string LastUrl;
        public static void OpenURL(string url) => LastUrl = url;
        public static void Quit() {}
        public static bool isFocused = true;
        public static string buildGUID = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee";
        public static string identifier = "test";
    }

    public class AndroidJavaException : Exception
    {
    }

    public class AndroidJavaObject : IDisposable
    {
        public AndroidJavaObject(params object[] args)
        {
        }

        public void Dispose()
        {
        }

        // Simulate an Android 13 phone with a controllable PowerManager reading.
        public static int thermal;
        public T GetStatic<T>(string key) => (T)(typeof(T) == typeof(int) ? (object)33 : new AndroidJavaObject());
        public T CallStatic<T>(string method, params object[] args) => default;
        public T Call<T>(string method, params object[] args) => (T)(typeof(T) == typeof(int) ? (object)thermal : new AndroidJavaObject());
        public void Call(string method, params object[] args)
        {
        }
    }

    public class AndroidJavaClass : AndroidJavaObject
    {
        public AndroidJavaClass(string cls)
        {
        }
    }

    // Mirrors JsonUtility's public field layout for the scalar trial record.
    public static class JsonUtility
    {
        public static string ToJson(object record) => System.Text.Json.JsonSerializer.Serialize(record,
            new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
    }

    public static class Debug
    {
        public static bool isDebugBuild = true;
        public static readonly List<string> Messages = new List<string>();
        public static void Log(string msg) => Messages.Add(msg);
        public static void LogWarning(string msg) => Console.WriteLine(msg);
    }
}

namespace UnityEngine.Android
{
    public class PermissionCallbacks
    {
        public Action<string> PermissionGranted, PermissionDenied, PermissionRequestDismissed;
    }

    public static class Permission
    {
        public const string Camera = "camera";
        public static bool granted = true;
        public static PermissionCallbacks callbacks;
        public static bool HasUserAuthorizedPermission(string key) => granted;
        public static void RequestUserPermission(string key, PermissionCallbacks cb)
        {
            callbacks = cb;
        }
    }
}
