# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and this
project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.0] - 2026-11-26

The first release as Azza's System Monitor. The numbering starts again with the new name;
the sections below it are the history of SystemBar Indicator, which ended at 2.3.0.

### Added

- A redesigned settings window: deep navy with teal-to-violet accents, rounded cards,
  slim gradient sliders with a round handle, square tick boxes and pill-shaped buttons,
  and a title bar in the same colour (Windows 11). It is dark by default; the sun / moon
  switch next to Defaults changes it and the right-click / tray menu to a
  light version (the window closes and reopens by itself to switch). The bar and the
  graphs keep their own colours.
- Live graphs inside the settings window: a "Live" card under the settings shows the
  history of the values that are switched on, two charts to a row, paired and in the order
  CPU, GPU, RAM + power, disk (read and write apart), network — in the window's
  own colours. FPS is left out there. The pop-up graphs at the bar are unchanged.
- The Live charts name your hardware: the detected processor and graphics card models and
  the installed memory appear next to the CPU, GPU and RAM titles (for example
  "CPU AMD Ryzen 5 7600"). On a PC with graphics built into the processor as well as a
  card, the card is the one named.
- The background colour of the Custom theme is shown as a swatch next to the choice; click
  it to pick another.
- Value colours: a new "Colours" column in the settings chooses how the numbers on the bar
  are coloured. "Dynamic" is the look so far (green, yellow, red by load). "Dynamic with
  app's theme" does the same in teal, blue and violet. "Dynamic with my colours" uses three
  colours you pick for low, medium and high load. "Fixed colour per value" gives each of
  the nine values (CPU, CPU temperature, GPU, GPU temperature, RAM, VRAM usage, VRAM
  temperature, power, FPS) one colour of its own that never changes. Click a swatch to
  pick a colour; only the swatches of the chosen mode can be changed.
- Disk and network colours are now a choice of their own, at the bottom of the "Colours"
  column: "App's theme (default)" - the theme's two colours, one for read / download and
  one for write / upload; "Classic" - the look up to 2.3.0, disk purple and pink, network
  orange and cyan; "My colours" - four colours you pick (disk read, disk write, network
  down, network up). "Dynamic" is now marked "(default)" in the list above it. To make
  room, the "My colours, by load" swatches share one row and the per-value swatches stand
  two to a row.
- Setup: an "Install to" row with the folder and a Browse button - the app can now be
  installed somewhere other than Program Files. Choosing a folder puts the app in its own
  "AzzaSystemMonitor" folder inside it. A copy that is already installed is updated where
  it is; the row then shows that folder and the button reads "Update".
- Setup: a sun / moon switch next to Cancel shows the setup window in light or dark.
- The power supply rating in the settings is a rounded box with a minus and a plus in the
  window's own style; the number can still be typed.
- The graph pop-up in a new look: the app theme's colours (dark or light), two charts to
  a row in pairs (a load with its temperature, RAM with power, disk read with write,
  download with upload), the lines in the theme's gradient. The values are written as on
  the bar - same units, same colours - disk is split into read and write, the processor,
  graphics card and memory are named, and the disk and network charts say what their top
  stands for ("max 8.0MB/s"). A chart without a partner (FPS) takes the whole row.
- FPS: while nothing in front is drawing frames, the cell shows the refresh rate of the
  monitor that bar is on, in plain text, instead of "--". Each bar shows its own monitor's. Settings → Behaviour →
  "Refresh rate if no FPS" (on by default) switches it off.
- Task Manager → Startup apps lists the app as "Azza's System Monitor" with its icon
  instead of "wscript.exe": the start-up entry now names the app itself, which passes the
  start on to its elevated task.
- Setup: the Windows permission prompt names "Azza's System Monitor Setup" instead of the
  name followed by a long random code.
