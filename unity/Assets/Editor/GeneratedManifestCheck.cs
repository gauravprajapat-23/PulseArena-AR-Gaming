#if UNITY_ANDROID
using System.IO;
using System.Linq;
using System.Xml.Linq;
using UnityEditor.Android;
using UnityEditor.Build;

namespace PulseArena.Editor
{
    // ARCoreBuildProcessor writes these declarations during Gradle project generation.
    public sealed class GeneratedManifestCheck : IPostGenerateGradleAndroidProject
    {
        public int callbackOrder => 100;

        public void OnPostGenerateGradleAndroidProject(string path)
        {
            string file = Path.Combine(path, "src/main/AndroidManifest.xml");
            var manifest = XDocument.Load(file);
            XNamespace android = "http://schemas.android.com/apk/res/android";

            void Require(string tag, string name, string attribute = null, string value = null)
            {
                bool present = manifest.Descendants(tag).Any(node =>
                    (string)node.Attribute(android + "name") == name &&
                    (attribute == null || (string)node.Attribute(android + attribute) == value));
                if (!present)
                    throw new BuildFailedException($"Missing or incorrect {name} in {file}. Check ARCore and XR Plug-in Management.");
            }

            Require("uses-permission", "android.permission.CAMERA");
            Require("uses-feature", "android.hardware.camera.ar", "required", "true");
            Require("meta-data", "com.google.ar.core", "value", "required");
            Require("meta-data", "unityplayer.SkipPermissionsDialog", "value", "true");
        }
    }
}
#endif
