# Native Android build baseline

AR-P00-03 through AR-P07 · 20 December 2026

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
2. [Target Lab](Assets/PulseArena/Runtime/TargetLab.cs) opens [guest setup and Home](Assets/PulseArena/Runtime/ArenaShell.cs). Choose **Play Solo → Target Lab** after setup and safety confirmation. [RoomProvider](Assets/PulseArena/Runtime/AR/RoomProvider.cs) checks support, installation and camera permission before starting the rear camera. The [HUD](Assets/PulseArena/Runtime/LabHud.cs) provides retry, settings and exit controls.
3. The centre ray must land inside a tracked upward plane 0.65–2.25 m away. Hold within 4 cm on the same plane for 350 ms. Placement requires at least 18 cm to the nearest tracked edge. The anchor must independently meet this threshold. The game waits for a tracked local AR anchor. A failed anchor request sends the player back to scanning.
4. [ArenaArt](Assets/PulseArena/Runtime/ArenaArt.cs) positions a mesh and guide rings relative to the anchor. [LabRound](Assets/PulseArena/Runtime/Rules/LabRound.cs) tests camera rays against the 9.3 cm outer orbit in Target Lab and LAN Sprint. Shared marker modes retain the 7.4 cm radius. The first slot is centred. A match seed shuffles the other seven. The course keeps the full 10.5 cm guide ring within the measured radius after a 3 cm inset, capped at 30 cm. A shrinking boundary that leaves less than 1 cm of margin interrupts play. Pulse and direct taps share one target ID, energy pool and cooldown.
5. A stale camera feed, lost tracking, anchor displacement above 15 cm, phone displacement above 45 cm from placement, a frame gap above 500 ms or severe thermal state interrupts play. Returning requires checking the area and placing again. These thresholds are prototype choices. They cannot detect hazards or measure absolute room drift.

The same scene includes [Drone Defense, Guided defense and Core Guardian](DEFENSE.md). The two defense modes use their own persistent result directories. The debug three-round G1 collector remains specific to Target Lab.

[LAN Sprint](LAN.md) runs in this scene under **Play Together**. It adds private TCP rooms, optional UDP discovery and a host-controlled score. Each participant uses a separate local anchor. The [host evidence](../docs/qa/evidence/AR-P04.md) covers loopback and simulated delays.

[Shared tabletop modes](SHARED_AR.md) add manual common-reference calibration, synchronized match revisions, a two-player gate duel, a three-round circuit and cooperative reactor defense. See the [AR-P05 report](../docs/qa/evidence/AR-P05.md) for simulation limits.

See [local progression](PROGRESSION.md) for guest migration, daily and lifetime claims, cosmetic unlocks, recovery and privacy controls.

## Target Lab scoring and replay

[LabRound](Assets/PulseArena/Runtime/Rules/LabRound.cs) accepts only the active solo guest, current match and current target with an unused positive event ID. Each accepted pulse consumes 10 energy. A 400 ms cooldown applies. After 1.5 seconds without firing, energy regenerates at 15 per second up to 100. A miss resets the streak. Hits award 100, 125, 150, 175 and then 200 points. Completion folds the accepted inputs into an immutable receipt. Cancellation earns nothing.

[ResultStore](Assets/PulseArena/Runtime/Rules/ResultStore.cs) writes one versioned file per completed match in the app’s persistent target-lab directory. The file contains an ordering number, local match ID, seed, score, counts, best streak, XP, credits and checksum. A same-directory rename publishes a flushed record. Idempotent retries preserve the original. A damaged newest record triggers a warning and the reader tries earlier records. The checksum detects accidental corruption. It cannot establish online authority.

The provisional local receipt awards 100 XP plus 10 per hit and 10 credits plus one per hit. No wallet, online balance or purchase is involved. Replaying reuses the seed and creates a fresh match ID. Room coordinates, images and the event list are never saved in the result.

The [ARCore setup reference](https://developers.google.com/ar/develop/unity-arf/enable-arcore), [physical trial](../docs/qa/ANDROID_TRIAL.md) and [G1 evidence](../docs/qa/evidence/G1.md) describe the remaining validation. Check the exact device variant before testing. Camera images and room coordinates stay out of the trial log.
