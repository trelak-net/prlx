# prlx — Oxanium and JetBrains Mono

This specification covers [FIX-018 in the playtest list](06-roadmap.md#playtest-fixes). Use **Oxanium** for the interface and visual identity. Use **JetBrains Mono** for measurements and diagnostics. Keep the simulation behavior, message language, number formats and calculation precision unchanged.

## Implementation and checks

[Typography.cs](../src/Prlx.Game/Typography.cs) defines the roles. [PilotPanel.cs](../src/Prlx.Game/PilotPanel.cs) draws text and aligns the value and unit fields. The 1280 × 720 canvas scales to the display. Small roles use a 12-pixel minimum before width fitting. Godot rounds the extra space between letters to whole pixels. JetBrains Mono supplies symbols missing in Oxanium. See [font versions and license files](../THIRD_PARTY.md#interface-fonts).

Run `tools/check.sh --game` for the headless checks. Run `tools/play.sh --resolution 1920x1080 res://TypographyCheck.tscn` for the visual samples. The last line cycles through the five test readings. Compare its unit and decimal separator with the rows above it.

[Main menu](flight-menu.png) · [Docking readings](hud-zenith.png) · [Station camera](hud-atlas.png) · [Task on sunlit terrain](hud-mission.png)

## 1. Review the existing code

Read the applicable repository instructions. Locate the resource loader, theme configuration, UI scaling and all code that draws text. Check the menus, HUD, object labels in the world view and diagnostic overlay separately. They can use different rendering methods.

Use the existing APIs and project conventions. Extend the current theme. If there is no shared theme, define one mapping from text roles to styles. Assign roles to the existing elements. Keep the current screens and UI rendering system.

## 2. Add the font assets

Get static TTF files from the official [Oxanium](https://github.com/sevmeyer/oxanium) and [JetBrains Mono](https://github.com/JetBrains/JetBrainsMono/releases) projects. Choose a specific release or revision for each family. Record both versions and source URLs in the asset documentation. Keep the original copyright notices and full SIL OFL 1.1 license files for both families.

Use this layout relative to the repository root. Adjust the prefix if the project already has an asset directory.

```text
assets/fonts/
├── Oxanium/
│   ├── Oxanium-Regular.ttf
│   ├── Oxanium-Medium.ttf
│   ├── Oxanium-SemiBold.ttf
│   ├── Oxanium-Bold.ttf
│   └── OFL.txt
└── JetBrainsMono/
    ├── JetBrainsMono-Regular.ttf
    ├── JetBrainsMono-Medium.ttf
    └── OFL.txt
```

- Check the family name and weight stored in each file. Use the actual font weights and disable synthetic bold.
- Add the fonts to version control, the asset import process and the release package. Include both licenses where users can read them. Check path capitalization on Linux.
- Load fonts from application resources regardless of the working directory. The application must run offline without system installations of these fonts.
- If a download fails, check the local project assets. List each missing file and mark the integration as incomplete if the required assets are unavailable.

## 3. Define text roles

The sizes below apply at 1920 × 1080 and 100% UI scale. Adapt the role names to the code conventions. Each component selects a role. The shared configuration supplies the font settings.

| Role | Use | Family | Weight | Size | Extra letter spacing |
| --- | --- | --- | ---: | ---: | ---: |
| Logo | PRLX wordmark | Oxanium | 600 | 96 px | 0.25 em |
| MainMenu | Main menu items | Oxanium | 500 | 28 px | 0 |
| PanelTitle | Panel headings | Oxanium | 600 | 18 px | 0.08 em |
| HudLabel | HUD labels | Oxanium | 500 | 14 px | 0.08 em |
| ObjectName | Names of celestial bodies | Oxanium | 400 | 16 px | 0 |
| Body | Descriptions and information | Oxanium | 400 | 16 px | 0 |
| Telemetry | Measured values | JetBrains Mono | 500 | 16 px | 0 |
| Coordinates | Coordinates | JetBrains Mono | 400 | 14 px | 0 |
| Diagnostics | Diagnostic data | JetBrains Mono | 400 | 12 px | 0 |
| Warning | Warnings | Oxanium | 700 | 20 px | 0 |

Draw the wordmark from the string `PRLX`. Apply letter spacing between glyphs without inserting spaces into the string. Use uppercase letters for panel headings and HUD labels, including Polish characters. Preserve the spelling and case of proper names, symbols and units, especially `km`, `m/s`, `kN` and `MW`.

## 4. Keep the HUD layout stable

- Give the label, value and unit separate fields on a common baseline. Align values to the right. Reserve space for the sign, digits and decimal separator according to the format of each reading. Keep the left edge of the unit field fixed.
- Use slightly smaller, dimmer text for units. Start with JetBrains Mono 400 at 14 px for a 16 px reading. Keep the text legible against a bright planet. Use cool white text, preserve the alert colors and avoid strong glow.
- Disable programming ligatures in JetBrains Mono. If the renderer applies ligatures and cannot disable them, use the official JetBrains Mono NL variant for both weights. Update the file names and family registration.
- Recalculate widths, row heights and label positions after the font change. Use the same metrics to measure and draw text. Check click targets, text clipping and overlapping map labels.
- Apply the project UI and DPI scaling once. At a fixed window size, a change to the internal rendering resolution of the world must leave the HUD size unchanged.
- Load the fonts once and share the resources. If the renderer uses a glyph atlas, prepare the required characters before the HUD first appears. Updating a value in the next frame must not reload the font or rebuild the full atlas.

## 5. Verify the result

Build the application and run the existing tests as described in the repository documentation. Where the test framework permits, add checks for role mapping, asset availability and fixed unit positions. Run the following checks in the application.

| Check | Acceptance criteria |
| --- | --- |
| Start the release package offline from another directory | Both font families load from the package without system fonts or path errors. |
| Polish characters and symbols | Display the samples below in the applicable roles. Check for missing glyphs, clipped accents and unintended font substitutions. |
| Changing readings | The unit and adjacent fields stay in place as the sign and digit count change. With a fixed number of decimal places, the decimal separator stays in one column. |
| 1280 × 720, 1920 × 1080, 3840 × 2160 | Text fits in the panels. The clickable areas match the visible buttons. Object labels stay aligned with their targets. |
| Dark sky and bright planetary surface | Values, units and warnings remain legible on both backgrounds. |
| Accelerated simulation time | Rapid telemetry updates cause no flicker, panel movement or repeated resource loading. |

### Visual test samples

```text
PRLX
PRĘDKOŚĆ WZGLĘDNA     ODLEGŁOŚĆ     WYSOKOŚĆ
Zażółć gęślą jaźń — Łódź, Ziemia, Księżyc
0 O   1 I l   5 S   8 B   ->   !=   <=
−12.345 km/s     +89.125°     9.807 m/s²     ×1000
```

In the same test field, display `−100.000`, `−9.999`, `0.000`, `9.999` and `100.000` in sequence with the fixed unit `km/s`. Use these values only for the test. Keep the production locale and formatting unchanged.

If a symbol is missing, first check which characters the atlas import includes. If the font lacks the glyph, use a local fallback font from the project for that glyph only. Record any remaining gaps.

## 6. Report the results

List the changed files, font versions and location of the style configuration. Report the commands and test results. Include screenshots of the menu and HUD with telemetry visible if the environment permits. List any checks that could not run separately from any deviations from the style table.
