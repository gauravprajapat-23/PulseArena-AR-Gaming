using System;
using UnityEngine;

namespace PulseArena
{
    public sealed partial class TargetLab
    {
        // Device-local control preference. No damage or loadout is trusted over LAN.
        const string GunKey = "controls.guns";
        Emitter primaryGun, backupGun, previewGun, pulseGun;
        readonly GunView gunView = new GunView();
        double muzzleUntil, rangeReady;
        int rangeHp;
        bool gunSaveFailed;
        static readonly string[] GunNames = { "Prism Rifle", "Arc Blaster", "Echo SMG", "Halo Wave", "Nova Cannon" };
        static readonly string[] GunEffects = {
            "Single shot", "Chains to one more drone", "Hold Fire for a beam",
            "Hits every open drone", "Heavy single shot"
        };
        static readonly Color[] GunColors = {
            new Color(.23f,.97f,.85f), new Color(.79f,.58f,1), new Color(.34f,.81f,1),
            new Color(1,.78f,.28f), new Color(1,.43f,.32f)
        };

        void LoadGuns()
        {
            int pair = PlayerPrefs.GetInt(GunKey,1);
            int a = pair / 10, b = pair % 10;
            bool valid = pair >= 0 && a < DefenseRound.GunCount && b < DefenseRound.GunCount && a != b;
            primaryGun = valid ? (Emitter)a : Emitter.Prism;
            backupGun = valid ? (Emitter)b : Emitter.Arc;
            gunSaveFailed = false;
        }

        void ResetGuns()
        {
            PlayerPrefs.DeleteKey(GunKey);
            LoadGuns();
        }

        Emitter Alternate(Emitter gun) => gun == primaryGun ? backupGun : primaryGun;

        void EquipGun(bool primary)
        {
            Emitter other = primary ? backupGun : primaryGun;
            if (previewGun == other) other = primary ? primaryGun : backupGun;
            var a = primary ? previewGun : other;
            var b = primary ? other : previewGun;
            try
            {
                PlayerPrefs.SetInt(GunKey,10*(int)a+(int)b);
                PlayerPrefs.Save();
                primaryGun = a;
                backupGun = b;
                gunSaveFailed = false;
            }
            catch (Exception ex) when (StorageError(ex) || ex is UnityException)
            {
                gunSaveFailed = true;
            }
        }

        void FireVisual(Emitter gun,double recovery=.4)
        {
            muzzleUntil = Now + .14;
            gunView.Fire(gun,Now,recovery);
            sound ??= new DefenseSound(gameObject);
            sound.PlayGun(gun,volume);
        }

        // Original side profiles in 96 x 44 design units. Draw directly in the
        // safe-area HUD so gun feedback is independent of the AR shader.
        void DrawGun(float left,float top,float scale,Emitter gun)
        {
            if (Event.current.type != EventType.Repaint) return;
            float kick = StillEffects ? 0 : (float)Math.Max(0,Math.Min(1,(muzzleUntil-Now)/.14));
            float x = left - 4*scale*kick;
            var neon = GunColors[(int)gun];
            var steel = new Color(.45f,.57f,.71f);
            var dark = new Color(.16f,.23f,.33f);
            void Bar(float u,float v,float w,float h,Color ink) =>
                Fill(new Rect(x+u*scale,top+v*scale,w*scale,h*scale),ink);
            Bar(6,14,36,12,dark);
            Bar(4,13,7,17,steel);
            Bar(4,14,3,14,neon);
            Bar(10,15,16,3,steel);
            Bar(22,22,12,13,dark);
            Bar(19,31,12,9,steel);
            Bar(19,38,12,2,neon);
            Bar(32,30,12,2,steel);
            Bar(42,24,2,8,steel);
            Bar(23,11,34,16,steel);
            Bar(26,13,29,11,dark);
            Bar(29,16,17,4,neon);
            Bar(29,16,11,1,Color.white);
            if (gun == Emitter.Prism)
            {
                Bar(31,6,17,6,steel); Bar(26,4,26,5,dark); Bar(49,4,4,5,neon);
                Bar(53,14,37,7,steel); Bar(56,16,32,2,neon); Bar(85,12,7,11,dark);
                Bar(52,22,16,4,steel);
            }
            else if (gun == Emitter.Arc)
            {
                for (int i=0;i<2;i++)
                {
                    Bar(52,8+i*14,29,8,dark); Bar(57,10+i*14,29,4,neon);
                    Bar(76,7+i*14,5,10,steel);
                }
                Bar(55,18,16,2,Color.white);
            }
            else if (gun == Emitter.Echo)
            {
                Bar(49,12,22,12,dark); Bar(71,15,9,6,steel);
                Bar(47,26,11,12,steel); Bar(47,34,11,3,neon);
                for(int i=0;i<4;i++) Bar(51+i*5,13,2,9,neon);
            }
            else if (gun == Emitter.Halo)
            {
                Bar(51,16,37,5,Color.white);
                for(int i=0;i<3;i++)
                {
                    Bar(55+i*10,5+i*3,6,27-i*6,neon);
                    Bar(57+i*10,8+i*3,2,21-i*6,dark);
                }
            }
            else
            {
                Bar(46,6,39,26,dark); Bar(51,9,33,5,steel); Bar(51,22,33,5,steel);
                Bar(47,16,42,4,neon); Bar(80,5,8,28,steel); Bar(83,7,3,24,neon);
                for(int i=0;i<3;i++) Bar(55+i*7,6,3,24,neon);
            }
            if (kick > .4f && !reducedFlash) Bar(gun == Emitter.Echo ? 81 : 92,16,7,5,neon);
        }

