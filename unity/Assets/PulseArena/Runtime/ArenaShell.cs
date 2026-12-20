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
            Progress, Equipment, Shop, Settings, Help, Practice }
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
            LoadCosmetics();
            alias = PlayerPrefs.GetString("alias");
            onboarded = PlayerPrefs.GetInt("safety.v1",0)==1 && ValidAlias(alias) &&
                Guid.TryParseExact(PlayerPrefs.GetString("guestId"),"N",out _);
            if (!ValidAlias(alias)) alias = "Pilot";
            practiceOnly = PlayerPrefs.GetInt("practiceOnly",0)==1;
            reducedFlash = PlayerPrefs.GetInt("reducedFlash",1)==1;
            lowEffects = PlayerPrefs.GetInt("lowEffects",0)==1;
        }

        void TryLoadArt()
        {
            var shader = Resources.Load<Shader>("PulsePrism");
            if (shader && shader.isSupported && art == null) art = new ArenaArt(shader);
        }

        void ResetGuest()
        {
            Leave();
            foreach (string key in new[] { "alias", "guestId", "safety.v1", "practiceOnly", "cueVolume",
                "damageHaptics", "reduceMotion", "highContrast", "reducedFlash", "lowEffects" })
                PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            ResetCosmetics();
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
                draft = ValidAlias(alias) ? alias : "Pilot";
                draftIcon = EquippedEmblem;
            }
            if (next == Shell.Permission && AndroidRoomServices.CameraAllowed) permissionDenied = false;
            if (next == Shell.Safety) clearSpace = false;
            if (next == Shell.Practice) { practiceHits = 0; practicePaused = false; }
        }

        void BackShell()
        {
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

        static bool ValidAlias(string name)
        {
            if (name == null || name.Length < 2 || name.Length > 16 || name.Trim()!=name) return false;
            bool letter = false;
            foreach (char c in name)
            {
                if (char.IsLetterOrDigit(c)) letter = true;
                else if (c != ' ' && c != '-' && c != '_') return false;
            }
            return letter;
        }

        void UpdateShell()
        {
            if (shell == Shell.Launch && Now-launchTime >= .3 && art != null)
                shell = onboarded ? Shell.Home : Shell.Welcome;
            if (waiting && Now >= setupLimit)
            {
                waiting = false;
                requestId++;
                setupHint = "Setup timed out. Retry or use screen practice.";
            }
            if (Input.GetKeyDown(KeyCode.Escape)) BackShell();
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
            practiceOnly = pendingPractice;
            onboarded = true;
            PlayerPrefs.SetInt("safety.v1",1);
            PlayerPrefs.SetInt("practiceOnly",practiceOnly ? 1 : 0);
            PlayerPrefs.Save();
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
            if (IsProfilePage(shell)) { ProfileMenu(x,y); return; }
            if (shell == Shell.Equipment) { EquipmentMenu(x,y); return; }
            if (shell == Shell.Home) { HomePage(x,y); return; }
            if (shell == Shell.Practice) { PracticePage(x,y); return; }
            if (shell == Shell.Launch || shell == Shell.Welcome)
            {
                Crest(new Vector2(x+115,y+145),124);
                Text(new Rect(x+224,y+40,310,50),"Pulse Arena",36,Color.white,true,TextAnchor.MiddleLeft);
                Text(new Rect(x+224,y+96,310,72),art==null ? "Graphics unavailable. Check the prism shader." :
                    shell==Shell.Launch ? "Loading your local profile…" :
                    "Your table becomes the arena. Play offline or connect on private Wi-Fi.",17,Soft,false,TextAnchor.MiddleLeft);
                if (art==null)
                {
                    if (Button(new Rect(x+224,y+179,306,52),"Retry",true)) TryLoadArt();
                    if (Button(new Rect(x+224,y+242,306,48),"Exit")) Application.Quit();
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
            Text(new Rect(x+22,y+12,380,48),title,26,Color.white,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+416,y+12,120,48),"Back")) { BackShell(); return; }
            if (shell == Shell.Guest)
            {
                Text(new Rect(x+22,y+63,510,40),"Local alias · 2–16 letters or digits, spaces, hyphens or _",16,Soft);
                draft = Field(new Rect(x+22,y+107,254,50),draft,16);
                DrawEmblem(new Rect(x+290,y+107,50,50),draftIcon);
                if (Button(new Rect(x+348,y+107,188,50),"Next emblem")) draftIcon = (draftIcon+1)%6;
                Text(new Rect(x+22,y+163,510,67),!ValidAlias(draft) ? "Choose a valid alias." :
                    "For adults only. Your alias stays on this device.",16,Gold);
                if (Button(new Rect(x+22,y+241,252,54),adult ? "18+ confirmed" : "I’m 18 or older",adult))
                    adult = !adult;
                if (Button(new Rect(x+284,y+241,252,54),"Save guest",true,adult && ValidAlias(draft)))
                {
                    PlayerPrefs.SetString("alias",alias=draft);
                    if (!Guid.TryParseExact(PlayerPrefs.GetString("guestId"),"N",out _))
                        PlayerPrefs.SetString("guestId",Guid.NewGuid().ToString("N"));
                    ChooseEmblem(draftIcon);
                    PlayerPrefs.Save();
                    if (onboarded) BackShell();
                    else OpenShell(Shell.Permission);
                }
                return;
            }
            if (shell == Shell.Safety)
            {
                Text(new Rect(x+22,y+65,512,96),
                    "Stay in one spot in a clear private space. Keep people out of the camera view. Aim only at virtual objects. Pause if the table shifts or you feel uncomfortable.",17,Soft);
                Accessibility(x+22,y+168);
                if (Button(new Rect(x+22,y+240,252,54),clearSpace ? "Space checked" : "Space is clear",clearSpace))
                    clearSpace = !clearSpace;
                if (Button(new Rect(x+284,y+240,252,54),"Enter arena",true,clearSpace)) ConfirmSafety();
                return;
            }
            bool permission = shell==Shell.Permission;
            string body = permission ? "The rear camera and motion sensors track a tabletop. Camera images stay out of game messages. Screen practice needs no camera." :
                $"Memory   {SystemInfo.systemMemorySize} MB   /   {(lowEffects ? "Low effects" : "Standard effects")}   /   30 FPS target";
            Text(new Rect(x+22,y+66,512,86),body,17,Soft);
            Text(new Rect(x+22,y+153,512,66),setupHint,16,Gold);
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
                else if (supported) ToSafety(false);
                else CheckDevice(room.NeedsInstall);
                return;
            }
            if (Button(new Rect(x+352,y+237,184,56),"Screen practice",false,!waiting)) ToSafety(true);
        }

        void HomePage(float x,float y)
        {
            DrawEmblem(new Rect(x+20,y+14,48,48),EquippedEmblem);
            Text(new Rect(x+80,y+12,290,48),alias,22,Color.white,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+382,y+12,152,48),"Edit profile")) OpenShell(Shell.Guest);
            Text(new Rect(x+20,y+68,512,34),practiceOnly ? "Offline guest   /   Camera-free practice" :
                "Offline guest   /   Solo works offline   /   LAN uses local Wi-Fi",16,Mint);
            if (Button(new Rect(x+20,y+107,254,62),practiceOnly ? "Screen practice" : "Play Solo",true))
            {
                if (practiceOnly) OpenShell(Shell.Practice);
                else { shell = Shell.None; panel = MenuPanel.Modes; modesFromHome = true; }
                return;
            }
            if (Button(new Rect(x+282,y+107,252,62),practiceOnly ? "Set up AR" : "Play Together"))
            {
                if (practiceOnly) OpenShell(Shell.Permission);
                else { shell = Shell.None; lanFromHome = true; EnterLan(); }
                return;
            }
            if (Button(new Rect(x+20,y+179,166,52),"Progress")) OpenShell(Shell.Progress);
            if (Button(new Rect(x+194,y+179,166,52),"Equipment")) OpenShell(Shell.Equipment);
            if (Button(new Rect(x+368,y+179,166,52),"Shop")) OpenShell(Shell.Shop);
            if (Button(new Rect(x+20,y+241,166,52),"Settings")) OpenShell(Shell.Settings);
            if (Button(new Rect(x+194,y+241,166,52),"Help & privacy")) OpenShell(Shell.Help);
            if (Button(new Rect(x+368,y+241,166,52),practiceOnly ? "Exit" : "Screen practice"))
            {
                if (practiceOnly) Application.Quit();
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
                if (Button(new Rect(x+110,y+188,336,60),practicePaused ? "Resume" : "Play again",true))
                {
                    if (!practicePaused) practiceHits = 0;
                    practicePaused = false;
                }
                return;
            }
            var target = new Rect(x+32+(practiceHits*179)%392,y+80+(practiceHits*53)%78,96,66);
            if (Button(target,"Tag "+(practiceHits+1),true)) practiceHits++;
            Text(new Rect(x+20,y+243,346,50),"Tap each target · No camera or rewards",16,Soft);
            if (Button(new Rect(x+386,y+243,150,50),"Pause")) practicePaused = true;
        }
    }
}
