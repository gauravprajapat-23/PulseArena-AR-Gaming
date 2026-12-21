using System;
using UnityEngine;

namespace PulseArena
{
    // Append-only indices within each slot. The launch collection is included for all guests.
    // These selections never enter a match command, ray test, reward calculation or receipt.
    internal static class CosmeticCatalog
    {
        internal static readonly string[] Slots = { "Skins", "Trails", "Emblems" };
        internal static readonly string[] Keys = { "kit.skin", "kit.trail", "kit.emblem" };
        internal static readonly string[][] Names = {
            new[] { "Tide", "Solar", "Lilac", "Fern", "Coral", "Glacier",
                    "Citrine", "Indigo", "Petal", "Lime", "Copper", "Pearl", "Vesper" },
            new[] { "Ribbon", "Helix", "Comet", "Beacon", "Split", "Spark", "Ripple", "Dash", "Orbit" },
            new[] { "Summit", "Frost", "Aperture", "Kite", "Bloom", "Crown", "Nova" }
        };
        internal static readonly int[] StarterCount = { 12,8,6 };
        internal static readonly string[] Goals = {
            "Finish a Target Lab round", "Clear 2 Drone Defense waves", "Defeat the Core Guardian"
        };

        internal static readonly Color[] Inks = {
            new Color(.28f,.88f,.82f), new Color(1,.72f,.37f), new Color(.83f,.68f,1),
            new Color(.45f,.90f,.56f), new Color(1,.56f,.57f), new Color(.51f,.83f,1),
            new Color(1,.9f,.39f), new Color(.65f,.69f,1), new Color(1,.68f,.87f),
            new Color(.80f,.97f,.45f), new Color(1,.66f,.47f), new Color(.95f,.97f,1),
            new Color(.45f,.93f,1)
        };

        // Seven scanlines of seven pixels per insignia. Solid runs are batched when drawn.
        internal static readonly byte[][] Icons = {
            new byte[] { 8, 28, 54, 99, 8, 28, 62 },
            new byte[] { 8, 73, 42, 127, 42, 73, 8 },
            new byte[] { 28, 50, 67, 93, 97, 38, 28 },
            new byte[] { 8, 20, 42, 93, 42, 20, 8 },
            new byte[] { 28, 20, 119, 93, 119, 20, 28 },
            new byte[] { 8, 73, 107, 127, 62, 0, 62 },
            new byte[] { 8, 42, 28, 119, 28, 42, 8 }
        };

        internal static bool Valid(int slot, int id) =>
            slot >= 0 && slot < Names.Length && id >= 0 && id < Names[slot].Length;

        // Half-width profile of a mirrored pulse trace. The clock drives only the ornament.
        internal static float Trace(int style, int i, double phase)
        {
            double wave = Math.Sin(i*.85-phase);
            switch (style)
            {
                case 0: return 2 + (float)wave;
                case 1: return (float)Math.Abs(6*wave);
                case 2: return (11-i)*.5f;
                case 3: return i%4 == 0 ? 6 : 1;
                case 4: return 1 + i*(5f/11f);
                case 5: return (i*5%7);
                case 6: return (float)(3.5 + 2.5*Math.Sin(i*1.5-phase));
                case 7: return i%3 == 2 ? -1 : 1;
                case 8: return (float)(6*Math.Sin(Math.PI*i/11));
                default: throw new ArgumentOutOfRangeException(nameof(style));
            }
        }
    }

    public sealed partial class TargetLab
    {
        readonly int[] equipped = new int[3];
        readonly bool[] earned = new bool[3];
        bool ownershipUnavailable, equipFailed;
        int kitTab, kitPreview;
        int EquippedEmblem => equipped[2];
        string EquipmentSummary => CosmeticCatalog.Names[0][equipped[0]] + " · " +
            CosmeticCatalog.Names[1][equipped[1]] + " · " + CosmeticCatalog.Names[2][equipped[2]];

        void LoadCosmetics()
        {
            for (int slot=0;slot<equipped.Length;slot++)
            {
                int id = PlayerPrefs.GetInt(CosmeticCatalog.Keys[slot],0);
                equipped[slot] = CosmeticCatalog.Valid(slot,id) ? id : 0;
            }
            kitTab = 0;
            kitPreview = equipped[0];
        }

