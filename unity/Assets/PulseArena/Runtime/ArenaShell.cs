using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        enum Shell { None, Launch, Welcome, Guest, Permission, Compatibility, Safety, Home,
            Progress, Equipment, Arsenal, Shop, Settings, Help, Practice, Recovery }
        Shell shell;
        readonly Stack<Shell> route = new Stack<Shell>();
        static readonly Color Edge = new Color(.46f,.54f,.63f);
        static readonly Color VioletInk = new Color(.63f,.53f,1);
        string alias, draft, setupHint = "";
        bool onboarded, adult, clearSpace, pendingPractice, practiceOnly, practicePaused, modesFromHome, lanFromHome;
        bool reducedFlash, lowEffects, waiting, permissionDenied, supported;
        bool StillEffects => reducedMotion || lowEffects;
        int draftIcon, requestId, practiceHits;
        double launchTime, setupLimit;

        void InitializeShell()
        {
            shell = Shell.Launch;
            launchTime = Now;
            RestoreGuest();
            LoadGuns();
        }

        int graphicsAttempts;
        string graphicsFailure = "Graphics unavailable.";

        static bool TryPrism(string resource, out Shader shader)
        {
            shader = Resources.Load<Shader>(resource);
            if (shader && shader.isSupported) return true;
            Debug.LogWarning($"[PulseArena] {resource} {(shader ? "unsupported" : "missing")}");
            return false;
        }

        void TryLoadArt()
        {
            if (art != null) return;
            graphicsAttempts++;
            if (TryPrism("PulsePrism", out var primary))
                art = new ArenaArt(primary);
            else if (TryPrism("PulsePrismMobile", out var mobile))
            {
                art = new ArenaArt(mobile);
                Debug.Log("[PulseArena] Using mobile prism shader.");
            }
            else
            {
                graphicsFailure = !primary && !mobile
                    ? "Graphics unavailable. Shaders missing."
                    : "Graphics unavailable. Shaders unsupported.";
                if (graphicsAttempts > 1) graphicsFailure += $" Retry {graphicsAttempts - 1} failed.";
#if !PULSE_ARENA_HOST
                Debug.LogWarning($"[PulseArena] {graphicsFailure} GPU={SystemInfo.graphicsDeviceName} API={SystemInfo.graphicsDeviceType}");
#endif
            }
        }

        void ResetGuest()
        {
            Leave();
            foreach (string key in new[] { "alias", "guestId", "safety.v1", "practiceOnly", "cueVolume",
                "damageHaptics", "reduceMotion", "highContrast", "reducedFlash", "lowEffects" })
                PlayerPrefs.DeleteKey(key);
            ResetCosmetics();
            ResetGuns();
            store = null;
            latest = defenseLatest = null;
            historyWarning = repeatLast = saveFailed = false;
            onboarded = adult = practiceOnly = permissionDenied = clearSpace = false;
            lowEffects = highContrast = haptics = reducedMotion = false;
            reducedFlash = true;
            volume = 2;
            alias = draft = "Pilot";
            requestId++;
            route.Clear();
            shell = Shell.Welcome;
        }

        void ReturnToHome()
        {
            Leave();
            route.Clear();
            modesFromHome = lanFromHome = false;
            shell = onboarded ? Shell.Home : Shell.Welcome;
        }

        void ReplayGuide()
        {
            if (!onboarded) return;
            if (art == null) { OpenShell(Shell.Practice); return; }
            if (practiceOnly) { OpenShell(Shell.Permission); return; }
            ReturnToHome();
            shell = Shell.None;
            modesFromHome = true;
            Choose(SoloMode.DroneDefense,true);
        }

        static bool IsProfilePage(Shell s) => s == Shell.Progress || s == Shell.Shop ||
            s == Shell.Settings || s == Shell.Help;

        void OpenShell(Shell next)
        {
            if (next == shell || runActive) return;
            // Shop and equipment link to each other. Revisit the existing page
            // instead of adding a cycle to the Android back stack.
            if (route.Count > 0 && route.Peek() == next) { BackShell(); return; }
            route.Push(shell);
            shell = next;
            setupHint = "";
            if (IsProfilePage(next)) InitProfileView();
            if (next == Shell.Guest)
            {
                adult = onboarded;
                draft = GuestData.ValidAlias(alias) ? alias : "Pilot";
                draftIcon = EquippedEmblem;
            }
            if (next == Shell.Permission && AndroidRoomServices.CameraAllowed) permissionDenied = false;
            if (next == Shell.Safety) clearSpace = false;
            if (next == Shell.Practice) { gunView.Reset(); pulseGun = primaryGun; practiceHits = 0; practicePaused = false; }
        }

        void BackShell()
        {
            if (shell == Shell.Shop && selectedOffer != null) { selectedOffer = null; return; }
            if (IsProfilePage(shell) && BackProfileView()) return;
            if (shell == Shell.Equipment) kitPreview = equipped[kitTab];
            requestId++;
            waiting = false;
            setupHint = "";
            if (route.Count == 0) { Application.Quit(); return; }
            shell = route.Pop();
            if (IsProfilePage(shell)) InitProfileView();
            if (shell == Shell.Compatibility) CheckDevice(false);
        }

        // Return to the existing permission page without stacking another copy.
        bool RecheckCamera()
        {
            if (AndroidRoomServices.CameraAllowed) return true;
            while (route.Count > 0 && shell != Shell.Permission) shell = route.Pop();
            requestId++;
            clearSpace = supported = waiting = false;
            permissionDenied = true;
            setupHint = "Camera permission changed. Retry, open settings or use screen practice.";
            return false;
        }

        void UpdateShell()
        {
            if (shell == Shell.Launch && Now-launchTime >= .3 && (art != null || (onboarded && practiceOnly)))
                shell = onboarded ? Shell.Home : Shell.Welcome;
            if (waiting && Now >= setupLimit)
            {
                waiting = false;
                requestId++;
                setupHint = "Setup timed out. Retry or use screen practice.";
            }
            if (Foreground && !waiting &&
                (shell == Shell.Compatibility || (shell == Shell.Safety && !pendingPractice)))
                RecheckCamera();
            RefreshMissionDay();
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (shell == Shell.Recovery && recoveryConfirmation) recoveryConfirmation = false;
                else BackShell();
            }
        }

        void AskCamera()
        {
            if (AndroidRoomServices.CameraAllowed) { CheckDevice(false); return; }
#if UNITY_ANDROID && !UNITY_EDITOR
            int id = ++requestId;
            waiting = true;
            setupLimit = Now+60;
            setupHint = "Waiting for camera permission…";
            void Answer(string _)
            {
                if (id != requestId || shell != Shell.Permission) return;
                requestId++;
                waiting = false;
                permissionDenied = !AndroidRoomServices.CameraAllowed;
                if (permissionDenied) setupHint = "Camera denied. Retry, open settings or practise without AR.";
                else CheckDevice(false);
            }
            var response = new PermissionCallbacks();
            response.PermissionDenied += Answer;
            response.PermissionGranted += Answer;
            response.PermissionRequestDismissed += Answer;
            Permission.RequestUserPermission(Permission.Camera,response);
#else
            CheckDevice(false);
#endif
        }

        void CheckDevice(bool install)
        {
            OpenShell(Shell.Compatibility);
            supported = false;
            waiting = true;
            setupLimit = Now+60;
            setupHint = install ? "Updating AR services…" : "Checking AR services…";
            StartCoroutine(Probe(++requestId,install));
        }

        IEnumerator Probe(int id,bool install)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (install) yield return ARSession.Install();
            else yield return ARSession.CheckAvailability();
            if (id!=requestId || shell!=Shell.Compatibility) yield break;
            supported = AndroidRoomServices.CameraAllowed &&
                (ARSession.state==ARSessionState.Ready || ARSession.state==ARSessionState.SessionTracking ||
                 ARSession.state==ARSessionState.SessionInitializing);
            bool warm = AndroidRoomServices.ThermalStatus(-1)>=3;
            setupHint = warm ? "Phone too warm. Let it cool, then retry." :
                supported ? "AR services ready. Table tracking is checked during placement." :
                room.NeedsInstall ? "Google Play Services for AR needs an update." :
                ARSession.state == ARSessionState.Unsupported ? "Room AR is unavailable on this phone." :
                "Camera or AR service unavailable. Check permissions and retry.";
            supported &= !warm;
