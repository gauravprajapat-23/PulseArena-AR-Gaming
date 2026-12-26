// Host inputs use logical HUD coordinates. No camera frames, native rendering or font shaping.
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace UnityEngine
{
    public static class HostScene
    {
        public static void Invoke(Object component, string method, params object[] args) =>
            component.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(component, args);

        public static T AddComponent<T>(this Object owner) where T : MonoBehaviour, new()
        {
            var instance = new T();
            Object.Scene[typeof(T)] = instance;
            Invoke(instance, "Awake");
            return instance;
        }

        public static Vector3? Aim;
        public static Vector2 LastRayPixels;
        // A centred ray points at the first target. A tap in the left margin misses.
        public static Ray ScreenPointToRay(this Camera camera, Vector2 pixels)
        {
            LastRayPixels = pixels;
            return new Ray { origin = camera.transform.position,
                direction = Aim ?? new Vector3(pixels.x < 100 ? -1 : 0, 0, 1) };
        }
    }

    public class GameObject : Object {}
    public class AudioClip : Object
    {
        public float[] Samples;
        public static AudioClip Create(string name, int length, int channels, int rate, bool stream) =>
            new AudioClip();
        public void SetData(float[] samples, int offset) => Samples = samples;
    }

    public class AudioSource : MonoBehaviour
    {
        public static readonly List<AudioClip> Played = new List<AudioClip>();
        public float spatialBlend;
        public bool playOnAwake;
        void Awake() {}
        public void PlayOneShot(AudioClip clip, float volume)
        {
            if (volume > 0) Played.Add(clip);
        }
        public void Stop() {}
    }

    public static class Handheld
    {
        public static int Vibrations;
        public static void Vibrate() => Vibrations++;
    }

    public struct Ray { public Vector3 origin, direction; }
    public class Shader : Object { public bool isSupported = true; }
    public static class Resources
    {
        public static bool Missing, MissingPrimary, UnsupportedPrimary;
        public static T Load<T>(string name) where T : new()
        {
            if (Missing || (MissingPrimary && name == "PulsePrism")) return default;
            var item = new T();
            if (item is Shader shader && name == "PulsePrism") shader.isSupported = !UnsupportedPrimary;
            return item;
        }
    }
    public enum KeyCode { Escape }
    public static class Input { public static bool Held; public static bool GetMouseButton(int button) => Held; public static bool GetKeyDown(KeyCode key) => false; }
    public static class SleepTimeout { public const int NeverSleep = -1, SystemSetting = -2; }
    public static class Screen
    {
        public static int width, height, sleepTimeout;
        public static Rect safeArea;
    }
    public static class GUIUtility
    {
        public static string systemCopyBuffer;
        public static void RotateAroundPivot(float angle,Vector2 pivot) {}
    }
    public enum ScaleMode { StretchToFill }
    public static class SystemInfo { public static int systemMemorySize = 6144; }
    public class UnityException : System.Exception {}
    public static class PlayerPrefs
    {
        public static readonly Dictionary<string,int> Values = new Dictionary<string,int>();
        public static readonly Dictionary<string,string> Strings = new Dictionary<string,string>();
        public static void DeleteKey(string key) { Values.Remove(key); Strings.Remove(key); }
        public static void DeleteAll() { Values.Clear(); Strings.Clear(); }
        public static string GetString(string key,string fallback="") => Strings.TryGetValue(key,out string value) ? value : fallback;
        public static void SetString(string key,string value) => Strings[key] = value;
        public static int GetInt(string key, int fallback) => Values.TryGetValue(key, out int v) ? v : fallback;
        public static void SetInt(string key, int value) => Values[key] = value;
        public static void Save() {}
    }

    public enum EventType { Repaint, MouseDown, MouseUp, Used }
    public class Event
    {
        public static Event current = new Event();
        public int button;
        public EventType type;
        public Vector2 mousePosition;
        public void Use() => type = EventType.Used;
    }

    public struct Matrix4x4
    {
        Vector3 origin, scale;
        public static Matrix4x4 TRS(Vector3 t, Quaternion q, Vector3 s) =>
            new Matrix4x4 { origin = t, scale = s };
        public Vector3 MultiplyPoint3x4(Vector3 v) =>
            new Vector3(origin.x + v.x * scale.x, origin.y + v.y * scale.y, 0);
    }
    public struct Color
    {
        public Color(float r, float g, float b, float a = 1) {}
        public static Color black => default;
        public static Color white => default;
    }
    public static class Mathf { public static float Min(float a, float b) => Math.Min(a,b); }
    public enum FontStyle { Normal, Bold }
    public enum TextClipping { Clip }
    public enum TextAnchor { MiddleCenter, MiddleLeft }
    public class RectOffset {}
    public class GUIContent { public static GUIContent none => null; }
    public enum TextureFormat { RGBA32 }
    public struct Color32 { public byte r,g,b,a; public Color32(byte r,byte g,byte b,byte a) {this.r=r;this.g=g;this.b=b;this.a=a;} }
    public class Texture2D : Object { public static Texture2D whiteTexture => null; public Texture2D(int width,int height,TextureFormat format,bool mipmaps) {} public void SetPixels32(Color32[] colors) {} public void Apply(bool mipmaps) {} }
    public class GUIStyle
    {
        public GUIStyle(GUIStyle source) {}
        public static GUIStyle none => null;
        public GUIStyle normal => this;
        public Color textColor;
        public FontStyle fontStyle;
        public TextAnchor alignment;
        public TextClipping clipping;
        public RectOffset padding;
        public bool wordWrap, richText;
        public int fontSize;
    }
    public class GUISkin { public GUIStyle label, textField; }
    public static class GUI
    {
        public static GUISkin skin = new GUISkin();
        public static Matrix4x4 matrix;
        public static Color color;
        public static bool enabled = true;
        public static readonly Dictionary<string,Rect> Labels = new Dictionary<string,Rect>();
        public static void Label(Rect r, string s, GUIStyle style) => Labels[s] = r;
        public static string NextText;
        public static string TextField(Rect r,string text,int length,GUIStyle style)
        {
            var value = NextText ?? text;
            NextText = null;
            return value;
        }
        public static void DrawTexture(Rect r,Texture2D t,ScaleMode mode,bool blend,float ratio,Color tint,float border,float radius) {}
        public static readonly List<Rect> Buttons = new List<Rect>();
        public static void DrawTexture(Rect r, Texture2D t) {}
        public static bool Button(Rect r, GUIContent content, GUIStyle style)
        {
            Buttons.Add(r);
            var e = Event.current;
            if (!enabled || e.type != EventType.MouseUp || !r.Contains(e.mousePosition)) return false;
            e.Use();
            return true;
        }
    }
}

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        // Supply a real loopback room without opening a discovery socket in the UI test.
        internal void AttachTestLan(LanRoom attached)
        {
            lan = attached;
            page = NetworkPage.Room;
        }
    }

    // Only the anchor-relative position matters for the controller ray test.
    internal sealed class ArenaArt
    {
        public ArenaArt(Shader shader) {}
        public Vector3 Center { get; private set; }
        public static DefenseRound Current;
        readonly Vector3[] targets = new Vector3[3];
        public Vector3 EnemyCenter(int index) => targets[index];
        public void PresentDefense(Transform anchor, DefenseRound game, bool still)
        {
            Current = game;
            for (int i=0; i<3; i++)
            {
                var p = game.Position(i,still);
                targets[i] = new Vector3((float)p.X,(float)p.Y,(float)p.Z);
            }
        }
        public void Hide() {}
        public void Scan(Pose p, bool ready) {}
        public void Present(Transform anchor, LabPoint p, float time, bool reducedMotion) =>
            Center = new Vector3(anchor.position.x + (float)p.X, anchor.position.y + (float)p.Y,
                anchor.position.z + (float)p.Z);
        public void PresentShared(LanMode mode, Vector3 worldCenter, Vector3 origin, float elapsed,
            bool reducedMotion, int stage, int integrity, Vector3 markerForward) => Center = worldCenter;
        public void Focus(bool locked) {}
        public void Dispose() {}
    }
}
