using System;
using UnityEngine;

namespace PulseArena
{
    // Direct coordinates allow a tap on the rendered gem, even on asymmetric camera frusta.
    public sealed partial class TargetLab
    {
        static readonly Color Navy = new Color(.063f,.082f,.125f,1);
        Color Panel => highContrast ? Color.black : new Color(.114f,.145f,.204f,.99f);
        static readonly Color Tile = new Color(.136f,.185f,.255f);
        static readonly Color Mint = new Color(.275f,.878f,.816f);
        Color Soft => highContrast ? Color.white : new Color(.74f,.79f,.86f);
        static readonly Color Gold = new Color(1,.722f,.369f);
        GUIStyle textStyle;
        long pressedId = -1;
        float width, height;
        Vector2 cross;

        void OnGUI()
        {
            Rect safe = Screen.safeArea;
            if (safe.width < 1 || safe.height < 1) return;
            float scale = Mathf.Min(safe.width / 604f, safe.height / 348f);
            width = safe.width / scale;
            height = safe.height / scale;
            float top = Screen.height - safe.yMax;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3(safe.x, top, 0), Quaternion.identity,
                new Vector3(scale, scale, 1));
            try
            {
                if (textStyle == null)
                    textStyle = new GUIStyle(GUI.skin.label)
                    {
                        wordWrap = true, padding = new RectOffset(), richText = false,
                        clipping = TextClipping.Clip
                    };
                if (ads?.Showing == true)
                {
                    Text(new Rect(0,0,width,height),"Waiting for test ad…",18,Mint);
                    return;
                }
                if (settingsFailed)
                {
                    float x = (width-504)/2, y = (height-176)/2;
                    Fill(new Rect(x,y,504,176),Panel);
                    Text(new Rect(x+16,y+8,472,90),"Settings could not be saved. Check device storage and try again.",17,Gold);
                    if (Button(new Rect(x+16,y+108,472,52),"Dismiss",true)) settingsFailed = false;
                    return;
                }
                if (shell != Shell.None) { DrawShell(); return; }
                if (panel == MenuPanel.Lan) { DrawLan(); return; }
                if (screen == ScreenState.Scanning || screen == ScreenState.Active)
                {
                    // An AR component can disappear after Update but before GUI input.
                    // Pause the active session before any HUD code uses the missing camera.
                    if (screen == ScreenState.Active && !room.Camera)
                    {
                        CheckTracking();
                        return;
                    }
                    var center = room.Camera ? room.Camera.pixelRect.center : new Vector2(Screen.width/2f, Screen.height/2f);
                    cross = new Vector2((center.x - safe.x) / scale, (Screen.height - center.y - top) / scale);
                    PlayHud();
                }
                else
                {
                    Fill(new Rect(-safe.x/scale, -top/scale, Screen.width/scale, Screen.height/scale), Navy);
                    Menu();
                }
            }
            finally { GUI.matrix = previous; }
        }

        static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void Text(Rect rect, string value, int size, Color color, bool bold = false,
            TextAnchor align = TextAnchor.MiddleCenter)
        {
            textStyle.fontSize = highContrast && size < 20 ? size + 1 : size;
            textStyle.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            textStyle.alignment = align;
            textStyle.normal.textColor = color;
            GUI.Label(rect, value, textStyle);
        }

        bool Button(Rect rect, string title, bool primary = false, bool available = true)
        {
            Rounded(rect,primary && available ? Mint : available ? Tile : Navy);
            if (!primary && available)
                Rounded(rect,highContrast ? Color.white : Edge,1.5f);
            Text(rect, title, 17, !available ? Soft : primary ? Navy : Color.white, true);
            bool previous = GUI.enabled;
            GUI.enabled = previous && available;
            bool clicked = GUI.Button(rect, GUIContent.none, GUIStyle.none);
            GUI.enabled = previous;
            return clicked;
        }

