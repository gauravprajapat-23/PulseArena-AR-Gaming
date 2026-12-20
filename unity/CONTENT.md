# Pulse Arena content register

AR-P06 · 19 December 2026 · Collection 1

The [native cosmetics](Assets/PulseArena/Runtime/Cosmetics.cs) and [cue synthesizer](Assets/PulseArena/Runtime/DefenseSound.cs) are original Pulse Arena project work, authored in code for this repository. Version 1 of this collection ships without external images, fonts, samples or recordings. The [project rights notice](../LICENSE.md) applies to all assets below. There is no additional attribution requirement or public redistribution grant.

## Player collection

Choose **Equipment** from Home. Select a category, inspect items with **Previous** and **Next**, and press **Equip** to apply the preview. Each slot has a saved local selection. The guest avatar and emblem use the same selection. During play the skin frames the aiming marks. The trail appears on lock. Low flash keeps the trail visible between locks, reduced motion keeps the pattern still, and low graphics draws a static trace at half the sample count.

| Slot | Contents in saved index order | Construction |
| --- | --- | --- |
| Skin | Tide, Solar, Lilac, Fern, Coral, Glacier, Citrine, Indigo, Petal, Lime, Copper, Pearl | Twelve colors paired with twelve distinct layouts of mirrored fins |
| Trail | Ribbon, Helix, Comet, Beacon, Split, Spark, Ripple, Dash | Two short traces with twelve samples per side, drawn outside the reticle |
| Emblem | Summit, Frost, Aperture, Kite, Bloom, Crown | Six original seven-row silhouettes drawn from bit masks |

All 26 items are included for every local guest. They carry no price, unlock condition or effect on scoring, target size, cooldown, damage or XP. Matches and connected rooms block editing. The three preference keys are `kit.skin`, `kit.trail` and `kit.emblem`. An out-of-range saved index falls back to the first item for that slot. Keep indices stable across revisions.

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

[Host regressions](../tests/host/CosmeticsTests.cs) cover collection counts, unique silhouettes and trace profiles, preview and equip navigation, invalid indices, local reset, in-match editing, sample bounds, distinct waveforms and muting. Actual audio output, touch legibility over real camera footage and render cost require a handset trial.