- Twelve colour themes for the app: Aurora (default, the look so far), Sunset, Neon, Ember, Crimson,
  Solar, Ocean, Emerald, Rose Gold, Lavender, Cyber and Graphite. Pick one from the row of
  round swatches next to the sun / moon switch at the bottom of the settings window; each
  works in dark and in light. The theme colours the settings window, the menu, the disk and
  network indicators on the bar and the "Dynamic with app's theme" value colours - and the
  app's icon on the taskbar, in the tray and on top of the menu. The setup window, the
  shortcuts and the Start menu keep the Aurora look.
- The right-click / tray menu in the same style: the app's name on top, an icon in the
  accent gradient in front of each item, and a highlight bar on the item under the mouse.
- A new setup window in the settings window's style, with the icon, the steps and the
  three options on one screen. It replaces the standard wizard and removes an installed
  "SystemBar Indicator" by itself.
- A new icon (a heartbeat line in the accent gradient).

### Changed

- The app is now called **Azza's System Monitor** (it was "SystemBar Indicator"): window
  titles, the tray, the Start menu, the program file (`AzzaSystemMonitor.exe`), the install
  folder, the scheduled task and the startup entry. Your settings are copied over from the
  old name on first start.
- Disk and network share one pair of colours on the bar, bars and numbers alike: teal for
  read and download, violet for write and upload (they were purple/pink and orange/cyan).
- "Second bar" in the settings is now "Second Monitor"; with it off, the two "Bar 2"
  settings are greyed out.

- "Update every" and the bar's theme are no longer a drop-down, and "Disk & Network" no
  longer round option buttons: every choice is laid out side by side as a tick box, and
  ticking one unticks the others.
- Settings labels: "Theme" is now "Bar background", and the per-bar rows read
  "Spacing - Bar 1 / Bar 2" and "Disk & Network - Bar 1 / Bar 2".
