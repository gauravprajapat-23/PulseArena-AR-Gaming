# AR-P10B · Encrypted rooms and LAN latency

**21 December 2026 · Host verification passed · Physical G3 and release G5 remain open**

[AR-P10 on main](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/f397cba7a0eeb66ec0c15694dba8c9e0c3c9e03b) is the comparison point. The private branch `development/ar-p10b` carries [source review 0.1.0-rc.2](../../release/candidate-rc2.json). Android builds and physical trials remain pending. No CI, signing, deployment or distribution was run.

## 01–02 · Transport and room setup

- [TCP transport](../../../unity/Assets/PulseArena/Runtime/Lan/LanTransport.cs) runs TLS through SslStream. It checks negotiated encryption, integrity and TLS 1.2 or newer before exposing a connection. Each room has a fresh self-signed RSA certificate. Clients pin the first 128 bits of its SHA-256 fingerprint on both connections. Room code proofs, tickets, scores and inputs travel inside TLS. No fallback to cleartext.
- The [room setup](../../../unity/LAN.md) presents the public fingerprint as eight groups. Verify it in person even after pasting an invitation. The six-digit code still controls entry. A player who trusts a substituted invitation without checking the fingerprint can select the wrong host. Clipboard history can retain the address, code and fingerprint. The private key and ticket are never copied into the invitation.
- Discovery uses PA4 over UDP and returns an address candidate only. Discovery metadata, IP addresses, traffic size and timing remain observable. The PA3 game message format is carried inside TLS. Old clients are incompatible. The game keeps the original pin through rejoin and discards it on leave.
- Key generation runs off the game loop. Cancelling preparation discards the result without opening a listener. TLS setup is asynchronous with a five-second transport deadline and bounded socket, event and output queues. Unsupported providers fail closed. The Unity path uses the bundled Mono.Security certificate builder and an in-memory key import. The [linker rules](../../../unity/Assets/PulseArena/Runtime/Lan/link.xml) retain the provider types.
- The first loopback run failed 23 of 29 cases because the host also ran the client-side certificate check. Restricting that callback to clients restored all 29. The [transport tests](../../../tests/host/LanTransportTests.cs) exercise TLS framing, pin substitution, rejected plaintext, invalid frames and backpressure. [Room tests](../../../tests/host/LanRoomSocketTests.cs) cover a different certificate during rejoin and recovery on the original host.

## 03 · Validated response timing

The [paired transport](../../../unity/Assets/PulseArena/Runtime/Lan/RedundantLanTransport.cs) binds two connections with a fresh client-generated nonce inside TLS. Both send the same ordered frames. The first copy at each position is delivered immediately and the later copy is checked and discarded. A disagreement, excessive skew or a failed connection closes the pair. Rejoin requires two fresh connections. The server remains authoritative. No predicted score counts toward the timing result.

[Simulation](../../../tests/host/LanImpairmentTests.cs) uses the original 20 ms polling interval, 20–80 ms one-way delays and a 120 ms penalty on every fifth physical transmission in the retry cases. Each stream preserves order. Every cell uses nearest-rank p95 across 100 hits per mode, timed from the originating player's input through receipt of the validated score. The test checks the host and client applied updates on the delivery ticks.

| Mode | Players | Original clean | Original retry | Paired clean | Paired retry |
| --- | ---: | ---: | ---: | ---: | ---: |
| Duel, Circuit, Reactor individually | 2 | 140 ms | 140 ms | 80 ms | 100 ms |
| Circuit, Reactor individually | 3 | 140 ms | 220 ms | 120 ms | 120 ms |
| Circuit, Reactor individually | 4 | 140 ms | 160 ms | 120 ms | 140 ms |

All 1,400 single-stream and 1,400 paired confirmations arrived. Another 4,000 confirmations swept every starting offset in the 20-send pattern for three-player Circuit and Reactor. Worst p95 was 140 ms for each. The paired runs enforce the original **below 200 ms** target. The deterministic schedule gives adjacent transmissions different delays. Shared radio stalls may delay both copies together. The model excludes TLS processing time, Wi-Fi contention, thermal effects and handset scheduling.

## 04 · Regression and remaining evidence

Debian Linux, Roslyn 4.10, C# 9, .NET 8.0.11, NUnitLite 3.14, synthetic XR, loopback sockets and Chromium. Use the [host commands](../../../README.md) and [source verification](../../release/RELEASE_NOTES.md).

- 336 C# tests passed with zero skipped, including the 20-match sequence. A separate 29-test run exercised the Unity identity path with Unity's Mono.Security.dll on the .NET host. This verifies certificate creation and TLS interoperability on the host. It leaves Unity import, code stripping and native runtime behavior open.
- 42 Python tests, 15 JavaScript tests, 240 browser layouts, six preview captures, two artwork exports and 11 managed billing assertions passed. The managed compiles covered 33 runtime sources and 35 sources including optional adapters and profiling.
- To repeat the provider-specific host run, point `UnityMonoSecurityPath` at the editor's local Mono.Security.dll. The DLL stays outside the repository.

~~~powershell
dotnet run --project tests/host -p:UnityMonoSecurityPath="$env:UnityMonoSecurityPath" -- --noresult --workers=0 --where="class =~ /LanTransport|LanRoomSocket/"
~~~

The next [device matrix](../DEVICE_REGRESSION.md) must check fresh room setup, rejected mismatches, encrypted rejoin, loss of either connection, clipboard handling and discovery exposure. Measure at least 100 validated echoes per condition on both a router and hotspot. Compare bandwidth, battery and heat with the baseline. Each visitor now uses two sockets and sends two copies of each game frame. Preserve the [release hold](../../release/G5_REVIEW.md) until the device and security reviews are complete.
