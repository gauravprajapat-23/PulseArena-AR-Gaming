# Shared tabletop play

Choose **Play Together → Create room**. Pick a mode before opening the room. All players need the same secure room version (PA4 discovery) on a trusted private network. Follow the [private room instructions](LAN.md) for discovery, manual entry and reconnect. The marker modes use a single physical table.

| Mode | Players | Goal |
| --- | ---: | --- |
| Pulse Duel | 2 | Tag virtual gates for 90 seconds. High score wins. Equal scores draw. |
| Arena Circuit | 2–4 | Clear triangle, square and hexagon sequences in three 30-second rounds. Points carry over. Each transition invalidates the previous target. |
| Team Reactor | 2–4 | Tag four drones per wave for five waves within 90 seconds. An unblocked drone attack after three seconds costs 10 of 100 integrity and a new drone appears. Clear 20 drones before time or integrity runs out. |
| LAN Sprint | 2–4 | Keep the original 60-second race with independent table placements. No print required. |

In Team Reactor, open **Teams** before tapping Ready to choose Sun or Tide. Switching may swap two unready players to keep the squads balanced. Both squads protect one reactor. The host can use **Auto balance** when all players are connected and nobody is ready. Each wave has one shared **Guard** charge. The first accepted use blocks the next impact in that wave.

## Prepare the table

1. With everyone's consent, print [SharedMarker.svg](SharedMarker.svg) once on A4 at **100%**. Disable page fitting. Measure from the centre of O to F and O to R. Both distances must be 120 mm. Alternatively, draw those three labelled centres with a ruler at the same scale and orientation.
2. Keep the sheet flat on a clear, textured table. Leave at least 30 cm of clear surface around O. Keep the same sheet still for the entire round. Each player needs a stationary, unobstructed view of the table. Aim only at the table and virtual objects.
3. Each adult selects **I’m 18+ · Scan table**. Stay 0.65–2 m from the reference. Gently rotate the phone to centre the reticle on the black dot inside the circle. Hold still until **Mark O** becomes available.
4. Repeat for the triangle **F**, the square **R**, then **O again**. Use the printed letters even if you are on the opposite side. F and R are reference samples only; the arena can be placed only at the final O with all clearance, tracking and fit checks. Return to O to check that the reference stayed stable. If the fit fails, check the print size, lighting and dot order. Pause and retry if needed.
5. Check the same reference number and each player's fit and readiness in the lobby. Fit measures the sampled geometry. It cannot identify the sheet. Confirm everyone used the same one. Tap **Ready** on each phone. P1 selects **Start match**.

## Play and recover

Aim until the brackets lock, then press **Pulse**, or tap the virtual target. Every player has the same 400 ms cooldown and 100-point award. The host awards each objective once, in the order valid hits arrive. A faster connection can help in close races. Reactor scores show each player's contribution. Match results stay in the room.

**Pause** clears your placement and releases the camera. Lost tracking, a stale feed, an app interruption or excessive phone movement can also interrupt you. Scan all four steps and tap **Ready** again. After a connection drop, use **Rejoin** within the 15-second reservation, then repeat calibration. At least two ready players are needed for the shared clock to advance.

**If the paper moves, tap Marker moved immediately.** The game monitors the tracked AR anchor. It does not continuously recognize paper movement. Reporting a move or detecting excess anchor drift changes the reference number, freezes shared play and clears every placement. Everyone remaining must realign and confirm readiness. A rematch also needs a fresh scan.

Only a reference number, fit score and game state are shared for calibration and play. Coordinates, geometry and images stay local. Room traffic uses pinned TLS. Discovery still exposes local network addresses. See the [host report and remaining device checks](../docs/qa/evidence/AR-P05.md).
