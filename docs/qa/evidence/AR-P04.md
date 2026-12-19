# AR-P04 · Private LAN rooms

**19 December 2026 · Host verification passed · G3 remains open**

Based on [74dd772](https://github.com/gauravprajapat-23/PulseArena-AR-Gaming/commit/74dd772d8d6aa9b637cb440c34218b313a893b9f). Find the tested change with `git log --diff-filter=A -1 --format=%H -- docs/qa/evidence/AR-P04.md`. See the [tracker](../../../DEVELOPMENT_TRACKER.md) and [LAN Sprint instructions](../../../unity/LAN.md).

## Coverage

| Task | Host evidence |
| --- | --- |
| 01 · Transport | [TCP tests](../../../tests/host/LanTransportTests.cs) exercised private numeric addresses, byte fragmentation, joined frames, ordered delivery, queue limits, invalid frames, listener release and peer isolation. [Protocol tests](../../../tests/host/LanProtocolTests.cs) checked versions, malformed fields and impossible snapshots. |
| 02 · Join | [Socket tests](../../../tests/host/LanRoomSocketTests.cs) ran a host with one, two or three peers over real IPv4 loopback. Wrong code and a fifth seat were rejected. |
| 03 · Discovery | [UDP tests](../../../tests/host/LanDiscoveryTests.cs) covered query and reply, version, port and challenge checks, deduplication, expiry and rate limits. Direct TCP join worked independently of discovery. Router broadcast, hotspot behavior and mobile text entry remain pending. |
| 04 · Lobby | [Controller tests](../../../tests/host/OfflineLabTests.cs) exercised host and peer controls using loopback rooms injected after opening the LAN menu. Synthetic AR placement and a separate Ready action gate host start. Loss of focus or tracking clears placement and releases the camera. |
| 05 · Authority | The host accepted one award per contested target. Tests checked score only after host confirmation, duplicate sequence, wrong round, cooldown, countdown, final state and reset. |
| 06 · Recovery | Disconnect cleared eligibility. Same-room rejoin preserved the seat and points. Tests covered duplicate admission, incorrect ticket proof, expiry, different session with the same code, graceful exit and silent host failure. |
| 07 · Review | Inspected the application message schemas and socket boundaries below. Tests rejected unknown links, invalid commands and reused join proofs. Flood limits and admission cooldown passed. |
| 08 · Network scenarios | [Deterministic simulations](../../../tests/host/LanImpairmentTests.cs) exercised 2, 3 and 4 seats through delayed delivery, retries, duplicate hits, old snapshots, peer loss, rejoin and host loss. Physical multi-device verification remains pending. |

## Run and interpretation

Linux x86-64, Roslyn C# 9, CoreCLR 10.0.11 and NUnitLite 3.14.0. Compiled the sources listed by [the host project](../../../tests/host/PulseArena.Host.csproj) and invoked its entry point directly with `--noresult --workers=0`. The host process used loopback sockets for real traffic. Tests simulated Unity lifecycle, camera, tracking, rendering and input. The simulated network used an in-memory transport.

- 115 C# cases passed. These include 6 transport, 4 discovery, 17 protocol, 6 socket session, 6 impaired network and 2 LAN controller cases plus the 74 earlier cases.
- 11 Python and 15 JavaScript regressions passed. Total across suites was 141.
- All 18 runtime sources compiled with zero errors against managed Unity and XR references using the [G1 approach](G1.md). Editor scripts, IL2CPP, package import, shader processing and Android packaging are outside this check.

Repeat with the [repository commands](../../../README.md), allowing IPv4 loopback. The standard developer command uses the .NET 8 SDK. Keep the [offline solo test](AR-P03.md) separate when blocking sockets.

The scenario advances by 20 ms per tick with 20–80 ms one-way delay. Every fifth application frame incurs a simulated lost first transmission and 120 ms retry delay. Later deliveries preserve stream order.

| Seats including host | First hit to all views in simulated time | Simulated retries through that observation | Outcome |
| --- | ---: | ---: | --- |
| 2 | 120 ms | 7 of 39 frames | Converged |
| 3 | 220 ms | 15 of 79 frames | Converged |
| 4 | 240 ms | 25 of 128 frames | Converged |

These are single first-hit observations under a fixed impairment schedule. They measure convergence to every view. The [G3 latency target](../GATES.md) measures p95 validated echo at the originating handset. No device performance conclusion follows from these samples.

## Security and privacy review

- [Discovery](../../../unity/Assets/PulseArena/Runtime/Lan/LanDiscovery.cs) carries the protocol tag, game port and per-query identifier. The IP comes from the datagram source. The host responds on its selected subnet. Discovery stops when play starts. Search runs at most once per second with a 16-result cap, 3.5-second expiry and at most 16 replies per host per second.
- [Transport](../../../unity/Assets/PulseArena/Runtime/Lan/LanTransport.cs) uses nonblocking IPv4 TCP, a two-byte big-endian size and 1–1,024 printable ASCII bytes per frame. It limits links to eight including handshakes and queues to 32 outgoing frames per link. Runtime entry fields exclude loopback. Private addressing alone does not authenticate peers.
- [PA1](../../../unity/Assets/PulseArena/Runtime/Lan/LanProtocol.cs) uses a fresh random session and connection challenge. Join proves knowledge of the code or a seat ticket with the standard HMAC-SHA256 library. The host sends a random resume ticket to the admitted peer. Only the assigned link can act for that seat. Eight invalid proofs trigger a 15-second admission cooldown. A link exceeding 24 requests in its one-second window is dropped.
- [Room state](../../../unity/Assets/PulseArena/Runtime/Lan/LanRoom.cs) accepts sequence-numbered placement, ready, hit, heartbeat and leave commands bound to the connection. Snapshots include the session, revision, round, phase, time left, target number and four state/score pairs. Updates are sent on changes or every 200 ms while polling. Idle peers send heartbeats every 750 ms. Four seconds of silence ends a live connection.
- No camera buffers, room poses, geometry, names, device identifiers or free-form chat are serialized. The client determines local tracking and ray intersection. The host enforces event eligibility and scoring but trusts those client declarations. There is no independent optical validation, encrypted channel or verified identity. A short code and exposed ticket are unsuitable on untrusted networks. Use only for private casual play. Network observers can see addresses and traffic. No LAN scores, codes or tickets are written to the solo store.

## Pending device matrix

1. After Android builds resume, verify the merged manifest, socket access and denial handling on the pinned target. Check that solo mode needs no network and that app traffic stays on the intended interface. Record build and model details using the [run template](../RECORD.md).
2. Run 2, 3 and 4 actual handsets on both an isolated router and a private hotspot with WAN disconnected. Test discovery, blocked broadcast with manual entry, incorrect code, full lobby, placement, start, contested hits, results and rematch.
3. Repeat under controlled delay and loss. Measure at least 100 input-to-validated-echo samples per scenario on the originating phone. Record p95 against the 200 ms target, convergence and 10-minute frame rate. Verify recovery before and after expiry, backgrounding, host exit and abrupt host shutdown.
4. Check camera release and re-placement during interruption. Keep imagery, addresses, codes and tickets out of evidence. AR-P05 must separately measure common-reference alignment and drift. G1, G2 and G3 stay open.
