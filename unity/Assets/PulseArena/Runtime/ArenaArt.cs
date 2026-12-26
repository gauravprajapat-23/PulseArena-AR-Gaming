using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace PulseArena
{
    // Geometry is constructed once. Anchor poses drive the arena in world metres.
    internal sealed partial class ArenaArt : IDisposable
    {
        readonly List<Mesh> meshes = new List<Mesh>();
        readonly List<Material> materials = new List<Material>();
        readonly Transform root, pad, crystal, halo, orbit;
        readonly Material guide, accent;
        static readonly Color Ice = new Color(.38f, .95f, 1f);
        static readonly Color Mint = new Color(.3f, 1f, .74f);
        static readonly Color Amber = new Color(1f, .71f, .22f);
        static readonly int Tint = Shader.PropertyToID("_Tint");
        public Vector3 Center => shared != null && shared.gameObject.activeSelf ? root.position : crystal.position;

        public ArenaArt(Shader shader)
        {
            root = new GameObject("Tabletop arena").transform;
            root.gameObject.SetActive(false);
            guide = MaterialFor(shader);
            accent = MaterialFor(shader);
            try { LoadAlloy(); }
            catch (UnityException e)
            {
                alloy = null;
                Debug.LogWarning("[PulseArena] Optional model import failed. " + e.Message);
            }
            if (!alloy) Debug.LogWarning("[PulseArena] Alloy unavailable. Using procedural geometry.");
            sourceShader = shader;
            pad = Part("Surface guide", Ring(.105f, .007f, 12), guide);
            crystal = alloy ? Part("Prism",alloyPrism,alloy,false) :
                Part("Prism",Gem(),MaterialFor(shader));
            halo = Part("Focus ring", Ring(.083f, .0038f, 6), accent);
            orbit = Part("Orbit", Ring(LabRound.OrbitRadius, .0025f, 3), accent);
        }

        Material MaterialFor(Shader shader)
        {
            var material = new Material(shader);
            materials.Add(material);
            return material;
        }

        Transform Part(string name, Mesh mesh, Material material, bool owned = true)
        {
            var part = new GameObject(name);
            part.transform.SetParent(root, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (owned) meshes.Add(mesh);
            return part.transform;
        }

        public void Hide() => root.gameObject.SetActive(false);

        public void Scan(Pose pose, bool stable)
        {
            root.SetPositionAndRotation(pose.position, pose.rotation);
            pad.localPosition = Vector3.up * .003f;
            guide.SetColor(Tint, stable ? Mint : Amber);
            Visible(false);
        }

        public void Present(Transform anchor, LabPoint slot, float elapsed, bool reducedMotion)
        {
            root.SetPositionAndRotation(anchor.position, anchor.rotation);
            var p = new Vector3((float)slot.X, (float)slot.Y, (float)slot.Z);
            pad.localPosition = new Vector3(p.x, .003f, p.z);
            guide.SetColor(Tint, Ice);
            float angle = reducedMotion ? 22 : elapsed * 38;
            crystal.localPosition = halo.localPosition = orbit.localPosition = p;
            crystal.localRotation = Quaternion.Euler(0, angle, 0);
            halo.localRotation = Quaternion.Euler(58, 0, 0) * Quaternion.Euler(0, -angle, 0);
            orbit.localRotation = Quaternion.Euler(-38, 0, 0) * Quaternion.Euler(0, angle, 0);
            Visible(true);
        }

        void Visible(bool playing)
        {
            HideShared();
            if (formation != null) formation.gameObject.SetActive(false);
            if (crystal.gameObject.activeSelf != playing)
            {
                crystal.gameObject.SetActive(playing);
                halo.gameObject.SetActive(playing);
                orbit.gameObject.SetActive(playing);
            }
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
        }

        public void Focus(bool locked) => accent.SetColor(Tint, locked ? Amber : Mint);

        static Mesh Gem()
        {
            var triangles = new Triangles();
            var shades = new[] { Mint, Ice, new Color(.14f,.74f,.9f), new Color(.33f,.8f,1) };
            for (int i=0; i<8; i++)
            {
                var a = Point(.054f, i/8f);
                var b = Point(.054f, (i+1)/8f);
                var top = shades[i%4];
                triangles.Add(Vector3.up * .073f, a, b, top);
                triangles.Add(Vector3.down * .073f, b, a, Color.Lerp(top, new Color(.16f,.18f,.72f), .68f));
            }
            return triangles.Build("Eight-sided prism");
        }

        static Vector3 Point(float r, float fraction)
        {
            float radians = fraction * 2 * Mathf.PI;
            return new Vector3(r * Mathf.Cos(radians), 0f, r * Mathf.Sin(radians));
        }

        static Mesh Ring(float r, float width, int segments)
        {
            var triangles = new Triangles();
            for (int i=0; i<96; i++)
            {
                if (i % (96/segments) == 0) continue;
                var a = Point(r, i/96f);
                var b = Point(r-width, i/96f);
                var c = Point(r, (i+1)/96f);
                var d = Point(r-width, (i+1)/96f);
                triangles.Add(a, b, c, Color.white);
                triangles.Add(c, b, d, Color.white);
            }
            return triangles.Build("Segmented orbit");
        }

        sealed class Triangles
        {
            readonly List<Vector3> positions = new List<Vector3>();
            readonly List<Color> colors = new List<Color>();
            readonly List<int> indices = new List<int>();
            public void Add(Vector3 a, Vector3 b, Vector3 c, Color shade)
            {
                positions.Add(a);
                positions.Add(b);
                positions.Add(c);
                for (int i=0; i<3; i++)
                {
                    indices.Add(indices.Count);
                    colors.Add(shade);
                }
            }
            public Mesh Build(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(positions);
                mesh.SetColors(colors);
                mesh.SetTriangles(indices, 0);
                mesh.UploadMeshData(true);
                return mesh;
            }
        }

        public void Dispose()
        {
            Object.Destroy(root.gameObject);
            foreach (var mesh in meshes) Object.Destroy(mesh);
            foreach (var material in materials) Object.Destroy(material);
        }
    }
}
