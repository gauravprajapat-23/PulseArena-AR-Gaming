# AR-P09-03 · LAN host regression

20 December 2026 · AR-P08 base `c74b067` · C# 9, .NET 8, NUnitLite, Linux loopback, simulated monotonic time. No Android build, hardware or real Wi-Fi. Run from the repository root with IPv4 loopback available.

~~~powershell
dotnet run --project tests/host -- --noresult --workers=0 --where="class =~ /Lan/"
~~~

The following baseline is retained for comparison. [AR-P10B](evidence/AR-P10B.md) repeats these measurements alongside the new paired transport.

## Failures and fixes

Eight of 29 [impairment tests](../../tests/host/LanImpairmentTests.cs) failed on the original room logic with the new regression cases. The version mismatch, oversized and truncated packet cases already passed. After the [room fixes](../../unity/Assets/PulseArena/Runtime/Lan/LanRoom.cs), all 29 passed.

| Finding | Impact and fix | Retest |
| --- | --- | --- |
| High · stale ready state | On all four modes, replacing the board before a delayed update could reuse the old Ready state without another tap. A peer now clears its local ready intent immediately on placement changes, tracking loss, reset, unready or reconnect. A prior ready snapshot cannot re-enable play. | Four modes block hits after rapid replacement and unready. Play resumes after a waiting state and fresh Ready. |
| High · invalid authoritative transition | A higher message revision could rewind a live round or change a locked roster. Validate phase, time, objective, integrity, block count, roster, squads and individual scores before applying a same-round update. A contradictory snapshot closes the peer session while preserving the last score. | Cases cover phase rollback, clock increase, score reassignment and missing participant. Lobby squad changes, reconnect and rematches still work. |

The full LAN filter passed **76/76** including 4 discovery, 29 impairment, 20 protocol, 16 loopback room and 7 transport tests. Coverage includes malformed data, old versions, duplicate commands, stale snapshots, reconnect deadlines, host departure and silent timeout. PA3 wire fields remain unchanged. Require a trusted private LAN. These checks do not establish the physical validity of another player's placement or hit.

## Timing result and remaining risk

Each entry below uses 100 originating-peer score confirmations per condition, nearest-rank p95. The model polls every 20 ms, injects 20–80 ms one-way delays and in the retry condition adds 120 ms on every fifth transmission while preserving stream order. No thresholds, transport delays or sample sizes changed.

| Mode | Seats | Baseline p95 | Retry p95 | Retry max |
| --- | ---: | ---: | ---: | ---: |
| Duel | 2 | 140 ms | 140 ms | 140 ms |
| Circuit and Reactor, each | 2 | 140 ms | 140 ms | 140 ms |
| Circuit and Reactor, each | 3 | 140 ms | 220 ms | 220 ms |
| Circuit and Reactor, each | 4 | 140 ms | 160 ms | 220 ms |

All 1,400 validated echoes arrived. Instrumentation checks the host emitted the first score snapshot on the scheduled input arrival tick and the originating peer applied it on the return delivery tick. No extra application tick was observed. The [known three-seat retry case](evidence/AR-P05.md) still exceeds the [under-200 ms target](GATES.md). The result is sensitive to the synthetic send order. Keep G3 open and repeat on a router and hotspot under measured loss before drawing conclusions about handset latency. Do not substitute a predicted hit for validated echo timing.
