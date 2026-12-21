# AR-P10-03 · Google Play listing draft

21 December 2026 · English (India) · Internal review only

The text describes the default Unity game. Native screenshots, hardware verification, final identity, legal review and store approval are pending. Nothing was uploaded. English (India) is a draft locale. The India test policy does not determine distribution territories or the release price.

## Copy and metadata

| Field | Source or proposal | Characters used / maximum |
| --- | --- | ---: |
| Name | [title.txt](listing/en-IN/title.txt) | 14 / 30 |
| Short description | [short.txt](listing/en-IN/short.txt) | 78 / 80 |
| Full description | [full.txt](listing/en-IN/full.txt) | 1,597 / 4,000 |

Counts include paragraph breaks and exclude the final file newline. Keep the three text fields separate. The [listing setup guide](https://support.google.com/googleplay/android-developer/answer/9859152?hl=en) defines their limits and requires a contact email. Listing details are shared across tracks. Check translations, metadata and assets together against the [metadata policy](https://support.google.com/googleplay/android-developer/answer/9898842?hl=en) after any change.

- **Identity** — Package `com.gamingworld.pulsearena`. Pulse Arena AR is a working name. Confirm name clearance, package availability, developer identity, asset rights and the monitored support email. Supply an approved public privacy URL. No developer contact or hosted URL is assumed.
- **Discovery** — Proposed category is Games → Action. Select only accurate tags available in the account. The game asks players to confirm they are 18 or older. Confirm target audience and complete the rating questionnaire separately.
- **Availability** — Confirm actual release territories, pricing, device exclusions and account-specific testing requirements in Play Console. Verify AR Required filtering, service installation and first-run setup on eligible hardware. Screen practice does not extend the device list.
- **Claims** — Validate the [solo rules](../../unity/DEFENSE.md), [LAN modes](../../unity/SHARED_AR.md) and [equipment unlocks](../../unity/CONTENT.md) in the exact candidate. Check that a player can reproduce the [A4 reference](../../unity/SharedMarker.svg) from **Help & privacy → Safety & setup → Shared marker**. Verify the 120 mm spacing and orientation on paper. One printed or hand-drawn reference is needed for Duel, Circuit and Reactor. LAN Sprint needs none. Keep remote rooms, paid offers, online rankings, speed claims and universal device support out of the listing.

## Native phone screenshot plan

**All six captures are pending.** The first three should show live gameplay. The [Play preview asset guide](https://support.google.com/googleplay/android-developer/answer/9866151?hl=en) specifies two to eight phone images, JPEG or opaque 24-bit PNG, at most 8 MB each, 320–3,840 pixels per side and a longest-to-shortest side ratio no greater than 2.3. For the game's landscape recommendation format, target at least three actual 16:9 gameplay images at 1,920 × 1,080 or higher. Use that format for all six when the candidate supports it.

| Order | What to capture in the candidate | Draft alt text |
| --- | --- | --- |
| 01 | Target Lab after placement, with a visible crystal and lock brackets | A floating crystal sits inside the aiming brackets above the table, with the timer and Pulse button visible. |
| 02 | Drone Defense during a Sentinel wave, showing the matching tool | A shielded Sentinel approaches the reactor. The HUD identifies the tool to use before the next strike. |
| 03 | Core Guardian during the opening after a volley | The Guardian shield opens and a countdown shows how long the player can fire. |
| 04 | Team Reactor after both phones align, with the wave and Guard control | Two players protect the same reactor. The screen shows the wave, core health and shared Guard control. |
| 05 | Progress → Daily missions after a saved solo round | Daily missions track completed rounds and waves, with a credit reward ready to claim. |
| 06 | Equipment with Vesper selected after one completed Target Lab round | The equipment screen previews the Vesper skin unlocked by finishing Target Lab. |

1. After separate build and hardware approval, capture from the candidate using an OS screenshot on a compatible phone in landscape. Use a clean, consented tabletop, a synthetic guest and a trusted test network. Keep people, identifying reflections, private documents, notifications, room codes, host keys, IP addresses and debug overlays out of frame.
2. Save originals privately outside Git. Record the source commit, build ID, phone model, OS, game language, screen path, pixel dimensions, byte size, capture date and reviewer decision for each slot. A missing camera layer, clipped control or identifying detail calls for a fresh capture. Preserve the full game view. Avoid cropping the HUD, stretching, staged composites or fabricated camera imagery.
3. Review each file at listing thumbnail size and full resolution. Reconcile the alt text with the actual shot and keep it within 140 characters. Browser previews, renders and mock purchases are excluded. Remove any unsupported claim or capture before seeking review.
4. Review the original store icon separately (512 × 512, 32-bit PNG with alpha, at most 1,024 KB) and feature graphic (1,024 × 500, JPEG or opaque 24-bit PNG). Check the [icon specifications](https://developer.android.com/distribute/google-play/resources/icon-design-specifications) and confirm ownership. Omit ranking badges, prices and promotional overlays. No tablet or foldable images are proposed without matching hardware evidence.

The [device matrix](../qa/DEVICE_REGRESSION.md) and [privacy review](../qa/PRIVACY_REVIEW.md) remain open. This draft gives no permission to create a store entry, upload files, publish, deploy or start CI.

## Internal artwork and previews

The [icon](artwork/icon.svg) shows an amber orbit crossing a mint and violet prism. The [feature graphic](artwork/feature.svg) shows the Guardian above an arena under a ringed planet. Both contain draft alternative text. The [six prototype views](PREVIEWS.md) are for design review only.

Run `node prototype/interface/export-artwork.cjs` with Node.js, Playwright and Chromium to export the two original SVGs locally. The [exporter](../../prototype/interface/export-artwork.cjs) checks PNG dimensions and color type, plus the icon size limit. It writes only to ignored `local-evidence/artwork/`. Set `CHROMIUM` for a custom browser path.