#else
            setupHint = "AR requires a supported Android phone. Screen practice works here.";
            yield return null;
            if (id!=requestId) yield break;
#endif
            waiting = false;
        }

        void ToSafety(bool practice)
        {
            pendingPractice = practice;
            OpenShell(Shell.Safety);
        }

        void ConfirmSafety()
        {
            if (!Foreground || !clearSpace) return;
            if (!pendingPractice && (art == null || !RecheckCamera())) return;
            bool previousMode = practiceOnly, previousSafety = onboarded;
            practiceOnly = pendingPractice;
            onboarded = true;
            if (!PersistGuest())
            {
                practiceOnly = previousMode;
                onboarded = previousSafety;
                setupHint = "Could not save your choice. Check storage and retry.";
                return;
            }
            ReturnToHome();
            if (practiceOnly) OpenShell(Shell.Practice);
        }

        static void Rounded(Rect box,Color tint,float border=0) =>
            GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,border,12);

        // Nested diamonds, cut with the background, form the arena crest.
        void Crest(Vector2 centre,float size)
        {
            var old = GUI.matrix;
            GUIUtility.RotateAroundPivot(45,centre);
            for (int i=0;i<4;i++)
            {
                float side = size*(1-i*.23f);
                var rect = new Rect(centre.x-side/2,centre.y-side/2,side,side);
                Rounded(rect,i==0 ? VioletInk : i==1 ? Mint : i==2 ? Color.white : Gold,i==3 ? 0 : 3);
            }
            GUI.matrix = old;
        }

        void DrawShell()
        {
            float x = (width-556)/2, y = (height-316)/2;
            Fill(new Rect(-width,-height,width*3,height*3),Navy);
            Rounded(new Rect(x,y,556,316),Panel);
            Fill(new Rect(x+20,y,96,4),Mint);
            Fill(new Rect(x+120,y,24,4),VioletInk);
            if (shell == Shell.Recovery) { RecoveryMenu(x,y); return; }
            if (IsProfilePage(shell)) { ProfileMenu(x,y); return; }
            if (shell == Shell.Arsenal) { GunMenu(x,y); return; }
            if (shell == Shell.Equipment) { EquipmentMenu(x,y); return; }
            if (shell == Shell.Home) { HomePage(x,y); return; }
            if (shell == Shell.Practice) { PracticePage(x,y); return; }
            if (shell == Shell.Launch || shell == Shell.Welcome)
            {
                Crest(new Vector2(x+115,y+145),124);
                Text(new Rect(x+224,y+40,310,50),"Pulse Arena",36,Color.white,true,TextAnchor.MiddleLeft);
                Text(new Rect(x+224,y+96,310,72),art==null ? graphicsFailure :
                    shell==Shell.Launch ? "Loading your local profile…" :
                    "Your table becomes the arena. Play offline or connect on private Wi-Fi.",17,Soft,false,TextAnchor.MiddleLeft);
                if (art==null)
                {
                    if (Button(new Rect(x+224,y+179,306,52),"Screen practice",true))
                    {
                        // Practice uses IMGUI only. Never bypass the guest or safety checks.
                        if (onboarded) { ReturnToHome(); OpenShell(Shell.Practice); }
                        else OpenShell(Shell.Guest);
                        return;
                    }
                    if (Button(new Rect(x+224,y+242,147,48),"Retry"))
                    {
                        TryLoadArt();
                        if (art != null)
                        {
                            screen = ScreenState.Briefing;
                            shell = onboarded ? Shell.Home : Shell.Welcome;
                        }
                        return;
                    }
                    if (Button(new Rect(x+383,y+242,147,48),"Exit")) Application.Quit();
                }
                else if (shell == Shell.Welcome)
                {
                    if (Button(new Rect(x+224,y+179,306,52),"Play as Guest",true)) OpenShell(Shell.Guest);
                    if (Button(new Rect(x+224,y+242,306,48),"Help & privacy")) OpenShell(Shell.Help);
                }
                return;
            }

            string title = shell == Shell.Guest ? "Local profile" : shell == Shell.Permission ?
                "Camera access" : shell == Shell.Compatibility ? "Device check" : "Play safely";
            Text(new Rect(x+22,y+12,shell == Shell.Permission ? 180 : 380,48),title,shell == Shell.Permission ? 22 : 26,Color.white,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+416,y+12,120,48),"Back")) { BackShell(); return; }
            if (shell == Shell.Guest)
            {
                Text(new Rect(x+22,y+63,510,40),"Local alias · 2–16 letters or digits, spaces, hyphens or _",16,Soft);
                draft = Field(new Rect(x+22,y+107,254,50),draft,16);
                DrawEmblem(new Rect(x+290,y+107,50,50),draftIcon);
                if (Button(new Rect(x+348,y+107,188,50),"Next emblem")) draftIcon = NextOwnedEmblem(draftIcon);
                Text(new Rect(x+22,y+163,510,67),!GuestData.ValidAlias(draft) ? "Choose a valid alias." : setupHint.Length > 0 ? setupHint :
                    "For adults only. Your alias stays on this device.",16,Gold);
                if (Button(new Rect(x+22,y+241,252,54),adult ? "18+ confirmed" : "I’m 18 or older",adult))
                    adult = !adult;
                if (Button(new Rect(x+284,y+241,252,54),"Save guest",true,adult && GuestData.ValidAlias(draft)))
                {
                    if (!SaveGuestDraft()) return;
                    if (onboarded) BackShell();
                    else if (art == null) ToSafety(true);
                    else OpenShell(Shell.Permission);
                }
                return;
            }
            if (shell == Shell.Safety)
            {
                Text(new Rect(x+22,y+65,512,96),
                    setupHint.Length > 0 ? setupHint : "Stay in one spot in a clear private space. Keep people out of camera view. Tag only virtual game objects, not people. Pause if the table shifts or you feel uncomfortable.",17,Soft);
                Accessibility(x+22,y+168);
                if (Button(new Rect(x+22,y+240,252,54),clearSpace ? "Space checked" : "Space is clear",clearSpace,Foreground))
                    clearSpace = !clearSpace;
                if (Button(new Rect(x+284,y+240,252,54),"Enter arena",true,clearSpace)) ConfirmSafety();
                return;
            }
            bool permission = shell==Shell.Permission;
            if (permission && Button(new Rect(x+204,y+12,204,48),"Google Privacy Policy",false,!waiting))
            {
                OpenGooglePrivacy();
                return;
            }
            string body = permission ?
                "Google Play Services for AR (ARCore) uses the rear camera and motion to track your table. Google collects IDs, usage and diagnostics. Screen practice needs no camera." :
                $"Memory   {SystemInfo.systemMemorySize} MB   /   {(lowEffects ? "Low effects" : "Standard effects")}   /   30 FPS target";
            Text(new Rect(x+22,y+62,512,98),body,16,Soft);
            Text(new Rect(x+22,y+163,512,66),setupHint,16,Gold);
            if (permission && permissionDenied)
            {
                if (Button(new Rect(x+22,y+237,154,56),"Settings",false,!waiting)) room.OpenSettings();
            }
            bool split = permission && permissionDenied;
            var button = new Rect(x+(split ? 184 : 22),y+237,split ? 160 : 322,56);
            if (Button(button,permission ? permissionDenied ? "Retry" : "Allow camera" :
                supported ? "Continue" : room.NeedsInstall ? "Update AR" : "Retry",true,!waiting))
            {
                if (permission) AskCamera();
                else if (supported) { if (RecheckCamera()) ToSafety(false); }
                else CheckDevice(room.NeedsInstall);
                return;
            }
            if (Button(new Rect(x+352,y+237,184,56),"Screen practice",false,!waiting)) ToSafety(true);
        }

        void HomePage(float x,float y)
        {
            bool practiceMode = practiceOnly || art == null;
            DrawEmblem(new Rect(x+20,y+14,48,48),EquippedEmblem);
            RefreshAds();
            bool adBreak = ads?.CanShow(AdKind.Interstitial) == true;
            Text(new Rect(x+80,y+12,adBreak ? 150 : 290,48),alias,22,Color.white,true,TextAnchor.MiddleLeft);
            if (adBreak && Button(new Rect(x+232,y+12,140,48),"Optional ad"))
            {
                ads.TryShow(AdKind.Interstitial);
                return;
            }
            if (Button(new Rect(x+381,y+6,153,48),"Edit profile")) { OpenShell(Shell.Guest); return; }
            if (Button(new Rect(x+381,y+56,153,48),"Guns",true))
            {
                previewGun = primaryGun;
                rangeHp = 10;
                rangeReady = muzzleUntil = 0;
                gunView.Reset();
                OpenShell(Shell.Arsenal);
                return;
            }
            Text(new Rect(x+20,y+63,362,40),art == null ? graphicsFailure : practiceMode ? "Offline guest   /   Camera-free practice" :
                "Offline solo   /   LAN on local Wi-Fi",16,Mint);
            if (Button(new Rect(x+20,y+107,254,62),practiceMode ? "Screen practice" : "Play Solo",true))
            {
                if (practiceMode) OpenShell(Shell.Practice);
                else { shell = Shell.None; panel = MenuPanel.Modes; modesFromHome = true; }
                return;
            }
            if (Button(new Rect(x+282,y+107,252,62),art == null ? "Retry graphics" : practiceMode ? "Set up AR" : "Play Together"))
            {
                if (art == null)
                {
                    TryLoadArt();
                    if (art != null) screen = ScreenState.Briefing;
                }
                else if (practiceMode) OpenShell(Shell.Permission);
                else { shell = Shell.None; lanFromHome = true; EnterLan(); }
                return;
            }
            if (Button(new Rect(x+20,y+179,166,52),"Progress")) OpenShell(Shell.Progress);
            if (Button(new Rect(x+194,y+179,166,52),"Equipment")) OpenShell(Shell.Equipment);
            if (Button(new Rect(x+368,y+179,166,52),"Shop")) OpenShell(Shell.Shop);
            if (Button(new Rect(x+20,y+241,166,52),"Settings")) OpenShell(Shell.Settings);
            if (Button(new Rect(x+194,y+241,166,52),"Help & privacy")) OpenShell(Shell.Help);
            if (Button(new Rect(x+368,y+241,166,52),practiceMode ? "Exit" : "Screen practice"))
            {
                if (practiceMode) Application.Quit();
                else OpenShell(Shell.Practice);
            }
        }

        void PracticePage(float x,float y)
        {
            Text(new Rect(x+20,y+12,350,50),$"Screen practice   /   {practiceHits} of 5",22,Color.white,true);
            if (Button(new Rect(x+386,y+12,150,50),"Home")) { BackShell(); return; }
            if (practiceHits==5 || practicePaused)
            {
                Text(new Rect(x+22,y+90,512,74),practicePaused ? "Practice paused" :
                    "Five targets cleared. Practice awards no credits.",19,Mint);
                if (Button(new Rect(x+110,y+188,336,60),practicePaused ? "Resume" : "Play again",true,Foreground))
                {
                    if (practiceHits == 5) practiceHits = 0;
                    practicePaused = false;
                }
                return;
            }
            var target = new Rect(x+32+(practiceHits*179)%392,y+80+(practiceHits*53)%78,96,66);
            if (Button(target,"Tag "+(practiceHits+1),true,Foreground))
            {
                FireVisual(pulseGun);
                practiceHits++;
            }
            gunView.Draw(new Rect(x+20,y+238,106,60),pulseGun,Now,false,StillEffects,reducedFlash);
            if (Button(new Rect(x+130,y+243,130,50),"Swap · "+Alternate(pulseGun),false,Foreground))
                pulseGun = Alternate(pulseGun);
            Text(new Rect(x+263,y+243,119,50),"No camera\nNo rewards",15,Soft);
            if (Button(new Rect(x+386,y+243,150,50),"Pause")) practicePaused = true;
        }
    }
}