        // Verify unlocks only at load and after the receipt history changes. The HUD reads
        // this snapshot. A saved selection or an edited legacy preference grants nothing.
        void RefreshOwnership()
        {
            Array.Clear(earned,0,earned.Length);
            try
            {
                var p = ResultStore.Summarize(Application.persistentDataPath);
                earned[0] = p.Labs >= 1;
                earned[1] = p.Waves >= 2;
                earned[2] = p.Guardians >= 1;
                ownershipUnavailable = p.Incomplete;
            }
            catch (Exception ex) when (StorageError(ex)) { ownershipUnavailable = true; }
            for (int slot=0;slot<equipped.Length;slot++)
                if (!OwnsCosmetic(slot,equipped[slot])) equipped[slot] = 0;
            kitPreview = equipped[kitTab];
            equipFailed = false;
        }

        bool OwnsCosmetic(int slot,int id) => CosmeticCatalog.Valid(slot,id) &&
            (id < CosmeticCatalog.StarterCount[slot] || (id == CosmeticCatalog.StarterCount[slot] && earned[slot]));

        int NextOwnedEmblem(int current)
        {
            int next = current+1;
            return OwnsCosmetic(2,next) ? next : 0;
        }

        void ResetCosmetics()
        {
            Array.Clear(earned,0,earned.Length);
            ownershipUnavailable = equipFailed = false;
            Array.Clear(equipped,0,equipped.Length);
            foreach (string key in CosmeticCatalog.Keys) PlayerPrefs.DeleteKey(key);
            kitTab = kitPreview = 0;
            PlayerPrefs.Save();
        }

        bool EquipCosmetic(int slot, int id)
        {
            if (runActive || lan != null || !OwnsCosmetic(slot,id)) return false;
            if (equipped[slot] == id) return true;
            int previous = equipped[slot];
            equipped[slot] = id;
            if (!PersistGuest())
            {
                equipped[slot] = previous;
                equipFailed = true;
                return false;
            }
            equipFailed = false;
            if (slot == kitTab) kitPreview = id;
            return true;
        }

        void DrawEmblem(Rect box,int index)
        {
            if (Event.current.type != EventType.Repaint) return;
            var icon = CosmeticCatalog.Icons[CosmeticCatalog.Valid(2,index) ? index : 0];
            float unit = Mathf.Min(box.width,box.height)/10;
            var center = box.center;
            Rounded(box,Navy);
            for (int row=0;row<7;row++)
            {
                int x = 0;
                while (x<7)
                {
                    if ((icon[row] & (64 >> x)) == 0) { x++; continue; }
                    int start = x++;
                    while (x<7 && (icon[row] & (64 >> x)) != 0) x++;
                    Fill(new Rect(center.x+(start-3.5f)*unit,center.y+(row-3.5f)*unit,
                        (x-start)*unit,unit),row < 4 ? Color.white : Mint);
                }
            }
        }

        void DrawCosmeticReticle(Vector2 at,bool onTarget)
        {
            if (Event.current.type != EventType.Repaint || (screen != ScreenState.Active && !placed)) return;
            DrawKit(at,1,equipped[0],equipped[1],reducedFlash || StillEffects || onTarget);
            if (wearAurora && shop?.Owns(StoreIds.Aurora) == true) DrawAurora(at);
        }

        // Side fins remain outside the central aiming marks. No flash or screen-wide effects.
        void DrawKit(Vector2 at,float scale,int skin,int trail,bool onTarget)
        {
            var ink = CosmeticCatalog.Inks[skin];
            double phase = StillEffects ? 0 : Now*2.5;
            for (int sign=-1; sign<=1; sign+=2)
            {
                // Vesper has an outward chevron on each side of the sight.
                bool chevron = skin == 12;
                int count = chevron ? 5 : 1+skin%4;
                for (int i=0;i<count;i++)
                {
                    float step = i-(count-1)*.5f;
                    float dx = chevron ? 39-Math.Abs(step)*4 : 32 + (skin/4-1)*step*3;
                    float x = at.x + (sign*dx-4)*scale;
                    float y = at.y + (step*(chevron ? 5 : 6)-1.5f)*scale;
                    Fill(new Rect(x-scale,y-scale,10*scale,5*scale),Navy);
                    Fill(new Rect(x,y,8*scale,3*scale),ink);
                }
                if (!onTarget) continue;
                for (int i=0;i<12;i+=lowEffects ? 2 : 1)
                {
                    float offset = CosmeticCatalog.Trace(trail,i,phase);
                    if (offset<0) continue;
                    float size = scale*(i<6 ? 3 : 2);
                    float x = at.x + (sign*(30+offset))*scale;
                    float y = at.y + (14+i*2.5f)*scale;
                    Fill(new Rect(x-size*.5f,y,size,size),i==0 ? Color.white : ink);
                }
            }
        }

