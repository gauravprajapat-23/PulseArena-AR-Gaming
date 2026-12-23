using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.ARCore;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARCore;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

namespace PulseArena.Editor
{
    public static class AndroidSetup
    {
        const string Root = "Assets/PulseArenaGenerated";
        const string ScenePath = Root + "/TargetLab.unity";
        const string ApkPath = "Builds/Android/PulseArena-AR-P01.apk";
        const BuildTargetGroup Android = BuildTargetGroup.Android;

        [MenuItem("Pulse Arena/Configure Android")]
        public static void Configure()
        {
            Require(EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android,
                "Switch to Android in Build Profiles or launch Unity with -buildTarget Android.");
#if !ENABLE_LEGACY_INPUT_MANAGER
            throw new BuildFailedException("Select Input Manager (Old) for Active Input Handling and restart Unity.");
#else
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                throw new BuildFailedException("Android setup cancelled.");

            if (!AssetDatabase.IsValidFolder(Root))
                AssetDatabase.CreateFolder("Assets", "PulseArenaGenerated");

            ConfigurePlayer();
            ConfigureXR();
            ConfigureRenderer();
            ValidatePrism("PulsePrism", "PulseArena/Prism");
            ValidatePrism("PulsePrismMobile", "PulseArena/PrismMobile");
            AssetDatabase.SaveAssets();

            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null
                ? CreateScene()
                : EditorSceneManager.OpenScene(ScenePath);
            ValidateScene(scene);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) }
                .Concat(EditorBuildSettings.scenes.Where(item => item.path != ScenePath)).ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"Configured Pulse Arena AR for Android. Launch scene: {ScenePath}");
#endif
        }

        // Cloud builds run Configure even when the editor test suite is skipped.
        // The build machine's GPU is not a proxy for phone support.
        static void ValidatePrism(string key, string expectedName)
        {
            var shader = Resources.Load<Shader>(key);
            Require(shader != null && shader.name == expectedName,
                $"Missing or incorrect Resources/{key}.shader. Check the committed shader and metadata.");
            Require(shader.FindPropertyIndex("_Tint") >= 0 && !ShaderUtil.ShaderHasError(shader),
                $"{expectedName} failed import or lacks _Tint. Check the shader compiler log.");
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.gamingworld.pulsearena");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.forceInternetPermission = true; // Local TCP and UDP sockets
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        }

        static T Asset<T>(string name) where T : ScriptableObject
        {
            string path = $"{Root}/{name}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
                return asset;

            Require(!File.Exists(path), $"Unexpected asset at {path}.");
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void ConfigureXR()
        {
            if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget targets))
            {
                targets = Asset<XRGeneralSettingsPerBuildTarget>("XRGeneralSettings");
                EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, targets, true);
            }
            if (!targets.HasManagerSettingsForBuildTarget(Android))
                targets.CreateDefaultManagerSettingsForBuildTarget(Android);

            var general = targets.SettingsForBuildTarget(Android);
            general.InitManagerOnStart = true;
            var manager = general.Manager;
            if (manager.activeLoaders.Count == 0)
                Require(manager.TryAddLoader(Asset<ARCoreLoader>("ARCoreLoader")), "Could not register the ARCore loader.");
            Require(manager.activeLoaders.Count == 1 && manager.activeLoaders[0] is ARCoreLoader,
                "Select only ARCore for Android under XR Plug-in Management.");

            var settings = ARCoreSettings.currentSettings ?? Asset<ARCoreSettings>("ARCoreSettings");
            settings.requirement = ARCoreSettings.Requirement.Required;
            settings.depth = ARCoreSettings.Requirement.Optional;
            ARCoreSettings.currentSettings = settings;
            EditorUtility.SetDirty(settings);
            EditorUtility.SetDirty(manager);
            EditorUtility.SetDirty(general);
            EditorUtility.SetDirty(targets);
        }

        static void ConfigureRenderer()
        {
            var renderer = Asset<UniversalRendererData>("MobileRenderer");
            var background = renderer.rendererFeatures.OfType<ARBackgroundRendererFeature>().FirstOrDefault();
            if (background == null)
            {
                background = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
                background.name = "AR Camera Background";
                AssetDatabase.AddObjectToAsset(background, renderer);
                renderer.rendererFeatures.Add(background);
            }
            background.SetActive(true);
            renderer.SetDirty();
            EditorUtility.SetDirty(background);
            EditorUtility.SetDirty(renderer);

            const string path = Root + "/MobilePipeline.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (pipeline == null)
            {
                Require(!File.Exists(path), $"Unexpected asset at {path}.");
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, path);
            }
            Require(pipeline.rendererDataList.Length == 1 && pipeline.rendererDataList[0] == renderer,
                "MobilePipeline must use the generated MobileRenderer with the AR camera background feature.");
            pipeline.supportsHDR = false;
            pipeline.msaaSampleCount = 1;
            EditorUtility.SetDirty(pipeline);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            // A clean project uses the Graphics default. Clear per-level overrides inherited from templates.
            int previous = QualitySettings.GetQualityLevel();
            try
            {
                for (int i = 0; i < QualitySettings.names.Length; ++i)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    QualitySettings.renderPipeline = null;
                }
            }
            finally
            {
                QualitySettings.SetQualityLevel(previous, false);
            }
        }

        static Scene CreateScene()
        {
            Require(!File.Exists(ScenePath), $"Cannot load existing scene {ScenePath}.");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var session = new GameObject("AR Session", typeof(ARInputManager)).AddComponent<ARSession>();
            session.enabled = false;
            session.requestedTrackingMode = TrackingMode.PositionAndRotation;
            session.matchFrameRateRequested = false;

            var root = new GameObject("XR Origin (Mobile AR)");
            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(root.transform, false);
            var view = new GameObject("Main Camera") { tag = "MainCamera" };
            view.transform.SetParent(offset.transform, false);
            var camera = view.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 30f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = false;
            view.AddComponent<UniversalAdditionalCameraData>();
            view.AddComponent<AudioListener>();
            // This project uses the legacy input backend for IMGUI. ARPoseDriver reads XR device poses directly.
#pragma warning disable CS0618
            view.AddComponent<ARPoseDriver>();
#pragma warning restore CS0618
            view.AddComponent<ARCameraManager>().enabled = false;
            view.AddComponent<ARCameraBackground>().enabled = false;

            var origin = root.AddComponent<XROrigin>();
            origin.Origin = root;
            origin.CameraFloorOffsetObject = offset;
            origin.CameraYOffset = 0f;
            origin.Camera = camera;
            var planes = root.AddComponent<ARPlaneManager>();
            planes.enabled = false;
            planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            root.AddComponent<ARRaycastManager>().enabled = false;
            root.AddComponent<ARAnchorManager>().enabled = false;
            new GameObject("Pulse Arena").AddComponent<TargetLab>();
            Require(EditorSceneManager.SaveScene(scene, ScenePath), $"Failed to save {ScenePath}.");
            return scene;
        }

        static void ValidateScene(Scene scene)
        {
            T One<T>(bool enabled) where T : Behaviour
            {
                var found = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<T>(true)).ToArray();
                Require(found.Length == 1 && found[0].enabled == enabled && found[0].gameObject.activeInHierarchy,
                    $"{ScenePath} needs exactly one {typeof(T).Name} with enabled={enabled} on an active object.");
                return found[0];
            }

            One<TargetLab>(true);
            One<ARSession>(false);
            One<ARInputManager>(true);
            var origin = One<XROrigin>(true);
            var camera = One<Camera>(true);
