# CLAUDE.md

Guidance for working in this repository.

## Overview

SystemBar Indicator — a small Windows 11 tray/taskbar system monitor (CPU, RAM, GPU,
VRAM, disk, network usage + CPU/GPU/VRAM temperature) with a pop-up history-graph overlay.
WinForms + GDI+ on .NET 10. Hardware temperatures via LibreHardwareMonitorLib.

## Solution layout

```
SystemBarIndicator.sln
├── src/
│   ├── SystemBarIndicator.Core/   # net10.0 — platform-independent core (no WinForms)
│   │   ├── Models/                #   SensorData, DataPoint, DataHistory
│   │   ├── Monitoring/            #   LoadLevel + thresholds, CpuLoad, VramLoad,
│   │   │                          #   FrameCounter
│   │   ├── Configuration/         #   AppSettings, SettingsStore, WindowPlacement, ColorCodec,
│   │   │                          #   StartupCommand
│   │   └── Util/                  #   Formatting, Ema, AutoScale, SmoothingRates, BarRows
│   └── SystemBarIndicator.App/    # net10.0-windows — WinForms UI + Windows sensors (WinExe)
│       ├── Program.cs             #   MainForm: the taskbar bar, drawing, tray
│       ├── GraphOverlay.cs        #   pop-up graphs
│       ├── SettingsForm.cs        #   appearance settings window
│       ├── BarTheme.cs            #   swappable GDI+ resources (theme + font scale)
│       ├── LayeredWindow.cs       #   per-pixel-alpha presenter (UpdateLayeredWindow)
│       ├── TopmostGuard.cs        #   keeps the bar above the taskbars after app switches
│       ├── SecondBar.cs           #   optional copy of the bar in its own window (drawn by MainForm)
│       ├── StartupRegistration.cs #   "Start with Windows" (HKCU Run + StartupApproved)
│       ├── Sensors/               #   Cpu/Ram/Disk/Network/Hardware/Fps (PerfCounter,
│       │                          #   P/Invoke, LHM, ETW)
│       └── Logging/Logger.cs      #   file logger
├── tests/
│   └── SystemBarIndicator.Tests/  # net10.0 — xUnit, references Core only
├── deploy/                        # Install.ps1 / Uninstall.ps1 (developer install), releasing
└── installer/                     # Inno Setup 6: SystemBarIndicator.iss, build.ps1, task.ps1,
                                   #   launch.vbs, README-setup.txt; output in installer/out/
```

## Commands

```bash
dotnet build -c Release        # build (TreatWarningsAsErrors — fails on any warning)
dotnet test  -c Release        # unit tests (xUnit)
dotnet run --project src/SystemBarIndicator.App   # run the app
pwsh -File installer/build.ps1 # setup wizard -> installer/out/ (needs Inno Setup 6)
```

## Architecture notes

- **2.0.0 - read this first.** The bar is arranged by dragging since 2.0.0, and several notes
  further down describe what that replaced. Where they disagree, this entry wins:
  - **Layout** (`Core/Configuration/BarLayout.cs`, tested): `AppSettings.Layout` and
    `SecondBarLayout` (null = follow the main bar; `LayoutFor(secondBar)` never returns null)
    hold a bar's tiles as two ordered lists, `Top` and `Bottom`, of `BarSlot { Id, Extra, Load,
    Temp }`; a tile in neither row is hidden. Tiles (`BarItems`): Cpu, Gpu (each ONE tile with
    its temperature - `Load` / `Temp` say which parts show), Ram, Vram, VramTemp (two tiles,
    the owner's choice), Power, Fps, Disk, Network. `Extra` is width added to the tile's
    natural one, in pixels at 96 DPI and 100 % font. The `Show*` and `*OnSecondRow` flags are
    now DERIVED from the main layout by `Normalized()` (`BarLayout.WriteFlags`) for the charts
    and old call sites; a pre-2.0.0 file has no layout and gets one from its flags
    (`BarLayout.FromFlags`).
  - **Drawing** (`MainForm.DrawBar`): builds one `BarCell` per available tile, keyed by id,
    then fills the rows in layout order; a tile's `Extra` goes into its bars / spring, or
    becomes room after plain text. NOTHING is stretched or aligned automatically any more
    (`BarRows.AlignRows` / `AlignRow` / `Share` remain in Core, tested, but the bar only uses
    `Share` inside the dual bars): the only automatic step is `BarRows.SnapDividers`
    (tested) - dividers of the two rows within `SnapDistance` (7 px at 100 %) of each other
    are put on one x by growing the tile before the lagging one.
  - **Bar looks** (`AppSettings.BarLook`, `BarLooks`: Classic, Icons, Stacked). Icons:
    `DrawLabelIcon` draws a SOLID pictogram per label as one alternate-fill path (holes show
    the bar's background - never paint "black", the bar can be translucent); colour = label
    colour, or with `CustomIconColors` the tile's `IconColors` entry. Stacked: `DrawLabel`
    only records the label (`_stackedLabel`) and `LayoutStacked` puts it above the values;
    it uses both lines, so ALL tiles go in one row (four lines were tried and dropped, as was
    a "Load lines" look).
  - **Layout editor** (`App/LayoutEditor.cs`): three zones (top row, bottom row, not shown),
    tiles as label chips, `Extra` drawn at half size. Drag = move (ghost + dashed landing
    outline), right edge = resize (solid handle), click = select, Ctrl+click = add to the
    selection; resizing one selected tile gives all selected the same `Extra`. It edits the
    `BarLayout` in place and raises `LayoutChanged` per change. In `SettingsForm`: "Bar 1 /
    Bar 2", "Import bar 1" (bar 2 only), "Reset", the Load / Temperature boxes of the selected
    CPU or GPU tile, and the "Look" choice with its note for Stacked.
  - **Settings window shell**: everything sits on one panel, `_stage`, sized to the fixed
    layout; the form is resizable and `PlaceStage` centres the stage or scrolls it with
    `ModernScrollBar`s (the app's own; `OnMouseWheel` scrolls). `Card`s are `Collapsible`:
    a click on the title folds them, `Reflow()` restacks the three columns, the full-width
    "Live" card and the footer from the positions they were BUILT at, and
    `AppSettings.CollapsedCards` (titles) remembers it. New cards must be added before
    `SetUpFolding()` runs.
  - **Colours**: `ColourPicker` (`App/ColourPicker.cs`: wheel, brightness, transparency, HEX,
    recent = `AppSettings.RecentColors`, Default) replaces `ColorDialog` everywhere
    (`SettingsForm.PickColour`). Picked colours keep their alpha (`CustomBrush` no longer
    forces opaque); the bar background is picked with `allowAlpha: false`. "Fixed colour per
    value" (`ValueColorModes.Custom`) is no longer offered and `Normalized()` turns it into
    Dynamic; the per-`ValueKind` colour properties still exist but nothing offers them.
  - **Dials**: `AppSettings.LiveGraphsAsCircles` ("Circle graphs") draws `LiveGraphs` and
    `GraphOverlay` charts as `DialGauge`s (270 degree arc, value, short title, history line),
    coloured by `MainForm.ChartColour(title, data)` / the overlay's own `Chart.Color`.
  - **Also new**: `VramAsGigabytes` (`Formatting.FormatGigabytesFromMegabytes`). Themes: thirteen
    built in (Dusk, Harbour, Cyberpunk right after Aurora; Lavender and Graphite removed) plus
    the user's own: `AppThemes.Custom` is a valid `AppTheme` that is NOT in `AppThemes.Names` /
    `UiPalette.Themes` (no swatch); its six colours are `AppSettings.CustomTheme`
    (`CustomThemeColors`), which `MainForm.ApplyAppLook` turns into `UiPalette.Custom`. Edited in
    `App/CustomThemeForm.cs`, opened by the "Custom theme" button after the theme picker; an
    edit while it is the theme in use reopens the settings like any theme change.
  - **Bar 1 / bar 2** name the windows, not the monitors: bar 1 is `MainForm`, bar 2 the
    `SecondBar`. Either can be dragged to any screen.

- **Core vs App.** Any logic that does not depend on WinForms or hardware lives in `Core`
  and is covered by tests. UI and OS access (P/Invoke, PerformanceCounter, LHM) live in
  `App`. Put new testable rules (formatting, thresholds, aggregation) in `Core`.
- **Performance counters are optional.** `Processor`/`PhysicalDisk` counters can be disabled
  machine-wide (`Perflib\Disable Performance Counters`, Win32 error 1058) or simply damaged,
  and they can start failing **after** a successful start — which, uncaught, would abort the
  whole polling tick every second. `PerfCounters.IsExpectedFailure` marks those cases;
  `CpuSensor` then switches one-way to `SystemTimesCpuSource` (`GetSystemTimes`, no registry,
  no elevation; the arithmetic lives in `Core/Monitoring/CpuLoad` — the deltas are **unsigned**,
  so the idle-vs-total guards must come before the subtraction), and `DiskSensor` latches
  `Available = false`, which hides the section instead of drawing an idle-looking disk. Both
  log once, not once per tick.
- **GPU sensor names.** LibreHardwareMonitor files several different numbers under similar
  names, so the pickers in `HardwareSensor` compare names **exactly** where it matters:
  `GPU Memory` (a `Load` sensor) is how full the VRAM is, `GPU Memory Controller` is the
  load on the memory bus, and `GPU Core` is the load of the GPU itself. Same for the
  used/total pair — a `Contains("D3D")` test also matches `D3D Shared Memory Used`, which is
  system RAM lent to the GPU rather than video memory. Nothing guarantees the order in which
  sensors are enumerated, so a loose match silently takes whichever happens to come last.
  Cards that report no ready-made VRAM percentage fall back to `VramLoad.Percent` (Core,
  covered by tests) over that pair. Since 1.0.5 every GPU reading (load, temperatures,
  memory, name) comes from ONE adapter, `HardwareSensor.PrimaryGpu()`: the one with the most
  `GPU Memory Total`. A processor with built-in graphics is a second adapter and can be
  enumerated first - its idle "GPU Core" was shown as 0 % during games. Only
  `GetPowerWatts` still adds up all adapters.
- **Repository folder.** The folder is `Azza's System Monitor`; `dotnet publish -o` fails
  (MSB3094) on an apostrophe in the output path, so `installer/build.ps1` then stages its
  intermediate folders in `%TEMP%\AzzaSystemMonitor-build` (setup and zip still land in
  `installer/out`).
