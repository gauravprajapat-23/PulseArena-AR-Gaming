using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.XR.ARFoundation;

namespace PulseArena.Tests
{
    public sealed partial class OfflineLabTests
    {
        void FirstVisit()
        {
            GuestStore.Clear(root);
            PlayerPrefs.DeleteAll();
            Open(false);
            Expect("Loading your local profile");
            Advance(4);
            Tap("Play as Guest");
            Assert.IsFalse(room.IsRunning);
        }

        void ToCamera()
        {
            FirstVisit();
            Tap("I’m 18 or older");
            Tap("Save guest");
        }

        [Test]
        public void MissingBothShadersStillAllowsSafeOfflinePractice()
        {
            GuestStore.Clear(root);
            PlayerPrefs.DeleteAll();
            Resources.Missing = true;
            try
            {
                Open(false);
                Advance(5);
                Tap("Screen practice");
                Expect("Local profile");
                Tap("I’m 18 or older");
                Tap("Save guest");
                Tap("Enter arena");
                Expect("Play safely");
                Tap("Space is clear");
                Tap("Enter arena");
                Tap("Tag 1");
                Tap("Home");
                Expect("Retry graphics");
                Assert.False(GUI.Labels.ContainsKey("Play Together"));
                Assert.False(room.IsRunning);
            }
            finally { Resources.Missing = false; }
            Tap("Retry graphics");
            Expect("Set up AR");
        }

        [Test]
        public void RevokedPermissionInvalidatesSafetyConfirmation()
        {
            ToCamera();
            Tap("Allow camera");
            Tap("Continue");
            Tap("Space is clear");
            Permission.granted = false;
            Advance();
            Expect("Camera permission changed");
            Tap("Screen practice");
            Tap("Enter arena");
            Expect("Play safely");
            Assert.False(room.IsRunning);
        }

        [Test]
        public void BackgroundCancelsPendingHost()
        {
            ReturnHome();
            Tap("Play Together");
            Tap("Create room");
            GUI.NextText = "192.168.1.27";
            Draw();
            Tap("Open private room");
            Expect("Preparing a private host key");
            HostScene.Invoke(game,"OnApplicationPause",true);
            HostScene.Invoke(game,"OnApplicationPause",false);
            Advance(4);
            Expect("Hosting cancelled");
            Expect("Join room");
            Assert.False(room.IsRunning);
        }

        [Test]
        public void LanRiskAndSetupAreVisibleBeforeOpeningAnyRoom()
        {
            ReturnHome();
            Tap("Play Together");
            Expect("TLS encrypts room data and reconnect tokens");
            Expect("discovery is unencrypted");
            Expect("Help & privacy");
            Expect("Create room");
            Expect("Join room");
            Assert.False(room.IsRunning);
        }

        [Test]
        public void ExpiredHostSetupCannotOpenALateListener()
        {
            ReturnHome();
            Tap("Play Together");
            Tap("Create room");
            GUI.NextText = "192.168.1.27";
            Draw();
            Tap("Open private room");
            Expect("Preparing a private host key");
            Time.realtimeSinceStartupAsDouble += 21;
            Advance();
            Expect("Host setup timed out");
            Expect("Open private room");
            Tap("Back");
            Expect("Join room");
            Assert.False(room.IsRunning);
        }

        [Test]
        public void CancellingHostKeyPreparationReturnsToMenuWithoutListening()
        {
            ReturnHome();
            Tap("Play Together");
            Tap("Create room");
            GUI.NextText = "192.168.1.27";
            Draw();
            Tap("Open private room");
            Expect("Preparing a private host key");
            Tap("Back");
            Advance(4);
            Expect("Join room");
            Assert.False(room.IsRunning);
        }