#pragma warning disable CS0618
            Require(One<ARPoseDriver>(true).gameObject == camera.gameObject, "Camera pose driver missing.");
#pragma warning restore CS0618
            Require(camera.CompareTag("MainCamera") && origin.Camera == camera &&
                camera.transform.IsChildOf(origin.transform) &&
                One<ARCameraManager>(false).gameObject == camera.gameObject &&
                One<ARCameraBackground>(false).gameObject == camera.gameObject,
                "XR Origin must reference its tagged AR camera.");
            var planes = One<ARPlaneManager>(false);
            Require(planes.requestedDetectionMode == PlaneDetectionMode.Horizontal &&
                planes.gameObject == origin.gameObject && One<ARRaycastManager>(false).gameObject == origin.gameObject &&
                One<ARAnchorManager>(false).gameObject == origin.gameObject,
                "XR Origin requires horizontal plane detection and raycast and anchor managers.");
        }

        [MenuItem("Pulse Arena/Build Android Debug APK")]
        public static void BuildDebug()
        {
            Configure();
            Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
            bool bundle = EditorUserBuildSettings.buildAppBundle;
            bool export = EditorUserBuildSettings.exportAsGoogleAndroidProject;
            bool custom = PlayerSettings.Android.useCustomKeystore;
            try
            {
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
                PlayerSettings.Android.useCustomKeystore = false;
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { ScenePath },
                    locationPathName = ApkPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.Development
                });
                Require(report.summary.result == BuildResult.Succeeded && File.Exists(ApkPath) &&
                    new FileInfo(ApkPath).Length > 0, $"Android build failed. See the Unity log for {report.summary.totalErrors} errors.");
                Debug.Log($"Built Pulse Arena debug APK at {Path.GetFullPath(ApkPath)}.");
            }
            finally
            {
                EditorUserBuildSettings.buildAppBundle = bundle;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = export;
                PlayerSettings.Android.useCustomKeystore = custom;
            }
        }

        static void Require(bool condition, string error)
        {
            if (!condition)
                throw new BuildFailedException(error);
        }
    }
}
