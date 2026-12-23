using NUnit.Framework;
using UnityEngine;

namespace PulseArena.Tests
{
    public class PrismShaderTests
    {
        [TestCase("PulsePrism", "PulseArena/Prism")]
        [TestCase("PulsePrismMobile", "PulseArena/PrismMobile")]
        public void CanLoadArenaShader(string key, string expectedName)
        {
            var shader = Resources.Load<Shader>(key);
            Assert.IsNotNull(shader, key);
            Assert.AreEqual(expectedName, shader.name);
            Assert.GreaterOrEqual(shader.FindPropertyIndex("_Tint"), 0, key);
            Assert.IsFalse(UnityEditor.ShaderUtil.ShaderHasError(shader), key);
        }
    }
}
