using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public class AlloyTests
    {
        [TestCase("Mite", .052f)]
        [TestCase("MiteWings", .052f)]
        [TestCase("Orbiter", .052f)]
        [TestCase("OrbiterRotor", .052f)]
        [TestCase("Sentinel", .052f)]
        [TestCase("SentinelJaws", .052f)]
        [TestCase("Guardian", .088f)]
        [TestCase("GuardianCrown", .088f)]
        [TestCase("Prism", .074f)]
        [TestCase("Reactor", .073f)]
        [TestCase("ReactorDock", .096f)]
        public void MeshSurvivesImport(string key, float radius)
        {
            var asset = Resources.Load<GameObject>("Alloy/" + key);
            Assert.IsNotNull(asset,key);
            var filters = asset.GetComponentsInChildren<MeshFilter>(true);
            Assert.AreEqual(1,filters.Length,key);
            var mesh = ArenaArt.Imported(key,radius);
            Assert.AreEqual(filters[0].sharedMesh,mesh);
            Assert.IsNotNull(mesh,key);
            Assert.AreEqual(1,mesh.subMeshCount);
            Assert.IsTrue(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.TexCoord0));
            Assert.That(mesh.GetIndexCount(0), Is.InRange(3u,1600u));
        }

        [TestCase(Drone.Mite)]
        [TestCase(Drone.Orbiter)]
        [TestCase(Drone.Sentinel)]
        [TestCase(Drone.Guardian)]
        public void JointResetsWhenReusedAndHonorsReducedMotion(Drone kind)
        {
            var joint = new GameObject("Armor test").transform;
            try
            {
                ArenaArt.AnimateJoint(joint,kind,0,false,false);
                var rest = joint.localRotation;
                var scale = joint.localScale;
                ArenaArt.AnimateJoint(joint,kind,.25f,false,false);
                Assert.IsTrue(joint.localRotation != rest || joint.localScale != scale);
                ArenaArt.AnimateJoint(joint,Drone.Orbiter,3,false,false);
                ArenaArt.AnimateJoint(joint,kind,5,true,false);
                Assert.AreEqual(rest,joint.localRotation);
                Assert.AreEqual(scale,joint.localScale);
                Assert.AreEqual(Vector3.zero,joint.localPosition);
            }
            finally { Object.DestroyImmediate(joint.gameObject); }
        }

        [Test]
        public void MissingOptionalMeshReturnsNull()
        {
            Assert.IsNull(ArenaArt.Imported("AbsentModel",.052f));
        }

        [Test]
        public void AtlasAndSurfaceImportTogether()
        {
            var atlas = Resources.Load<Texture2D>("Alloy/AlloyAtlas");
            Assert.IsNotNull(atlas);
            Assert.AreEqual(256,atlas.width);
            Assert.AreEqual(256,atlas.height);
            var shader = Resources.Load<Shader>("Alloy/AlloySurface");
            Assert.IsNotNull(shader);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader));
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_MainTex"),0);
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_Tint"),0);
        }
    }
}