- The settings are grouped in four cards — Appearance, Values (units and labels), the two
  row lists, and Behaviour — and some captions are shorter ("Click-through", "Read GPU
  sensors", "Decimal comma (15,3)"); their tooltips say the rest.

## [2.3.0] - 2026-11-26

### Added

- RAM can show the amount in use instead of a percentage: Settings → Behaviour → "RAM in
  GB" (off by default) shows `RAM 15.3GB`, in gigabytes with one decimal, counted like
  Task Manager. The colour still follows how full the memory is.
- "Decimal comma" (Settings → Behaviour, off by default) writes decimals in the bar with a
  comma instead of a dot: `15,3GB`, `1,5MB/s`. It covers RAM in GB and the disk and network
  numbers, and does not depend on Windows' regional settings.
- "DSK / NET labels" (Settings → Behaviour, off by default) labels disk and network `DSK`
  and `NET` instead of `D` and `N`.
- Each bar chooses bars or numbers for disk and network on its own: Settings → Appearance
  now has "Disk & network, bar 1" and "Disk & network, bar 2", each a choice between Bars and
  Numbers that covers disk and network together (bar 1 is the main bar, bar 2 the second
  bar). Until you change it, bar 2 keeps following bar 1, as before.
- "Spacing" sliders (Settings → Appearance, one for each bar, 0–300 % in steps of 5, 100 % by default) make a bar
  more compact or more spread out: they scale the gaps between labels, values, dividers,
  bars and numbers. The text and the padding at the bar's edges stay as they are. The
  settings window is now two columns wide instead of one tall one.

### Changed

- A bar you have placed yourself is now anchored by its left edge: when a setting makes it
  wider or narrower it grows to the right and shrinks back to the left, instead of moving
  its left end and needing to be dragged back. Your saved positions are converted
  automatically. A bar you never moved still stays docked next to the tray.
- Disk and network numbers no longer drop to kilobytes or kilobits: megabytes (disk) and
  megabits (network) are the smallest unit, so a slow rate reads `0.1MB/s` or `0.8Mb/s`
  instead of `136KB/s` or `819Kb/s`, and anything under 0.05 reads `0.0`.
- Disk and network as numbers are spread across their section: its width is split in two
  and each number is centred in its half, so the pair fills the space it has and no spare
  width is left as a hole before the divider.

### Fixed

- The dividers of the two rows now also line up when the stretched row has no bars: with
  "Numbers instead of bars" for disk or network, or when it is the row of plain values
  that is the shorter one. 2.2.1 only did this for a row with bars. The gap around a
  divider, or the space between a section's two numbers, may then differ slightly from
  its neighbours.
- Two rows of nearly the same width had too little spare room to line anything up. The bar
  now grows a little (up to 64 px at 100 %) when that is what it takes to put one divider
  of each row on the same spot; further apart than that, the rows stay as they were.

## [2.2.1] - 2026-11-19

### Changed

- With two rows, a row that is stretched through its disk/network bars now lines its
  dividers up with the other row's where it can, instead of ending a few pixels beside
  them. The bars of the two sections may then differ slightly in length.

## [2.2.0] - 2026-11-19

### Added

- Power draw in watts: tick "Power (CPU + GPU)" under Top row or Bottom row in the settings
  (off by default) and the bar shows `PWR 312W` — the processor and the graphics card added
  together, the only parts of a PC that report their power. It is not a wall-socket
  reading: motherboard, memory, drives and fans are not included. The graphs get a
  "Power CPU+GPU" chart. CPU power needs the same elevated task and PawnIO driver as CPU
  temperature; with "Read graphics card sensors" off it is the processor alone.
- The power value is coloured against your power supply: Settings → Behaviour → "PSU (W)"
  (750 by default). Yellow from half the rating and red from 80 %, after allowing 75 W for
  the parts that cannot be measured — with 750 W that is yellow from 300 W and red from
  525 W.

## [2.1.0] - 2026-11-12

### Added

- A second bar: Settings → Behaviour → "Second bar" shows a copy of the bar — same values,
  rows and appearance — that you drag anywhere and that remembers its own position. It
  first appears directly above the first bar. The graphs open at the bar you click and
  move when you click the other one.

### Changed

- "Lock position" is now "Lock bars" and covers both bars, as does click-through. The
  menu's "Reset Position" is now "Reset Positions" and resets both.

## [2.0.9] - 2026-11-07

### Removed

- The auto-update: the "Install updates automatically" setting, the "Check for Updates..."
  menu item and the daily check. The app now makes no network requests at all; to update,
  run a newer setup over the installed copy — your settings are kept.

## [2.0.8] - 2026-11-07

### Added

- Disk and network can show numbers instead of bars: Settings → Appearance → "Numbers
  instead of bars", with a box for Disk and one for Network (both off by default, so the
  bars stay the standard look). A ticked section shows two numbers, ▼ read/download and
  ▲ write/upload, each in its bar's colour, the same as its arrow: disk read purple, disk
  write pink, network download orange, network upload cyan. They show the latest reading
  rather than the smoothed one, and pick their unit by themselves, with never more than
  three digits: network in bits per second, the way connection speeds are quoted
  (`999Kb/s`, `1.0Mb/s`, `9.9Mb/s`, `10Mb/s`, `999Mb/s`, `1.0Gb/s`, steps of 1000), disk in
  bytes per second, like disk speeds and Task Manager (`KB/s`, `MB/s`, `GB/s`, steps of
  1024). Each number keeps room for its widest form, so the bar does not change width when
  the unit switches. A shorter row without bars now also stretches in the gap between the
  two numbers, not only between its sections.

### Changed

- The settings window's "Sections" and "Second row" groups are replaced by two lists side
  by side, "Top row" and "Bottom row", each with all ten values: CPU, CPU temperature, GPU,
  GPU temperature, RAM, VRAM usage, VRAM temperature, FPS, Disk and Network. Tick a value
  in either list and it shows on that row; ticking it in one list unticks it in the other,
  and a value ticked in neither is hidden. No more ticking a section in two places to get
  it onto the second row.
- The row is chosen per value instead of per section, so a temperature can sit on the other
  row than its load. It then gets its own place there, under the same label (`CPU 56°C`).
- "Row spacing" moved into the Appearance group. It is still greyed out until something is
  on the bottom row.

