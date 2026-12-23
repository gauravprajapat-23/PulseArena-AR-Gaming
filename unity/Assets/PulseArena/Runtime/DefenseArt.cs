using UnityEngine;

namespace PulseArena
{
    internal sealed partial class ArenaArt
    {
        readonly Shader sourceShader;
        Transform formation, reactor;
        readonly Transform[] ships = new Transform[3], rims = new Transform[3];
        readonly Mesh[] models = new Mesh[4];
        readonly MeshFilter[] filters = new MeshFilter[3];
        readonly Material[] indicators = new Material[3];
        readonly Transform[,] glyphs = new Transform[3,2];
        Material core;
        static readonly Color Violet = new Color(.77f,.55f,1);
        static readonly Color Coral = new Color(1,.39f,.28f);

        static Vector3 Local(LabPoint p) => new Vector3((float)p.X, (float)p.Y, (float)p.Z);
        static Mesh DroneMesh(Drone kind, Color paint)
        {
            var palette = new[] { paint, Color.Lerp(paint,Color.black,.49f),
                Ice, Violet, Color.white, Amber };
            var builder = new Triangles();
            foreach (var face in DroneShape.Build(kind))
                builder.Add(Local(face.A),Local(face.B),Local(face.C),palette[face.Shade]);
            return builder.Build(kind.ToString());
        }

        void MakePool()
        {
            formation = new GameObject("Reactor defense").transform;
            formation.SetParent(root,false);
            core = CellMaterial();
            reactor = Part("Reactor",alloy ? cell : Gem(),core,!alloy);
            if (alloy)
            {
                turbine = Part("Reactor dock",dock,alloy,false);
                turbine.SetParent(formation,false);
            }
            reactor.SetParent(formation,false);
            reactor.localPosition = Vector3.up * .049f;
            reactor.localScale = Vector3.one * .64f;
            var paint = new[] { Mint, Ice, Amber, Coral };
            for (int i=0; i<4; i++)
            {
                models[i] = alloy ? armor[i] : DroneMesh((Drone)i,paint[i]);
                if (!alloy) meshes.Add(models[i]);
            }
            var hull = alloy ? alloy : MaterialFor(sourceShader);
            for (int i=0; i<3; i++)
            {
                var t = new GameObject("Contact " + i).transform;
                t.SetParent(formation,false);
                filters[i] = t.gameObject.AddComponent<MeshFilter>();
                var renderer = t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = hull;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                ships[i] = t;
                if (alloy)
                {
                    var joint = Part("Armor joint",moving[0],alloy,false);
                    joint.SetParent(t,false);
                    joints[i] = joint.GetComponent<MeshFilter>();
                }
                indicators[i] = MaterialFor(sourceShader);
                rims[i] = Part("Shield",Ring(.059f,.004f,8),indicators[i]);
                rims[i].SetParent(t,false);
                rims[i].localRotation = Quaternion.Euler(90,0,0);
                // One bright stroke means Prism, two mean Arc. Always face the near side.
                for (int j=0; j<2; j++)
                {
                    var glyph = Part("Shield key",Gem(),indicators[i]);
                    glyph.SetParent(t,false);
                    glyph.localScale = new Vector3(.086f,.27f,.086f);
                    glyphs[i,j] = glyph;
                }
            }
        }

        public Vector3 EnemyCenter(int index) => ships[index].position;

        public void PresentDefense(Transform anchor, DefenseRound game, bool still)
        {
            HideShared();
            // The pool starts active on its first creation. Clear a previous solo
            // target even when no scan frame was rendered between modes.
            ShowPart(crystal,false);
            ShowPart(halo,false);
            ShowPart(orbit,false);
            if (formation == null) MakePool();
            root.SetPositionAndRotation(anchor.position,anchor.rotation);
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            ShowPart(formation,true);
            pad.localPosition = Vector3.up * .003f;
            bool danger = !game.Between && !game.Guided && !game.Exposed && game.HazardMs <= 1500;
            guide.SetColor(Tint,game.Guard ? Mint : danger ? Amber : Ice);
            core.SetColor(Tint,game.Reactor < 35 ? Coral : Color.white);
            float angle = still ? 0 : (float)game.MotionSeconds * 48;
            reactor.localRotation = Quaternion.Euler(0,angle,0);
            if (turbine) turbine.localRotation = Quaternion.Euler(0,-angle*.45f,0);
            for (int i=0; i<3; i++)
            {
                var c = game.At(i);
                var ship = ships[i];
                if (ship.gameObject.activeSelf != c.Alive) ship.gameObject.SetActive(c.Alive);
                if (!c.Alive) continue;
                if (filters[i].sharedMesh != models[(int)c.Kind]) filters[i].sharedMesh = models[(int)c.Kind];
                if (alloy)
                {
                    var joint = joints[i];
                    if (joint.sharedMesh != moving[(int)c.Kind]) joint.sharedMesh = moving[(int)c.Kind];
                    AnimateJoint(joint.transform,c.Kind,(float)game.MotionSeconds,still,game.Exposed);
                }
                ship.localPosition = Local(game.Position(i,still));
                ship.localRotation = Quaternion.Euler(0,0,c.Kind == Drone.Orbiter ? angle :
                    game.Boss ? angle * .3f : 0);
                rims[i].localScale = Vector3.one * (game.Boss ? 1.65f : game.Lens ? 1.10f : 1);
                bool sentinel = c.Kind == Drone.Sentinel;
                bool pair = c.Required == Emitter.Arc;
                for (int j=0; j<2; j++)
                {
                    var mark = glyphs[i,j];
                    bool show = sentinel && (j == 0 || pair);
                    if (mark.gameObject.activeSelf != show) mark.gameObject.SetActive(show);
                    if (show) mark.localPosition = new Vector3(pair ? (j == 0 ? -.009f : .009f) : 0,0,-.034f);
                }
                bool shield = game.Boss ? !game.Exposed :
                    c.Kind == Drone.Sentinel && c.Required != game.Tool;
                indicators[i].SetColor(Tint,game.Lens ? Color.white : shield ? Amber : Mint);
            }
        }
    }
}
