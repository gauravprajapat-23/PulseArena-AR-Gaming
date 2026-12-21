using System;
using UnityEngine;

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        enum ProfileTab { Main, Goals, Daily, Support, Marker, Data, Erase }
        ProfileTab profilePage;
        ResultStore.Progress progress;
        string profileNotice;
        DateTime progressDate;

        void InitProfileView()
        {
            profilePage = ProfileTab.Main;
            profileNotice = "";
            progress = null;
            if (shell == Shell.Shop && CommerceSafe && shop != null && !shop.Busy) shop.Connect();
            if (shell != Shell.Progress) return;
            progressDate = DateTime.Today;
            try { progress = ResultStore.Summarize(Root,progressDate); }
            catch (Exception ex) when (StorageError(ex))
            { profileNotice = "Could not read saved results. Check local storage and retry."; }
        }

        bool BackProfileView()
        {
            if (profilePage == ProfileTab.Main || (shell != Shell.Help && shell != Shell.Progress)) return false;
            profilePage = profilePage == ProfileTab.Marker ? ProfileTab.Support : ProfileTab.Main;
            profileNotice = "";
            return true;
        }

        void ProfileMenu(float x,float y)
        {
            string heading = shell == Shell.Progress ? "Local progress" :
                shell == Shell.Shop ? "Shop" : shell == Shell.Settings ? "Settings" : "Help & privacy";
            if (profilePage == ProfileTab.Erase) heading = "Reset this guest?";
            if (profilePage == ProfileTab.Support) heading = "Play safely";
            if (profilePage == ProfileTab.Marker) heading = "Shared marker";
            if (profilePage == ProfileTab.Data) heading = "AR & data";
            if (profilePage == ProfileTab.Goals) heading = "Solo milestones";
            if (profilePage == ProfileTab.Daily) heading = "Daily missions";
            x += 26;
            bool showData = shell == Shell.Help && profilePage == ProfileTab.Main;
            Text(new Rect(x,y+8,showData ? 210 : 364,48),heading,24,Mint,true,TextAnchor.MiddleLeft);
            if (showData && Button(new Rect(x+216,y+8,160,48),"AR & data"))
            {
                profilePage = ProfileTab.Data;
                return;
            }
            if (Button(new Rect(x+388,y+8,116,48),"Back")) { BackShell(); return; }
            if (shell == Shell.Help) { PrivacyMenu(x,y); return; }
            if (!onboarded) return;
            switch (shell)
            {
                case Shell.Progress: ShowProgress(x,y); break;
                case Shell.Settings: ProfileSettings(x,y); break;
                case Shell.Shop:
                    if (shop != null) { DrawTestShop(x,y); break; }
                    DrawEmblem(new Rect(x+222,y+62,60,60),0);
                    Text(new Rect(x,y+122,504,46),"Purchases unavailable",22,Gold,true);
                    Text(new Rect(x,y+168,504,66),
                        "This version has no paid items or purchases to restore. Your starter gear works offline.",16,Soft);
                    if (Button(new Rect(x,y+244,504,50),"Browse equipment",true))
                        OpenShell(Shell.Equipment);
                    break;
            }
        }

        void ShowProgress(float x,float y)
        {
            var p = progress;
            if (p == null)
            {
                Text(new Rect(x,y+84,504,124),profileNotice,17,Gold);
                if (Button(new Rect(x,y+246,504,48),"Retry",true)) InitProfileView();
                return;
            }
            if (profilePage == ProfileTab.Goals || profilePage == ProfileTab.Daily)
            {
                ShowMissions(x,y,profilePage == ProfileTab.Daily);
                return;
            }
            Text(new Rect(x,y+62,180,48),$"Level {p.Level}",26,Color.white,true,TextAnchor.MiddleLeft);
            Text(new Rect(x+180,y+62,324,48),p.Level == 20 ? "Level cap reached" :
                $"{p.LevelXp} / {p.Goal} XP toward level {p.Level+1}",16,Soft);
            Fill(new Rect(x,y+114,504,8),Tile);
            Fill(new Rect(x,y+114,p.Level == 20 ? 504 : 504f*p.LevelXp/p.Goal,8),Mint);
            Chip(new Rect(x,y+132,244,48),$"{p.Xp:N0} XP",Mint);
            Chip(new Rect(x+260,y+132,244,48),$"{p.Credits:N0} credits",Gold);
            string note = p.Incomplete ? "Some records were skipped. Totals may be incomplete." :
                p.Matches == 0 ? "Finish a solo round to earn your first XP." :
                $"{p.Matches:N0} solo rounds   ·   {p.Hits:N0} hits from {p.Attempts:N0} shots";
            Text(new Rect(x,y+184,504,54),note,16,p.Incomplete ? Gold : Soft);
            if (Button(new Rect(x,y+246,160,48),"Daily missions",true)) profilePage = ProfileTab.Daily;
            if (Button(new Rect(x+172,y+246,160,48),"Milestones")) profilePage = ProfileTab.Goals;
            if (Button(new Rect(x+344,y+246,160,48),"Equipment")) OpenShell(Shell.Equipment);
        }

        void RefreshMissionDay()
        {
            if (shell != Shell.Progress || progress == null || DateTime.Today == progressDate) return;
            var tab = profilePage;
            InitProfileView();
            if (progress != null) profilePage = tab;
        }

        void ShowMissions(float x,float y,bool daily)
        {
            var p = progress;
            int row = 0;
            foreach (var m in p.Missions)
            {
                if (daily != m.Daily) continue;
                float top = y+64+row++*58;
                bool met = m.Value >= m.Target;
                string status = met ? "Earned" : $"{m.Value}/{m.Target}";
                Text(new Rect(x,top,318,50),m.Title+"  ·  "+status,16,met ? Mint : Soft,true,TextAnchor.MiddleLeft);
                bool enabled = met && !m.Claimed && !p.Incomplete && !(daily && p.ClockRollback);
                string action = m.Claimed ? $"Claimed +{m.Reward}" : met ? $"Claim +{m.Reward}" : $"+{m.Reward} credits";
                if (Button(new Rect(x+324,top,180,50),action,enabled,enabled))
                {
                    ClaimMission(m);
                    return;
                }
            }
            if (daily)
                Text(new Rect(x,y+180,504,44),$"Local date   {p.Day}    ·    Resets at midnight",16,Soft);
            string note = p.Incomplete ? "Missing or damaged records. Claims paused." :
                daily && p.ClockRollback ? "Check your device date. Daily claims paused." :
                profileNotice.Length > 0 ? profileNotice :
                $"{p.Credits:N0} local credits  ·  {p.BonusCredits:N0} from bonuses";
            Text(new Rect(x,y+238,504,58),note,16,Gold);
        }

        void ClaimMission(ResultStore.Mission mission)
        {
            if (runActive || lan != null || !onboarded || shell != Shell.Progress || recoveryBlocked) return;
            try
            {
                bool granted = ResultStore.Claim(Root,mission.Id,progress.Day);
                var tab = profilePage;
                InitProfileView();
                if (progress == null) return;
                profilePage = tab;
                profileNotice = granted ? $"+{mission.Reward} credits saved  ·  {progress.Credits:N0} local credits" :
                    "Progress refreshed. Check your current rewards.";
            }
            catch (Exception ex) when (StorageError(ex))
            { profileNotice = "Could not confirm reward. Retry to check your balance."; }
        }

        void ProfileSettings(float x,float y)
        {
            Accessibility(x,y+66);
            if (Button(new Rect(x,y+124,245,48),volume == 0 ? "Sound · Off" : $"Sound · {volume}/3"))
            {
                volume = (volume+1)%4;
                if (volume == 0) sound?.Stop();
                WriteSettings();
            }
            if (Button(new Rect(x+259,y+124,245,48),StillEffects ? "Haptics · Muted" :
                haptics ? "Haptics · On" : "Haptics · Off",false,!StillEffects))
            { haptics = !haptics; WriteSettings(); }
            if (Button(new Rect(x,y+182,245,48),lowEffects ? "Graphics · Low" : "Graphics · Standard"))
            { lowEffects = !lowEffects; WriteSettings(); }
            if (Button(new Rect(x+259,y+182,245,48),reducedFlash ? "Low flash · On" : "Low flash · Off"))
            { reducedFlash = !reducedFlash; WriteSettings(); }
            if (Button(new Rect(x,y+246,160,48),"Defaults"))
            {
                volume = 2;
                lowEffects = reducedMotion = haptics = highContrast = false;
                reducedFlash = true;
                WriteSettings();
            }
            if (Button(new Rect(x+172,y+246,160,48),"Replay guide")) { ReplayGuide(); return; }
            if (Button(new Rect(x+344,y+246,160,48),"Help & privacy")) OpenShell(Shell.Help);
        }

        void CopyProgress()
        {
            try
            {
                var p = ResultStore.Summarize(Application.persistentDataPath);
                GUIUtility.systemCopyBuffer = $"Pulse Arena AR · {alias}\nLevel {p.Level}\n{p.Xp} XP\n{p.Credits} credits\n" +
                    $"{p.Matches} solo rounds\n{p.Hits} hits from {p.Attempts} attempts\n" +
                    $"{p.BonusCredits} bonus credits included\n{EquipmentSummary}\n" +
                    $"{p.Labs} lab sessions\n{p.Waves} waves\n{p.Guardians} Guardian victories" +
                    (p.Incomplete ? "\nIncomplete records" : "");
                profileNotice = "Guest name and progress copied to the clipboard.";
            }
            catch (Exception ex) when (StorageError(ex))
            { profileNotice = "Could not copy. Check storage and clipboard access."; }
        }

        // Only open fixed provider destinations on an explicit user tap, outside play.
        static void OpenGooglePrivacy() => Application.OpenURL("https://policies.google.com/privacy");

        void PrivacyMenu(float x,float y)
        {
            if (profilePage == ProfileTab.Data)
            {
                Text(new Rect(x,y+60,504,176),
                    "Google provides Google Play Services for AR (ARCore). It processes camera and motion data for tracking. Google collects a Google account ID when signed in or a device ID otherwise, plus AR usage and performance diagnostics for analytics.\n\nReset clears local game data only. Google manages its own data under the Google Privacy Policy.",16,Soft,false,TextAnchor.MiddleLeft);
                if (Button(new Rect(x,y+246,244,48),"Google Privacy Policy")) OpenGooglePrivacy();
                if (Button(new Rect(x+256,y+246,248,48),"ARCore on Google Play"))
                    Application.OpenURL("https://play.google.com/store/apps/details?id=com.google.ar.core");
                return;
            }
            if (profilePage == ProfileTab.Marker)
            {
                Text(new Rect(x,y+60,504,176),
                    "On A4 paper, draw a dot labelled O near the bottom left. Measure from its centre. Draw F exactly 120 mm above O and R exactly 120 mm to the right of O.\n\nLay the sheet flat. Keep 30 cm clear around O. Everyone uses the same sheet. Without moving it, aim at O, F, R, then O again. Realign if it shifts.",16,Soft,false,TextAnchor.MiddleLeft);
                if (Button(new Rect(x,y+246,504,48),"Safety & setup")) BackProfileView();
                return;
            }
            if (profilePage == ProfileTab.Erase && savedGuest != null)
            {
                Text(new Rect(x,y+70,504,100),
                    "Erase this guest, backup copies, rounds, XP, credits, claims, gear, saved access and settings? This cannot be undone. Clipboard copies remain.",17,Soft);
                Text(new Rect(x,y+174,504,62),profileNotice,16,Gold);
                if (Button(new Rect(x,y+246,244,48),"Cancel",true)) { BackProfileView(); return; }
                if (Button(new Rect(x+260,y+246,244,48),"Erase local data"))
                    EraseGuest();
                return;
            }
            if (profilePage == ProfileTab.Support)
            {
                Text(new Rect(x,y+62,504,166),
                    "Use a clear private space and stay in one spot. Aim only at virtual objects. Pause if tracking slips or you feel unwell.\n\nAR needs a supported phone, current AR services, camera access and a well-lit textured table. If a marker moves, tell everyone and realign.",16,Soft,false,TextAnchor.MiddleLeft);
                if (Button(new Rect(x,y+246,244,48),"Shared marker")) profilePage = ProfileTab.Marker;
                if (Button(new Rect(x+256,y+246,248,48),"Privacy and data")) BackProfileView();
                return;
            }
            Text(new Rect(x,y+62,504,126),
                "Google Play Services for AR (ARCore) tracks the table. See AR & data for Google’s privacy policy. Guest settings and solo results are saved locally.\n\nLAN peers see network addresses and game state on unencrypted connections. Use trusted Wi-Fi.",16,Soft,false,TextAnchor.MiddleLeft);
            Text(new Rect(x,y+190,504,48),profileNotice.Length > 0 ? profileNotice :
                onboarded ? "Copy includes your name, equipment and solo totals." : "No account or cloud save is required.",16,Gold);
            if (Button(new Rect(x,y+246,onboarded ? 160 : savedGuest == null ? 504 : 332,48),"Safety & setup"))
            { profilePage = ProfileTab.Support; return; }
            if (savedGuest == null) return;
            if (onboarded && Button(new Rect(x+172,y+246,160,48),"Copy summary")) CopyProgress();
            if (Button(new Rect(x+344,y+246,160,48),"Reset data"))
            { profileNotice = ""; profilePage = ProfileTab.Erase; }
        }
    }
}
