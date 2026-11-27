# Roadmap

Where the project stands and what may come next. Items under **Ideas** are not commitments —
they are the things most likely to be picked up, in roughly that order.

## Done

- Taskbar bar with CPU, GPU, RAM, VRAM, FPS, disk and network sections, plus CPU/GPU/VRAM
  temperature
- Fixed-width value slots and availability latches, so the layout never jumps when a value
  changes width or a sensor drops out for a tick
- Content-driven bar width, measured per frame (correct under PerMonitorV2 DPI)
- Optional second row inside the same bar height: every value — a load and its temperature
  separately — goes on the top or the bottom row, picked in the settings' "Top row" /
  "Bottom row" lists, with a row-spacing slider; the shorter row is stretched to end on
  exactly the same pixel as the longer one
- Optional power section: processor + graphics card draw in watts (not the whole PC),
  coloured against the power supply's rating
- History overlay with twelve charts over the last ~120 samples
- Smoothed disk/network dual bars — EMA plus an auto-scaling full-scale value, recalibrated
  when the poll interval changes
- Disk and network as numbers instead of bars (optional, each on its own): read/write and
  download/upload rates that pick their unit by themselves — bits per second for network,
  bytes per second for disk — in fixed-width slots, coloured like their bars
- Load and temperature colours in three plain steps (green, yellow, red; `LoadLevels`),
  with a later red threshold for RAM; the colour matches the rounded number shown
- FPS tracker: frame rate of the foreground app from Windows' frame-present events (a
  real-time ETW session, nothing injected into the game); needs the elevated task
- Tray icon with tooltip and context menu
- Appearance settings applied live: theme, opacity, font scale, section visibility, poll
  interval, °C/°F
- Background opacity independent of text opacity, down to a fully transparent background
  that stays clickable — the bar and the overlay are per-pixel-alpha layered windows
  (`UpdateLayeredWindow`)
- Position persistence, including recovery when the saved spot is no longer on screen
  (`WM_DISPLAYCHANGE`)
- Optional second bar: a copy of the bar in a window of its own, drawn by the same code,
  with its own remembered position; the graphs open at whichever bar is clicked
- Lock bars (no dragging, clicks and menu still work) and click-through, where the bar
  ignores the mouse like an RTSS on-screen display (`WS_EX_TRANSPARENT`) and the tray icon
  keeps the menu, graphs and settings within reach
- Always-on-top via z-order in `WM_WINDOWPOSCHANGING` rather than a `SetWindowPos` loop
- Single-instance guard (named mutex)
- Elevation without a per-launch UAC prompt, via a scheduled task (`deploy/Install.ps1`)
- LibreHardwareMonitorLib 0.9.6 with the signed PawnIO driver instead of WinRing0
- Unit tests for all of `Core`; CI builds and tests on `windows-latest` with warnings as errors
- Minimize to tray: a tray-only mode where the bar stays on screen but drops its taskbar
  button and Alt+Tab entry; the mode survives a restart
- Start with Windows from the settings (per-user Run entry, elevated through the scheduled
  task where it is set up; Task Manager's Startup apps toggle is respected)
- Setup wizard (Inno Setup, `installer/`): per-user install with a Start menu entry,
  optional autostart and the elevated no-UAC task as a setup option, and uninstall from
  Windows Settings → Apps — once built, it brings the elevated setup to a machine without
  a clone of the repository

## Ideas

**Distribution**
- Self-contained publish as an alternative to the framework-dependent one
- Attaching the setup wizard to every release, so users download it instead of building it
  (today that is an optional manual release step)
- Keeping the version shown in Installed apps current after an in-app update (it stays at
  the version the setup installed until the next setup run)
- Publishing the release build from CI instead of a local machine
- Code signing, to avoid the SmartScreen warning

**Monitoring**
- Research whether OEM laptops expose CPU/GPU temperature through vendor firmware interfaces
  (ACPI/WMI) that need no kernel driver. One field report confirms an Acer Nitro does, via
  `root/WMI` `AcerGamingFunction`; whether usable equivalents exist across vendors is exactly
  what needs establishing before this becomes a second sensor backend to maintain
- An opt-in `-InstallPawnIO` switch for `Install.ps1`, gated on verifying the Authenticode
  signature of the downloaded installer before running it
- Disk throughput without performance counters (ETW or `IOCTL_DISK_PERFORMANCE`), so the
  section survives a machine where the counter registry is disabled
- CPU/GPU clock speeds
- Picking a specific disk or network interface instead of aggregating all of them
- Per-core CPU load in the overlay

**Behaviour**
- Auto-hide over fullscreen apps (games, video)
- Threshold notifications
- Exporting history to CSV/JSON

**Code**
- Extract an `ISensor` interface once a third sensor family justifies it
- Localisation, if there is demand for languages other than English