        [Test]
        public void PastedInviteRequiresInPersonVerificationAndClearsOnLeave()
        {
            ReturnHome();
            Tap("Play Together");
            Tap("Join room");
            const string pin = "0123456789abcdef0123456789abcdef";
            GUIUtility.systemCopyBuffer = "PulseArena-TLS 192.168.1.27 001234 " + pin;
            Tap("Paste invite");
            Expect("Check the host key");
            Expect("192.168.1.27");
            Expect("001234");
            Expect("0123 4567 89AB CDEF 0123 4567 89AB CDEF");
            Tap("Back");
            Tap("Verify host");
            Expect("Host key uses");
            GUI.NextText = pin.Substring(1);
            Draw();
            Tap("Connect");
            Expect("Verify host");
            GUI.NextText = "0123 4567 89ab cdef 0123 4567 89ab cdef";
            Draw();
            Expect("0123 4567 89AB CDEF 0123 4567 89AB CDEF");
            Tap("Back");
            Tap("Back");
            Tap("Join room");
            Tap("Verify host");
            Expect("Paste invite");
            Assert.False(room.IsRunning);
            GUIUtility.systemCopyBuffer = "";
        }

        [Test]
        public void BadInvitesDoNotStartAConnection()
        {
            ReturnHome();
            Tap("Play Together");
            Tap("Join room");
            const string pin = "0123456789abcdef0123456789abcdef";
            foreach (var text in new[] { "", "PulseArena-TLS 192.168.1.1 123456",
                "PulseArena-TLS 127.0.0.1 123456 " + pin,
                "PulseArena-TLS 8.8.8.8 123456 " + pin,
                "PulseArena-TLS 192.168.1.1 12345x " + pin,
                "PulseArena-TLS 192.168.1.1 123456 " + pin.Replace("f","g"),
                "PulseArena-TLS 192.168.1.1 123456 " + pin + " extra",
                new string('x',100) })
            {
                GUIUtility.systemCopyBuffer = text;
                Tap("Paste invite");
                Expect("Invalid invite");
                Tap("Verify host");
                Expect("Join room");
            }
            Assert.False(room.IsRunning);
            GUIUtility.systemCopyBuffer = "";
        }

        [Test]
        public void ProviderNoticePrecedesPermissionAndLinksOnlyOnTap()
        {
            Application.LastUrl = null;
            Permission.callbacks = null;
            Permission.granted = false;
            ToCamera();
            Expect("Google Play Services for AR (ARCore)");
            Expect("IDs, usage and diagnostics");
            Assert.IsNull(Application.LastUrl);
            Assert.IsNull(Permission.callbacks);
            Tap("Google Privacy Policy");
            Assert.AreEqual("https://policies.google.com/privacy",Application.LastUrl);
            Tap("Screen practice");
            Tap("Space is clear");
            Tap("Enter arena");
            Expect("Screen practice");
            Assert.IsNull(Permission.callbacks);
            Assert.False(room.IsRunning);
        }

