# Drone Defense and Core Guardian

Choose **Play Solo** from Home. Select a mode, confirm safety, scan the tabletop and press **Place**. Stay seated or standing in a clear private space. Turn the phone gently, tap the virtual target or aim with the reticle and press **Fire**. Pause before repositioning. A tracking interruption freezes the simulation and requires another placement.

## First match

**Guided defense** runs on wave one of Drone Defense. Tap each of the three glowing Mites. Misses do not count. The guide holds enemy attacks until you use **Phase Guard** or choose **Skip**. The round clock continues. Completing the guide starts wave two. Skipping keeps the targets and score already earned. Choose Guided defense again to replay it.

In **Drone Defense**, clear all five waves within 120 seconds. Protect the reactor from the remaining drones at each countdown. The warning appears 1.5 simulation seconds before impact. Each cleared wave gives a two-second break.

| Wave | Enemies | Attack interval |
| --- | --- | --- |
| 1 | Three Prism Mites | 6 s |
| 2 | Two Orbiters and a Mite | 5.5 s |
| 3 | Mite, Relay Sentinel and Orbiter | 5 s |
| 4 | Two stronger Orbiters and a Sentinel | 4.5 s |
| 5 | Two Sentinels and an Orbiter | 4 s |

A Mite needs one hit. Orbiters drift in their lanes and take two hits, increasing to three in wave four. Sentinels display a symbol on their shield. Use **I · Prism** first and **II · Arc** second. The matching tool appears in the banner. Each surviving Sentinel deals 10 reactor damage and other drones deal 6 each.

In **Core Guardian**, clear three phases within 90 seconds. The shield blocks damage during the warning and volley. Use Guard before impact or absorb the damage, then fire during the **OPEN** window. Each strike deals 13 damage. Each recovery lasts 3.5 simulation seconds.

| Phase | Health | Warning countdown | Strikes per volley |
| --- | ---: | ---: | ---: |
| 1 | 4 | 3 s | 1 |
| 2 | 6 | 2.5 s | 2, spaced 0.6 s apart |
| 3 | 8 | 2 s | 3, spaced 0.6 s apart |

## Loadout

Tap **Gun ›** to cycle all five guns or **Swap** for your saved pair. Switching preserves the remaining cooldown. Energy starts at 100 and regenerates at 15 per second after 1.5 seconds without a shot. Misses and blocked hits cost energy.

| Gun | Cost | Recovery | Effect |
| --- | ---: | --- | --- |
| Prism | 10 | 0.4 s | One direct hit |
| Arc | 20 | 0.8 s | Two damage plus one to another eligible target. Each Sentinel symbol requires its own hit. |
| Echo | 3 per tick | 0.2 s between ticks, 1 s on release | Hold **Hold Echo** to maintain a link through the reticle. A direct tap gives one tick. |
| Halo | 30 | 2 s | One damage to every eligible target after a valid direct hit |
| Nova | 32 | 1.45 s | Three damage to one unshielded target |

Tap **Next ability** to cycle, then tap the named ability. They share a 10-second cooldown. **Phase Guard** blocks attacks for 4 seconds. **Energy Bloom** restores up to 40 energy and 20 reactor points. **Time Ripple** halves the movement and hazard clocks for 5 seconds. **Signal Lens** brightens the rings and extends the base body radius by 25% for 6 seconds.

**Options** offers mute and three volume settings, optional damage vibration, high contrast and reduced motion. Reduced motion stops drifting and rotation and disables vibration. Text, bracket shapes, shield strokes and the strike countdown remain available without audio.

## Results and replay

Every defeated drone or depleted Guardian phase earns 100 points. Each completed stage earns another 250 points. A finished match records 100 XP plus 10 per defeat and 50 per completed stage. Local credits start at 10 plus one per defeat and two per completed stage. These are provisional offline receipts. Ending a round early earns nothing.

**Play again** creates a new seed. **Repeat formation** reuses the formation with a fresh match ID, full energy and a fresh placement. Each mode displays its last saved score on its briefing screen. Results use separate app-local directories named `defense` and `guardian`. Damage to a saved file is detected with the existing checksum. **Retry save** preserves the same ID. No room image, anchor location, microphone or network connection is used for result storage.

See [host evidence and pending device checks](../docs/qa/evidence/AR-P03.md).

## First-person rendering

[GunModel](Assets/PulseArena/Runtime/GunModel.cs) builds five triangle models on demand. [GunView](Assets/PulseArena/Runtime/GunView.cs) projects the animated parts into a reusable 352 × 200 transparent texture with depth testing. Idle poses reuse the last frame. The 2D swap icon remains a separate control. The renderer never moves the AR camera or changes hit detection.

Power-cell reload follows the existing firing delay. Swap lowers the old gun and raises the new one over 260 ms. A valid shot interrupts the transition. Reduced motion or low effects holds the static pose. Reduced flash suppresses the muzzle burst.
