using System;
using UnityEngine;

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        enum ProfileTab { Main, Goals, Support, Erase }
        ProfileTab profilePage;
        ResultStore.Progress progress;
        string profileNotice;

        void InitProfileView()
        {
            profilePage = ProfileTab.Main;
            profileNotice = "";
            progress = null;
            if (shell != Shell.Progress) return;
            try { progress = ResultStore.Summarize(Application.persistentDataPath); }
            catch (Exception ex) when (StorageError(ex))
            { profileNotice = "Could not read saved results. Check local storage and retry."; }
        }

        bool BackProfileView()
        {
            if (profilePage == ProfileTab.Main || (shell != Shell.Help && shell != Shell.Progress)) return false;
            profilePage = ProfileTab.Main;
            profileNotice = "";
            return true;
        }

        void ProfileMenu(float x,float y)
        {
            string heading = shell == Shell.Progress ? "Local progress" :
                shell == Shell.Shop ? "Shop" : shell == Shell.Settings ? "Settings" : "Help & privacy";
            if (profilePage == ProfileTab.Erase) heading = "Reset this guest?";
            if (profilePage == ProfileTab.Support) heading = "Play safely";
            if (profilePage == ProfileTab.Goals) heading = "Solo milestones";
            x += 26;
            Text(new Rect(x,y+8,364,48),heading,24,Mint,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+388,y+8,116,48),"Back")) { BackShell(); return; }
            if (shell == Shell.Help) { PrivacyMenu(x,y); return; }
            if (!onboarded) return;
            switch (shell)
            {
                case Shell.Progress: ShowProgress(x,y); break;
                case Shell.Settings: ProfileSettings(x,y); break;
                case Shell.Shop:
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
            if (profilePage == ProfileTab.Goals)
            {
                string State(long value,int target) => value >= target ? "Earned" : $"{value} / {target}";
                Chip(new Rect(x,y+68,504,46),"Finish a Target Lab session     ·     "+State(p.Labs,1),Mint);
                Chip(new Rect(x,y+120,504,46),"Clear two defense waves     ·     "+State(p.Waves,2),Mint);
                Chip(new Rect(x,y+172,504,46),"Defeat the Guardian     ·     "+State(p.Guardians,1),Mint);
                Text(new Rect(x,y+222,504,70),"Lifetime goals use saved solo results. XP and credits are included in each receipt.",16,Soft);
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
            if (Button(new Rect(x,y+246,244,48),"Milestones")) profilePage = ProfileTab.Goals;
            if (Button(new Rect(x+260,y+246,244,48),"Equipment",true)) OpenShell(Shell.Equipment);
        }

        void WriteSettings()
        {
            PlayerPrefs.SetInt("cueVolume",volume);
            PlayerPrefs.SetInt("damageHaptics",haptics ? 1 : 0);
            PlayerPrefs.SetInt("reduceMotion",reducedMotion ? 1 : 0);
            PlayerPrefs.SetInt("highContrast",highContrast ? 1 : 0);
            PlayerPrefs.SetInt("reducedFlash",reducedFlash ? 1 : 0);
            PlayerPrefs.SetInt("lowEffects",lowEffects ? 1 : 0);
            PlayerPrefs.Save();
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
            if (Button(new Rect(x+259,y+124,245,48),reducedMotion ? "Haptics · Muted" :
                haptics ? "Haptics · On" : "Haptics · Off",false,!reducedMotion))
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
                    $"{p.Labs} lab sessions\n{p.Waves} waves\n{p.Guardians} Guardian victories" +
                    (p.Incomplete ? "\nIncomplete records" : "");
                profileNotice = "Guest name and progress copied to the clipboard.";
            }
            catch (Exception ex) when (StorageError(ex) || ex is NotSupportedException)
            { profileNotice = "Could not copy. Check storage and clipboard access."; }
        }

        void PrivacyMenu(float x,float y)
        {
            if (profilePage == ProfileTab.Erase && onboarded)
            {
                Text(new Rect(x,y+70,504,100),
                    "Erase the local guest, saved rounds, XP, credits, gear choices and settings on this device? This cannot be undone. Copies on the clipboard will remain.",17,Soft);
                Text(new Rect(x,y+174,504,62),profileNotice,16,Gold);
                if (Button(new Rect(x,y+246,244,48),"Cancel",true)) { BackProfileView(); return; }
                if (Button(new Rect(x+260,y+246,244,48),"Erase local data"))
                {
                    try
                    {
                        ResultStore.ClearSoloHistory(Application.persistentDataPath);
                        profilePage = ProfileTab.Main;
                        ResetGuest();
                    }
                    catch (Exception ex) when (StorageError(ex))
                    { profileNotice = "Reset incomplete. Check storage and retry. Some records may have been removed."; }
                }
                return;
            }
            if (profilePage == ProfileTab.Support)
            {
                Text(new Rect(x,y+62,504,166),
                    "Use a clear private space and stay in one spot. Aim only at virtual objects. Pause if tracking slips or you feel unwell.\n\nAR needs a supported phone, current AR services, camera access and a well-lit textured table. If a marker moves, tell everyone and realign.",16,Soft,false,TextAnchor.MiddleLeft);
                if (Button(new Rect(x,y+246,504,48),"Privacy and data")) BackProfileView();
                return;
            }
            Text(new Rect(x,y+62,504,126),
                "ARCore processes camera and motion input for tracking. The game sends no images or room coordinates. Guest settings and solo results stay on this device.\n\nLAN rooms exchange game state over unencrypted local connections. Use trusted Wi-Fi.",16,Soft,false,TextAnchor.MiddleLeft);
            Text(new Rect(x,y+190,504,48),profileNotice.Length > 0 ? profileNotice :
                onboarded ? "Copy includes your guest name and solo totals." : "No account or cloud save is required.",16,Gold);
            if (Button(new Rect(x,y+246,onboarded ? 160 : 504,48),"Safety & setup"))
            { profilePage = ProfileTab.Support; return; }
            if (!onboarded) return;
            if (Button(new Rect(x+172,y+246,160,48),"Copy summary")) CopyProgress();
            if (Button(new Rect(x+344,y+246,160,48),"Reset data"))
            { profileNotice = ""; profilePage = ProfileTab.Erase; }
        }
    }
}
