# Target Lab on Android

Open this `unity` directory in **Unity 6000.3.30f1** with an activated Editor, Android Build Support, SDK, NDK and OpenJDK. Install Android platform 36. The [Android baseline](android-baseline.json) lists the toolchain versions. Allow network access during initial package resolution and Gradle setup.

## First build in the Editor

1. In **File → Build Profiles**, switch the active platform to **Android**. Keep **Player → Active Input Handling** set to **Input Manager (Old)**. If the Input System package asks to switch backends, decline. Restart Unity after any backend change.
2. Select **Pulse Arena → Configure Android**. This creates and opens `Assets/PulseArenaGenerated/TargetLab.unity` the first time. Later runs validate the saved scene and keep existing objects. Save any edits before running setup.
3. Review **Project Settings → XR Plug-in Management → Project Validation** for Android. Check ARCore is the sole Android loader and AR is Required. Run the EditMode tests in **Window → General → Test Runner**.
4. Select **Pulse Arena → Build Android Debug APK**. This runs setup again, builds only Target Lab with development settings, and checks the build result and APK. Find the file at `Builds/Android/PulseArena-AR-P01.apk` under this directory.
5. Follow the [physical Android trial](../docs/qa/ANDROID_TRIAL.md) on a certified phone. Keep the generated package lock, Editor log, test XML, build identifier and observations with the evidence for that revision. Review any generated settings and asset changes before committing them. Keep signing material, APKs and device logs out of Git.

## Batch mode on Windows

Close the project in Unity first. Run these PowerShell commands from the repository root. Adjust the executable path for your Unity Hub installation. Each command waits for Unity to exit. Keep the test process free of `-quit` so the test runner can finish.

```powershell
$editor = "C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe"
$project = (Resolve-Path ./unity).Path
$logs = (New-Item -ItemType Directory -Force "$project/Logs").FullName
$common = @("-batchmode", "-projectPath", $project, "-buildTarget", "Android")

& $editor @common -quit -executeMethod PulseArena.Editor.AndroidSetup.Configure -logFile "$logs/setup.log" | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Setup failed. See $logs/setup.log" }

& $editor @common -runTests -testPlatform EditMode -testResults "$logs/editmode.xml" -logFile "$logs/tests.log" | Out-Host
if ($LASTEXITCODE -ne 0) { throw "EditMode tests failed. See $logs/tests.log" }
$run = ([xml](Get-Content -Raw "$logs/editmode.xml")).'test-run'
if ($run.result -ne "Passed" -or [int]$run.passed -lt 1) { throw "Check $logs/editmode.xml" }

& $editor @common -quit -executeMethod PulseArena.Editor.AndroidSetup.BuildDebug -logFile "$logs/build.log" | Out-Host
if ($LASTEXITCODE -ne 0) { throw "Android build failed. See $logs/build.log" }
```

## What setup controls

- The Android identifier is `com.gamingworld.pulsearena`. This landscape build uses ARM64, IL2CPP, OpenGLES3, minimum API 26 and target API 36. The game requests 30 frames per second.
- The generated URP asset becomes the graphics default across quality levels. Setup clears per-quality rendering overrides. The mobile renderer includes the AR background feature. AR Foundation 6.3.5 supports URP 17 Render Graph directly.
- XR initializes the ARCore loader on startup with optional depth. The AR session, camera manager, camera background, horizontal plane detection, raycast and anchor managers begin disabled. The game controls activation after permission and availability checks.
- IMGUI and touch handling use the legacy input backend. AR Foundation also depends on the Input System package. The pinned AR Foundation version supplies the deprecated `ARPoseDriver` for device poses. XR Origin may suggest adding a Tracked Pose Driver. Keep just one pose driver on the AR camera.
- The ARCore build processor adds camera permission, the required AR hardware and service declarations, and `unityplayer.SkipPermissionsDialog=true`. The [manifest check](Assets/Editor/GeneratedManifestCheck.cs) rejects a Gradle project missing any of those settings.

If configuration reports a scene mismatch, repair the saved scene or back it up outside `Assets` with its meta file and rerun setup. Check [AndroidSetup.cs](Assets/Editor/AndroidSetup.cs) for the component checks. A successful host build or Editor test cannot establish real camera output, spatial lock, thermal behavior or a G1 pass.
