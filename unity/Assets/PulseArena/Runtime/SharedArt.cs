using UnityEngine;

namespace PulseArena
{
    internal sealed partial class ArenaArt
    {
        Transform shared, gate, contactRing, drone, powerCell;
        readonly Transform[] prisms = new Transform[3];
        Material charge;

        // An open, bevelled tunnel. Broken outer ribs expose the bright inside edge.
        // The extra ring crosses the opening so the gate reads even from the side.
        static Mesh GateMesh()
        {
            var t = new Triangles();
            const int steps = 64;
            for (int i=0; i<steps; i++)
            {
                if (i%8 == 0) continue;
                float a = i/(float)steps, b = (i+1)/(float)steps;
                var innerA = Point(.047f,a);
                var innerB = Point(.047f,b);
                var outerA = Point(.071f,a);
                var outerB = Point(.071f,b);
                for (int sign=-1; sign<=1; sign+=2)
                {
                    var offset = Vector3.up * (sign*.012f);
                    var edgeA = Point(.054f,a) + offset;
                    var edgeB = Point(.054f,b) + offset;
                    var paint = (i/8)%2 == 0 ? Violet : Ice;
                    t.Add(innerA,innerB,edgeA,Color.white);
                    t.Add(edgeA,innerB,edgeB,Ice);
                    t.Add(edgeA,edgeB,outerA,paint);
                    t.Add(outerA,edgeB,outerB,Color.Lerp(paint,Color.black,.45f));
                }
            }
            return t.Build("Duel gate");
        }

        static Mesh CircuitMesh(int sides, Color paint)
        {
            var t = new Triangles();
            for (int i=0; i<sides; i++)
            {
                var a = Point(.053f,i/(float)sides);
                var b = Point(.053f,(i+1)/(float)sides);
                var dy = Vector3.up * .023f;
                var face = Color.Lerp(paint,Color.black,(i%3)*.18f);
                t.Add(a+dy,b+dy,Vector3.up*.069f,Color.Lerp(face,Color.white,.45f));
                t.Add(a+dy,b+dy,a-dy,face);
                t.Add(a-dy,b+dy,b-dy,Color.Lerp(face,Violet,.3f));
                t.Add(a-dy,b-dy,Vector3.down*.069f,Color.Lerp(face,Color.black,.45f));
            }
            return t.Build("Circuit " + sides);
        }

        void MakeShared()
        {
            shared = new GameObject("Shared objectives").transform;
            shared.SetParent(root,false);
            shared.gameObject.SetActive(false);
            var paint = MaterialFor(sourceShader);
            Transform Add(string name, Mesh mesh, Material tint, bool owned = true)
            {
                var part = Part(name,mesh,tint,owned);
                part.SetParent(shared,false);
                return part;
            }
            gate = Add("Pulse gate",GateMesh(),paint);
            contactRing = Add("Target lock",Ring(.073f,.004f,4),accent);
            prisms[0] = Add("Triangle",CircuitMesh(3,Ice),paint);
            prisms[1] = Add("Square",CircuitMesh(4,Violet),paint);
            prisms[2] = Add("Hexagon",CircuitMesh(6,Amber),paint);
            if (alloy)
            {
                var threat = CellMaterial();
                threat.SetColor(Tint,Coral);
                drone = Add("Reactor threat",armor[(int)Drone.Orbiter],threat,false);
                sharedRotor = Add("Threat rotor",moving[(int)Drone.Orbiter],threat,false);
                sharedRotor.SetParent(drone,false);
            }
            else drone = Add("Reactor threat",DroneMesh(Drone.Orbiter,Coral),paint);
            drone.localScale = Vector3.one * 1.27f;
            charge = CellMaterial();
            powerCell = Add("Shared reactor",alloy ? cell : Gem(),charge,!alloy);
        }

        static void ShowPart(Transform part, bool show)
        {
            if (part.gameObject.activeSelf != show) part.gameObject.SetActive(show);
        }

        void HideShared()
        {
            if (shared != null) ShowPart(shared,false);
        }

        // Keep the adjudicated point at the root. Only child meshes rotate.
        // The reactor stays on the physical reference when a drone changes slot.
        public void PresentShared(LanMode mode, Vector3 worldCenter, Vector3 origin,
            float elapsed, bool reducedMotion, int stage, int integrity, Vector3 markerForward)
        {
            if (shared == null) MakeShared();
            if (!shared.gameObject.activeSelf)
            {
                Visible(false);
                ShowPart(shared,true);
            }
            ShowPart(root,true);
            root.SetPositionAndRotation(worldCenter,Quaternion.LookRotation(markerForward,Vector3.up));
            bool duel = mode == LanMode.Duel, coop = mode == LanMode.Reactor;
            ShowPart(gate,duel);
            ShowPart(drone,coop);
            ShowPart(powerCell,coop);
            float angle = reducedMotion ? 22f : elapsed * 32f;
            gate.localRotation = Quaternion.Euler(70,angle,0);
            contactRing.localRotation = Quaternion.Euler(duel ? -22 : 36,-angle,0);
            for (int i=0; i<prisms.Length; i++)
            {
                bool show = mode == LanMode.Circuit && i == stage-1;
                ShowPart(prisms[i],show);
                if (show) prisms[i].localRotation = Quaternion.Euler(15,angle,0);
            }

            pad.position = (coop ? origin : new Vector3(worldCenter.x,origin.y,worldCenter.z))
                + Vector3.up*.003f;
            guide.SetColor(Tint,coop ? (integrity <= 30 ? Coral : Mint) : Ice);
            if (!coop) return;

            if (sharedRotor) AnimateJoint(sharedRotor,Drone.Orbiter,elapsed,reducedMotion,false);
            drone.localRotation = Quaternion.Euler(10,angle,stage*12);
            float health = Mathf.Clamp01(integrity*.01f);
            float halfHeight = .014f + .024f*health;
            charge.SetColor(Tint,Color.Lerp(Coral,Color.white,health));
            powerCell.position = origin + Vector3.up*(halfHeight+.004f);
            powerCell.localScale = new Vector3(.58f,halfHeight/.073f,.58f);
            powerCell.localRotation = Quaternion.Euler(0,-angle,0);
        }
    }
}
