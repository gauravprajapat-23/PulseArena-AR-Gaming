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
    public sealed partial class OfflineLabTests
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
            PlayerPrefs.DeleteAll();
            HostScene.Aim = null;
            Input.Held = false;
            AudioSource.Played.Clear();
            Handheld.Vibrations = 0;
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
            PlayerPrefs.DeleteAll();
            Directory.Delete(root, true);
        }

        static T Register<T>() where T : MonoBehaviour, new()
        {
            var component = new T();
            SceneObject.Scene[typeof(T)] = component;
            return component;
        }

        void Open(bool briefing = true)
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
            if (!briefing) return;
            Advance(4);
            if (GUI.Labels.ContainsKey("Play as Guest")) Onboard();
            Tap("Play Solo");
            Tap("Target Lab");
        }

        void Onboard()
        {
            Tap("Play as Guest");
            Tap("I’m 18 or older");
            Tap("Save guest");
            Tap("Allow camera");
            Tap("Continue");
            Tap("Space is clear");
            Tap("Enter arena");
        }

        void ReturnHome()
        {
            HostScene.Invoke(game,"ReturnToHome");
            Draw();
        }

        void Draw(EventType kind = EventType.Repaint, Vector2 at = default)
        {
            GUI.Labels.Clear();
            GUI.Buttons.Clear();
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
            Assert.IsTrue(GUI.Labels.ContainsKey("Pulse") || GUI.Labels.ContainsKey("Fire") || GUI.Labels.ContainsKey("Hold Echo"));
        }

        void Expect(string text) => Assert.IsTrue(GUI.Labels.Keys.Any(label => label.Contains(text)),
            text + " missing from " + string.Join(", ", GUI.Labels.Keys));

        void StartMode(string mode)
        {
            Tap("Modes");
            Tap(mode);
            Tap("I’m 18+ and ready");
            Place();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LanSprintRequiresPlacementAndStopsOnTrackingLoss(bool missingCamera)
        {
            Tap("Modes");
            Tap("LAN rooms");
            Tap("Join room");
            Expect("Six-digit code");
            Tap("Back");
            Tap("Create room");
            Expect("Open private room");
            Assert.IsFalse(room.IsRunning);

            using var tcp = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(tcp,"001234");
            using var peer = LanRoom.Join(TcpLanTransport.Connect("127.0.0.1",tcp.HostPin,tcp.Port),"001234");
            bool submitted = false, calibrated = false;
            for (int i=0; i<1000 && !host.Ready(2); i++)
            {
                host.Poll(0);
                peer.Poll(0);
                if (peer.Connected && !calibrated) calibrated = peer.SetPlaced(true);
                if (peer.Placed(peer.Self) && !submitted) submitted = peer.SetReady(true);
                System.Threading.Thread.Sleep(1);
            }
            Assert.IsTrue(host.Ready(2));
            game.AttachTestLan(host);
            Draw();
            Tap("Start sprint");
            Assert.AreEqual(LanPhase.Lobby,host.Phase);
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            Tap("Place");
            Advance();
            Assert.IsTrue(host.Placed(1));
            Assert.IsFalse(host.CanStart);
            Tap("Ready");
            Assert.IsTrue(host.CanStart);
            Tap("Start sprint");
            Advance();
            Tap("Swap\nArc");
            Expect("Swap\nPrism");
            Assert.Zero(host.Score(1));
            room.Camera.pixelRect = new Rect(250,0,300,360);
            Draw(EventType.MouseDown,new Vector2(200,155));
            Draw(EventType.MouseUp,new Vector2(200,155));
            Assert.Zero(host.Score(1), "Black-margin taps must not submit a LAN game action.");
            var pulseButton = GUI.Labels["Pulse"].center;
            Draw(EventType.MouseDown,pulseButton);
            HostScene.Aim = new Vector3(1,0,0);
            Draw(EventType.MouseUp,pulseButton);
            HostScene.Aim = null;
            Advance();
            Assert.AreEqual(100,host.Score(1));
            if (missingCamera)
            {
                typeof(RoomProvider).GetProperty(nameof(RoomProvider.Camera)).SetValue(room,null);
                Tap("Pulse");
            }
            else
            {
                background.backgroundRenderingEnabled = false;
                Advance();
            }
            Assert.IsFalse(host.Ready(1));
            Assert.IsFalse(host.Placed(1));
            Assert.IsFalse(host.CanPlay);
            Assert.IsFalse(room.IsRunning);
            Expect("Tracking interrupted");
            Tap("End room");
            Assert.AreEqual(LanPhase.Closed,host.Phase);
            Assert.IsNull(host.RoomCode);
            Assert.IsFalse(Directory.Exists(Results) && Directory.EnumerateFiles(Results).Any());
            Tap("Back");
            Expect("Target Lab");
        }

        [Test]
        public void LanPeerRequiresHostConfirmationAndUnplacesOnFocusLoss()
        {
            Tap("Modes");
            Tap("LAN rooms");
            using var tcp = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(tcp,"558800");
            using var peer = LanRoom.Join(TcpLanTransport.Connect("127.0.0.1",tcp.HostPin,tcp.Port),"558800");
            game.AttachTestLan(peer);
            void ExchangeUntil(Func<bool> reached)
            {
                for (int i=0; i<1000 && !reached(); i++)
                {
                    host.Poll((long)(Time.realtimeSinceStartupAsDouble*1000));
                    HostScene.Invoke(game,"Update");
                    System.Threading.Thread.Sleep(1);
                }
                Assert.IsTrue(reached());
                Draw();
            }
            ExchangeUntil(() => peer.Connected);
            Assert.IsTrue(host.SetPlaced(true) && host.SetReady(true));
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            Advance(6);
            Tap("Place");
            Advance();
            ExchangeUntil(() => peer.Placed(2));
            Tap("Ready");
            ExchangeUntil(() => host.CanStart && peer.Ready(2));
            Assert.IsFalse(GUI.Labels.ContainsKey("Start sprint"));
            Assert.IsTrue(host.Start());
            ExchangeUntil(() => peer.CanPlay);
            Tap("Pulse");
            Assert.AreEqual(0,peer.Score(2));
            ExchangeUntil(() => peer.Score(2) == 100);
            Assert.AreEqual(100,host.Score(2));
            HostScene.Invoke(game,"OnApplicationFocus",false);
            ExchangeUntil(() => !host.Placed(2));
            Assert.IsFalse(room.IsRunning);
            Tap("Leave room");
            ExchangeUntil(() => !host.Online(2));
            Assert.IsTrue(host.Connected);
        }

        void Mark(string label,float x,float z)
        {
            var rays = (ARRaycastManager)SceneObject.Scene[typeof(ARRaycastManager)];
            rays.hit.pose = new Pose(new Vector3(x,0,z),Quaternion.identity);
            Advance(6);
            Assert.IsTrue(room.MarkerSteady);
            Tap("Mark "+label);
        }

        [Test]
        public void HostMenuSelectsAllSharedModes()
        {
            Tap("Modes");
            Tap("LAN rooms");
            Tap("Create room");
            Tap("Pulse Duel");
            Expect("virtual gates");
            Tap("Arena Circuit");
            Expect("Three 30s rounds");
            Tap("Team Reactor");
            Expect("five drone waves");
            Tap("LAN Sprint");
            Expect("Separate tables");
            Assert.IsFalse(room.IsRunning);
        }

        [Test]
        public void SharedReferenceArmCanBeSampledOnAnOtherwiseValidTable()
        {
            Tap("Modes");
            Tap("LAN rooms");
            using var tcp = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(tcp,"122333",LanMode.Duel);
            using var peer = LanRoom.Join(TcpLanTransport.Connect("127.0.0.1",tcp.HostPin,tcp.Port),"122333");
            game.AttachTestLan(host);
            for (int i=0;i<500 && !peer.Connected;i++)
            {
                peer.Poll(0);
                HostScene.Invoke(game,"Update");
                System.Threading.Thread.Sleep(1);
            }
            Assert.IsTrue(peer.Connected);
            Draw();
            // O has .29m clear radius: final placement is valid. Each arm is
            // .12m from O so has .17m clearance, below the solo placement inset.
            var plane = (ARPlaneManager)SceneObject.Scene[typeof(ARPlaneManager)];
            plane.plane.boundary = new[] { new Vector2(-.29f,-.29f), new Vector2(.29f,-.29f),
                new Vector2(.29f,.29f), new Vector2(-.29f,.29f) };
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            Mark("O",0,0);
            Mark("F",.12f,0);
            Mark("R",0,-.12f);
            Mark("O again",0,0);
            Advance();
            Assert.IsTrue(host.Placed(1));
            Assert.GreaterOrEqual(room.ClearanceMetres,.25);
            Tap("End room");
        }

        [TestCase(LanMode.Duel)]
        [TestCase(LanMode.Circuit)]
        [TestCase(LanMode.Reactor)]
        public void SharedControllerRejectsInvalidMarksScoresAndRevokesOnDrift(LanMode mode)
        {
            Tap("Modes");
            Tap("LAN rooms");
            using var tcp = TcpLanTransport.Listen("127.0.0.1",0);
            using var host = LanRoom.Host(tcp,"122333",mode);
            using var peer = LanRoom.Join(TcpLanTransport.Connect("127.0.0.1",tcp.HostPin,tcp.Port),"122333");
            game.AttachTestLan(host);
            void Pump(Func<bool> ready)
            {
                for (int i=0;i<500 && !ready();i++)
                {
                    long ms = (long)(Time.realtimeSinceStartupAsDouble*1000);
                    peer.Poll(ms);
                    HostScene.Invoke(game,"Update");
                    System.Threading.Thread.Sleep(1);
                }
                Assert.IsTrue(ready());
                Draw();
            }
            Pump(() => peer.Connected);
            Tap("I’m 18+ · Scan table");
            ARSession.state = ARSessionState.SessionTracking;
            Mark("O",0,0);
            Mark("F",.12f,0);
            Mark("R",0,.12f);
            Mark("O again",0,0);
            Assert.IsFalse(host.Placed(1));
            Expect("Mark O");
            // Complete a second scan on a table rotated 90 degrees.
            Mark("O",0,0);
            Mark("F",.12f,0);
            Mark("R",0,-.12f);
            Mark("O again",0,0);
            Advance();
            Assert.IsTrue(host.Placed(1));
            Assert.AreEqual(100,host.Quality(1));
            Tap("Ready");
            Assert.IsFalse(host.CanStart);
            // The simulated peer may have timed out during the deliberately long bad scan.
            Pump(() => peer.CanReconnect || peer.Placed(1));
            if (peer.CanReconnect)
            {
                Assert.IsTrue(peer.Reconnect(TcpLanTransport.Connect("127.0.0.1",tcp.HostPin,tcp.Port)));
                Pump(() => peer.Connected);
            }
            Assert.IsTrue(peer.Align(host.AlignmentRevision,90));
            Pump(() => peer.Placed(2));
            Assert.IsTrue(peer.SetReady(true));
            Pump(() => host.CanStart);
            Tap("Start match");
            Advance();
            Tap("Pulse");
            Advance();
            Assert.AreEqual(100,host.Score(1));
            Pump(() => peer.Score(1)==100);
            var anchor = room.Anchor;
            anchor.position = new Vector3(.025f,0,0);
            Advance();
            Assert.IsFalse(host.CanPlay);
            Assert.IsFalse(room.IsRunning);
            Assert.IsTrue(host.Frozen);
            Assert.AreEqual(2,host.AlignmentRevision);
            Assert.IsFalse(host.Placed(2));
            Assert.IsFalse(host.Hit(host.Objective));
            Pump(() => peer.AlignmentRevision == 2);
            Assert.IsFalse(peer.CanPlay);
            Assert.AreEqual(100,peer.Score(1));
            Tap("End room");
        }

        void AimAt(int index)
        {
            var pos = ArenaArt.Current.Position(index,PlayerPrefs.GetInt("reduceMotion",0) == 1);
            HostScene.Aim = new Vector3((float)pos.X,(float)pos.Y-.16f,1+(float)pos.Z);
        }

        [Test]
        public void VirtualPrismTapOutsideCameraViewportDoesNotCount()
        {
            Tap("I’m 18+ and ready");
            Place();
            // Screen is 800x360, but the synthetic camera draws only a
            // central viewport. A tap in the black margin has no game target.
            room.Camera.pixelRect = new Rect(250,0,300,360);
            var art = (ArenaArt)typeof(TargetLab).GetField("art",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(game);
            HostScene.Aim = art.Center - room.Camera.transform.position;
            var margin = new Vector2(200,155);
            Draw(EventType.MouseDown,margin);
            Draw(EventType.MouseUp,margin);
            Advance();
            Assert.IsTrue(GUI.Labels.ContainsKey("0 pts"), "A tap outside the rendered AR viewport is not a game attempt.");
            Assert.IsFalse(GUI.Labels.ContainsKey("100 pts"));
            Tap("Pulse");
            Advance();
            Assert.IsTrue(GUI.Labels.ContainsKey("100 pts"));
        }

        [Test]
        public void VirtualTapConvertsInsetHudPositionToCameraPixels()
        {
            Screen.width = 1280;
            Screen.height = 720;
            Screen.safeArea = new Rect(100,40,1080,640);
            room.Camera.pixelRect = Screen.safeArea;
            Draw();
            Tap("I’m 18+ and ready");
            Place();
            var art = (ArenaArt)typeof(TargetLab).GetField("art",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(game);
            HostScene.Aim = art.Center - room.Camera.transform.position;
            var logical = new Vector2(300,160);
            Draw(EventType.MouseDown,logical);
            float scale = Math.Min(1080f/604,640f/348);
            Assert.AreEqual(100 + logical.x*scale,HostScene.LastRayPixels.x,.001);
            Assert.AreEqual(680 - logical.y*scale,HostScene.LastRayPixels.y,.001);
            Advance();
            Assert.IsTrue(GUI.Labels.ContainsKey("100 pts"));
        }

        [Test]
        public void VirtualDefenseTapOutsideCameraViewportDoesNotCount()
        {
            StartMode("Drone Defense");
            AimAt(0);
            room.Camera.pixelRect = new Rect(250,0,300,360);
            var margin = new Vector2(200,155);
            Draw(EventType.MouseDown,margin);
            Draw(EventType.MouseUp,margin);
            Assert.Zero(ArenaArt.Current.Attempts);
            Tap("Fire");
            Assert.AreEqual(1,ArenaArt.Current.Attempts);
        }

        [Test]
        public void VirtualDefenseRepaintDropsStaleLockImmediately()
        {
            StartMode("Core Guardian");
            AimAt(0);
            Advance();
            background.backgroundRenderingEnabled = false;
            Draw();
            Expect("Tracking lost");
            Assert.IsFalse(GUI.Labels.ContainsKey("Locked"));
        }

        [Test]
        public void VirtualDefenseLockNamesContactAndShowsShieldState()
        {
            StartMode("Core Guardian");
            AimAt(0);
            Advance();
            Expect("Guardian · Shielded");
            Assert.Zero(ArenaArt.Current.Attempts);
            HostScene.Aim = new Vector3(0,1,0);
            Advance();
            Expect("Aim or tap a virtual drone");
            Assert.Zero(ArenaArt.Current.Attempts);
            AimAt(0);
            Advance();
            Expect("Guardian · Shielded");
            // Loss between Update and repaint must not display a stale lock.
            background.backgroundRenderingEnabled = false;
            Draw();
            Expect("Tracking lost");
            Assert.IsFalse(GUI.Labels.Keys.Any(x => x.Contains("Guardian · Shielded")));
        }

        [TestCase("Drone Defense","defense",2750)]
        [TestCase("Core Guardian","guardian",1050)]
        public void DefensePlaythroughWithPauseAndRestart(string mode,string directory,int expected)
        {
            Tap("Options");
            Tap("Reduced motion · Off");
            Tap("High contrast · Off");
            Tap("Back");
            StartMode(mode);
            var r = ArenaArt.Current;
            var seconds = r.SecondsLeft;
            Tap("Pause");
            Advance(20);
            Assert.AreEqual(seconds,r.SecondsLeft);
            Tap("Clear to recalibrate");
            Place();
            background.backgroundRenderingEnabled = false;
            Advance();
            Expect("Round paused");
            background.backgroundRenderingEnabled = true;
            Tap("Clear to recalibrate");
            Place();
            Assert.AreSame(r,ArenaArt.Current);
            Tap("Next ability");
            for (int frame = 0; frame < 1200 && r.Result == Outcome.Pending; frame++)
            {
                if (!r.Between && (!r.Boss || r.Exposed) && r.ReloadMs == 0)
                {
                    int i = Enumerable.Range(0,3).First(n => r.At(n).Alive);
                    var target = r.At(i);
                    var tool = target.Kind == Drone.Sentinel ? target.Required : Emitter.Prism;
                    for (int n=0; n<DefenseRound.GunCount && r.Tool != tool; n++) Tap("Gun ›\n"+r.Tool);
                    Assert.AreEqual(tool,r.Tool);
                    if (r.Energy < r.Cost + 10 && r.CanSupport) Tap("Energy Bloom");
                    if (r.CanFire)
                    {
                        AimAt(i);
                        Tap("Fire");
                    }
                }
                Advance();
            }
            Expect("Core secured");
            Expect("local credits");
            Assert.Greater(AudioSource.Played.Count,0);
            Assert.AreEqual(expected,r.Score);
            Assert.IsFalse(room.IsRunning);
            string path = Path.Combine(root,directory);
            var store = new ResultStore(path);
            var saved = store.Latest();
            Assert.AreEqual(Outcome.Cleared,saved.Result);
            Assert.AreEqual(expected,saved.Score);
            Assert.AreEqual(r.Receipt.Xp,saved.Xp);
            Assert.IsFalse(store.Save(r.Receipt));
            Tap("Repeat formation");
            Place();
            Assert.AreEqual(r.Seed,ArenaArt.Current.Seed);
            Assert.AreNotEqual(r.MatchId,ArenaArt.Current.MatchId);
            Assert.Zero(ArenaArt.Current.Score);
            Tap("Pause");
            Tap("End round");
            Open();
            Tap("Modes");
            Tap(mode);
            Expect($"Last {expected:N0} pts");
            Assert.AreEqual(1,Directory.GetFiles(path,"*.lab").Length);
        }

        [Test]
        public void GuideUsesVisibleTargetsAndSupportsSkipOnReplay()
        {
            StartMode("Guided defense");
            Expect("0/3");
            Tap("Phase Guard");
            Assert.IsFalse(ArenaArt.Current.Guard);
            for (int i=0;i<3;i++)
            {
                AimAt(i);
                Draw(EventType.MouseDown,new Vector2(200,155));
                Draw(EventType.MouseUp,new Vector2(200,155));
                Advance(5);
                Assert.AreEqual(i+1,ArenaArt.Current.Kills);
            }
            Expect("Tap Phase Guard");
            Tap("Phase Guard");
            Assert.IsTrue(ArenaArt.Current.Guard);
            Advance(20);
            Expect("Wave 2/5");
            Tap("Pause");
            Tap("End round");
            Tap("I’m 18+ and ready");
            Place();
            Expect("0/3");
            Tap("Skip");
            Assert.IsFalse(ArenaArt.Current.Guided);
            Assert.Zero(ArenaArt.Current.Score);
        }

        [Test]
        public void CueSamplesStayInRangeAndVibrationCanBeMuted()
        {
            using var audio = new DefenseSound(new GameObject());
            foreach (Cue cue in Enum.GetValues(typeof(Cue))) audio.Play(cue,3,true);
            Assert.AreEqual(5, AudioSource.Played.Count);
            Assert.AreEqual(1,Handheld.Vibrations);
            foreach (var clip in AudioSource.Played)
            {
                Assert.AreEqual(4410,clip.Samples.Length);
                Assert.IsTrue(clip.Samples.All(x => x >= -1 && x <= 1));
                Assert.IsTrue(clip.Samples.Any(x => x > .1f));
                Assert.Less(Math.Abs(clip.Samples.Last()),.001f);
            }
            Tap("Options");
            Tap("Haptics · Off");
            Tap("Reduced motion · Off");
            Expect("Haptics · Muted");
            Tap("Back");
            StartMode("Core Guardian");
            Advance(31);
            Assert.Less(ArenaArt.Current.Reactor,100);
            Assert.AreEqual(1,Handheld.Vibrations);
        }

        [Test]
        public void DefenseSaveFailureRetriesWithoutDoubleAward()
        {
            string path = Path.Combine(root,"guardian");
            File.WriteAllText(path,"test");
            StartMode("Core Guardian");
            Advance(800);
            Expect("Unsaved");
            Tap("Play again");
            Assert.IsFalse(room.IsRunning);
            File.Delete(path);
            Tap("Retry save");
            Expect("Saved");
            Assert.AreEqual(1,Directory.GetFiles(path,"*.lab").Length);
            var store = new ResultStore(path);
            var saved = store.Latest();
            Assert.AreEqual(Outcome.ReactorLost,saved.Result);
            Assert.IsFalse(store.Save(saved));
            var file = Directory.GetFiles(path,"*.lab").Single();
            File.WriteAllText(file,File.ReadAllText(file).Replace("defense-v1","changed"));
            Assert.IsNull(store.Latest());
            Assert.IsTrue(store.HasUnreadableResults);
            Assert.Throws<InvalidDataException>(() => store.Save(saved));
        }

        [Test]
        public void MuteEchoReleaseAndLossReplay()
        {
            Tap("Options");
            Tap("Sound · 2/3");
            Tap("Sound · 3/3");
            Tap("Back");
            StartMode("Drone Defense");
            Tap("Gun ›\nPrism");
            Tap("Gun ›\nArc");
            AimAt(0);
            var at = GUI.Labels["Hold Echo"].center;
            Input.Held = true;
            Draw(EventType.MouseDown,at);
            Advance(5);
            Input.Held = false;
            Draw(EventType.MouseUp,at);
            Assert.IsFalse(ArenaArt.Current.Linking);
            var spent = ArenaArt.Current.Attempts;
            Assert.Greater(spent,1);
            Advance(20);
            Assert.AreEqual(spent,ArenaArt.Current.Attempts);
            Advance(800);
            Expect("Reactor depleted");
            Assert.Zero(AudioSource.Played.Count);
            Tap("Play again");
            Place();
            Expect("Core 100%");
        }

        [TestCase(604,348,0)]
        [TestCase(800,360,32)]
        [TestCase(1280,800,48)]
        public void DefenseControlsRespectLogicalInsets(int width, int height, int inset)
        {
            Screen.width = width;
            Screen.height = height;
            Screen.safeArea = new Rect(inset,0,width-inset,height);
            Draw();
            StartMode("Core Guardian");
            float scale = Math.Min((width-inset)/604f,height/348f);
            foreach (var rect in GUI.Labels.Values)
            {
                Assert.GreaterOrEqual(rect.x,0);
                Assert.GreaterOrEqual(rect.y,0);
                Assert.LessOrEqual((rect.x+rect.width)*scale,width-inset);
                Assert.LessOrEqual(rect.yMax*scale,height);
            }
            Assert.GreaterOrEqual(GUI.Labels["Pause"].height,48);
            Assert.GreaterOrEqual(GUI.Labels["Phase Guard"].height,48);
        }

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
