using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("PulseArena.Tests.Editor")]

namespace PulseArena
{
    internal sealed partial class ArenaArt
    {
        // Resource meshes belong to Unity. Only runtime-created meshes go in meshes.
        readonly Mesh[] armor = new Mesh[4], moving = new Mesh[4];
        readonly MeshFilter[] joints = new MeshFilter[3];
        Mesh alloyPrism, cell, dock;
        Material alloy;
        Transform turbine, sharedRotor;

        internal static Mesh Imported(string key, float maxRadius)
        {
            var asset = Resources.Load<GameObject>("Alloy/" + key);
            var filter = asset ? asset.GetComponentInChildren<MeshFilter>(true) : null;
            var mesh = filter ? filter.sharedMesh : null;
            if (!mesh || mesh.subMeshCount != 1 || mesh.vertexCount == 0 ||
                !mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0)) return null;
            var bounds = mesh.bounds;
            float span = Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z);
            return span >= maxRadius*.68f && span <= maxRadius*2.01f && bounds.center.magnitude < maxRadius*.3f
                ? mesh : null;
        }

        void LoadAlloy()
        {
            var shader = Resources.Load<Shader>("Alloy/AlloySurface");
            var atlas = Resources.Load<Texture2D>("Alloy/AlloyAtlas");
            if (!shader || !shader.isSupported || !atlas) return;
            alloyPrism = Imported("Prism",.074f);
            cell = Imported("Reactor",.073f);
            dock = Imported("ReactorDock",.096f);
            var parts = new[] { "MiteWings", "OrbiterRotor", "SentinelJaws", "GuardianCrown" };
            for (int i=0; i<armor.Length; ++i)
            {
                float radius = i == (int)Drone.Guardian ? .088f : .052f;
                armor[i] = Imported(((Drone)i).ToString(),radius);
                moving[i] = Imported(parts[i],radius);
                if (!armor[i] || !moving[i]) return;
            }
            if (!alloyPrism || !cell || !dock) return;
            alloy = MaterialFor(shader);
            alloy.mainTexture = atlas;
        }

        Material CellMaterial()
        {
            if (!alloy) return MaterialFor(sourceShader);
            var material = MaterialFor(alloy.shader);
            material.mainTexture = alloy.mainTexture;
            return material;
        }

        // Animate only the child. Never move a collider, aim point or network anchor.
        // Use match time so that pause, replay and reduced motion have stable poses.
        internal static void AnimateJoint(Transform joint, Drone kind, float seconds, bool still, bool exposed)
        {
            float t = still ? 0f : seconds;
            var rotation = Quaternion.identity;
            var scale = Vector3.one;
            switch (kind)
            {
                case Drone.Mite:
                    rotation = Quaternion.Euler(19f*Mathf.Sin(t*9f),0,0);
                    break;
                case Drone.Orbiter:
                    rotation = Quaternion.Euler(0,0,-t*124f);
                    break;
                case Drone.Sentinel:
                    scale.x = 1f + .065f*Mathf.Sin(t*3.2f);
                    break;
                case Drone.Guardian:
                    rotation = Quaternion.Euler(0,0,-t*32f);
                    scale *= (exposed ? 1.04f : .95f) + .026f*Mathf.Sin(t*3f);
                    break;
            }
            joint.localRotation = rotation;
            joint.localScale = scale;
        }
    }
}