- **Polling.** `MainForm._timer` (1 s) refreshes a single `SensorData _current` snapshot
  through the `Sensors` classes, then pushes a point into `DataHistory` (a 120-point ring
  buffer). `HardwareSensor.Update()` must be called once per tick — without it LHM returns
  empty values.
- **FPS.** `App/Sensors/FpsSensor.cs` runs a real-time ETW session "SystemBarIndicator FPS"
  via raw advapi32 P/Invoke (no NuGet) and consumes present events from
  Microsoft-Windows-DXGI / Microsoft-Windows-D3D9, with DxgKrnl as a fallback for APIs that
  do not go through those, without double counting (details in the sensor's doc comment).
  Frames of the foreground window's process are counted on a background thread — no
  polling, nothing injected into the game, so anti-cheat has nothing to object to. The bar
  and the taskbar do not count as foreground: the last real app keeps being measured.
  Sessions outlive a crashed process, so a stale one with the same name is stopped before
  starting and on dispose. It needs elevation (same as temperatures): access denied ->
  unavailable, logged once, and the section is hidden / `(n/a)` in settings.
  `Core/Monitoring/FrameCounter` (tested) is a ring buffer of QPC timestamps: FPS over the
  last second of frames, measured from the newest frame (events arrive in flush batches),
  0 when stale > 2 s (the bar then shows `--`). Plumbing: `AppSettings.ShowFps`, `SensorData.Fps`, `DataPoint.Fps`,
  `Formatting.FormatFps` / `FpsSlotTemplate` ("999"); coloured by `LoadLevels.FromFps` (≤60 red, ≥120 green, yellow between; "--" in `BarTheme.Value`).
- **Colours column layout (1.0.3, the owner's own mock-up).** The swatches sit directly under the choice they belong to, with NO headings: Low / Medium / High under "Dynamic with my colours", the per-value grid under "Fixed colour per value". Since 1.0.4 the two modes with given colours show them the same way, as `ColourChip`s (flat samples: no frame, no hover, no click - deliberately unlike the pickable `ModernButton` swatches) captioned Low / Medium / High: `BarTheme.Green/Yellow/Red` under "Dynamic", `FlowIn/FlowMid/FlowOut` under "Dynamic with app's theme". That is why the mode `ChoiceGroup` has uneven rows (`ChoiceGroup.RowTops` / `RowHeight`; a click in a gap chooses nothing) and is sent to the back of the card: the swatches are its siblings, placed in its gaps.
- **High alert (1.0.2).** `AppSettings.HighAlert` (off by default) + `HighAlertColor` (default `#FFFF0000`): the first thing `MainForm.ValueBrush` checks - a value at `LoadLevel.Critical` takes that colour in EVERY `ValueColors` mode (FPS at 60 or less included; the idle refresh rate is `Normal`, so never). Settings: "High always in" tick box + swatch in the Colours column, between the per-value swatches and "Disk & Network".
- **Refresh rate colour (1.0.1).** `ValueKind.RefreshRate` / `AppSettings.RefreshRateColor` (default the old plain white): the idle refresh rate is coloured by `ValueBrush(ValueKind.RefreshRate, LoadLevel.Normal)` - green in Dynamic, the theme's low colour in Theme, `LowColor` in DynamicCustom, its own swatch ("Refresh rate", next to FPS) in Custom. "--" stays `BarTheme.Value`.
- **FPS idle = refresh rate.** `AppSettings.FpsIdleRefreshRate` (Settings → Behaviour → "Refresh rate if no FPS", default on; off = "--"). While no frames are measured the FPS cell shows `Sensors/RefreshRate.For(handle)` - the refresh rate of the monitor THAT bar is on (`EnumDisplaySettings` per `Screen.DeviceName`, cached; reset on `WM_DISPLAYCHANGE` and once a minute) - in `BarTheme.Value`, never a load colour; "--" only when Windows reports none. Same "999" slot, so the bar's width does not change.
- **Graph pop-up (`GraphOverlay`).** Themed like the settings (`UiPalette.Current` each frame: window, cards, accent gradient lines); `Rows` pairs the charts two to a row (CPU/temp, GPU/temp, VRAM/temp, RAM/power, disk read/write, net down/up, and FPS alone LAST - the owner's order since 1.0.2: it comes and goes, so it must not push the fixed ones about). The small "max ..." note under a title is the chart's full scale for disk/network (`Chart.Scale`) and the highest reading in the history on screen for the temperatures and power (`Chart.Peak`), a chart whose partner is not shown takes the full row. Values use the bar's formatters and colours (`MainForm.ValueColor` / `FlowColor`, darkened by `OnCard` on a light card); hardware names from `DetectedHardware()` every 20 frames. Min width 540. `--graphs` on the command line opens it at start. `BarTheme`'s old overlay members (`OverlayBackground`, `CardBrush`, `TitleBrush`, `GridPen`) are no longer used by it.
- **Power.** `AppSettings.ShowPower` (off by default) shows `PWR 312W`, between VRAM and FPS (bar, settings lists and overlay charts alike):
  `HardwareSensor.GetPowerWatts()` adds the processor's and every graphics card's draw —
  the only parts that report one, so it is NOT the whole PC (the settings label says
  "Power (CPU + GPU)"). One reading per device, picked by `Core/Monitoring/PowerDraw`
  (tested): the "Package" sensor, else the largest — the other power sensors are parts of
  the package, so summing them would double count. CPU power needs PawnIO + elevation like
  CPU temperature; with `ReadGpuSensors` off it is the CPU alone. Latched (`_hasPower`).
  Plumbing: `SensorData.PowerWatts`, `DataPoint.PowerWatts`, `Formatting.FormatWatts` /
  `PowerSlotTemplate` ("999W"), `PowerOnSecondRow`. Colour: `LoadLevels.FromPower(watts,
  AppSettings.PsuWatts)` — yellow from 50 % and red from 80 % of the power supply's rating
  (Settings → Behaviour → "PSU (W)", 300..2000, default 750), less `RestOfSystemWatts`
  (75 W) for the unmeasured parts: 750 W → yellow 300 W, red 525 W.
- **RAM in GB.** `AppSettings.RamAsGigabytes` (Settings → Behaviour → "RAM in GB", default
  off): the RAM cell shows `Formatting.FormatGigabytes(_current.RamUsed, …)` ("15.3GB",
  1024³ bytes, one decimal) in a `GigabytesSlotTemplate` "99.9GB" slot
  instead of the percentage. Coloured by the percentage as before (`GetRamBrush`); the
  overlay's RAM chart stays in percent. Read every frame, so it applies live.
- **Settings window look (`App/ModernControls.cs`).** The window does not use stock
  WinForms controls for anything visible except plain `Label`s (the power supply box is `ModernNumberBox`: a pill with minus / plus around a borderless `TextBox`, NumericUpDown's member names):
  `Card` (was GroupBox), `ModernSlider` (TrackBar's member names; no mouse wheel on
  purpose), `ModernCheckBox` (a real CheckBox with its own OnPaint), `ChoiceGroup` (pick
  one of N, drawn as the SAME square tick boxes — the owner wants no round radio dots and
  no drop-downs; used for Bar background, Update every and Disk & Network) and
  `ModernButton` (pill; `Primary` = gradient, `Swatch` = colour sample). `ModernButton`
  is a `Control` implementing `IButtonControl`, NOT a `Button`: in dark mode WinForms lets
  Windows draw standard buttons and never calls `OnPaint`. All colours come from
  `UiPalette.Current` (`Dark` = deep navy with a teal→violet accent gradient, the default;
  `Light`), set in the `SettingsForm` constructor before the controls are built; controls
  clear themselves with `UiPalette.Behind(Parent)` (card or window colour) because nothing
  is transparent. Text on a gradient is drawn with `Graphics.DrawString` — `TextRenderer`
  needs one flat background colour. Public settable properties on these controls carry
  `DesignerSerializationVisibility.Hidden` (analyzer WFO1000). The title bar is tinted
  with `DwmSetWindowAttribute` (caption/text/border colour, Windows 11). Layout is still
  absolute pixel coordinates in two columns (788 × 576): Appearance + Values on the left,
  Top row / Bottom row + Behaviour on the right. `--settings` on the command line opens
  the window at start (used to capture it while working on it).
- **Live graphs in the settings (`App/LiveGraphs.cs`).** A "Live" card under the two columns holds `LiveGraphs`: two charts per row, in pairs — CPU / CPU temperature, GPU / GPU temperature, VRAM / VRAM temperature, RAM / power, disk read / disk write, network download / upload (the owner's order; NO FPS chart, and disk split in two, unlike `GraphOverlay`) — in `UiPalette` colours (line = accent gradient, soft fill). A row shows when either of its two is switched on; the card is sized at open from `LiveGraphs.RowCount` (56 px rows, 48 px with all six so the window still fits 1080p). It owns no data: `MainForm.HistoryPoints()` / `CurrentData` and the window's working settings are passed in as delegates, and a 500 ms `Timer` in `SettingsForm` (stopped in `Dispose`) repaints it. The CPU, GPU and RAM charts carry the detected model after their title, in the accent colour (`Spec.Detail`): `MainForm.DetectedHardware()` → `HardwareSensor.GetCpuName()` / `GetGpuName()` (LHM hardware names, no driver needed; of several adapters the one with the most `GPU Memory Total`, i.e. the card rather than the processor's built-in graphics) cleaned by `Formatting.CleanHardwareName`, plus `Formatting.InstalledMemoryLabel` (usable bytes rounded up to the next even GB: 31.1 → "32 GB"); both tested. Re-read every 20 repaints, not each one. The row of buttons (Defaults, the `ThemeToggle` sun/moon switch, Close) sits BELOW that card; `BuildGraphs` sets `ButtonsTop` and `BuildButtons` the final `ClientSize` (788 × about 940).
- **Dark / light.** Dark is the default; `AppSettings.LightMode` (the sun/moon `ThemeToggle` next to Defaults; was a tick box under Behaviour →
  "Light settings window") switches to light. Besides the palette above it drives WinForms'
  own `Application.SetColorMode` (`MainForm.ApplyColorMode`, called in the constructor
  before any control exists, and from `ApplySettings` on change; `WFO5001` is suppressed
  around the call), which is what colours the `ContextMenuStrip`, tooltips and the number
  box. Existing controls
  keep their colours, so on a change `ReopenSettings` closes the settings window and opens
  a new one in the same place (deferred with `BeginInvoke`: the change comes from that
  window's own checkbox handler). The bar and the overlay draw themselves (`BarTheme`) and
  are unaffected.
- **App themes.** `AppSettings.AppTheme` (one of `AppThemes.Names` in Core, twelve, default "Aurora"; `Normalized()` repairs unknown names; tested). The colours live in `UiPalette.Themes` (`ModernControls.cs`): window, card, border, gradient start/end and the text colour on the gradient; `UiPalette.For(name, light)` builds the palette (Aurora returns the hand-made `Dark`/`Light`, the others are derived, light variants included). `MainForm.ApplyAppLook` is the single place it is applied: `UiPalette.Current`, `BarTheme.SetAccents(start, end)` (the `FlowIn`/`FlowMid`/`FlowOut` brushes: disk/network and the "Dynamic with app's theme" value colours, lightened by `UiPalette.Legible` so dark accents stay readable on the bar) and the WinForms colour mode; a change reopens the settings window like light/dark does. Picked with `ThemePicker` (`LiveGraphs.cs`), the row of round swatches right of the `ThemeToggle`. The icon follows too: `MainForm.ThemedIcon` (Aurora = the embedded `appicon.ico`, the others drawn by `App/PulseIcon.cs`, a run-time port of `docs/make-icon.ps1` that builds a multi-size .ico in memory) and `ApplyThemedIcon` swap it on the form, the tray, the second bar and the menu header; the exe's file icon (shortcuts, Start menu) cannot follow. The Setup program always uses `UiPalette.Dark` (Aurora) - the owner's choice. Keep the two name lists (`AppThemes.Names`, `UiPalette.Themes`) in step.
- **Name.** The app is "Azza's System Monitor" since 1.0.0 (the version numbering restarted with the new name - SystemBar Indicator ended at 2.3.0, so "up to 2.3.0" in these notes means the old app); `Core/Configuration/AppIdentity` holds the display name, the identifier `AzzaSystemMonitor` (exe via `AssemblyName`, install and settings folders, scheduled task, Run value, mutex, ETW session prefix) and the legacy id `SystemBarIndicator`. Namespaces, project and solution names were deliberately NOT renamed. The installer script and the deploy scripts spell the names out themselves - change them together with `AppIdentity`. `SettingsStore.MigrateLegacy` (tested) copies `settings.json` from `%LOCALAPPDATA%SystemBarIndicator` on first start.
- **Value colours.** `AppSettings.ValueColors` (`ValueColorModes`: `Dynamic` green/yellow/red by load - the default; `Theme` teal/blue/violet by load, shown as "Dynamic with app's theme"; `DynamicCustom` by load in the user's `LowColor`/`MediumColor`/`HighColor`; `Custom` one fixed colour per `ValueKind`, the nine `*Color` properties). `MainForm.ValueBrush(kind, level)` is the single place a value's brush is chosen; the level still comes from the value's own `LoadLevels` rule. Custom brushes are cached per colour (`_customBrushes`). Settings: the "Colours" column (third column, `BuildColoursGroup`), a vertical `ChoiceGroup` plus swatch rows that are enabled only for the chosen mode. Disk/network have their own choice, `AppSettings.FlowColors` (`FlowColorModes`: `Theme` - the default, `BarTheme.FlowIn` = read/download and `FlowOut` = write/upload, which follow the app theme; `Classic` - the pre-1.0.0 pairs, disk purple/pink and network orange/cyan, `AppSettings.ClassicFlowColor`; `Custom` - the user's `DiskReadColor`/`DiskWriteColor`/`NetDownColor`/`NetUpColor`, per `FlowKind`); `MainForm.FlowBrush(kind)` is the single place those brushes are chosen. In the settings it is the "Disk & Network" block at the bottom of the Colours column; to fit it the load swatches share one row and the per-value swatches stand two to a row with short captions. The default choice of each list carries "(default)" in its caption (the owner's wish), as does the Aurora swatch's tooltip.
- **Menu.** `App/ModernMenu.cs` styles the `ContextMenuStrip` (custom `ToolStripRenderer`, `MenuGlyph` line icons in the accent gradient, a disabled first item as the header - NOT a `ToolStripLabel`, which a drop-down lays out further right - and `MinimumSize` to hold the width, since a drop-down sizes items to their text). `--menu` on the command line pops it up for capturing.
- **Setup window.** `src/SystemBarIndicator.Setup` (`AzzaSystemMonitor-Setup.exe`, shares `ModernControls.cs` as a linked file) is what users run: it embeds the Inno Setup program as `payload.exe` (`-p:PayloadPath`, done by `installer/build.ps1`), runs it with `/VERYSILENT /TASKS=...` and shows options / progress / result itself. `SelfContained=false` must stay in its csproj (the CLI flag alone produced a 120 MB file). The Inno script still does all the installing, and its `PrepareToInstall` silently runs the old "SystemBar Indicator" uninstaller (old AppId) - the owner wants no notice about that. The options page has an "Install to" row (`PathBox` + Browse; the pick gets `AzzaSystemMonitor` appended) passed as `/DIR=`; an existing install (HKLM uninstall key of the AppId, `InstallLocation`) is updated in place: Browse is disabled, no `/DIR` is sent, the button reads "Update" - keep `UninstallKey` in `SetupForm.cs` in step with the script's AppId. The sun / moon `ThemeToggle` (`App/ThemeToggle.cs`, linked like `ModernControls.cs`) re-creates the window in the other Aurora palette through the loop in `SetupProgram.Main`, carrying `SetupState`. `--light` and `--page installing|done|failed` open it on a given look and page without installing, for captures. `/DPreviewOnly` compiles a wizard that opens without elevation, for looking at only.
- **Icon.** `docs/make-icon.ps1` draws `appicon.ico` (nine sizes, each drawn on its own) and the installer artwork in `installer/art`.
- **Horizontal spacing.** `AppSettings.HorizontalSpacing` and, for the second bar, the nullable `SecondBarHorizontalSpacing` (null = follow the main bar; `HorizontalSpacingFor(secondBar)`), two sliders "Spacing, main" / "Spacing, second" (Settings → Appearance →
  "Horizontal spacing", 0..3, default 1) scales the bar's horizontal gaps through
  `MainForm.Gap(int)` — which reads `_gapScale`, set at the top of `DrawBar` for the bar being drawn — : `LabelGap`, `ValueGap`, `CellGap`, `SeparatorGap` and the 6 px
  between two bars or two rates. `EdgePad`, the text, the arrows and the bars' base length
  are not scaled. Use `Gap(...)` for any new gap; read every frame, so it applies live.
- **Decimal comma.** `AppSettings.DecimalComma` (Settings → Behaviour → "Decimal comma",
  default off) writes the bar's decimals with a comma: RAM in GB and the disk/network
  numbers (`FormatGigabytes` / `FormatDiskRate` / `FormatNetworkRate` take a
  `decimalComma` flag; they format invariant first and swap the dot afterwards). The
  app's own setting, never the system locale. The overlay is not affected.
- **DSK / NET labels.** `AppSettings.LongDiskNetworkLabels` (Settings → Behaviour →
  "DSK / NET labels", default off) labels the disk and network cells "DSK" / "NET" instead
  of "D" / "N" (`diskLabel` / `netLabel` in `DrawBar`), bars and numbers alike.
- **Temperatures and PawnIO.** LHM 0.9.6 reads CPU sensors through the signed **PawnIO**
  kernel driver (instead of the vulnerable WinRing0, which Microsoft Defender flags).
  PawnIO is installed separately (pawnio.eu); without it CPU temperature is unavailable,
  but the vulnerable driver is not loaded either.
- **Single instance.** `Program.Main` holds a named `Mutex`
  (`Local\SystemBarIndicator_SingleInstance`); a second launch exits immediately — after
  setting the named event `Local\SystemBarIndicator_ShowBar`, which the running instance waits
  on (`ThreadPool.RegisterWaitForSingleObject`, marshalled to the UI thread) to leave
  tray-only mode (taskbar button back) and re-assert topmost. Otherwise a Start-menu click
  on an app in tray-only mode would look dead. Within the first 30 s after start the request
  is ignored, though: two autostart entries at sign-in (`Install.ps1 -AutoStart` plus
  "Start with Windows") must not undo a persisted tray-only mode. For that second launch to
  start at all through the scheduled task, the task uses `MultipleInstances Parallel` —
  `IgnoreNew` would drop the `schtasks /run`. It only works between instances at the same
  elevation level (the mutex itself already throws `UnauthorizedAccessException` across
  levels), which covers both normal setups: every shortcut of an elevated install goes
  through the task, a plain copy starts the exe. `System.Threading` is fully qualified in
  `Program.cs`: a `using` would make `Timer` ambiguous with the WinForms one.
- **Always-on-top.** Kept on top by modifying the z-order in `WM_WINDOWPOSCHANGING`
  (no recursive `SetWindowPos`). That cannot help against the primary taskbar
  (`Shell_TrayWnd`): whenever it is activated (e.g. a click on a taskbar button to switch
  apps) it moves itself to the top of the topmost band, and since nothing moves our window,
  no message arrives — it covered the bar until the next timer tick. Hence a WinEvent hook,
  `SetWinEventHook(EVENT_SYSTEM_FOREGROUND)` with
  `WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS`, that calls `ForceTopMost()` on every
  foreground change (skipped while the context menu is open, like the timer).
  Out-of-context: no DLL is injected into other processes, nothing runs per frame, no
  polling — one `SetWindowPos` per app switch. The delegate is kept in a field (the GC must
  not collect it under a live hook) and unhooked in `OnFormClosing`. The 1 s timer stays as
  the safety net. Measured: the event alone still lost the race (46–95 ms covered) — the
  taskbars raise themselves once more right after, with no WinEvent of their own — and a
  15 ms WinForms timer still let one frame through. So after EVERY foreground change,
  `App/TopmostGuard.cs` watches all taskbars (`Shell_TrayWnd` and every
  `Shell_SecondaryTrayWnd`, looked up afresh: the Start menu lifts them all) for 1 s on a
  background thread: every ~1 ms (high-resolution waitable timer, not `timeBeginPeriod`) it
  checks whether a taskbar sits above the bar (`GetWindow(GW_HWNDPREV)` walk) and only then
  calls `SetWindowPos(... SWP_ASYNCWINDOWPOS)`; it sleeps on an event otherwise and is
  suspended while the context menu is open.
  **Z-order bands (measured on 26300 with the undocumented, read-only `GetWindowBand`):**
  while Start, Quick Settings or the notification centre is open — and for up to ~20 s
  after — the main taskbar sits in band 6 (`ZBID_IMMERSIVE_MOGO`, Start's band) instead of
  band 1 (`ZBID_DESKTOP`, every ordinary window's, topmost included). No desktop-band window
  can rise above that (only UIAccess windows can — needs a trusted code signature, ruled
  out), so the bar is simply hidden meanwhile; and when the taskbar drops back it lands on
  top of band 1 at a moment no event marks. The guard therefore extends its watch while any
  taskbar is in a band above 1 (polling every 4 ms, capped at 60 s per watch) and re-raises
  the bar the moment it is back. If `GetWindowBand` ever disappears, the guard falls back to
  z-order checks alone.
- **Positioning.** `SHAppBarMessage(ABM_GETTASKBARPOS)` determines the taskbar rectangle
  and edge; `MainForm.BarEdge` controls whether the overlay pops up above or below the bar
  (after a drag it is recomputed from the actual position — `UpdateBarEdgeFromPosition`).
  The window width is not fixed: after the content (with two rows, the wider row) is measured
  in `DrawBar`, every frame, it is adjusted (`ApplyPendingBarWidth`, deferred via
  `BeginInvoke` with coalescing) while the **left** edge stays put — the bar grows to the
  right and shrinks back, so a setting that changes its width never moves it off the spot
  the user chose (the owner's requirement since 2.3.0; before, the right edge was held). A
  bar the user never placed is the exception: it is re-docked to the taskbar
  (`PositionOnTaskbar`) on every width change, because its right end belongs next to the
  tray. The 520 px in the constructor is only a starting estimate. The second bar anchors
  the same way and, unplaced, sits above the main bar with the left edges together.
- **Saved position.** Settings store the **left edge** (`BarLeft`, `SecondBarLeft`) and the
  top. `BarRight` / `SecondBarRight` are the pre-2.3.0 form and are only migrated: a file
  with a right edge but no left one is restored by the right edge once more, the first
  width fit still holds it (`_legacyRight` in `MainForm` and in `SecondBar`), and the left
  edge the bar ends up at is saved while the right one is cleared. The position is written
  **only** when the user dragged the bar themselves (`OnResizeEnd` + comparison against
  the saved pair) or by that migration: writing it unconditionally would permanently stop
  the bar from following the taskbar.
  `Reset Position` clears all of them. Point validity is checked by
  `WindowPlacement` (Core, covered by tests): an unreachable position is pushed back into
  the screen, and the corrected value is saved immediately. Monitor reconfiguration is
  caught via the `WM_DISPLAYCHANGE` message in `WndProc` (not `SystemEvents`: that arrives
  off the UI thread and requires unsubscribing).
- **Clicking the bar.** Unless the bar is locked or click-through (below), the window
  returns `HTCAPTION` for any hit-test, so the system turns a press straight into
  `WM_SYSCOMMAND`/`SC_MOVE`; client-area `WM_LBUTTONDOWN/UP` never arrive,
  `WM_NCLBUTTONUP` is swallowed, and `WM_ENTERSIZEMOVE` does not arrive at all for a click
  **without** movement. The gesture is therefore decoded inside `SC_MOVE` itself:
  `base.WndProc` returns once the button is released, and if `Location` did not change it
  was a click (open the graphs). The other two title-bar gestures are intercepted for the
  same reason: `WM_NCLBUTTONDBLCLK` is dropped (a double-click would maximize the bar to
  full screen; there is nothing to bind to it either, since the first click has already
  toggled the graphs), and `WM_NCRBUTTONUP` opens the app's own menu instead of the window
  system menu — which offers "Maximize" as a second route to the same trap. `SC_MAXIMIZE`
  is refused in `WM_SYSCOMMAND` as the backstop: `Form.MaximizeBox` is **not** an option,
  because WinForms fills in the title-bar button styles only when
  `FormBorderStyle != None`, so the flag never reaches the window.
  **Lock position** (`AppSettings.LockPosition`): `WM_NCHITTEST` returns `HTCLIENT`
  instead, so no `SC_MOVE` drag loop starts; the ordinary client mouse messages arrive, and
  `OnMouseClick` opens the graphs (left) or the menu (right). **Click-through**
  (`AppSettings.ClickThrough`): `CreateParams` adds `WS_EX_TRANSPARENT`, which on the
  already layered window takes it out of hit-testing altogether — clicks go to whatever is
  underneath, and the tray icon (left = graphs, right = menu) is the only way back to the
  settings. Not done through alpha: only alpha-0 pixels pass clicks through, the content
  would still catch them. Toggled at runtime by `ApplySettings` via `UpdateStyles()`, no
  handle recreation. Click-through implies the lock, so the settings window greys out the
  Lock checkbox while it is on.
- **Minimize to tray.** Two modes, the bar on screen and fully working in both: normal
  (taskbar button "SystemBar Indicator", Alt+Tab entry) and tray-only (neither). Only
  minimizing the bar itself — a taskbar-button click (`SC_MINIMIZE`) or "Minimize to Tray"
  — enters tray-only; the item then reads "Show on Taskbar", and a second launch leaves it
  too (not in the first 30 s — see Single instance). Tray-only adds `WS_EX_TOOLWINDOW` and
  drops `WS_EX_APPWINDOW` in `CreateParams` (WinForms sets APPWINDOW since `ShowInTaskbar`
  stays true, and APPWINDOW wins over TOOLWINDOW). `WS_MINIMIZEBOX` is added by hand, in
  normal mode only, for the same reason `MaximizeBox` is ignored (no title-bar button styles
  when `FormBorderStyle == None`); without it a taskbar-button click cannot minimize the
  window at all. `SetTrayOnly` does `ShowWindow(SW_HIDE)` → `UpdateStyles()` →
  `SW_SHOWNOACTIVATE` → `ForceTopMost()`: the shell re-evaluates a taskbar button only when
  the window is shown ("Managing Taskbar Buttons"). The re-show sits in a `finally`, so an
  exception cannot leave the bar hidden. The overlay stays open — it is unowned and tracks
  the bar's bounds, which the switch does not change. **Not** `ShowInTaskbar = false`: that
  recreates the handle, changing the HWND and destroying owned windows (the settings window
  is `Show(this)`). `SC_MINIMIZE` in `WM_SYSCOMMAND` enters tray-only (ignored once there).
  Shell-wide minimizes (Win+M, Win+D, the Show-desktop corner) bypass it and must not change
  the mode: `OnResize` catches the minimized state and undoes it with
  `ShowWindow(SW_SHOWNOACTIVATE)` (deferred via `BeginInvoke`) — no mode switch, no
  activation; the bar simply stays on screen. `TrayOnly` is persisted and applied by
  `CreateParams` from the first handle creation, so a start needs no switch. The settings
  window has its own taskbar button and a minimize box; minimizing it closes it —
  everything is applied live, so nothing is lost.
- **Load colours.** Three plain steps, no gradient: `Core/Monitoring/LoadLevels` (covered by
  tests) maps a value to `LoadLevel` (`Normal`/`Elevated`/`Critical` = green/yellow/red).
  `FromUsagePercent` (CPU, GPU, VRAM: `UsageYellowAt/UsageRedAt` = 60/80 %), `FromRamPercent`
  (`RamYellowAt/RamRedAt` = 60/90 % — Windows fills RAM with caches, 80 % is ordinary),
  `FromTemperature` (`TempYellowAt/TempRedAt` = 60/80 °C — always fed Celsius, also when °F
  is shown). They take the value in the unit shown and round it exactly like the bar's text
  (`Formatting`), so the colour always matches the printed number: 59.6 °C prints "60°C" and
  is yellow. `BarTheme` maps the levels to its static Green/Yellow/Red palette brushes.
- **Drawing.** GDI+ resources live in `BarTheme` (fonts and colours that depend on settings)
  and are recreated when the theme or scale changes; the palette brushes are
  `static`, and per-graph coloured resources belong to their graph. Section order in the
  bar: CPU (+ temp) → GPU (+ temp) → RAM → VRAM (usage + temp under one `VRAM` label) →
  FPS → Disk → Network, a divider between groups; the overlay's charts follow the same order
  (CPU, CPU Temp, GPU, GPU Temp, RAM, VRAM, VRAM Temp, FPS, Disk, Net DL, Net UL). History is
  taken as a single snapshot per frame. Numeric values are drawn LEFT-aligned (right after
  their label) in fixed-width slots sized by a template (`DrawValueSlot`): "100%" for loads,
  `Formatting.TemperatureSlotTemplate` for temperatures — "99°C" (a working PC stays below
  100 °C) or "999°F" — "999" for FPS, and "999MB/s"/"999Mb/s" for disk/network shown as
  numbers (see Disk/network in the bar); a rarer wider value widens its slot instead of
  overlapping. All text is measured and drawn with `GenericTypographic` (`Tight`): the
  default format adds ~1/6 em of margin per side, which was most of the bar's slack. Gaps
  are explicit (`LabelGap`, `ValueGap` between a load and its temperature, `CellGap` before
  a divider, `SeparatorGap` after it, `EdgePad`). Dividers separate groups, never a load
  from its own temperature. The CPU-temp and GPU sections are shown through availability
  latches, so the layout jumps neither when the digit count changes nor during a brief
  sensor dropout.
  **Neither the slot width nor the line height may be cached between frames:** under
  PerMonitorV2, `MeasureString` returns pixels for the current monitor, so both are measured
  in `DrawBar`, every frame. Dividers are drawn only **between** the groups of a row
  (`LayoutRow`) — so disabled sections never leave dangling bars. Both the bar
  and the overlay are per-pixel-alpha layered windows (`WS_EX_LAYERED` in `CreateParams`)
  presented with `UpdateLayeredWindow` through `LayeredWindow.Present`. Such a window gets
  no `WM_PAINT`: frames are driven by `Invalidate()` — `OnInvalidated` queues one
  `RenderFrame` per message-loop turn, so a burst of invalidations collapses into one frame.
  The frame is rendered off-screen at the DPI of the window's own DC (`CreateGraphics()` in
  `RenderFrame`, the same DPI a `WM_PAINT` `Graphics` would carry — so the PerMonitorV2
  measuring above is unchanged): the background fill, plus an optional extra background
  (the overlay's chart cards), at the background alpha (`BackgroundOpacity`), and the
  content on its own layer, composited at the content alpha (`Opacity`). ClearType only
  where the content lands on an opaque background; over a translucent one grayscale
  anti-aliasing (ClearType needs an opaque surface). **Never** set `Form.Opacity` or
  `TransparencyKey` on these windows: WinForms would call `SetLayeredWindowAttributes`,
  which cannot be mixed with `UpdateLayeredWindow`. The background alpha is at least 1/255
  even at 0 %: alpha-0 pixels are click-through, and the bar must stay clickable and
  draggable everywhere (deliberate click-through is `WS_EX_TRANSPARENT` — see Clicking the
  bar).
  **Second row** (one flag per **value**: `AppSettings.CpuOnSecondRow` (the CPU load only),
  `CpuTempOnSecondRow`, `GpuOnSecondRow` (GPU load only), `GpuTempOnSecondRow`,
  `RamOnSecondRow`, `VramOnSecondRow` (VRAM usage only), `VramTempOnSecondRow`,
  `FpsOnSecondRow`, `DiskOnSecondRow`, `NetworkOnSecondRow`; plus `RowSpacing`): `DrawBar`
  puts every shown value on row 1 or row 2 by its flag, each row keeping the order above.
  Up to 2.0.6 the flags were per group (a load took its temperature along); the
  `*TempOnSecondRow` flags were added beside them, so `CpuOnSecondRow`, `GpuOnSecondRow` and
  `VramOnSecondRow` kept their names but now move the load/usage alone. A load and its
  temperature on the same row stay one group, as always; on different rows `Group` splits
  them into two groups, each under the same label (`CPU 19%` on one row, `CPU 56°C` on the
  other) — a bare number on the other row would not say what it measures. If either row
  comes out empty — nothing on the bottom row, or everything on it — the bar is the single
  row it always was: an empty row would only push the other one off-centre. Two rows do
  **not** make the window taller — it keeps the height derived from the taskbar
  (`PositionOnTaskbar`: taskbar height − 4 px) — so both must fit inside it. That is why they
  are placed by their ink, not by the line box: the bar's text is digits and capitals (no
  descenders), whose ink is Segoe UI's cap height, 0.70 em, while the `MeasureString` line
  box is about 1.33 em, nearly half of it empty space above the capitals and below the
  baseline — two stacked line boxes overflow the bar at larger font scales.
  `BarRows.InkTops` (Core, covered by tests) centres the pair; `RowSpacing` is a 0..1
  fraction, not pixels (clamped by `Normalized()`, NaN/infinity → 0.5), so the rows stay
  inside the bar whatever the taskbar height, DPI and font scale — 0 puts them about 2 px
  apart in the middle, 1 against the top and bottom edges (a 3 px margin, DPI-scaled). In a
  bar too low even for that, the rows stay centred, touching at worst. Like the slot widths,
  the row positions are computed in `DrawBar` every frame. The window is as wide as the
  wider row's natural width, and the shorter row is stretched to end on exactly the same
  pixel, so the two read as one block. What may take the extra width is declared per cell,
  `BarCell(Bars, Springs, Paint)`: `Bars` counts the bars that can grow (disk/network shown
  as bars: two each), `Springs` the gaps inside the cell that can widen (disk/network shown
  as numbers: one, between the ▼ and ▲ halves). A row with any bars puts all of the extra
  into them (they can grow without changing meaning); a row without bars but
  with cell springs (disk/network as numbers) puts it all into those springs, so each
  section's two rates sit at its two edges and nothing dangles before a divider; only a
  row of plain values, with neither, widens the gaps between its groups (a gap grows
  BEFORE its divider only, so whatever follows a divider starts the same distance after it
  in both rows and aligned dividers mean aligned labels). `RowSpec` in `Program.cs` makes
  that choice. A lone group of plain text has nothing to stretch and simply stays
  left-aligned. The base split is `BarRows.Share`, whose shares always add up exactly,
  where rounding each on its own could leave the two right ends a pixel apart. On top of
  that, `BarRows.AlignRow` (tested) moves the stretched row's dividers onto the other
  row's dividers where reachable — for all three kinds of row (bars, numbers, plain
  text): each target goes to the divider the even split puts nearest to it; that divider
  gets there by growing the group before it or, if that group cannot grow, the gap it sits
  in; nothing shrinks, and what is left is split evenly over the places after it
  (unreachable = the even split). Two rows of nearly the same width leave no slack for
  that, so `BarRows.AlignRows` (tested; the entry point `DrawBar` calls) may then **grow
  the bar**: if the first step put no two dividers on one x, it takes the pair of dividers
  (one per row) that needs the narrowest bar, puts both on the right-hand one of their two
  positions, and gives the growth to the places after them — at most `MaxAlignGrowth`
  (64 px at 100 %, scaled with DPI and font scale); beyond that the rows stay as the first
  step left them. So the bar's width is no longer simply the wider row's. That is why
  `LayoutRow` can report divider positions and take a per-group-and-gap stretch. Measuring
  and drawing share one code path: every `Draw*` helper of the bar takes a `draw` flag and
  only measures when it is false, so a row is measured with exactly the code that then
  draws it. Each row has its own dividers, only between its own groups, and with two rows a
  divider spans only its own row's text (about ±4 px), never reaching into the other row.
  The settings window does not show the flags as such: two groups side by side, "Top row"
  and "Bottom row", each list all ten values (CPU, CPU temperature, GPU, GPU temperature,
  RAM, VRAM usage, VRAM temperature, FPS, Disk, Network). Ticked under Top row = `Show*` on
  and the flag off, under Bottom row = both on, in neither = both off (`RowBoxes.Choice`);
  ticking one unticks its twin (`OnRowBoxChanged` swallows the twin's own event, so the
  click is applied once), so each value is in exactly one of three states. 2.0.6 had
  "Sections" plus a per-group "Second row" box instead, and a value had to be ticked in
  both to reach row 2. The two lists are pure presentation in `SettingsForm`: the settings
  file and the bar still read `Show*` + `*OnSecondRow`. Both lists mark unavailable sensors
  `(n/a)`, and their GPU/VRAM entries grey out with "Read graphics card sensors" off. "Row
  spacing" (0–100 %) sits in the Appearance group, enabled only while something is on the
  bottom row (otherwise there is nothing to space).
- **Disk/network in the bar.** By default a pair of fixed-width bars (▼ read/download,
  ▲ write/upload) — wider only when they stretch a shorter row (see Second row). Jagged
  instantaneous values are smoothed with `Ema`, and the full-scale value is an adaptive
  `AutoScale` over the recent peak (both classes in `Core`, covered by tests). The shared
  drawing method is `DrawDualBars`. The base coefficients (alpha 0.4, decay 0.97) are
  calibrated for a 1 s tick; when the poll interval changes they are recomputed
  (`SmoothingRates`, Core) — otherwise at 0.5 s the indicators would be twice as sluggish,
  and at 5 s they would be jagged.
  **Numbers instead of bars** (`AppSettings.DiskAsNumbers` / `NetworkAsNumbers`, default
  off). The second bar has its own pair,
  `SecondBarDiskAsNumbers` / `SecondBarNetworkAsNumbers` —
  nullable, null = follow the main bar, so pre-2.3.0 files look unchanged. The settings window offers ONE Bars / Numbers choice per bar ("Disk & network, bar 1 / bar 2", radio buttons, `StyleChoice`) and always writes disk and network alike; the file keeps both flags. "Bar 1" is the main bar and "bar 2" the second bar throughout that window. `DrawBar` takes
  `secondBar` for this one difference and asks `AppSettings.DiskShownAsNumbers(secondBar)`
  / `NetworkShownAsNumbers(secondBar)`; everything else is still identical on both bars.
  `DrawDualRates` draws the
  same arrows (`DrawArrow`, shared with the bars), each followed by its rate in the colour
  of that arrow and its bar: `BarTheme.DiskRead`/`DiskWrite` purple/pink, `NetDown`/`NetUp`
  orange/cyan — not `BarTheme.Value`, not a `LoadLevels` colour (a throughput has no
  green/yellow/red range). The rates are the tick's raw readings (`_current.DiskRead` …),
  not the `Ema`; the EMAs and `AutoScale`s keep updating either way, so switching back to
  bars needs no warm-up. Units come from `Formatting.FormatNetworkRate` / `FormatDiskRate`
  (Core, covered by tests): network in **bits** per second, decimal steps of 1000 (`Mb/s`,
  `Gb/s` — how connection speeds are quoted); disk in **bytes** per second, binary
  steps of 1024 (`MB/s`, `GB/s` — how disk speeds and Task Manager quote them). **Mega is
  the smallest unit** (the owner's choice since 2.3.0: no `K` form) — a slow rate reads
  "0.1" … "0.9", and under 0.05 "0.0". The
  sensors deliver network KB/s (of 1024 bytes) and disk MB/s (of 1048576 bytes), so both
  formatters first go back to bytes (network also × 8).
  At most three digits ("0.0Mb/s" … "9.9Mb/s", "10Mb/s" … "999Mb/s",
  "1.0Gb/s"): each step switches **before** rounding could add a digit (999.5 would print
  "1000"), so the text never outgrows its fixed-width `DrawValueSlot`, sized by
  `Formatting.NetworkRateSlotTemplate` "999Mb/s" / `DiskRateSlotTemplate` "999MB/s" ("M" is
  the widest unit letter) — the bar keeps its width while the units switch. A numbers cell
  has no bars but one spring, between its halves (`BarCell(0, 1, …)`; see Second row).
  The room after the label is cut into two equal halves and each rate (arrow + number) is
  centred in its half, so both fill the space they have (the owner's choice); the cell's
  width depends only on the template and the stretch, never on the values.
- **Settings.** `%LOCALAPPDATA%\SystemBarIndicator\settings.json` (next to `app.log`; the
  scheduled task runs as the same user, so the path does not change with elevation).
  Loading never throws: corrupt JSON, a `null` document or a missing file all yield
  defaults, with the reason logged. Writing is **atomic** (`.tmp` + `File.Move(overwrite)`)
  and always persists `Normalized()` — NaN/infinity are not valid JSON. `Normalized()` also
  repairs `null` in non-nullable string properties: nullable annotations do not affect
  deserialization (`RespectNullableAnnotations` is off by default). Serialization uses a
  source-generated `JsonSerializerContext`: not strictly required today (trim/AOT analyzers
  are not enabled and there are no warnings), but it stays correct if publishing is ever
  switched to trimming. Section flags are **auto-properties, not fields**:
  `System.Text.Json` silently ignores fields. Disk writes are deferred (`_saveTimer`,
  1.5 s) — dragging and sliders must not cause a storm of writes; the settings window
  applies changes immediately but recreates the theme only when fields that affect it
  changed (`AppSettings.DiffersInAppearance`; it ignores `Opacity` and `BackgroundOpacity`,
  which are applied at presentation without rebuilding GDI+ resources, and the layout
  settings — the `*OnSecondRow` flags, `RowSpacing` and `DiskAsNumbers`/`NetworkAsNumbers` —
  which `DrawBar` reads every frame, so the `Invalidate()` at the end of `ApplySettings`
  applies them live).
  `MainForm.ApplySettings` deliberately **ignores** the saved positions (`BarLeft`/`BarRight`/`BarTop` and the second bar's) and `TrayOnly` from
  the incoming snapshot: otherwise an open settings window would overwrite the position (or
  the tray-only state) with its own stale copy. `LockPosition`, `ClickThrough` and
  `ReadGpuSensors`, by contrast, are user preferences edited in that window, so they are
  applied live (click-through via `UpdateStyles()`, GPU reading via `ApplyGpuSensors`).
- **Read graphics card sensors** (`AppSettings.ReadGpuSensors`, default on) is a compatibility
  switch: concurrent GPU polling next to AMD Adrenalin / AIDA64 / HWiNFO has been reported to
  cause stutter or driver timeouts on some drivers. `HardwareSensor(readGpu)` sets LHM's
  `Computer.IsGpuEnabled`, so with it off the GPU groups (and ADL/NVAPI) are never opened —
  which is why `InitSensors()` runs **after** the settings are loaded. Toggled live through
  `HardwareSensor.GpuEnabled`; `ApplyGpuSensors` also zeroes the GPU readings and clears the
  GPU/VRAM availability latches, so those sections vanish instead of freezing. GPU sections
  do not count toward `Normalized()`'s "keep at least one section" rule while it is off; the
  overlay's GPU charts follow it too. FPS is unaffected (ETW, not the card).

- **Second bar.** `AppSettings.ShowSecondBar` (Settings → Behaviour → "Second bar", default
  off) shows `App/SecondBar.cs`: a copy of the bar in a window of its own. It owns no
  sensors, timers, theme or settings — each frame is drawn by `MainForm.PresentBarOn`, which
  runs the same `DrawBar(g, barHeight)` as the main bar, so the two cannot differ. That is
  why `DrawBar` takes the bar height and returns the content width instead of reading
  `this`; the main bar's width fit lives in `DrawMainBar`. `MainForm` invalidates both bars
  on every tick and settings change, raises both (second first, main last, so the main
  bar's owned settings window ends on top), and creates/closes the window in
  `SyncSecondBar` (`OnLoad`, `ApplySettings`); it is closed in `OnFormClosing`, before the
  shared theme is disposed. The window mechanics (styles, `SC_MOVE` click decoding,
  `WM_NCHITTEST` lock, `WM_WINDOWPOSCHANGING`, width fit, un-minimize) are **copies** of
  `MainForm`'s — change both together. Always a tool window (the main bar's tray-only style
  bits); topmost comes from `WS_EX_TOPMOST` in `CreateParams`, **not** `Form.TopMost`:
  WinForms focuses a TopMost form when it shows it, and `ShowWithoutActivation` must keep
  the focus in the settings window when the box is ticked. `SC_CLOSE` is dropped (Alt+F4
  does nothing) and it never cancels a close, so it cannot block an exit. It has its own
  `TopmostGuard` instance, disposed with its handle (which is why the guard's wait
  tolerates being disposed mid-run). Position: `SecondBarLeft` / `SecondBarTop`, saved on
  drag like the main pair and likewise kept out of the settings window's stale snapshot in
  `ApplySettings`; null = directly above the main bar; an unreachable saved spot is
  clamped into view **without** being saved, so the bar returns when the spot does. "Lock
  bars" (`LockPosition`) and click-through cover both bars; "Reset Positions" resets both.
  The graph overlay hangs on whichever bar was clicked and moves when the other is clicked
  (`GraphOverlay.AnchorTo`); the tray icon and the menu open it at the main bar.
- **No auto-update, no network.** The app is private and makes no network requests at all;
  the upstream auto-updater (GitHub Releases check, download, `swap.ps1`) was removed in
  2.0.9 together with `AppSettings.AutoUpdate`. A settings file that still has
  `"AutoUpdate"` loads fine: System.Text.Json skips unknown members. Updating means running
  a newer setup, which replaces the files and keeps `%LOCALAPPDATA%\SystemBarIndicator`.
- **Start with Windows.** `App/StartupRegistration.cs` manages the per-user
  `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` value `SystemBarIndicator` (also what
  Task Manager → Startup apps lists). The registry is the **single source of truth** — the
  flag is not in `AppSettings` — so disabling the entry in Task Manager shows up unticked
  instead of being overwritten by a stale copy, and "Defaults" in the settings window never
  turns autostart off. Task Manager does not touch the Run value when disabling: it writes a
  marker under `Explorer\StartupApproved\Run` (binary, first byte odd = disabled —
  `StartupCommand.IsApproved`), so ticking the box deletes that marker too, or the entry
  would stay disabled. The command line comes from `Core/Configuration/StartupCommand`
  (covered by tests): with `launch.vbs` next to the exe (elevated task set up by the
  installer or `Install.ps1`) it is `"<exe>" --autostart` - NOT `wscript.exe launch.vbs`,
  which Task Manager listed as "wscript.exe": the Run value must name the app's own exe to
  be listed by its name and icon. `Program.Main` sees `--autostart` first thing (before the
  mutex), and if it is not elevated and `launch.vbs` exists it runs the launcher
  (`StartupCommand.LauncherCommand`) and exits, so the app still starts elevated and has
  temperatures; if that fails it carries on unelevated. Otherwise the exe itself, unelevated. The installer writes the
  **identical** shape — change both together. `Install.ps1 -AutoStart` (a logon trigger on
  the task) still exists; with both enabled the second launch simply exits on the
  single-instance mutex, and its show request falls inside the 30 s start-up window (see
  Single instance), so tray-only mode survives.
- **Installer.** `installer/SystemBarIndicator.iss` (Inno Setup 6), compiled by
  `installer/build.ps1` into `installer/out/SystemBarIndicator-Setup-<version>.exe`, then
  packed with `installer/README-setup.txt` (ASCII, `@VERSION@` filled in, enforced by the
  script) and a generated `CHANGELOG.txt` (the release sections of `CHANGELOG.md` as plain
  text, down to `-ChangelogStopAt`, default 1.2.0; UTF-8 with BOM) into
  `SystemBarIndicator-Setup-<version>.zip`.
  Admin install into `C:\Program Files\SystemBarIndicator` (`PrivilegesRequired=admin`, one
  UAC prompt at the start; uninstall entry in HKLM; `UsedUserAreasWarning=no` because the Run
  value stays in the installing user's HKCU). `Install.ps1` still installs per-user into `%LOCALAPPDATA%\Programs` — Setup does not
  upgrade such a copy (other folder, other uninstall root); uninstall it first. Start menu
  entry, optional desktop shortcut, and two tasks, both on by default: "Start with Windows"
  (the Run value above) and "Show CPU/GPU temperatures and FPS", which runs
  `installer/task.ps1` (via ShellExec runas, no extra prompt from the elevated Setup) to
  register the scheduled task and installs `installer/launch.vbs` as the hidden launcher. It checks for the .NET 10 Desktop
  Runtime (offers the download page) and closes a running copy first. Uninstall from
  Settings → Apps removes the task, the Run entry, shortcuts and files, but keeps
  `%LOCALAPPDATA%\SystemBarIndicator` (`settings.json`, `app.log`). `task.ps1` runs
  elevated, so it stays ASCII-only (see Conventions). Unsigned → SmartScreen warns.

## Conventions

- `nullable` is enabled everywhere; `TreatWarningsAsErrors=true` (see `Directory.Build.props`).
- The build must stay warning-free.
- English for code, comments, documentation and commit messages.
- Application log: `%LOCALAPPDATA%\SystemBarIndicator\app.log`.
- `ROADMAP.md` separates what is implemented from what is merely an idea — keep that
  distinction accurate when it changes.
- **Patch notes, not a changelog (since 1.0.1, the owner's rule).** User-visible changes go
  into `PATCHNOTES.txt` at the repository root: plain ASCII text, one `Version X.Y.Z  (date)`
  section per release saying what changed since the previous version, the NEWEST ON TOP.
  `installer/build.ps1` ships it in the zip as `patchnotes.txt` and refuses to build unless
  its first section is the version being built. `CHANGELOG.md` is frozen history (up to
  1.0.0) - do not add to it, and no `CHANGELOG.txt` is produced any more. Internal
  refactors and test-only changes get no entry. Releasing (version bump, changelog, setup build)
  is manual and documented in `deploy/README.md#releasing`.
- **Desktop deployment.** `LibreHardwareMonitorLib` 0.9.6 is a RID-split package (the real
  assemblies live in `runtimes/<rid>/lib/<tfm>/`). To get a clean flat layout of a single
  version, publish with a RID into a separate folder (outside OneDrive):
  `dotnet publish src/SystemBarIndicator.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=false -o <folder>`.
  The regular `bin` sits in OneDrive and its contents can drift — do not rely on it.
  The full reproducible install is `deploy/Install.ps1` (see `deploy/README.md`); for users
  it is the setup wizard from `installer/build.ps1`.
- **Running as administrator without UAC.** The app needs admin rights (the PawnIO driver),
  but the manifest is `asInvoker`. A shortcut with the "run as administrator" flag would
  prompt for UAC every time, so a **scheduled task** is used instead (RunLevel=Highest) and
  the shortcut launches a silent `launch.vbs` → `schtasks /run` (triggering your own task
  does not require elevation). Registering the task is the only step needing admin rights
  (`Install.ps1` self-elevates for it; the installer runs `installer/task.ps1` elevated).
- **Icon.** The multi-size `src/SystemBarIndicator.App/appicon.ico` is embedded both in the
  exe (`ApplicationIcon`) and as an `EmbeddedResource` — `LoadAppIcon()` loads it for the
  tray and the window.
- **Keep `.ps1` scripts that self-elevate ASCII-only.** Non-ASCII text in a `.ps1` (UTF-8
  without a BOM) re-read by `powershell.exe` under the ANSI code page gets corrupted, and
  once broke the scheduled task (registered under a mojibake folder). Text used for
  elevated relaunch stays ASCII. This covers `deploy/*.ps1` and the elevated scripts in
  `installer/` alike.
