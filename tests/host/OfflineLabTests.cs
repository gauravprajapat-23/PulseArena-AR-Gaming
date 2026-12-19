using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.XR.ARFoundation;
using SceneObject = UnityEngine.Object;

namespace PulseArena.Tests
{
    // Exercise the shipped controller, HUD, room provider, rules and disk store together.
    // Frames and button events are synthetic. This does not qualify as an Android run.
    [NonParallelizable]
    public sealed class OfflineLabTests
    {
        string root;
        string Results => Path.Combine(root, "target-lab");
        TargetLab game;
        RoomProvider room;
        ARCameraManager frames;
        ARCameraBackground background;

        [SetUp]
        public void Setup()
        {
            root = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))).FullName;
            Application.persistentDataPath = root;
            PlayerPrefs.Values.Clear();
            Application.isFocused = true;
            Permission.granted = true;
            AndroidJavaObject.thermal = 0;
            Screen.width = 800;
            Screen.height = 360;
            Screen.safeArea = new Rect(0,0,800,360);
            Time.realtimeSinceStartupAsDouble = 0;
            Open();
        }

        [TearDown]
        public void Cleanup()
        {
            room.StopRoom();
            SceneObject.Scene.Clear();
            PlayerPrefs.Values.Clear();
            Directory.Delete(root, true);
        }

        static T Register<T>() where T : MonoBehaviour, new()
        {
            var component = new T();
            SceneObject.Scene[typeof(T)] = component;
            return component;
        }

        void Open()
        {
            SceneObject.Scene.Clear();
            ARSession.state = ARSessionState.Ready;
            Register<ARSession>();
            var camera = Register<Camera>();
            camera.transform.position = new Vector3(0, .16f, -1);
            camera.pixelRect = new Rect(0,0,Screen.width,Screen.height);
            Register<ARPlaneManager>();
            Register<ARAnchorManager>();
            Register<ARRaycastManager>();
            frames = Register<ARCameraManager>();
            background = Register<ARCameraBackground>();
            game = Register<TargetLab>();
            HostScene.Invoke(game, "Awake");
            room = (RoomProvider)SceneObject.Scene[typeof(RoomProvider)];
            Draw();
        }

        void Draw(EventType kind = EventType.Repaint, Vector2 at = default)
        {
            GUI.Labels.Clear();
            Event.current = new Event { type = kind, mousePosition = at };
            HostScene.Invoke(game, "OnGUI");
        }

        void Tap(string title)
        {
            Assert.IsTrue(GUI.Labels.ContainsKey(title), title + " missing from " + string.Join(", ",GUI.Labels.Keys));
            var at = GUI.Labels[title].center;
            Draw(EventType.MouseDown, at);
            Draw(EventType.MouseUp, at);
            Draw();
        }

        void Advance(int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                Time.realtimeSinceStartupAsDouble += .1;
                frames.Frame((long)(Time.realtimeSinceStartupAsDouble * 1e9));
                HostScene.Invoke(room, "Update");
                HostScene.Invoke(game, "Update");
            }
            Draw();
        }

        void Place()
        {
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            Tap("Place");
            Advance();
            Assert.IsTrue(room.IsTracking);
            Assert.IsTrue(GUI.Labels.ContainsKey("Pulse"));
        }

        void Expect(string text) => Assert.IsTrue(GUI.Labels.Keys.Any(label => label.Contains(text)),
            text + " missing from " + string.Join(", ", GUI.Labels.Keys));

        [Test]
        public void CompleteRetryAndRestartWithoutServices()
        {
            Tap("I’m 18+ and ready");
            Place();
            Expect("1:00");
            Expect("Locked");
            Tap("Pulse");
            Advance();
            Expect("100 pts");
            Tap("Pulse"); // Cooldown rejects this tap.
            Advance(599);
            Expect("1 of 1");
            Expect("110 XP");
            Expect("11 local credits");
            Expect("Saved locally");
            Assert.IsFalse(room.IsRunning);
            var first = new ResultStore(Results).Latest();
            Tap("Repeat same course");
            Place();
            Expect("0 pts");
            Expect("Energy  100");
            Expect("1:00");
            Advance(600);
            var second = new ResultStore(Results).Latest();
            Assert.AreEqual(first.Seed, second.Seed);
            Assert.AreNotEqual(first.MatchId, second.MatchId);
            Assert.AreEqual(0, second.Hits);
            Assert.AreEqual(2, Directory.GetFiles(Results, "*.lab").Length);
            Tap("Play again");
            Place();
            Draw(EventType.MouseDown, new Vector2(50, 140));
            Advance(5);
            Tap("Pulse");
            Advance(595);
            Expect("1 of 2");
            Assert.AreEqual(3, Directory.GetFiles(Results, "*.lab").Length);
            Open();
            Expect("Last round   100 pts");
        }

        [Test]
        public void RestartCanRepeatLatestSeedOnlyAfterSafetyConfirmation()
        {
            var store = new ResultStore(Results);
            store.Save(new MatchReceipt("previous", 912, 100, 1, 1, 1));
            Open();
            Tap("Last round   100 pts    /    Repeat course · Off");
            Assert.IsFalse(room.IsRunning);
            Expect("Repeat course · On");
            Tap("I’m 18+ and ready");
            Place();
            Advance(600);
            Assert.AreEqual(912, store.Latest().Seed);
            Assert.AreNotEqual("previous", store.Latest().MatchId);
            Assert.AreEqual(0, store.Latest().Score);
        }

        [Test]
        public void PauseAndLostTrackingRequirePlacementBeforeInput()
        {
            Tap("I’m 18+ and ready");
            Place();
            Tap("Pulse");
            Advance(10);
            Tap("Pause");
            Advance(15);
            Expect("59 s remaining");
            Assert.IsFalse(room.IsRunning);
            Tap("High contrast · Off");
            Tap("Reduced motion · Off");
            Tap("Clear to recalibrate");
            Assert.IsFalse(GUI.Labels.ContainsKey("Pulse"));
            Place();
            Expect("100 pts");
            Expect("0:59");
            background.backgroundRenderingEnabled = false;
            Advance();
            Expect("Round paused");
            Assert.IsFalse(GUI.Labels.ContainsKey("Pulse"));
            Tap("End round");
            Assert.IsNull(new ResultStore(Results).Latest());
            Open();
            Expect("High contrast · On");
            Expect("Reduced motion · On");
        }

        [Test]
        public void SaveFailureAllowsRetryWithoutAnotherGame()
        {
            File.WriteAllText(Results, "obstruction");
            Tap("I’m 18+ and ready");
            Place();
            Advance(600);
            Expect("Unsaved");
            Tap("Play again");
            Assert.IsFalse(room.IsRunning);
            File.Delete(Results);
            Tap("Retry save");
            Expect("Saved locally");
            Assert.AreEqual(1, Directory.GetFiles(Results, "*.lab").Length);
        }

        [TestCase(604,348,0)]
        [TestCase(800,360,32)]
        [TestCase(1280,800,48)]
        public void HudControlsStayInsideSafeArea(int width, int height, int inset)
        {
            Screen.width = width;
            Screen.height = height;
            Screen.safeArea = new Rect(inset,0,width-inset,height);
            Draw();
            Tap("High contrast · Off");
            Tap("I’m 18+ and ready");
            Place();
            float scale = Math.Min((width-inset)/604f,height/348f);
            foreach (var label in GUI.Labels.Values)
            {
                Assert.GreaterOrEqual(label.x, 0);
                Assert.GreaterOrEqual(label.y, 0);
                Assert.LessOrEqual((label.x+label.width)*scale, width-inset);
                Assert.LessOrEqual(label.yMax*scale, height);
            }
            Assert.Less(GUI.Labels["1:00"].x + GUI.Labels["1:00"].width, GUI.Labels["0 pts"].x);
            Tap("Pause");
            Expect("Clear to recalibrate");
        }
    }
}