        void EquipmentMenu(float x,float y)
        {
            Text(new Rect(x+18,y+5,290,32),"Equipment · Cosmetic only",20,Color.white,true,TextAnchor.MiddleLeft);
            Text(new Rect(x+18,y+37,292,26),EquipmentSummary,16,Soft,false,TextAnchor.MiddleLeft);
            if (Button(new Rect(x+316,y+10,105,48),"Shop")) { OpenShell(Shell.Shop); return; }
            if (Button(new Rect(x+429,y+10,109,48),"Back")) { equipFailed = false; BackShell(); return; }
            for (int i=0;i<3;i++)
            {
                if (Button(new Rect(x+18+i*176,y+68,168,48),CosmeticCatalog.Slots[i],kitTab==i))
                {
                    kitTab = i;
                    kitPreview = equipped[i];
                    equipFailed = false;
                }
            }
            Fill(new Rect(x+18+kitTab*176,y+118,168,3),Mint);
            var items = CosmeticCatalog.Names[kitTab];
            var preview = new Rect(x+18,y+128,212,172);
            if (kitTab == 2) DrawEmblem(preview,kitPreview);
            else if (Event.current.type == EventType.Repaint)
            {
                Rounded(preview,Navy);
                var at = new Vector2(preview.center.x,preview.center.y-23);
                DrawKit(at,2,kitTab==0 ? kitPreview : equipped[0],kitTab==1 ? kitPreview : equipped[1],true);
                Fill(new Rect(at.x-14,at.y-2,28,4),Color.white);
                Fill(new Rect(at.x-2,at.y-14,4,28),Color.white);
            }

            float pitch = 180f/items.Length;
            for (int i=0;i<items.Length;i++)
            {
                float h = i==kitPreview ? 6 : 3;
                Fill(new Rect(preview.x+16+i*pitch,preview.yMax-10-h,pitch-4,h),
                    i==kitPreview ? Mint : i==equipped[kitTab] ? Gold : Tile);
            }

            bool selected = kitPreview == equipped[kitTab];
            bool owned = OwnsCosmetic(kitTab,kitPreview);
            Text(new Rect(x+244,y+126,294,36),items[kitPreview]+"  ·  "+(kitPreview+1)+"/"+items.Length,
                22,Color.white,true);
            string detail = equipFailed ? "Could not save. Retry to equip." :
                !owned ? ownershipUnavailable ? "Check missing solo results" : CosmeticCatalog.Goals[kitTab] :
                kitPreview < CosmeticCatalog.StarterCount[kitTab] ? "Owned  ·  No stat changes" : "Earned  ·  No stat changes";
            Text(new Rect(x+244,y+164,294,24),detail,16,owned && !equipFailed ? Soft : Gold);
            if (Button(new Rect(x+244,y+195,143,48),"Previous"))
            {
                kitPreview = (kitPreview+items.Length-1)%items.Length;
                equipFailed = false;
            }
            if (Button(new Rect(x+395,y+195,143,48),"Next"))
            {
                kitPreview = (kitPreview+1)%items.Length;
                equipFailed = false;
            }
            if (Button(new Rect(x+244,y+252,294,48),!owned ? "Locked" : selected ? "Equipped" : "Equip",!selected,
                owned && !selected && !runActive && lan == null) && EquipCosmetic(kitTab,kitPreview) && volume > 0)
            {
                sound ??= new DefenseSound(gameObject);
                sound.PlayEquip(volume);
            }
        }
    }
}
