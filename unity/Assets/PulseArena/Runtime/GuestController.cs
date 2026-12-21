using System;
using System.IO;
using UnityEngine;

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        // The versioned profile is authoritative after migration. PlayerPrefs is only
        // a compatibility mirror. Never let stale preferences override a damaged save.
        GuestData savedGuest;
        string guestId;
        bool recoveryBlocked, resetPending, recoveryConfirmation, settingsFailed;
        string recoveryNotice = "";
        static string Root => Application.persistentDataPath;
        static string ResetPath => Path.Combine(Root,"guest.reset.pending");

        GuestData Snapshot() => new GuestData {
            Id=guestId, Alias=alias, Onboarded=onboarded, PracticeOnly=practiceOnly,
            ReducedMotion=reducedMotion, HighContrast=highContrast, ReducedFlash=reducedFlash,
            LowEffects=lowEffects, Haptics=haptics, Volume=volume,
            Skin=equipped[0], Trail=equipped[1], Emblem=equipped[2]
        };

        GuestData ReadLegacy()
        {
            LoadCosmetics();
            guestId = PlayerPrefs.GetString("guestId");
            alias = PlayerPrefs.GetString("alias");
            onboarded = PlayerPrefs.GetInt("safety.v1",0)==1;
            practiceOnly = PlayerPrefs.GetInt("practiceOnly",0)==1;
            reducedFlash = PlayerPrefs.GetInt("reducedFlash",1)==1;
            lowEffects = PlayerPrefs.GetInt("lowEffects",0)==1;
            volume = Math.Max(0,Math.Min(3,PlayerPrefs.GetInt("cueVolume",2)));
            haptics = PlayerPrefs.GetInt("damageHaptics",0)==1;
            reducedMotion = PlayerPrefs.GetInt("reduceMotion",0)==1;
            highContrast = PlayerPrefs.GetInt("highContrast",0)==1;
            var data = Snapshot();
            if (data.Valid) return data;
            // Incomplete legacy setup must go through guest and safety confirmation again.
            guestId = null;
            alias = "Pilot";
            onboarded = practiceOnly = false;
            return null;
        }

        void ApplySettings(GuestData g)
        {
            reducedMotion = g.ReducedMotion;
            highContrast = g.HighContrast;
            reducedFlash = g.ReducedFlash;
            lowEffects = g.LowEffects;
            haptics = g.Haptics;
            volume = g.Volume;
        }

        void RestoreGuest()
        {
            recoveryBlocked = recoveryConfirmation = false;
            recoveryNotice = "";
            try
            {
                resetPending = HasPendingReset();
                if (resetPending)
                {
                    BlockGuest("A confirmed reset was interrupted. Finish erasing this guest before playing.");
                    return;
                }
                savedGuest = GuestStore.Load(Root,ReadLegacy(),out bool recovered);
                if (savedGuest == null && ResultStore.HasSoloHistory(Root))
                {
                    BlockGuest("Found local progress with no guest profile. Retry if you can recover the profile. Reset erases this progress.");
                    return;
                }
                if (savedGuest != null)
                {
                    var g = savedGuest;
                    guestId = g.Id;
                    alias = g.Alias;
                    onboarded = g.Onboarded;
                    practiceOnly = g.PracticeOnly;
                    ApplySettings(g);
                    equipped[0] = g.Skin;
                    equipped[1] = g.Trail;
                    equipped[2] = g.Emblem;
                }
                RefreshOwnership();
                LoadLatestRound();
                if (recovered)
                {
                    recoveryNotice = "Recovered a local save. Check your name, settings and equipment. Recent changes may be missing.";
                    shell = Shell.Recovery;
                }
                else shell = Shell.Launch;
            }
            catch (Exception ex) when (StorageError(ex))
            {
                BlockGuest("This save cannot be opened. Check storage or update the game, then retry. Reset only if you want to erase local progress.");
            }
        }

        void BlockGuest(string notice)
        {
            route.Clear();
            recoveryBlocked = true;
            recoveryConfirmation = false;
            recoveryNotice = notice;
            shell = Shell.Recovery;
        }

        bool PersistGuest()
        {
            if (recoveryBlocked || resetPending || string.IsNullOrEmpty(guestId)) return false;
            var g = Snapshot();
            try { GuestStore.Save(Root,g); }
            catch (Exception ex) when (StorageError(ex)) { return false; }
            savedGuest = g;
            PlayerPrefs.SetString("guestId",g.Id);
            PlayerPrefs.SetString("alias",g.Alias);
            PlayerPrefs.SetInt("safety.v1",g.Onboarded ? 1 : 0);
            PlayerPrefs.SetInt("practiceOnly",g.PracticeOnly ? 1 : 0);
            PlayerPrefs.SetInt("cueVolume",g.Volume);
            PlayerPrefs.SetInt("damageHaptics",g.Haptics ? 1 : 0);
            PlayerPrefs.SetInt("reduceMotion",g.ReducedMotion ? 1 : 0);
            PlayerPrefs.SetInt("highContrast",g.HighContrast ? 1 : 0);
            PlayerPrefs.SetInt("reducedFlash",g.ReducedFlash ? 1 : 0);
            PlayerPrefs.SetInt("lowEffects",g.LowEffects ? 1 : 0);
            for (int slot=0;slot<equipped.Length;slot++)
                PlayerPrefs.SetInt(CosmeticCatalog.Keys[slot],equipped[slot]);
            PlayerPrefs.Save();
            return true;
        }

        void WriteSettings()
        {
            settingsFailed = !PersistGuest();
            if (settingsFailed && savedGuest != null) ApplySettings(savedGuest);
        }

        bool SaveGuestDraft()
        {
            if (runActive || lan != null || !adult || !GuestData.ValidAlias(draft) ||
                !OwnsCosmetic(2,draftIcon)) return false;
            string oldAlias = alias;
            int previous = EquippedEmblem;
            guestId ??= Guid.NewGuid().ToString("N");
            alias = draft;
            equipped[2] = draftIcon;
            if (PersistGuest())
            {
                kitPreview = equipped[kitTab];
                return true;
            }
            alias = oldAlias;
            equipped[2] = previous;
            setupHint = "Could not save the guest. Check storage and retry.";
            return false;
        }

        static bool HasPendingReset()
        {
            if (string.IsNullOrWhiteSpace(Root) || !Path.IsPathRooted(Root))
                throw new InvalidDataException("Missing storage.");
            try
            {
                if ((File.GetAttributes(ResetPath) & (FileAttributes.Directory|FileAttributes.ReparsePoint)) != 0 ||
                    new FileInfo(ResetPath).Length != 0)
                    throw new InvalidDataException("Unexpected reset record.");
                return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
        }

        // A marker survives a force-close between deleting history and clearing the guest.
        // A new guest must never inherit a previous guest's partial history.
        void EraseGuest()
        {
            if (runActive || lan != null) return;
            try
            {
                GuestStore.ValidateClear(Root);
                ResultStore.ValidateClear(Root);
                GrantCache.Clear(Root,true);
                if (!HasPendingReset())
                {
                    // Creation itself records the decision. There is no payload to tear.
                    using var stream = new FileStream(ResetPath,FileMode.CreateNew,FileAccess.Write,FileShare.None);
                    stream.Flush(true);
                }
                resetPending = true;
                CloseSandbox();
                GrantCache.Clear(Root,false);
                ResultStore.ClearSoloHistory(Root);
                GuestStore.Clear(Root);
                ResetGuest();
                File.Delete(ResetPath);
                resetPending = recoveryBlocked = recoveryConfirmation = settingsFailed = false;
                savedGuest = null;
                guestId = null;
                progress = null;
                profilePage = ProfileTab.Main;
                profileNotice = recoveryNotice = setupHint = "";
            }
            catch (Exception ex) when (StorageError(ex))
            {
                BlockGuest("Reset incomplete. Check storage and retry. Some records may have been removed.");
            }
        }

        void RecoveryMenu(float x,float y)
        {
            string heading = recoveryConfirmation ? "Erase this guest?" :
                recoveryBlocked ? "Local save unavailable" : "Save recovered";
            Text(new Rect(x+26,y+20,504,48),heading,25,Mint,true);
            Text(new Rect(x+26,y+80,504,122),recoveryConfirmation ?
                "Permanently remove the guest, settings, saved rounds, rewards, gear and recovery copies? Clipboard copies remain." :
                recoveryNotice,17,Soft);
            if (recoveryConfirmation)
            {
                if (Button(new Rect(x+26,y+238,244,52),"Cancel",true)) recoveryConfirmation = false;
                if (Button(new Rect(x+286,y+238,244,52),"Erase local data")) EraseGuest();
                return;
            }
            if (!recoveryBlocked)
            {
                if (Button(new Rect(x+26,y+238,504,52),"Continue",true)) shell = Shell.Launch;
                return;
            }
            if (Button(new Rect(x+26,y+238,244,52),"Retry",true)) { RestoreGuest(); return; }
            if (Button(new Rect(x+286,y+238,244,52),"Reset data")) recoveryConfirmation = true;
        }
    }
}
