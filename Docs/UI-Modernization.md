# UI modernization (BetterUI fork)

What was changed and where. Build/source notes are in `VENDORED.md` at the repo root.

## Keyboard
| Keys | Action |
|---|---|
| Ctrl+K | Command palette: panels (by group), pop-outs, open tabs, actions |
| Ctrl+T | Palette filtered to opening a panel |
| Ctrl+1 .. 9 | Go to tab N |
| Ctrl+W | Close current tab |
| Ctrl+B | Collapse / expand the navigation rail |
| Ctrl+= / Ctrl+- / Ctrl+0 | Text size larger / smaller / reset |
| Ctrl+Shift+A | Appearance dialog |

## Appearance (Tools > Appearance...)
Palette, typography, text size, table text size, scroll bars, buttons, navigation (top tabs / left rail / right rail),
tab shape, alternate rows, layout mode (Automatic / Wide / Compact / Vertical), icon rail in narrow windows, Windows
window frame, header add-on buttons. Palettes only change colours; everything else is independent.
Contrast of the current colours is checked against WCAG AA (4.5:1) and reported.

## Themes
- New default "Modern Dark" (and "Modern Light"): Segoe UI 10pt, neutral palette, one accent, flat buttons, skinny scrollbars.
- ~50 permutation themes collapsed to 12 palettes. Old names still resolve for saved settings/scripts (`ThemeList.FindTheme`).
- `ThemeComposer` = palette + `ThemeTypography` + `ThemeOptions`. `ThemeContrast` = contrast checks.

## Window and DPI
- `EDD/app.manifest`: per-monitor v2 DPI awareness. The main form re-applies tab sizing when moved between monitors.
- Native window frame is the default, so Windows Snap Layouts and PowerToys FancyZones work. The title bar follows the
  theme (dark mode / caption colour via DWM). The old custom frame is still available by unticking the option.

## Responsive layout (`EDDiscoveryFormLayout.cs`)
- Mode from the client size with hysteresis, debounced 250ms. Vertical = portrait or narrower than ~700px.
- Vertical stacks every split in the main tabs (one panel above another, minimum height each, scrolls if short).
  Original orientations/proportions are restored on widening and before the layout is saved.
- Optional: in narrow windows switch navigation to an icon rail. Off by default, because changing the tab control
  alignment from top to left recreates it and takes seconds. If the rail is your navigation, switching is near instant.
- `ResponsiveColumns` hides low priority grid columns when narrow (used by the history grid).
- Settings groups reflow to the panel width and can be filtered with the search box.

## Exobiology panel and Scans fixes
- New panel "Exobiology" (Ctrl+K, "open exobiology"): card grid of the current system's bodies, nearest the main star first.
  Each card has the planet picture with landable/atmosphere badges, mapped state, distance from the star and from you (approximate,
  from arrival distances), the biological signal count and one line per signal with three pips (logged, sampled, analysed).
  Click a card for its details, click again or Esc to close. "Follow/Pinned" keeps a chosen system.
- Scans panel: hover tooltips are capped to a short card ("... click for full details"); the click-through info panel is no longer
  hidden behind the image, has an X button and scrolls when long.

## Naming and web data
- The app is named EDDiscovery-BetterUI (window title, splash, assembly title/product, executable `EDDiscovery-BetterUI.exe`, installer script).
  Unchanged on purpose: the data folder `%LOCALAPPDATA%\EDDiscovery`, namespaces, and the name sent to EDDN/plugins.
- Exobiology "Web data" toggle (default on) adds EDSM/Spansh bodies. Web-only cards have a dashed border and read
  "Web data - not mapped by you"; a body you scanned but have not mapped gets its life signals from the web and says
  so. Cards also show gravity and surface temperature.
- The web bodies are kept inside the Exobiology panel (`ExoWeb`), they are NOT merged into the shared scan data. The
  closed-source scan library treats a web scan that has no parent information as an "old style" scan and, when the next
  journal scan arrives, discards every body of the system (`StarScan.AddJournalScan` -> `SystemNode.ClearBodies`),
  including the ones you scanned yourself. Calling `FindSystemAsync(sys, true)` from a panel therefore corrupts the
  system for every panel; do not do that. Other panels that still do it (Scans with its EDSM button) keep that risk.

## Narrow windows
- Compact (< ~900px) and Vertical (portrait or < ~700px) both stack the panels of a splitter container full width.
  Pop-out windows holding a splitter container follow the same rules.
- Route and Expedition scroll horizontally (`UserControls/Helpers/NarrowScroll.cs`) instead of clipping their controls.

## Not done / known limits
- Statistics and Carrier are docked-fill (tabs, grids, splitters) and resize on their own; System Info scrolls vertically.
- Pop-out stacking is built but not exercised with a populated splitter pop-out (an empty one opens fine).
- Resizing within the same mode still costs about 0.2s per event (panel layout of owner-drawn controls).
- Rail rows have no close button (use Ctrl+W, middle click, or the tab menu).
- `UnitTest` builds against the 20.0.6 DLLs (two API calls adapted) but the harness prints nothing, so results are unchecked.
