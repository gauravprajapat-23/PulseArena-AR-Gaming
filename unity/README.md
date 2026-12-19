# Native Android build baseline

AR-P00-03 and AR-P01 · 19 December 2026

Open this directory as a Unity project. Follow [the Android setup guide](SETUP.md) to generate the scene and build a development APK. The project includes the runtime, tests, shader, player settings, package manifest and Editor setup. The first licensed Editor run must still resolve packages, generate the lock and validate the Android build.

| Component | Pin / choice | Basis |
| --- | --- | --- |
| Unity 6.3 LTS | 6000.3.30f1 | [Editor release and Android support](https://unity.com/releases/editor/whats-new/6000.3.30f1) |
| AR Foundation | 6.3.5 | [Unity 6.3 package list](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.arfoundation.html) |
| Google ARCore XR Plugin | 6.3.5 | [Unity 6.3 provider list](https://docs.unity3d.com/6000.3/Documentation/Manual/com.unity.xr.arcore.html) |
| Universal Render Pipeline | 17.3.0 | [URP 17.3](https://docs.unity3d.com/Packages/com.unity.render-pipelines.universal@17.3/changelog/CHANGELOG.html) |
| Android toolchain | Build Tools 36.0.0, command-line tools 21.0, platform-tools 37.0.1, NDK r27c (27.2.12479018), OpenJDK 17 | [Unity 6.3 supported dependencies](https://docs.unity3d.com/6000.3/Documentation/Manual/android-supported-dependency-versions.html) |
| Android application | ARM64, IL2CPP, OpenGLES3, minimum API 26, compile and target API 36 | Engineering baseline for the device trial. Recheck store requirements before distribution. |

## How the game uses a real room

1. [Android setup](Assets/Editor/AndroidSetup.cs) creates a mobile XR Origin, AR session, tracked camera, rendering pipeline, horizontal plane detection, raycasts and anchor management. A [Gradle manifest check](Assets/Editor/GeneratedManifestCheck.cs) runs after the ARCore package configures Android.
2. [Target Lab](Assets/PulseArena/Runtime/TargetLab.cs) starts on a safety screen. [RoomProvider](Assets/PulseArena/Runtime/AR/RoomProvider.cs) checks support, installation and camera permission before starting the rear camera. The [HUD](Assets/PulseArena/Runtime/LabHud.cs) provides retry, settings and exit controls.
3. The centre ray must land inside a tracked upward plane 0.65–2.25 m away. Holding within 4 cm on the same plane for 350 ms enables **Place**. The game waits for a tracked local AR anchor. A failed anchor request sends the player back to scanning.
4. [ArenaArt](Assets/PulseArena/Runtime/ArenaArt.cs) positions a mesh and guide rings relative to the anchor. [LabRound](Assets/PulseArena/Runtime/Rules/LabRound.cs) tests camera rays against a 7.4 cm target radius. Hits advance the target across eight slots. Pulse and direct taps share one target ID, energy pool and cooldown.
5. A stale camera feed, lost tracking, anchor displacement above 15 cm, phone displacement above 45 cm from placement, a frame gap above 500 ms or severe thermal state interrupts play. Returning requires checking the area and placing again. These thresholds are prototype choices. They cannot detect hazards or measure absolute room drift.

The [ARCore setup reference](https://developers.google.com/ar/develop/unity-arf/enable-arcore), [physical trial](../docs/qa/ANDROID_TRIAL.md) and [G1 evidence](../docs/qa/evidence/G1.md) describe the remaining validation. Check the exact device variant before testing. Camera images and room coordinates stay out of the trial log.
