# Private rooms and LAN Sprint

Select **LAN Sprint** for the independent placements described below. For **Pulse Duel**, **Arena Circuit** or **Team Reactor**, use the same room setup and then follow [shared calibration](SHARED_AR.md). All participants need the same secure room version (PA4 discovery). Older clients cannot join.

Choose **Play Together** in the native Unity scene. Two to four adults can compete for the same sequence of virtual prisms. Each player stays in one clear spot and places the game on their own textured tabletop. The phones share a target number and scoreboard.

Use a trusted, private IPv4 Wi-Fi network or hotspot that allows devices to communicate. Room messages use two encrypted TLS connections to the same host. Nearby discovery is unencrypted and can reveal your local address. No account or internet service is required by the game protocol. Install the app and required AR services before disconnecting the network from the internet.

## Start a room

1. On one phone, choose **Create room** and select the mode. Tap **Name** to cycle through six room names and **Limit** to set two to four seats. Duel uses two seats. Confirm the address belongs to Wi-Fi or the hotspot. Use **Next interface** or type the phone’s private address if necessary. Tap **Open private room**.
2. Wait for the private host key to be ready. The lobby displays an address, six-digit code and eight groups of four hexadecimal characters. Share these in person and keep any leading zeros. **Copy invite** puts the address, code and public certificate fingerprint on the clipboard. Keep the invitation private. Clipboard history can outlive the room.
3. On the other phones, choose **Join room → Find nearby** and select the host address, or enter it manually. If needed, tap **Via** to change interfaces. Enter the code, choose **Verify host** and enter the 32-character host key. Alternatively, choose **Paste invite** in Join room. Compare all eight groups with the host phone in person before tapping **Connect**. If they differ, go back and ask the host for a new invitation. Discovery cannot verify a host.
4. On each phone, check the surrounding area, choose **I’m 18+ · Scan table**, allow the camera and gently aim at a clear textured surface. Tap **Place** when the ring is stable. After placement is acknowledged, tap **Ready**. The lobby shows placement, readiness, score and time since the last update.
5. Once every occupied seat is ready, P1 can tap **Start sprint**. New players cannot enter a running round.

## Play and recover

- Aim at the prism and press **Pulse**, or tap the prism. The host awards 100 points to the first valid hit it processes for that target. The next target then appears for everyone. Pulses have a 400 ms cooldown. Network delay can favor the host.
- The host runs a 60-second clock. **Pause** releases your camera and clears placement and readiness. Losing tracking, moving too far or leaving the app also interrupts play. Scan, place and ready up again. The clock continues while a player is away. At least two ready players are required to score. The scoreboard marks inactive seats as **out**.
- After a lost connection, tap **Rejoin** within the countdown. The host reserves a disconnected seat for 15 seconds. Rejoin checks the original host key on both connections before resuming. Successful rejoin restores the score and requires fresh placement. Closing the app loses the in-memory ticket. **Leave room** gives up the seat.
- **End room** closes the session for everyone. A silent host failure leads to timeout and expiry. There is no host migration. At the results screen P1 can choose **Rematch**. Connected seats stay in the room. Everyone places again. LAN results are temporary and give no solo rewards.

## If the room is missing

Check that both phones use the same private network and the same game version. Allow local network access when required. Discovery uses UDP 42741. Manual entry bypasses discovery but still requires the code, host key and two TCP connections to port 42740. Guest networks, client isolation and some hotspots block peer traffic. Use another trusted network if necessary. Keep these ports private. After repeated code errors, wait 15 seconds before trying again.

The [Android setup](Assets/Editor/AndroidSetup.cs) enables the internet permission for sockets. The [LAN controller](Assets/PulseArena/Runtime/LanController.cs) starts networking only on a room action. Camera frames, audio, room geometry, coordinates and personal names stay out of game messages. The six-digit code controls admission. A separate certificate fingerprint identifies the host. Reopening a room generates a different key. If secure setup fails, the game refuses the connection. See the [transport review and pending handset tests](../docs/qa/evidence/AR-P10B.md).