## [2.0.7] - 2026-11-07

### Changed

- Interim build: the new drawing of 2.0.8 (disk and network as numbers, a temperature on
  the other row than its load) with the 2.0.6 settings window, so the new options could not
  be switched on from it yet.

## [2.0.6] - 2026-11-07

### Added

- A second row in the bar: the settings get a "Second row" group with a box for each of
  CPU, GPU, RAM, VRAM, FPS, Disk and Network, and ticked sections move to a second row under
  the first, inside the same bar. The bar keeps its height, with both rows fitting inside it
  one above the other, so it gets narrower rather than taller. CPU, GPU and VRAM take their
  temperatures along. The shorter row is stretched to exactly the width of the longer one:
  the disk and network bars get longer, and a row of numbers spreads its sections out
  evenly. With no box ticked the bar is a single row, exactly as before.
- A "Row spacing" slider (0–100 %) sets how far apart the two rows are: at 0 % they sit
  close together in the middle of the bar, at 100 % against its top and bottom edges, and
  both always stay inside the bar. It is greyed out until at least one box is ticked.

## [2.0.5] - 2026-11-07

### Fixed

- After the Start menu, Quick Settings or the notification centre had been open, the bar
  could stay covered by the taskbar for up to a second once they closed. Windows moves the
  main taskbar into the Start menu's drawing layer while those are open (and for a while
  after), above every ordinary window; when it drops back, it lands on top of the bar with
  no event to react to. The bar now keeps watching while the taskbar is up there and is back
  the moment it returns. While the taskbar is in that layer the bar stays hidden — no
  ordinary always-on-top window can show above it.

## [2.0.4] - 2026-11-07

### Added

- "Read graphics card sensors" in the settings (Behaviour), on by default: a compatibility
  switch for the rare case where reading the graphics card at the same time as AMD
  Adrenalin, AIDA64 or HWiNFO causes stutter or driver timeouts, as has been reported for
  those tools on some drivers. Off, the hardware library never even opens its GPU support;
  the GPU and VRAM values are hidden, and FPS keeps working (it comes from Windows).

### Fixed

- The bar still flickered when the Windows key was pressed (opening or closing Start), on
  every monitor: Windows lifts all taskbars, not just the main one, around such a change of
  the active window. The bar now guards against every taskbar after any change of the active
  window, not only after a click on the main taskbar.

## [2.0.3] - 2026-11-07

### Changed

- A more compact bar, same font: values sit right after their label, the gaps between
  values and dividers are smaller, and text no longer carries the invisible margins GDI+
  adds around every string. The room kept for a load's widest value ("100%") now follows
  the number instead of preceding it, so the bar still never changes width as numbers
  change. Temperatures keep room for two digits in °C (three in °F), since a working PC
  stays below 100 °C; a higher reading widens its slot rather than being cut off.
- The setup installs into `C:\Program Files\SystemBarIndicator` instead of the per-user
  `%LOCALAPPDATA%\Programs` folder. It asks for administrator rights once, at the start, and
  registers the temperatures/FPS task without a second prompt; the entry in Settings → Apps
  is now machine-wide. The in-app updater can write to Program Files only while the app
  runs elevated, which the temperatures/FPS option provides. A per-user copy (from an older
  setup or `Install.ps1`) is not upgraded in place — uninstall it first.

## [2.0.2] - 2026-11-07

### Added

- FPS tracker: a new `FPS` section in the bar, after VRAM, shows the frame rate of the app in
  the foreground — the game you are playing — as `FPS 144` in a fixed-width slot. Coloured
  the other way round from a load: 60 or less red, 61–119 yellow, 120 or more green. It
  reads `--` while the foreground app is not drawing frames (the desktop, idle windows, and
  browsers or Electron apps, which draw from a separate process), and clicking the bar, the
  taskbar, Start or Search does not switch away from the game. The value is averaged over
  the update interval, like every other measurement. The history overlay gets an `FPS`
  chart, and Settings → Sections an `FPS` checkbox (on by default).