        void Accessibility(float x, float y)
        {
            if (Button(new Rect(x,y,245,48), reducedMotion ? "Reduced motion · On" : "Reduced motion · Off"))
            {
                reducedMotion = !reducedMotion;
                WriteSettings();
            }
            if (Button(new Rect(x+259,y,245,48), highContrast ? "High contrast · On" : "High contrast · Off"))
            {
                highContrast = !highContrast;
                WriteSettings();
            }
        }

        void Menu()
        {
            float x = (width-556)/2, y = (height-316)/2;
            Fill(new Rect(x,y,556,316), Panel);
            Fill(new Rect(x,y,556,4), Mint);
            if (panel != MenuPanel.None) { SelectPanel(x,y); return; }
            if (screen == ScreenState.Briefing && Button(new Rect(x+285,y+10,110,48),"Modes"))
            {
                modesFromHome = false;
                panel = MenuPanel.Modes;
                return;
            }
            if ((screen == ScreenState.Briefing || screen == ScreenState.Paused) &&
                Button(new Rect(x+405,y+10,125,48),"Options"))
            {
                panel = MenuPanel.Options;
                return;
            }
            if (screen == ScreenState.Briefing &&
                Button(new Rect(x+26,y+10,245,48), "Gear · "+CosmeticCatalog.Names[0][equipped[0]]))
            {
                OpenShell(Shell.Equipment);
                return;
            }
            if (Defending && screen != ScreenState.Failure) { DefenseMenu(x,y); return; }
            if (screen != ScreenState.Briefing)
                Text(new Rect(x+26,y+16,250,24), "PULSE ARENA   /   ROOM AR", 14, Mint, true, TextAnchor.MiddleLeft);
            string title, detail, action, secondary;
            bool settings = false;
            switch (screen)
            {
                case ScreenState.Briefing:
                    title = "Target Lab";
                    detail = "Stay in one spot in a clear, private space. Scan a textured table with the camera. Aim and press Pulse, or tap the prism.";
                    if (historyWarning) detail += "\nSome local results could not be read.";
                    else if (latest != null) detail = "Stay in one spot in a clear, private space. Scan a table with the camera, then tap the prism.";
                    action = "I’m 18+ and ready";
                    secondary = "Home";
                    break;
                case ScreenState.Paused:
                    title = "Round paused";
                    detail = message + " Check your space before placing again." +
                        $"\n{round.Score:N0} points    /    {Math.Ceiling(round.SecondsLeft)} s remaining";
                    action = "Clear to recalibrate";
                    secondary = "End round";
                    break;
                case ScreenState.Results:
                    title = round.Score.ToString("N0") + " points";
                    int accuracy = round.Attempts == 0 ? 0 : (int)Math.Round(100.0 * round.Hits / round.Attempts);
                    var receipt = round.Receipt;
                    detail = $"Round {trial.Number}    /    {receipt.Hits} of {receipt.Attempts} hits    /    {accuracy}% accuracy" +
                        $"\nBest streak   {receipt.BestStreak}    /    {receipt.Xp} XP    /    {receipt.Credits} local credits" +
                        (saveFailed ? "\nUnsaved. Leaving will discard this result." : "\nSaved locally. Check your space before playing again.");
                    action = "Play again";
                    secondary = "Home";
                    break;
                default:
                    title = room.IsUnsupported ? "AR unavailable" : room.NeedsSettings ? "Camera access" :
                        room.NeedsInstall ? "AR service update" : "Setup paused";
                    detail = message;
                    action = "Retry";
                    secondary = "Home";
                    settings = room.NeedsSettings;
                    break;
            }
            if (room.IsTooHot && screen != ScreenState.Results) detail = "Let your phone cool down before starting another AR session.";
            Text(new Rect(x+26,y+58,504,32), title, 26, Color.white, true, TextAnchor.MiddleLeft);
            bool offerRepeat = screen == ScreenState.Briefing && latest != null && !historyWarning && !room.IsTooHot;
            Text(new Rect(x+26,y+90,504,offerRepeat ? 48 : 96), detail, 17, Soft, false, TextAnchor.MiddleLeft);
            if (offerRepeat)
            {
                string option = repeatLast ? "Repeat course · On" : "Repeat course · Off";
                if (Button(new Rect(x+26,y+138,504,48), $"Last round   {latest.Score:N0} pts    /    {option}", repeatLast))
                    repeatLast = !repeatLast;
            }
            if (screen == ScreenState.Briefing || screen == ScreenState.Paused)
                Accessibility(x+26, y+192);
            else if (screen == ScreenState.Results)
            {
                if (saveFailed)
                {
                    if (Button(new Rect(x+26,y+192,245,48), "Retry save")) SaveResult();
                }
                else if (Button(new Rect(x+26,y+192,245,48), "Repeat same course", false, !room.IsTooHot))
                {
                    BeginScan(round.Seed);
                    return;
                }
            }
            else if (screen == ScreenState.Failure && ResumingRound &&
                     Button(new Rect(x+285,y+192,245,48), "Back to pause"))
            {
                CancelScan();
                return;
            }
            else if (screen == ScreenState.Failure && !ResumingRound && onboarded && !room.IsTooHot &&
                     Button(new Rect(x+285,y+192,245,48), "Screen practice"))
            {
                ReturnToHome();
                OpenShell(Shell.Practice);
                return;
            }
            else if (settings && Button(new Rect(x+26,y+192,245,48), "Open Android settings"))
            {
                room.OpenSettings();
                message = room.Hint;
            }

            if (Button(new Rect(x+26,y+250,324,50), action, true, !room.IsTooHot && art != null && !room.IsUnsupported && !(screen == ScreenState.Results && saveFailed)))
                BeginScan();
            if (Button(new Rect(x+362,y+250,168,50), secondary))
            {
                if (secondary == "Home") ReturnToHome();
                else Leave();
            }
        }

