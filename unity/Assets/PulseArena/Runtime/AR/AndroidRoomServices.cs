using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace PulseArena
{
    // Never log a device identifier, a room image or the settings URI.
    internal static class AndroidRoomServices
    {
        internal static bool CameraAllowed
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
                return false;
#endif
            }
        }

        internal static bool OpenSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var uriClass = new AndroidJavaClass("android.net.Uri");
                using var uri = uriClass.CallStatic<AndroidJavaObject>("parse", "package:" + Application.identifier);
                using var intent = new AndroidJavaObject("android.content.Intent",
                    "android.settings.APPLICATION_DETAILS_SETTINGS", uri);
                activity.Call("startActivity", intent);
                return true;
            }
            catch (AndroidJavaException) { return false; }
#else
            return false;
#endif
        }

        // Android API 29+. -1 is unavailable, 0..6 are PowerManager status codes.
        // A previous severe warning stays latched until a valid cooler reading.
        internal static int ThermalStatus(int previous)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                if (version.GetStatic<int>("SDK_INT") < 29) return -1;
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var power = activity.Call<AndroidJavaObject>("getSystemService", "power");
                if (power != null) return power.Call<int>("getCurrentThermalStatus");
            }
            catch (AndroidJavaException) { /* Optional on older or restricted devices. */ }
#endif
            return previous >= 3 ? previous : -1;
        }
    }
}
