using System;
using UnityEngine;

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        enum MenuPanel { None, Modes, Options, Lan }
        MenuPanel panel;
        SoloMode mode;
        DefenseRound defense;
        DefenseSound sound;
        int volume;
        bool haptics, tutorial, holding;
        bool Defending => mode != SoloMode.TargetLab;
        string ModeTitle => mode == SoloMode.Guardian ? "Core Guardian" : "Drone Defense";

        void PlayCue(Cue cue) => sound.Play(cue,volume,haptics && !StillEffects);

        void StopLink()
        {
            if (holding && defense?.Linking == true) gunView.Reload(Now,1);
            holding = false;
            defense?.Release();
        }

        // A tap can land just after the last rendered lock. Allow only a small
        // edge tolerance on that same live revision for a centre-trigger shot.
        int paintedContact = -1;
        long paintedRevision = -1;
        double paintedAt, coreUntil;
        int ContactAt(Vector2 pixels, bool trigger = false)
        {
            if (!InGameViewport(pixels)) return -1;
            Ray ray = room.Camera.ScreenPointToRay(pixels);
            int closest = -1;
            double best = double.PositiveInfinity;
            int edge = -1;
            bool core = false;
            for (int i=0; i<3; i++)
            {
                var c = defense.At(i);
                if (!c.Alive) continue;
                Vector3 point = art.EnemyCenter(i);
                double radius = c.HitRadius(defense.Lens);
                bool Inside(double r) => LabRound.Intersects(Point(ray.origin),Point(ray.direction),Point(point),r);
                if (!Inside(radius))
                {
                    if (trigger && paintedContact == i && paintedRevision == defense.Revision &&
                        Now >= paintedAt && Now-paintedAt <= .10 && Inside(radius+.01)) edge = i;
                    continue;
                }
                // A nearby rim must not steal a shot through another drone's body.
                bool body = Inside(c.Radius);
                double distance = (point-ray.origin).sqrMagnitude;
                if ((body && !core) || (body == core && distance < best))
                { closest = i; best = distance; core = body; }
            }
            return closest >= 0 ? closest : edge;
        }

        void Note(string text)
        {
            feedback = text;
            feedbackUntil = Now + .65;
        }

        bool AdvanceDefense()
        {
            if (screen != ScreenState.Active || !CheckTracking()) return false;
            int strikes = defense.Strikes;
            bool warning = Warning;
            defense.Tick(Now);
            if (defense.Phase == LabPhase.Paused)
            {
                Interrupt("gap", "Frame tracking was interrupted.");
                return false;
            }
            if (defense.Phase == LabPhase.Finished)
            {
                EndDefense();
                return false;
            }
            if (defense.Strikes != strikes)
            {
                coreUntil = Now + .65;
                PlayCue(defense.LastDamage == 0 ? Cue.Guard : Cue.Damage);
            }
            else if (!warning && Warning) PlayCue(Cue.Alarm);
            return true;
        }

        bool Warning => !defense.Between && !defense.Guided && !defense.Exposed && defense.HazardMs <= 1500;

        void EndDefense()
        {
            screen = ScreenState.Results;
            PowerDown();
            SaveResult();
            PlayCue(defense.Result == Outcome.Cleared ? Cue.Clear : Cue.Damage);
        }

        void UpdateDefense()
        {
            if (!AdvanceDefense()) return;
            art.PresentDefense(room.Anchor,defense,StillEffects);
            presentedId = defense.Revision;
            locked = ContactAt(room.Camera.pixelRect.center) >= 0;
            if (holding)
            {
                if (!Input.GetMouseButton(0) || defense.Between || defense.Energy < defense.Cost)
                    StopLink();
                else if (defense.CanFire) Shoot(room.Camera.pixelRect.center,true);
            }
        }

        void Shoot(Vector2 pixels, bool sustain)
        {
            if (!InGameViewport(pixels) || !AdvanceDefense() || presentedId != defense.Revision) return;
            int target = ContactAt(pixels,sustain && !holding);
            Shot outcome = defense.Fire(target,presentedId);
            if (outcome == Shot.Rejected) return;
            presentedId = -1;
            FireVisual(defense.Tool,DefenseRound.Interval(defense.Tool)/1000.0);
            holding = sustain && defense.Linking;
            if (!holding) { defense.Release(); if (defense.Tool==Emitter.Echo) gunView.Reload(Now,1); }
            if (outcome == Shot.Miss) Note("Miss");
            else if (outcome == Shot.Shield)
                Note(defense.Boss ? "Shielded · Wait for OPEN" : $"Shielded · Use {defense.At(target).Required}");
            else
            {
                PlayCue(Cue.Hit);
                var hit = defense.At(target);
                string result = outcome == Shot.Cleared ? "Cleared" : hit.Alive ? $"{hit.Health}/{hit.MaxHealth} HP" : "KO";
                Note($"−{defense.ShotDamage} HP total · {result}");
            }
            if (defense.Phase == LabPhase.Finished) EndDefense();
        }

        void SelectPanel(float x, float y)
        {
            Text(new Rect(x+26,y+10,230,48), panel == MenuPanel.Modes ? "Play" : "Effects and controls",
                25,Color.white,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+415,y+10,115,48),"Back"))
            {
                if (panel == MenuPanel.Modes && modesFromHome) ReturnToHome();
                else panel = MenuPanel.None;
                return;
            }
            if (panel == MenuPanel.Modes)
            {
                if (Button(new Rect(x+224,y+10,180,48),"LAN rooms",true)) { lanFromHome = false; EnterLan(); return; }
                if (Button(new Rect(x+26,y+70,504,49),"Target Lab",mode == SoloMode.TargetLab))
                    Choose(SoloMode.TargetLab,false);
                if (Button(new Rect(x+26,y+129,504,49),"Drone Defense",mode == SoloMode.DroneDefense && !tutorial))
                    Choose(SoloMode.DroneDefense,false);
                if (Button(new Rect(x+26,y+188,504,49),"Core Guardian",mode == SoloMode.Guardian))
                    Choose(SoloMode.Guardian,false);
                if (Button(new Rect(x+26,y+247,504,49),"Guided defense",tutorial))
                    Choose(SoloMode.DroneDefense,true);
                return;
            }
            Accessibility(x+26,y+70);
            if (Button(new Rect(x+26,y+128,245,48), volume == 0 ? "Sound · Off" : $"Sound · {volume}/3"))
            {
                volume = (volume+1)%4;
                WriteSettings();
                if (volume == 0) sound?.Stop();
            }
            if (Button(new Rect(x+285,y+128,245,48),StillEffects ? "Haptics · Muted" :
                haptics ? "Haptics · On" : "Haptics · Off",false,!StillEffects))
            {
                haptics = !haptics;
                WriteSettings();
            }
            Text(new Rect(x+26,y+183,504,120),
                "Prism fires once. Arc chains. Hold Echo. Halo hits the group. Nova deals 3 damage.\nGuard blocks strikes. Bloom repairs and charges. Ripple slows attacks. Lens widens aim.",
                16,Soft,false,TextAnchor.MiddleLeft);
        }

        void Choose(SoloMode selection, bool guided)
        {
            mode = selection;
            tutorial = guided;
            repeatLast = false;
            defenseLatest = null;
            if (Defending)
            {
                try { defenseLatest = DefenseStore.Latest(); }
                catch (Exception ex) when (StorageError(ex)) { defenseLatest = null; }
            }
            panel = MenuPanel.None;
        }

        void DefenseMenu(float x, float y)
        {
            bool result = screen == ScreenState.Results;
            bool paused = screen == ScreenState.Paused;
            string title = paused ? "Round paused" : result ?
                defense.Result == Outcome.Cleared ? "Core secured" :
                defense.Result == Outcome.Timeout ? "Time expired" : "Reactor depleted" : ModeTitle;
            string heading = "PULSE ARENA   /   SOLO";
            if (!paused && !result && defenseLatest != null) title += $"   ·   Last {defenseLatest.Score:N0} pts";
            if (paused || result)
                Text(new Rect(x+26,y+16,245,24),heading,14,Mint,true,TextAnchor.MiddleLeft);
            Text(new Rect(x+26,y+58,504,32),title,25,Color.white,true,TextAnchor.MiddleLeft);
            string detail = paused ? $"{message} Check your space before placing again.\n{StageText}     {defense.SecondsLeft}s left     Core {defense.Reactor}%" :
                result ? $"{ModeTitle}    /    {defense.Score:N0} points\n{StageText}    /    {defense.Hits} of {defense.Attempts} hits    /    {defense.Blocks} blocked\n" +
                    (saveFailed ? "Unsaved. Leaving discards this result." :
                    $"Saved   /   {defense.Receipt.Xp} XP   /   {defense.Receipt.Credits} local credits") :
                "Stay in one spot in a clear, private space. Scan a table with the camera. " +
                (tutorial ? "Tag three drones, then try Phase Guard. Skip the guide at any time." :
                mode == SoloMode.Guardian ? "Survive three phases. Block incoming strikes and hit the open core." :
                "Defend the reactor for five waves. Tap drones or aim and fire. Tap Gun to switch.");
            if (room.IsTooHot && !result) detail = "Let your phone cool before playing.";
            Text(new Rect(x+26,y+90,504,96),detail,17,Soft,false,TextAnchor.MiddleLeft);
            if (!result) Accessibility(x+26,y+192);
            else if (saveFailed)
            {
                if (Button(new Rect(x+26,y+192,245,48),"Retry save")) SaveResult();
            }
            else if (Button(new Rect(x+26,y+192,245,48),"Repeat formation",false,!room.IsTooHot))
            {
                BeginScan(defense.Seed);
                return;
            }
            if (Button(new Rect(x+26,y+250,324,50),paused ? "Clear to recalibrate" :
                result ? "Play again" : "I’m 18+ and ready",true,!room.IsTooHot && !room.IsUnsupported && !(result && saveFailed)))
                BeginScan();
            if (Button(new Rect(x+362,y+250,168,50),paused ? "End round" : result ? "Home" : "Modes list"))
            {
                if (result) { ReturnToHome(); return; }
                Leave();
                if (!paused && !result) panel = MenuPanel.Modes;
            }
        }

        string StageText => defense.Boss ? $"Phase {defense.Stage}/3" : $"Wave {defense.Stage}/5";
        static string AbilityName(Support value) => value switch
        {
            Support.PhaseGuard => "Phase Guard",
            Support.TimeRipple => "Time Ripple",
            Support.SignalLens => "Signal Lens",
            _ => "Energy Bloom"
        };

        string Objective(int aim)
        {
            if (defense.Guided)
                return defense.NeedsAbility ? "Tap Phase Guard to shield the reactor" :
                    $"Tap a glowing drone     {defense.Kills}/3";
            if (defense.Between) return "Sector clear   /   Next formation incoming";
            // The same threshold drives the alarm and a persistent text cue.
            string strike = Warning ? "Incoming" : "Strike in";
            if (defense.Boss)
            {
                var boss = defense.At(0);
                string window = defense.Exposed ? $"OPEN · Fire for {defense.RecoveryMs/1000f:0.0}s" :
                    $"Block {defense.StrikesLeft} · {strike} {defense.HazardMs/1000f:0.0}s";
                return $"Guardian {boss.Health}/{boss.MaxHealth}    /    {window}";
            }
            string symbol = "";
            for (int i=0; i<3; i++)
            {
                var c = defense.At(i);
                if (c.Alive && c.Kind == Drone.Sentinel)
                {
                    symbol = c.Required == Emitter.Prism ? "I · Prism" : "II · Arc";
                    if (aim == i) break;
                }
            }
            string cue = symbol.Length == 0 ? "Clear drones" : "Sentinel " + symbol;
            return $"{cue}   /   {strike} {defense.HazardMs/1000f:0.0}s";
        }

        string VirtualContactHint(int index)
        {
            if (index < 0) return "Aim or tap a virtual drone";
            var contact = defense.At(index);
            if (defense.Boss && !defense.Exposed) return "Guardian · Shielded";
            if (contact.Kind == Drone.Sentinel && contact.Required != defense.Tool)
                return $"Sentinel · {contact.Required} needed";
            return $"{contact.Kind} · Locked · {contact.Health}/{contact.MaxHealth} HP";
        }

        void Chip(Rect bounds, string label, Color color)
        {
            Fill(bounds,Panel);
            Text(bounds,label,16,color,true);
        }

        void DefenseHud()
        {
            if (Button(new Rect(width-114,10,102,48),"Pause"))
            {
                Interrupt("manual","Round paused.");
                return;
            }
            float col = (width-150)/4;
            string coreLabel = $"Core {defense.Reactor}%";
            if (Now < coreUntil) coreLabel += defense.LastDamage == 0 ? "\nBlocked" : $"\n-{defense.LastDamage} core";
            Chip(new Rect(12,10,col,48),coreLabel,defense.Reactor <= 30 ? Gold : Mint);
            Chip(new Rect(18+col,10,col,48),$"Energy {defense.Energy}",Color.white);
            Chip(new Rect(24+2*col,10,col,48),$"{StageText}\n{defense.SecondsLeft}s",Color.white);
            Chip(new Rect(30+3*col,10,col,48),$"{defense.Score:N0} pts",Color.white);
            // Repaint can occur after camera/anchor state changes and before
            // Update runs. Name only the currently presented virtual contact.
            bool tracking = room.IsTracking && room.Anchor;
            bool current = tracking && presentedId == defense.Revision;
            int contact = current ? ContactAt(room.Camera.pixelRect.center) : -1;
            if (Event.current.type == EventType.Repaint)
            {
                paintedContact = contact;
                paintedRevision = presentedId;
                paintedAt = Now;
            }
            float bannerWidth = defense.Guided ? width-128 : width-24;
            Chip(new Rect(12,64,bannerWidth,48),Objective(contact),Warning || defense.Guided ? Gold : Mint);
            if (defense.Guided && Button(new Rect(width-110,64,98,48),"Skip"))
            {
                if (AdvanceDefense()) defense.Skip();
                return;
            }

            FirstPerson(defense.Tool);
            bool vulnerable = contact >= 0 && !defense.Protected(defense.At(contact));
            DrawReticle(vulnerable);
            if (contact >= 0 && (feedback == "Miss" || (vulnerable &&
                feedback != null && feedback.StartsWith("Shielded",StringComparison.Ordinal)))) feedbackUntil = 0;
            bool showingFeedback = Now < feedbackUntil;
            string status = !tracking ? "Tracking lost · pausing" : showingFeedback ? feedback :
                !current ? "Updating virtual arena…" : VirtualContactHint(contact);
            if (defense.EffectMs > 0)
                status += $"   /   {AbilityName(defense.ActiveEffect)} {defense.EffectMs/1000f:0.0}s";
            else if (defense.Energy < defense.Cost) status += "   /   Recharging";
            else if (defense.ReloadMs > 0 && !showingFeedback) status += $"   /   Ready in {defense.ReloadMs/1000f:0.0}s";
            var statusBounds = new Rect(width/2-188,height-116,376,34);
            DrawContactHealth(contact,statusBounds);
            Chip(statusBounds,status,Color.white);

            float section = (width-42)/4;
            float bottom = height-74;
            var swap = new Rect(12,bottom-60,96,54);
            bool quick = GunSwap(swap,defense.Tool,!defense.Guided);
            if (quick || Button(new Rect(12,bottom,section,62),$"Gun ›\n{defense.Tool}",false,!defense.Guided))
            {
                bool sameFormation = presentedId == defense.Revision;
                StopLink();
                if (quick) defense.SelectGun(Alternate(defense.Tool));
                else defense.CycleTool();
                if (sameFormation) presentedId = defense.Revision;
                return;
            }
            if (Button(new Rect(18+section,bottom,section,62),"Next ability",false,!defense.Guided))
                defense.CycleAbility();
            string skill = AbilityName(defense.Ability);
            if (defense.AbilityMs > 0) skill += $"\n{defense.AbilityMs/1000f:0.0}s";
            if (Button(new Rect(24+2*section,bottom,section,62),skill,defense.NeedsAbility,defense.CanSupport))
            {
                if (AdvanceDefense() && defense.Activate()) { PlayCue(Cue.Guard); Note("Activated"); }
                return;
            }
            var trigger = new Rect(30+3*section,bottom,section,62);
            bool ready = current && defense.CanFire;
            Fill(trigger,ready ? Mint : Tile);
            Text(trigger,defense.Tool == Emitter.Echo ? "Hold Echo" : "Fire",18,ready ? Navy : Soft,true);
            Event e = Event.current;
            if (e.type == EventType.MouseUp) StopLink();
            if (e.type != EventType.MouseDown || e.button != 0) return;
            if (trigger.Contains(e.mousePosition))
            {
                Shoot(room.Camera.pixelRect.center,true);
                e.Use();
            }
            else if (e.mousePosition.y > 112 && e.mousePosition.y < height-78 &&
                !statusBounds.Contains(e.mousePosition) && !new Rect(swap.x,swap.y-46,swap.width,swap.height+46).Contains(e.mousePosition))
            {
                var p = GUI.matrix.MultiplyPoint3x4(e.mousePosition);
                Shoot(new Vector2(p.x,Screen.height-p.y),false);
                e.Use();
            }
        }
    }
}