        void PlacementButton(Rect rect)
        {
            if (room.CanRecalibrate)
            {
                if (Button(rect,"Recalibrate",true)) room.Recalibrate();
                return;
            }
            if (Button(rect,room.IsPlacing ? "Anchoring…" : "Place",true,room.CanPlace))
                room.TryPlace();
        }

        void PlayHud()
        {
            bool live = screen == ScreenState.Active;
            if (live && Defending) { DefenseHud(); return; }
            if (live)
            {
                var energy = new Rect(14,12,152,50);
                Fill(energy, Panel);
                Text(new Rect(14,12,152,34), $"Energy  {(int)round.Energy}",16,Color.white,true);
                Fill(new Rect(26,48,128,7), Tile);
                Fill(new Rect(26,48,1.28f*(float)round.Energy,7), Mint);
                var time = new Rect(width/2-63,12,126,50);
                Fill(time,Panel);
                int secs = (int)Math.Ceiling(round.SecondsLeft);
                Text(time, $"{secs/60}:{secs%60:00}", 24, Color.white, true);
                var score = new Rect(width-232,12,106,50);
                Fill(score,Panel);
                Text(score, $"{round.Score:N0} pts",16,Color.white,true);
            }
            else
            {
                var info = new Rect(14,12,230,50);
                Fill(info,Panel);
                Text(info, "Table calibration",19,Color.white,true);
            }
            if (Button(new Rect(width-119,12,105,50), live ? "Pause" : "Cancel"))
            {
                if (live) Interrupt("manual", "Round paused.");
                else CancelScan();
                return;
            }

            bool tracking = live && room.IsTracking && room.Anchor;
            bool current = tracking && presentedId == round.TargetId;
            bool liveLock = current && AimingAtTarget(room.Camera.pixelRect.center);
            if (live) FirstPerson(pulseGun);
            DrawReticle(liveLock);
            if (!live)
            {
                var prompt = new Rect(14,height-78,width-202,64);
                Fill(prompt, Panel);
                Text(new Rect(prompt.x+10,prompt.y,prompt.width-20,prompt.height),room.Hint,16,Soft);
                PlacementButton(new Rect(width-176,height-78,162,64));
                return;
            }

            if (PulseSwap()) return;
            var streak = new Rect(14,height-76,140,62);
            Fill(streak, Panel);
            Text(new Rect(14,height-76,140,31), tracking ? "Tracking" : "Tracking lost",16,
                tracking ? Mint : Gold,true);
            Text(new Rect(14,height-48,140,30), $"Streak  {round.Streak}",16,Color.white,true);
            var label = new Rect(164,height-76,width-342,62);
            Fill(label, Panel);
            if (liveLock && feedback == "Miss") feedbackUntil = 0;
            bool givingFeedback = Now < feedbackUntil;
            string hint = !tracking ? "Tracking lost · pausing" : givingFeedback ? feedback :
                !current ? "Updating virtual arena…" : round.Energy < 10 ? "Recharging…" :
                liveLock ? "Locked · Pulse now" : "Aim or tap the prism";
            Text(label, hint, 16, liveLock ? Gold : Color.white, true);
            if (givingFeedback) ProfileRepaint();
            var pulse = new Rect(width-168,height-76,154,62);
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                pressedId = -1;
                if (pulse.Contains(e.mousePosition) && round.CanPulse)
                    BeginPulse(presentedId,liveLock);
                else if (e.mousePosition.y > 66 && e.mousePosition.y < height-82)
                {
                    // GUI coordinates start at the top. Camera coordinates start at the bottom.
                    var p = GUI.matrix.MultiplyPoint3x4(e.mousePosition);
                    Fire(new Vector2(p.x, Screen.height-p.y),presentedId);
                    e.Use();
                }
            }
            if (Button(pulse, "Pulse", true, round.CanPulse) && room.Camera)
            {
                Fire(room.Camera.pixelRect.center, pressedId, PressHit(presentedId));
                pressedId = -1;
            }
        }

        void DrawReticle(bool onTarget)
        {
            var color = onTarget ? Gold : Color.white;
            float radius = onTarget ? 13 : 18;
            if (onTarget)
            {
                // A backing keeps the lock brackets visible against a bright room.
                for (int i=-1; i<=1; i+=2)
                    for (int j=-1; j<=1; j+=2)
                    {
                        Fill(new Rect(cross.x+i*19-6, cross.y+j*22-3,12,6),Navy);
                        Fill(new Rect(cross.x+i*22-3, cross.y+j*19-6,6,12),Navy);
                    }
                for (int i=-1; i<=1; i+=2)
                    for (int j=-1; j<=1; j+=2)
                    {
                        Fill(new Rect(cross.x+i*19-5, cross.y+j*22-2,10,4),color);
                        Fill(new Rect(cross.x+i*22-2, cross.y+j*19-5,4,10),color);
                    }
            }
            for (int sign=-1; sign<=1; sign+=2)
            {
                var horizontal = new Rect(cross.x + sign*radius-5,cross.y-1.5f,10,3);
                var vertical = new Rect(cross.x-1.5f,cross.y + sign*radius-5,3,10);
                Fill(new Rect(horizontal.x-1,horizontal.y-1,12,5), Navy);
                Fill(new Rect(vertical.x-1,vertical.y-1,5,12), Navy);
                Fill(horizontal,color);
                Fill(vertical,color);
            }
            if (screen == ScreenState.Active || (panel == MenuPanel.Lan && !scanning))
                DrawCosmeticReticle(cross,onTarget);
            Fill(new Rect(cross.x-3,cross.y-3,6,6),Navy);
            Fill(new Rect(cross.x-2,cross.y-2,4,4),color);
        }
    }
}
