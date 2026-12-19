# Native Android build baseline

AR-P00-03 · 19 December 2026

These starter files pin the direct dependencies for AR-P01. The Unity editor has not generated Assets, scenes, player settings or a resolution lock yet. The Android JSON is a reference for setup and validation. Unity does not automatically apply it.

| Component | Pin / choice | Basis |
| --- | --- | --- |
| Unity 6.3 LTS | 6000.3.30f1 | [Editor release and Android support](https://unity.com/releases/editor/whats-new/6000.3.30f1) |
| AR Foundation | 6.3.5 | [Unity 6.3 package list](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.arfoundation.html) |
| Google ARCore XR Plugin | 6.3.5 | [Unity 6.3 provider list](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.arcore.html) |
| Universal Render Pipeline | 17.3.0 | [URP 17.3](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.3/changelog/CHANGELOG.html) |
| Android toolchain | Build Tools 36.0.0, command-line tools 21.0, platform-tools 37.0.1, NDK r27c (27.2.12479018), OpenJDK 17 | [Unity 6.3 supported dependencies](https://docs.unity3d.com/6000.3/Documentation/Manual/android-supported-dependency-versions.html) |
| Android application | ARM64, IL2CPP, OpenGLES3, minimum API 26, compile and target API 36 | Engineering baseline for the device trial. Recheck store requirements before distribution. |

## AR-P01 setup

1. Install the pinned editor with Android Build Support and its SDK, NDK and OpenJDK modules. Install Android platform 36. Match [ProjectVersion.txt](ProjectSettings/ProjectVersion.txt) and [android-baseline.json](android-baseline.json).
2. Create a Universal 3D project in a temporary folder. Bring the generated Assets, ProjectSettings and template dependencies into this directory, retaining the three [manifest](Packages/manifest.json) pins. Commit the generated package lock only after successful resolution. Record any editor-mandated package overrides as a separate reviewable change.
3. Switch the build profile to Android. Apply the Android baseline. Enable XR Plug-in Management for Android, then ARCore with AR Required. Set up AR Session, XR Origin (Mobile AR), AR camera manager/background, tracked pose driver, AR plane, raycast and anchor managers. Configure the URP renderer with the AR background renderer feature. Run project validation.
4. Reference coordinates use metres. Perform a tracked plane hit and explicitly confirm placement. Maintain an anchor parent for all game objects. Keep overlay controls separate from game input. Monitor session, tracking, interruption and app lifecycle.
5. Verify [Google's ARCore setup](https://developers.google.com/ar/develop/unity-arf/enable-arcore) and open a real Android build on a certified phone. The [test gates](../docs/qa/GATES.md) specify required evidence. Record the resolved dependencies and editor log before closing AR-P01-01.
