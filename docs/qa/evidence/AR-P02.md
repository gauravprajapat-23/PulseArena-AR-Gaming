# AR-P02 · Target Lab host run 01

**19 December 2026 · Eight tasks host verified · Android and physical acceptance pending**

Base revision [be8d2eb](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/be8d2ebeae6f2b5cdf24b1c922c4946a59c91e20). Find the implementation revision with `git log --diff-filter=A -1 --format=%H -- docs/qa/evidence/AR-P02.md`. The [tracker](../../../DEVELOPMENT_TRACKER.md) retains the G1 dependency for device acceptance.

## Results

| Checks | Passed | Observations |
| --- | ---: | --- |
| [Domain](../../../unity/Assets/PulseArena/Tests/Editor/LabRoundTests.cs) | 19 | Invalid events and repeated IDs leave totals unchanged. A nine-pulse fixture replayed to eight hits, 1,175 points, best streak six, 180 XP and 18 local credits. Seeds repeated across five clearances. |
| [AR provider](../../../tests/host/RoomProviderTests.cs) | 21 | Synthetic plane boundaries, anchor offsets, drift, stale frames, camera revocation and thermal interruption. |
| [Local store](../../../tests/host/ResultStoreTests.cs) | 5 | Reopened files, concurrent save requests, interrupted temporary files, checksum failure and conflicting duplicates. Eight concurrent writers produced one committed record. |
| [Controller and HUD](../../../tests/host/OfflineLabTests.cs) | 7 | Three consecutive simulated rounds, fresh IDs, same-seed replay, restart, pause, lost tracking, save retry and logical control bounds at three screen sizes. |
| [Trial logger](../../../tests/host/TrialLogTests.cs) | 3 | Frame statistics, reset across rounds, release logging disabled. |
| Python | 11 | Synthetic ADB reports and local server helpers. No phone interaction. |
| JavaScript | 15 | Browser rules and session simulations. |

**Total: 81 tests passed.** The runtime reference compilation also passed with zero C# errors across eight files. Repository checks covered 79 task dependencies, 22 Unity asset GUIDs, internal links and toolchain pins.

## Host procedure

Linux x86-64, Roslyn C# 9, CoreCLR 10.0.11 and NUnitLite 3.14.0. The runner compiled the files linked in [PulseArena.Host.csproj](../../../tests/host/PulseArena.Host.csproj) and invoked the entry point directly. A process-local Linux seccomp filter denied creation of IPv4 and IPv6 sockets. Both denials were checked before running the 55 C# tests. The Python loopback and browser suites ran separately.

The test host uses the actual rules, controller, HUD logic, AR provider, receipt store and temporary local files. Unity services, graphics, camera poses, AR tracking, player preferences and GUI dispatch are simulated. A separate managed compilation used Unity 6000.3.30f1 engine and Mono API references plus the XR package assemblies described in [G1](G1.md). It excludes shader compilation and full Editor package processing.

To reproduce on a machine with the .NET 8 SDK, restore the test dependencies once, disconnect networking for the C# run, then execute the remaining checks separately with loopback available. The SDK command below is the normal entry point. This host used the direct Roslyn runner described above.

~~~powershell
dotnet restore tests/host/PulseArena.Host.csproj
dotnet run --no-restore --project tests/host -- --noresult --workers=0
py -3 tools/verify_baseline.py
py -3 -m unittest discover -s tests -v
node --test tests/rules.test.mjs tests/session.test.mjs
~~~

## Pending physical verification

After [native setup](../../../unity/SETUP.md) and [G1](../ANDROID_TRIAL.md), enable airplane mode on a supported handset with AR services already installed. Keep Wi-Fi off. In a clear private space place the course, verify the guide stays inside the tracked area, land a hit, pause and recalibrate. Check contrast, reduced motion, readable controls and input at the screen edges. Finish, repeat the course, force-close after a save and reopen offline. Confirm the last result appears once, the same course can be selected and a new round starts at zero. Record phone, build, OS, tracking and measured performance in a [new record](../RECORD.md). These checks were held by request. G2 also requires the other solo modes.
