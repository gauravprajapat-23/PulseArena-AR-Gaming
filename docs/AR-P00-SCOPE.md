# G0 · Real-world AR game scope

19 December 2026 · AR-P00-01 · Working name **Pulse Arena AR**

The owner requested AR-P00 and real-world AR gameplay in the existing private repository. This establishes the Android-first design below for engineering. The specific device models, test surface, interaction sizes and local prototype choices are engineering decisions. Branding, age rating and any commercial release remain open.

## What happens in the room

A player stands or sits in a cleared private room and points a phone at a textured tabletop. The game shows a placement ring when tracking finds a steady, upward-facing surface. The player confirms placement. A luminous prism rises above that physical spot. As the phone turns, the prism stays in the room. The player aims at it and taps Pulse. After a hit, the next prism appears a short distance from the first. The goal is to score as many hits as possible in 60 seconds.

A valid AR round needs the live rear-camera view, tracked position and rotation, a real surface hit, a session-local reference and a tracked virtual target. A static camera background or an on-screen animation alone cannot pass the AR gate. Only generated geometry accepts hits. No face or body recognition, GPS, recordings or physical contact are needed. The first room is the player's actual room. Lighting, tracking and the surface affect play.

## First milestone

- Use a device-supported AR session and a horizontal surface. Reject distant, tilted, unstable and missing poses. A local anchor holds placement for this session. Any reference-space reset invalidates placement.
- Position a virtual target above the reference. Resolve the pulse against its three-dimensional bounds, with a rotating phone and a stationary player. A miss earns nothing. Each target scores once.
- Stop input and freeze the clock on tracking loss, long gaps, visibility changes or a manual pause. Confirm the play area before resuming. End the session and release the camera on exit.
- Use guest play and local rules. Do not upload room data. Initial platform setup or AR service updates may require a connection. Verify offline play separately after setup.
- The included browser experiment exercises these ideas. G1 still requires the native Unity player on physical Android hardware.

## First local multiplayer release

Two to four players in the same private space face a shared **virtual** reactor. Each phone uses the same known-size physical reference for initial alignment. The lobby shows readiness and tracking separately. The host publishes a session ID, reference revision, target offsets, game clock and scores over local Wi-Fi. Each phone converts those offsets into its own AR space. Reject mismatched revisions and duplicate events. If the reference moves, pause and realign every phone. A room code identifies a session and cannot align two spatial coordinate systems.

Keep solo Target Lab, Drone Defense, Core Guardian and local Pulse Duel, Arena Circuit and Team Reactor in the first release. Defer internet rooms, accounts, store purchases, eight-player modes, cloud mapping, iOS and global rankings to their tracked phases. The production target is phone-only solo play. A printed calibration card is allowed for early shared-room tests.

## Acceptance boundaries

The browser exercise measures interaction feasibility. A Unity build, tested tracking, thermal data and multiplayer agreement each need separate evidence. A field test must record unsupported and failed attempts. Privacy and safety features reduce risk, and players still need to check their surroundings. Use a clear private area, stay in place during play and stop before repositioning.
