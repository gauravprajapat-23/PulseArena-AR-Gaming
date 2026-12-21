# AR-P10-03 · Internal screen references

21 December 2026 · Six **browser prototype** images for internal design review. Each has a visible “Prototype · Internal review” label. Camera views, scores, connection details and guests are synthetic. Keep these out of Play Console. Original Android screenshots require the actual candidate running on hardware and remain pending.

![Six browser prototype screens showing guest entry, Target Lab, Core Guardian, progress, equipment and the simulated team lobby](preview-sheet.jpg)

## Reproduce locally

From the repository root with Node.js 22+, Playwright and Chromium installed, run the [capture script](../../prototype/interface/capture-previews.cjs).

~~~sh
node prototype/interface/capture-previews.cjs
~~~

Append `--sheet` to regenerate the tracked `docs/release/preview-sheet.jpg` contact sheet from that same run. The default command leaves the sheet unchanged.

To use an existing Chromium installation, set the `CHROMIUM` environment variable to its executable path. The capture uses a fresh offline browser session with a 1280 × 720 CSS viewport at double resolution. It hides the prototype picker in memory. It checks the screen ID, review label, layout bounds, dimensions and browser errors before writing the six PNGs to the ignored `local-evidence/previews/` directory. Repeating the run replaces those six files.

| PNG file | View | Captured state |
| --- | --- | --- |
| `01-welcome.png` | UI-02 · Welcome | Original Orbit Basin artwork and guest entry |
| `02-target-lab.png` | UI-12 · Target Lab | Locked prism and pulse controls after one hit |
| `03-core-guardian.png` | UI-14 · Core Guardian | Opening in the shield and the Phase Guard control |
| `04-progress.png` | UI-26 · Progress | Three sample rounds completed and first milestone claimed |
| `05-equipment.png` | UI-27 · Equipment | Vesper, Orbit and Nova earned and selected |
| `06-team-lobby.png` | UI-18 · Lobby | Two fictional players ready for Team Reactor after simulated alignment |

All six landscape images measured 2560 × 1440 pixels and passed the capture checks. Two fresh runs produced identical PNG hashes. Visual review found no clipped controls or browser navigation. The [interactive prototype](../../prototype/interface/index.html) remains unchanged.
