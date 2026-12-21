# AR-P09-05 · Accessibility review

20 December 2026 · Host evidence for FR-16. Android builds and physical checks remain pending.

## Findings and fixes

| Scenario | Change | Host evidence |
| --- | --- | --- |
| Low graphics with vibration enabled | Low graphics previously still vibrated on damage. Low graphics and reduced motion now both mute haptics. Both menus show “Muted” and keep the saved preference for when the player returns to standard effects. | A simulated Guardian strike reduced the reactor with zero vibrations after restarting in low graphics. The saved haptics preference returned on switching back. |
| Imminent attack with audio off | The last 1.5 seconds now show “Incoming” plus a countdown at the same threshold as the alarm. The status panel has more space for text. | Guardian and Drone Defense displayed the countdown and damage amount with high contrast and reduced motion enabled and sound off. No sound or vibration was emitted. |
| Aim and visibility | The locked reticle gains backed corner brackets. Low flash, low graphics and reduced motion keep the trail visible through lock changes. The tracking label uses the 16-unit body size. | Simulated rays produced distinct “Locked” and “Aim or tap” prompts. Brackets and trail changes were checked in source. |
| Prototype controls | A check mark identifies selected choices. Reduced motion suppresses button travel and mutes haptics. Low flash removes the bright primary hover change. Toggling options keeps keyboard focus and preserves the safety check on the current screen. | Chromium exercised the settings, disabled control, keyboard, safety confirmation, team choice, shield text and stationary button. |

The design uses text, shape and position as well as color. The Guardian states include block and open prompts. A Sentinel uses a one- or two-stroke shield key with an emitter name. A team has a name and symbol in the prototype. Inspect these cues on real hardware before accepting them. No task requires detecting a flash.

## Reproduction

Run the [host suite](../../README.md) or filter to `PulseArena.Tests.OfflineLabTests`. The four new [accessibility cases](../../tests/host/AccessibilityTests.cs) passed alongside the existing [settings checks](../../tests/host/ProfileViewTests.cs). The host doubles exercise control labels, logical dimensions, pause and damage events. They do not render native fonts or camera imagery.

Run `node prototype/interface/audit.cjs` with Playwright and Chromium. The [audit](../../prototype/interface/audit.cjs) passed all **240 layouts** across 30 screens, two contrast settings and 360×800, 800×360, 1024×768 and 1280×800 viewports. It checks horizontal overflow, HUD height and 48 CSS pixel control bounds, using the label for checkboxes. Menus may scroll vertically.

| Browser palette | Lowest tested text ratio | Control edge ratio |
| --- | ---: | ---: |
| Standard | 5.71 to 1 | 4.12 to 1 |
| Enhanced | 6.81 to 1 | 9.47 to 1 |

These ratios cover selected CSS tokens against menu backgrounds. Native contrast, camera overlays, glyph clipping, 48 dp touch targets, display scaling, system navigation, vibration hardware and TalkBack behavior still need device evidence. On each test phone, repeat with a bright and a dark table, reduced effects, audio muted, high contrast and multiple screen cutouts. Check that a player can identify a target, read the attack warning, pause and leave without relying on hue or sound.