- Frames are counted the way Intel PresentMon does it: from Windows' frame-present events
  (ETW), read from outside the game — DirectX 9–12 from the runtimes' events, Vulkan and
  OpenGL from the graphics kernel's, never both for one game. Nothing is injected or hooked
  and no other process is ever opened, so anti-cheat has nothing to object to, unlike
  overlays that inject. It is one small real-time ETW session and a background thread,
  running only while the FPS section is on; measured at well under 0.1 % of the CPU. Known
  gap: Vulkan or OpenGL in legacy exclusive fullscreen shows `--`.
- FPS needs administrator rights, like the temperatures — the setup's *Show CPU and GPU
  temperatures* option provides them. Without them the section is hidden and the settings
  window marks it `(n/a)`.

### Changed

- Value colours are three plain steps again — green, yellow, red, no orange — replacing the
  2.0.1 gradient. CPU, GPU and VRAM load: yellow from 60 %, red from 80 %. RAM: yellow from
  60 %, red from 90 % (Windows keeps memory well filled with caches, so 80 % is ordinary).
  Temperatures: yellow from 60 °C, red from 80 °C, always judged in Celsius. The colour is
  decided on the number as shown, so "60°C" is yellow even when the sensor read 59.6.
- Temperatures carry a degree sign: `55°C` (or `131°F`) instead of `55C`, in the bar and
  in the history overlay.

## [2.0.1] - 2026-11-07

### Added

- Colour gradient: load and temperature values in the bar no longer jump between four fixed
  colours (green, yellow, orange, red); they shade smoothly from green when low through
  yellow when average to red when high. A load is pure green up to 25 %, yellow at 60 % and
  red from 90 %; a temperature is green up to 45 °C, yellow at 65 °C and red from 90 °C —
  always judged in Celsius, also when °F is shown. The blend runs in OKLab, so the shades
  in between stay bright instead of turning the muddy olive a plain RGB blend gives.
- "Lock position" in the settings (Behaviour): the bar can no longer be dragged and stays
  where it is, on whichever monitor. A click still opens the graphs and a right-click the
  menu.
- "Click-through (ignore the mouse)" in the settings (Behaviour): the bar ignores the mouse
  completely and every click goes to whatever is underneath, like a RivaTuner (RTSS)
  on-screen display. The menu, the graphs and the settings stay reachable through the tray
  icon (left-click for the graphs, right-click for the menu). While it is on, "Lock
  position" is greyed out, since it is implied.

### Changed

- New section order in the bar: CPU (load and temperature), GPU (load and temperature),
  RAM, VRAM, disk, network, each set off by a divider. VRAM usage and VRAM temperature are
  now a section of their own under one `VRAM` label instead of the tail of the GPU section.
  The history overlay's charts follow the same order: CPU, CPU temp, GPU, GPU temp, RAM,
  VRAM, VRAM temp, disk, net down, net up.
- The bar's text — labels and values — is bold, so it stays legible on a transparent
  background and over a busy taskbar.

## [2.0.0] - 2026-11-07

### Added

- Background opacity, independent of the text: in the settings, the old "Opacity" slider is
  now "Text opacity" (30–100 %, for the text, load bars and chart lines), and a new
  "Background" slider (0–100 %, default 92 %) fades the window background on its own. At
  0 % only the content is left, floating over whatever is behind it, and the bar still
  takes clicks and drags everywhere. It applies to the bar and the graph overlay alike; in
  the overlay the chart cards fade with the background.
- Minimize to tray: the bar now has a taskbar button ("SystemBar Indicator") while it is on
  screen. Minimizing it — that button, or the new "Minimize to Tray" menu item (right-click
  the bar or the tray icon) — switches to tray-only mode: the bar stays on screen and works
  as before (always on top, click for graphs, drag, right-click menu), but the taskbar
  button and the Alt+Tab entry are gone, so besides the bar the app is just the tray icon by
  the clock. Win+M, Win+D and Show desktop leave the bar on screen and its mode as it is.
  The same menu item reads "Show on Taskbar" in that mode, and launching the app again
  (Start menu, desktop shortcut) puts the taskbar button back on the running copy — except
  in its first 30 seconds, so two autostart entries at sign-in cannot undo the mode. The
  mode is remembered, so a restart or sign-in comes back the same way. The settings window
  also gets its own taskbar button and a minimize button, which closes it.