        void DrawContactHealth(int index, Rect status)
        {
            if (index < 0 || Event.current.type != EventType.Repaint) return;
            var contact = defense.At(index);
            if (!contact.Alive) return;
            float step = 144f/contact.MaxHealth;
            float left = status.center.x - 72;
            Fill(new Rect(left-2,status.y-11,148,10),Navy);
            for (int i=0; i<contact.MaxHealth; ++i)
                Fill(new Rect(left+i*step,status.y-9,step-2,6),i < contact.Health ? Mint : Edge);
        }

        void GunMenu(float x,float y)
        {
            Text(new Rect(x+16,y+8,410,46),"Guns   /   Choose a loadout",23,Color.white,true,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+428,y+6,114,48),"Back")) { BackShell(); return; }
            for (int i=0;i<DefenseRound.GunCount;i++)
            {
                var gun = (Emitter)i;
                if (Button(new Rect(x+14+i*106,y+60,100,48),gun.ToString(),previewGun==gun))
                {
                    previewGun = gun;
                    muzzleUntil = 0;
                }
            }
            Rounded(new Rect(x+14,y+115,191,87),Navy);
            gunView.Draw(new Rect(x+31,y+115,154,87),previewGun,Now,true,StillEffects,reducedFlash);
            int index = (int)previewGun;
            Text(new Rect(x+213,y+114,330,28),GunNames[index],20,GunColors[index],true);
            Text(new Rect(x+211,y+141,332,58),
                $"{DefenseRound.Power(previewGun)} DMG · {DefenseRound.GunCost(previewGun)} energy · {DefenseRound.Interval(previewGun)} ms\n{GunEffects[index]}",16,Soft);
            if (Button(new Rect(x+14,y+205,170,50),rangeHp==0 ? "Reset target" : "Test fire",false,Foreground && Now >= rangeReady))
            {
                if (rangeHp==0) rangeHp = 10;
                else
                {
                    rangeHp = Math.Max(0,rangeHp-DefenseRound.Power(previewGun));
                    rangeReady = Now + DefenseRound.Interval(previewGun)/1000.0;
                    FireVisual(previewGun,DefenseRound.Interval(previewGun)/1000.0);
                }
            }
            Text(new Rect(x+192,y+204,350,40),gunSaveFailed ? "Save failed · retry" :
                $"Test target {rangeHp}/10 HP · Lab & LAN use equal shots",15,Soft);
            Fill(new Rect(x+200,y+244,330,5),Tile);
            Fill(new Rect(x+200,y+244,33*rangeHp,5),GunColors[index]);
            if (Button(new Rect(x+14,y+262,260,48),"Set primary · "+primaryGun,previewGun==primaryGun)) EquipGun(true);
            if (Button(new Rect(x+282,y+262,260,48),"Set backup · "+backupGun,previewGun==backupGun)) EquipGun(false);
        }

        void FirstPerson(Emitter gun)
        {
            float span=Math.Min(270,width*.40f);
            gunView.Draw(new Rect(width-span-8,height-78-span*200/352,span,span*200/352),
                gun,Now,false,StillEffects,reducedFlash);
        }

        bool GunSwap(Rect bounds, Emitter gun, bool enabled)
        {
            bool clicked = Button(bounds,enabled ? "Swap\n"+Alternate(gun) : "Guided",false,enabled);
            Rounded(new Rect(bounds.x,bounds.y-46,bounds.width,44),Panel);
            DrawGun(bounds.x+5,bounds.y-44,.9f,gun);
            if (bounds.width > 120)
                Text(new Rect(bounds.x+93,bounds.y-44,54,40),gun.ToString(),14,GunColors[(int)gun],true);
            return clicked;
        }

        bool PulseSwap()
        {
            var bounds = new Rect(14,height-135,148,52);
            if (GunSwap(bounds,pulseGun,true))
            {
                pulseGun = Alternate(pulseGun);
                pressedId = -1;
                return true;
            }
            // A press on the selector must never count as a missed shot.
            return Event.current.type == EventType.MouseDown &&
                new Rect(bounds.x,bounds.y-46,bounds.width,bounds.height+46).Contains(Event.current.mousePosition);
        }
    }
}
