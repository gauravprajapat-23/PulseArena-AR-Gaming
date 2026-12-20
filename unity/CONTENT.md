# Pulse Arena content register

AR-P07 · 20 December 2026 · Starter collection and solo awards

The [native cosmetics](Assets/PulseArena/Runtime/Cosmetics.cs) and [cue synthesizer](Assets/PulseArena/Runtime/DefenseSound.cs) are original Pulse Arena project work, authored in code for this repository. Version 1 of this collection ships without external images, fonts, samples or recordings. The [project rights notice](../LICENSE.md) applies to all assets below. There is no additional attribution requirement or public redistribution grant.

## Player collection

Choose **Equipment** from Home. Select a category, inspect items with **Previous** and **Next**, and press **Equip** to apply the preview. Each slot has a saved local selection. The guest avatar and emblem use the same selection. During play the skin frames the aiming marks. The trail appears on lock. Low flash keeps the trail visible between locks, reduced motion keeps the pattern still, and low graphics draws a static trace at half the sample count.

| Slot | Contents in saved index order | Construction |
| --- | --- | --- |
| Skin | Tide, Solar, Lilac, Fern, Coral, Glacier, Citrine, Indigo, Petal, Lime, Copper, Pearl, Vesper | Mirrored fins and a sky-blue pair of five-step chevrons |
| Trail | Ribbon, Helix, Comet, Beacon, Split, Spark, Ripple, Dash, Orbit | Two short traces with twelve samples per side, drawn outside the reticle |
| Emblem | Summit, Frost, Aperture, Kite, Bloom, Crown, Nova | Seven original seven-row silhouettes drawn from bit masks |

Every guest keeps the 26 starter items. Three additional items unlock automatically through saved solo results. In Equipment, tap **Previous** from the first item in any slot to preview the final item and check its goal.

| Award | Lifetime requirement |
| --- | --- |
| Vesper skin | Finish one Target Lab round |
| Orbit trail | Clear two Drone Defense waves across any number of rounds |
| Nova emblem | Defeat the Core Guardian once |

The game checks [saved results](Assets/PulseArena/Runtime/Rules/ResultStore.cs) at startup and after a solo save or reset. Earlier valid rounds count. A duplicate receipt cannot advance a goal twice. Practice and LAN play give no solo awards. No claim or credit spend is needed. All 29 items leave score, target size, cooldown, damage and XP unchanged.

The [guest profile](Assets/PulseArena/Runtime/Rules/GuestStore.cs) stores selected indices. The legacy preference keys are `kit.skin`, `kit.trail` and `kit.emblem`. Keep the index order stable. A selection alone cannot unlock an item. If a saved selection lacks supporting results, the game uses the first starter item in that slot. Resetting guest data removes solo awards and restores the starter selections. Matches and connected rooms block changes.

## Sound design

The game synthesizes six 200 ms mono clips on demand. Each contains 4,410 samples at 22,050 Hz, with a short attack and decaying envelope. The five existing event cues received distinct synthesized voices in this collection. Equipment adds a sixth cue. A muted volume suppresses playback.

| Event | Voice |
| --- | --- |
| Hit | Descending chirp with a high overtone |
| Guard | 440 and 660 Hz chord |
| Alarm | 370 Hz tone with 10 Hz amplitude modulation |
| Damage | Descending tone with phase modulation |
| Clear | Ascending chirp over a 1,320 Hz tone |
| Equip | 587 and 880 Hz confirmation chord |

[Host regressions](../tests/host/CosmeticsTests.cs) cover collection counts, unique silhouettes and trace profiles, unlocks, preview and equip navigation, save recovery, invalid indices, local reset, match and room restrictions, sample bounds, distinct waveforms and muting. Actual audio output, touch legibility over real camera footage and render cost require a handset trial.