- "Start with Windows" in the settings: a per-user startup entry (the `SystemBarIndicator`
  value under `HKCU\...\CurrentVersion\Run`, also listed in Task Manager → Startup apps).
  Where the elevated scheduled task is set up, the entry starts the app through it, so
  temperatures work; otherwise it starts the exe directly. Disabling the entry in Task
  Manager shows up as unticked, and "Defaults" never turns it off.
- A setup wizard (Inno Setup 6, built with `installer/build.ps1`): a per-user install into
  `%LOCALAPPDATA%\Programs\SystemBarIndicator` without administrator rights, a Start menu
  entry, an optional desktop shortcut, and the options "Start with Windows" and "Show CPU
  and GPU temperatures" (registers the elevated scheduled task — one UAC prompt). It checks
  for the .NET 10 Desktop Runtime, closes a running copy first, upgrades an `Install.ps1`
  copy in place, and uninstalls from Windows Settings → Apps, keeping `settings.json` and
  `app.log`. The build also packs the setup with a short read-me into
  `SystemBarIndicator-Setup-<version>.zip` for sharing.

### Changed

- `deploy/Uninstall.ps1` also removes the "Start with Windows" entry.
- The scheduled task now allows a second instance to start (`MultipleInstances Parallel`
  instead of `IgnoreNew`), so a second launch can reach the running app; re-run
  `deploy/Install.ps1` (or the setup) to update an existing task.
- A divider now separates the VRAM values from the GPU ones in the bar, like the dividers
  between sections.

### Fixed

- The bar flickered on the main monitor's taskbar: whenever that taskbar became the active
  window — for example on a click on a taskbar button to switch apps — Windows lifted it
  above all always-on-top windows, covering the bar for up to a second until the bar pulled
  itself back up. The bar now reclaims its place as soon as the active window changes, and
  keeps it while the taskbar handles the click.
- The labels in the bar ("CPU", "RAM", …) sat about 2 px higher than their values: both
  were drawn from the same top edge in different font sizes. They now share one baseline.

## [1.2.0] - 2026-09-12

### Added

- VRAM usage: how full the video memory is, as a percentage in the bar in front of the VRAM
  temperature (`VRAM 31% 56C`), as a tenth chart in the history overlay, and as its own
  section checkbox in the settings. Read straight from the card where it is reported that
  way, derived from the used/total pair otherwise, and hidden where neither is available.

### Fixed

- GPU load could be read off a memory sensor on a card that does not enumerate "GPU Core"
  first: "GPU Memory" is how full the VRAM is and "GPU Memory Controller" is the load on the
  memory bus, and neither is the load of the GPU itself.

## [1.1.1] - 2026-08-31

### Added

- CPU load now survives a machine whose Windows performance counters are unavailable: it
  falls back to a kernel call (`GetSystemTimes`) that needs no counter registry, at startup
  or if the counter breaks later while running.

### Changed

- The disk section is hidden, and marked `(n/a)` in the settings, when the performance
  counters it needs are unavailable — instead of drawing bars that claim the disk is idle.
  A one-time notification explains it, with a Troubleshooting entry in the README.
- Failed update checks are logged by what actually went wrong: an unreachable network is a
  warning and is not repeated on every check, while an unexpected answer from GitHub stays
  an error. Connection attempts also give up sooner.

### Fixed

- A performance counter that broke *after* startup aborted the whole polling cycle — every
  sensor, the graph history and the repaint with it — once per second. CPU and disk counters
  now fail on their own.
- The README no longer claims the app makes no network requests; it has contacted the GitHub
  Releases API since 1.1.0. What is and is not sent is now spelled out.