        [Test]
        public void PrivacyAndMarkerGuidesWorkBeforeGuestCreation()
        {
            FirstVisit();
            Tap("Back");
            Tap("Help & privacy");
            Expect("discovery is unencrypted");
            Expect("TLS protects room traffic");
            Tap("AR & data");
            Expect("Google account ID");
            Expect("device ID");
            Tap("ARCore on Google Play");
            Assert.AreEqual("https://play.google.com/store/apps/details?id=com.google.ar.core",Application.LastUrl);
            Tap("Google Privacy Policy");
            Assert.AreEqual("https://policies.google.com/privacy",Application.LastUrl);
            Tap("Back");
            Tap("Safety & setup");
            Tap("Shared marker");
            Expect("120 mm above O");
            Expect("120 mm to the right");
            Tap("Back");
            Expect("textured table");
            Tap("Back");
            Tap("Back");
            Expect("Play as Guest");
            Assert.False(room.IsRunning);
            Assert.IsEmpty(PlayerPrefs.GetString("guestId"));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MobilePrismRecoversStartupWithoutRetry(bool missing)
        {
            GuestStore.Clear(root);
            PlayerPrefs.DeleteAll();
            Resources.MissingPrimary = missing;
            Resources.UnsupportedPrimary = !missing;
            try
            {
                Open(false);
                Advance(6);
                Expect("Play as Guest");
                Assert.IsFalse(room.IsRunning);
            }
            finally { Resources.MissingPrimary = Resources.UnsupportedPrimary = false; }
        }

        [Test]
        public void StartupCanRetryMissingArtAndDoesNotTrustAnIncompleteGuest()
        {
            GuestStore.Clear(root);
            PlayerPrefs.DeleteKey("alias");
            Resources.Missing = true;
            try
            {
                Open(false);
                Advance(6);
                Expect("Graphics unavailable");
                Assert.IsFalse(room.IsRunning);
                Tap("Retry");
                Advance();
                Expect("Retry 1 failed");
            }
            finally { Resources.Missing = false; }
            Tap("Retry");
            Advance(4);
            Expect("Play as Guest");
        }

        [Test]
        public void ProfileRequiresAgeValidAliasAndConfirmedSpace()
        {
            FirstVisit();
            Tap("Save guest");
            Expect("Local profile");
            Tap("I’m 18 or older");
            foreach (string bad in new[] { "", "a", "  Pilot", "___", "<b>test", "01234567890123456" })
            {
                GUI.NextText = bad;
                Tap("Save guest");
                Expect("Choose a valid alias");
                Assert.IsEmpty(PlayerPrefs.GetString("guestId"));
            }
            GUI.NextText = "Pilot-7";
            Tap("Next emblem");
            Tap("Save guest");
            string id = PlayerPrefs.GetString("guestId");
            Assert.IsTrue(Guid.TryParseExact(id,"N",out _));
            Tap("Allow camera");
            Tap("Continue");
            Tap("Enter arena");
            Expect("Play safely");
            Assert.Zero(PlayerPrefs.GetInt("safety.v1",0));
            Assert.IsFalse(room.IsRunning);
            Tap("Space is clear");
            Tap("Enter arena");
            Expect("Pilot-7");
            Tap("Edit profile");
            GUI.NextText = "Local_2";
            Tap("Save guest");
            Open(false);
            Advance(4);
            Expect("Local_2");
            Assert.AreEqual(id,PlayerPrefs.GetString("guestId"));
            Assert.AreEqual(1,PlayerPrefs.GetInt("kit.emblem",0));
        }

        [Test]
        public void DenialAndLatePermissionDoNotInterruptCameraFreePractice()
        {
            ToCamera();
            Permission.granted = false;
            Tap("Allow camera");
            Permission.callbacks.PermissionDenied("camera");
            Draw();
            Expect("Camera denied");
            Tap("Settings");
            Tap("Retry");
            var prior = Permission.callbacks;
            Advance(601);
            Expect("Setup timed out");
            Tap("Screen practice");
            Tap("Space is clear");
            Tap("Enter arena");
            Permission.granted = true;
            prior.PermissionGranted("camera");
            Advance();
            Tap("Tag 1");
            HostScene.Invoke(game,"OnApplicationPause",true);
            Draw();
            Expect("Practice paused");
            HostScene.Invoke(game,"OnApplicationPause",false);
            Draw();
            Tap("Resume");
            for (int i=2;i<=5;i++) Tap("Tag "+i);
            HostScene.Invoke(game,"OnApplicationPause",true);
            HostScene.Invoke(game,"OnApplicationPause",false);
            Draw();
            Expect("Five targets cleared");
            Assert.Zero(ResultStore.Summarize(root).Matches);
            Assert.IsFalse(room.IsRunning);
            Tap("Home");
            Tap("Set up AR");
            Tap("Allow camera");
            Tap("Continue");
            Tap("Back");
            Tap("Back");
            Tap("Back");
            Expect("Set up AR");
            Assert.IsFalse(GUI.Labels.ContainsKey("Play Solo"));
        }

        [Test]
        public void UnsupportedUpdateAndThermalStatesKeepArClosedUntilReady()
        {
            ToCamera();
            ARSession.state = ARSessionState.Unsupported;
            Tap("Allow camera");
            Expect("unavailable on this phone");
            Assert.IsFalse(GUI.Labels.ContainsKey("Continue"));
            ARSession.state = ARSessionState.NeedsInstall;
            Tap("Retry");
            Expect("Update AR");
            ARSession.doInstall = true;
            AndroidJavaObject.thermal = 3;
            Tap("Update AR");
            Expect("too warm");
            Assert.IsFalse(GUI.Labels.ContainsKey("Continue"));
            AndroidJavaObject.thermal = 0;
            Tap("Retry");
            Tap("Continue");
            Expect("Space is clear");
            Assert.IsFalse(room.IsRunning);
            ARSession.doInstall = false;
        }

        [Test]
        public void GearReturnsToBriefingAndShopDoesNotLoop()
        {
            Tap("Gear · Tide");
            Tap("Next");
            Tap("Equip");
            for (int i=0;i<3;i++) { Tap("Shop"); Tap("Browse equipment"); }
            Tap("Back");
            Expect("Gear · Solar");
            Tap("I’m 18+ and ready");
            Place();
            Assert.IsFalse(GUI.Labels.ContainsKey("Gear · Solar"));
        }

        [Test]
        public void GuestResetKeepsOtherPreferencesAndRequiresFreshConsent()
        {
            ReturnHome();
            PlayerPrefs.SetInt("other.module",42);
            Tap("Help & privacy");
            Tap("Reset data");
            Tap("Erase local data");
            Assert.AreEqual(42,PlayerPrefs.GetInt("other.module",0));
            Assert.IsEmpty(PlayerPrefs.GetString("guestId"));
            Open(false);
            Advance(4);
            Tap("Play as Guest");
            Tap("Save guest");
            Expect("I’m 18 or older");
        }

        [TestCase(604,348,0,0)]
        [TestCase(800,360,32,8)]
        [TestCase(1024,768,22,24)]
        [TestCase(1280,800,48,16)]
        public void ShellTouchesFitSafeAreaWithoutOverlap(int w,int h,int left,int top)
        {
            Screen.width = w;
            Screen.height = h;
            Screen.safeArea = new Rect(left,0,w-left,h-top);
            float scale = Math.Min((w-left)/604f,(h-top)/348f);
            void Check()
            {
                var controls = GUI.Buttons;
                foreach (Rect r in GUI.Labels.Values.Concat(controls))
                {
                    Assert.GreaterOrEqual(r.x,0);
                    Assert.GreaterOrEqual(r.y,0);
                    Assert.LessOrEqual((r.x+r.width)*scale,w-left+.01);
                    Assert.LessOrEqual(r.yMax*scale,h-top+.01);
                }
                for (int i=0;i<controls.Count;i++)
                {
                    var a = controls[i];
                    Assert.GreaterOrEqual(Math.Min(a.width,a.height)*scale,48);
                    foreach (var b in controls.Skip(i+1))
                        Assert.IsTrue(a.x+a.width<=b.x || b.x+b.width<=a.x || a.yMax<=b.y || b.yMax<=a.y);
                }
            }
            FirstVisit();
            Check();
            foreach (var action in new[] { "I’m 18 or older","Save guest","Allow camera","Continue",
                "Space is clear","Enter arena","Guns","Nova","Back","Settings","High contrast · Off","Help & privacy",
                "AR & data","Back","Safety & setup","Shared marker","Back","Back",
                "Reset data","Cancel","Back","Back","Progress","Daily missions","Back","Milestones","Back","Equipment",
                "Shop","Back","Back","Back","Play Together","Create room","Team Reactor",
                "Name · Orbit","Limit · 4","Back","Join room","Paste invite","Back","Back","Back","Play Solo",
                "Guided defense","Gear · Tide","Back","I’m 18+ and ready" })
            {
                if (action == "Paste invite")
                    GUIUtility.systemCopyBuffer = "PulseArena-TLS 192.168.1.27 001234 0123456789abcdef0123456789abcdef";
                Tap(action);
                if (action == "Paste invite")
                {
                    GUIUtility.systemCopyBuffer = "";
                    Expect("Check the host key");
                }
                Check();
            }
            Place();
            Check();
        }
    }
}