- Performance counters left undisposed when a sensor failed partway through starting up.

## [1.1.0] - 2026-08-30

### Added

- Auto-update: the app checks GitHub Releases shortly after start and then daily, and
  installs a newer version by itself — download, SHA-256 verification (when the release
  ships `SHA256SUMS.txt`), file swap after exit and a restart through the scheduled task.
  "Install updates automatically" in the settings turns it off; "Check for Updates..." in
  the tray menu asks on demand and reports the outcome either way.
- VRAM temperature: shown in the bar next to the GPU temperature (under a dim `VRAM`
  label), as a ninth chart in the history overlay, and as its own section checkbox in the
  settings. Available where LibreHardwareMonitor exposes a GPU memory temperature sensor
  (NVIDIA "GPU Memory Junction", AMD "GPU Memory"); hidden otherwise.

## [1.0.0] - 2026-08-10

First public release. The feature set below grew over the project's private history; the
individual steps are in the commit log.

### Added

- Taskbar bar with CPU, RAM, GPU, disk and network sections plus CPU and GPU temperature,
  coloured by load level.
- History overlay with eight charts over the last ~120 samples — click the bar to open it.
  It follows the bar around the screen and flips to open downwards near the top edge.
- Smoothed disk and network dual bars: an EMA over the raw counters and an auto-scaling
  full-scale value, both recalibrated when the poll interval changes.
- Fixed-width value slots and sensor availability latches, so the layout never jumps when a
  number changes width or a sensor drops out for a tick.
- Content-driven bar width, measured every frame so it stays correct under PerMonitorV2 DPI.
- Appearance settings applied live: theme, opacity, font scale, section visibility, poll
  interval and °C/°F, stored in `%LOCALAPPDATA%\SystemBarIndicator\settings.json`.
- Position persistence, including recovery when the saved spot is no longer on screen
  (monitor unplugged, resolution changed).
- Tray icon with a load tooltip and a context menu; the same menu opens on a right-click on
  the bar itself.
- Always-on-top by adjusting the z-order in `WM_WINDOWPOSCHANGING` rather than looping on
  `SetWindowPos`.
- Single-instance guard (named mutex).
- Hardware temperatures via LibreHardwareMonitorLib 0.9.6 and the signed PawnIO driver, so
  the vulnerable WinRing0 is never loaded.
- `deploy/Install.ps1` — a reproducible install that launches the app elevated **without** a
  UAC prompt on every start (scheduled task plus a silent launcher).
- Prebuilt `win-x64` binaries attached to the release, so running the app no longer requires
  the .NET SDK.
- Unit tests covering all of `Core`; CI builds and tests on `windows-latest` with warnings
  as errors.

[Unreleased]: https://github.com/coldneuro/SystemBarIndicator/compare/v1.0.0...HEAD
[1.0.0]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.3.0...v1.0.0
[2.3.0]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.2.1...v2.3.0
[2.2.1]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.2.0...v2.2.1
[2.2.0]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.1.0...v2.2.0
[2.1.0]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.9...v2.1.0
[2.0.9]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.8...v2.0.9
[2.0.8]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.7...v2.0.8
[2.0.7]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.6...v2.0.7
[2.0.6]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.5...v2.0.6
[2.0.5]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.4...v2.0.5
[2.0.4]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.3...v2.0.4
[2.0.3]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.2...v2.0.3
[2.0.2]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.1...v2.0.2
[2.0.1]: https://github.com/coldneuro/SystemBarIndicator/compare/v2.0.0...v2.0.1
[2.0.0]: https://github.com/coldneuro/SystemBarIndicator/compare/v1.2.0...v2.0.0
[1.2.0]: https://github.com/coldneuro/SystemBarIndicator/compare/v1.1.1...v1.2.0
[1.1.1]: https://github.com/coldneuro/SystemBarIndicator/compare/v1.1.0...v1.1.1
[1.1.0]: https://github.com/coldneuro/SystemBarIndicator/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/coldneuro/SystemBarIndicator/releases/tag/v1.0.0
