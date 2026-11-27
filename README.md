# SystemBar Indicator

[![CI](https://github.com/coldneuro/SystemBarIndicator/actions/workflows/ci.yml/badge.svg)](https://github.com/coldneuro/SystemBarIndicator/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/coldneuro/SystemBarIndicator)](https://github.com/coldneuro/SystemBarIndicator/releases/latest)
[![License: MIT](https://img.shields.io/badge/license-MIT-yellow.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D6)](#requirements)

A small always-on-top system monitor that sits on the Windows 11 taskbar. It shows live
CPU, GPU, RAM, VRAM, disk and network load, the frame rate of the game in front, plus
CPU/GPU/VRAM temperature, and expands into a history-graph overlay when you click it.

![The bar sitting on the taskbar: CPU load and temperature, GPU load and temperature, RAM, VRAM usage and temperature, FPS, then disk and network activity bars](docs/bar.png)

Reading left to right: CPU load and temperature, GPU load and temperature, RAM usage, how
full the video memory is and how hot it runs (under one `VRAM` label), the frame rate of
the app in the foreground (`FPS 144`), then disk (`D`) and network (`N`), each section set off by a divider. Each number lives in a fixed-width slot,
so nothing shifts sideways as values change, and its colour steps from green through
yellow to red as the load or temperature climbs. Disk and network are drawn
as a pair of bars — ▼ is read/download, ▲ is write/upload — smoothed and auto-scaled to
recent peaks, or, if you prefer, as two numbers (see *Disk and network as numbers* below).

Click the bar and it unfolds into the history overlay, covering roughly the last two minutes:

<img src="docs/graphs.png" alt="The history overlay above the bar: charts for CPU, CPU temperature, GPU, GPU temperature, RAM, VRAM usage, VRAM temperature, FPS, disk read/write and network download/upload" width="420">

The overlay tracks the bar — it follows it around the screen, shows only the sections you
have enabled, and opens downwards instead of upwards if you drag the bar to the top half of
the screen.

## Features

- **CPU** — total load and temperature
- **GPU** — load and temperature (NVIDIA / AMD / Intel)
- **RAM** — memory usage
- **VRAM** — how full the video memory is, plus its temperature, where the card exposes
  those sensors
- **FPS** — frame rate of the app in the foreground (the game you are playing), read from
  Windows' frame-present events (ETW) from outside the game: nothing is injected or
  hooked, so anti-cheat has nothing to object to. Needs administrator rights, like the
  temperatures; shows `--` when the foreground app is not drawing frames (see *Troubleshooting*)
- **Power** (optional, off by default) — watts drawn by the processor and the graphics card
  together (`PWR 312W`). Not the whole PC: nothing else reports its power. Coloured against
  your power supply's rating, set under Settings → Behaviour → "PSU (W)"
- **Disk** — read/write throughput as a smoothed dual bar, or as two numbers in bytes per
  second (KB/s, MB/s, GB/s)
- **Network** — download/upload throughput as a smoothed dual bar, or as two numbers in bits
  per second (Kb/s, Mb/s, Gb/s), the way connection speeds are quoted
- **Graph overlay** — click the bar for twelve history charts (CPU, CPU temp, GPU, GPU temp,
  RAM, VRAM, VRAM temp, power, FPS, disk R/W, net down, net up) over the last ~120 samples
- **Load colours** — load and temperature values turn green, yellow or red in three plain
  steps (see *Colours* below)
- **Two rows** — put each value on the top or the bottom row, both inside the same bar:
  the bar gets narrower, not taller (see *Top row and bottom row* below)
- **Always on top** — the bar keeps its z-order above the taskbar
- **Tray icon** — shows `CPU / RAM / GPU` in the tooltip, with a context menu
- **Minimize to tray** — minimize the bar and its taskbar button goes away while the bar
  stays on screen and keeps working; only the tray icon remains besides it, and the mode
  is remembered across restarts
- **Remembered position** — drag the bar anywhere; it returns there after a restart, and
  is pulled back on screen if that spot no longer exists
- **Lock bars** — pin the bar where it is so it can no longer be dragged; clicks and
  the menu still work
- **Click-through** — the bar ignores the mouse entirely, like an RTSS on-screen display;
  the tray icon keeps the menu, the graphs and the settings within reach
- **Second bar** — an optional copy of the bar (Settings → *Behaviour* → **Second bar**):
  the same values and look, dragged and remembered on its own — on another monitor, for
  example. Lock and click-through cover both bars, and the graphs open at the bar you click
- **Read graphics card sensors** — a compatibility switch: turn it off if reading the card
  next to AMD Adrenalin, AIDA64 or HWiNFO ever causes stutter or driver timeouts (GPU/VRAM
  values are then hidden; FPS keeps working)
- **Appearance settings** — theme, text and background opacity (down to a fully
  transparent background), font scale, which values to show and on which row, numbers or
  bars for disk and network, poll interval, °C/°F
- **Start with Windows** — one checkbox in the settings; it starts elevated, with
  temperatures, when the app was installed with them
- **Installer** — a setup wizard that installs into Program Files, with a Start menu entry,
  optional autostart and temperatures/FPS, and a regular entry under Windows Settings → Apps
  for uninstalling

## Requirements

- Windows 10 (build 19041+) or Windows 11
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download) — to run a prebuilt
  build; the [.NET 10 SDK](https://dotnet.microsoft.com/download) only if you build it
  yourself
- Administrator rights — required to read hardware temperatures (the sensor driver is
  loaded into the kernel) and the FPS counter (Windows' frame-present events need an
  elevated session)
- [PawnIO](https://pawnio.eu) — needed for **CPU** temperature, on AMD as well as Intel.
  Without it the CPU temperature reads 0 while GPU temperature still works; see
  [Troubleshooting](#troubleshooting)

## Install

### Option 1 — setup wizard (recommended)

`SystemBarIndicator-Setup-<version>.exe` installs the app for your user, the way any other
Windows program is installed. A release may carry it as an asset; otherwise build it
yourself — that needs the .NET 10 SDK and, once, [Inno Setup 6](https://jrsoftware.org/isinfo.php):

```powershell
winget install JRSoftware.InnoSetup      # once
git clone https://github.com/coldneuro/SystemBarIndicator.git
cd SystemBarIndicator
pwsh -File installer/build.ps1           # -> installer/out/SystemBarIndicator-Setup-<version>.exe
```

The build also packs that setup with a plain-text read-me into
`installer/out/SystemBarIndicator-Setup-<version>.zip` — the file to hand to someone else.

Run the setup. It asks for administrator rights once, at the start, installs into
`C:\Program Files\SystemBarIndicator`, and adds a Start menu entry, plus a desktop shortcut
if you tick it. Two options, both on by default:

- **Start with Windows** — adds the app to your startup apps (Task Manager → Startup apps).
  You can change it later in the settings.
- **Show CPU/GPU temperatures and FPS** — registers a scheduled task that starts the app
  elevated **without a UAC prompt every time** (the setup is already elevated, so this costs
  no extra prompt). Untick it and everything but temperatures and FPS still works.

The setup checks for the .NET 10 Desktop Runtime and offers its download page if it is
missing, and closes a running copy before it replaces any files. **To update**, run a
newer setup over the installed copy: it replaces the program and keeps your settings (the
app does not update itself). A copy installed per-user by the install script (option 3)
lives elsewhere; run `deploy/Uninstall.ps1` before switching to the setup. The setup is
unsigned, so SmartScreen will ask once before it starts.

### Option 2 — a plain copy, no setup

Publish a copy from a clone and run `SystemBarIndicator.exe` from that folder:

```powershell
dotnet publish src/SystemBarIndicator.App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=false -o C:\Tools\SystemBarIndicator
```

It needs the .NET 10 SDK to build and the .NET 10 Desktop Runtime to run.

Launched this way the app is **not** elevated, so temperatures stay unavailable — for those,
use option 1.

### Option 3 — install script (for developers)

Publishes the app from a clone, then sets it up so a desktop shortcut launches it
**elevated without a UAC prompt every time** — the same arrangement the setup makes, without
building a setup first:

```powershell
git clone https://github.com/coldneuro/SystemBarIndicator.git
cd SystemBarIndicator
pwsh -File deploy/Install.ps1            # add -AutoStart to also start it at logon
```

You get exactly one UAC prompt during installation — for registering the scheduled task.
See [deploy/README.md](deploy/README.md) for how and why this works, and for uninstalling.

### Option 4 — run from source

Needs the .NET 10 **SDK**, not just the desktop runtime that a prebuilt release requires.

```powershell
git clone https://github.com/coldneuro/SystemBarIndicator.git
cd SystemBarIndicator
dotnet run --project src/SystemBarIndicator.App
```

Started this way the app is **not** elevated, so temperatures will be unavailable —
everything else works.

### Uninstall

- **Setup (option 1):** Windows Settings → Apps → Installed apps → *SystemBar Indicator* →
  Uninstall. It removes the scheduled task, the startup entry, the shortcuts and the program
  files. Your settings and log in `%LOCALAPPDATA%\SystemBarIndicator` are kept — delete that
  folder by hand to remove every trace.
- **Install script (option 3):** `pwsh -File deploy/Uninstall.ps1` — see
  [deploy/README.md](deploy/README.md#uninstall).
- **Zip or source (options 2 and 4):** untick *Start with Windows* in the settings if you
  turned it on, exit the app and delete its folder.

## Usage

Right-click the tray icon — or the bar itself — for the menu:

| Item | Action |
|------|--------|
| **Graphs** | Open/close the history overlay (same as clicking the bar itself) |
| **Minimize to Tray** / **Show on Taskbar** | Drop the bar's taskbar button and Alt+Tab entry (the bar stays on screen, the tray icon remains), or bring them back — the item reads **Show on Taskbar** in tray-only mode |
| **Settings...** | Settings window — appearance and behaviour, applied live |
| **Reset Positions** | Snap the bar back to the taskbar (and the second bar back above it) and forget the saved positions |
| **Exit** | Quit |

**Moving it.** Drag the bar with the mouse — the position is remembered and restored on
the next start. Until you move it, the bar docks to the right edge of the taskbar and
follows it. If the saved spot becomes unreachable (monitor unplugged, resolution changed),
the bar is moved back into the visible area.

**Lock bars and click-through.** Both are in the settings, under *Behaviour*. With
**Lock bars** ticked the bar can no longer be dragged and stays where it is, on
whichever monitor — a click still opens the graphs and a right-click the menu.
**Click-through (ignore the mouse)** goes further: the bar no longer reacts to the mouse at
all, and every click lands on whatever is underneath, like a RivaTuner (RTSS) on-screen
display over a game. The tray icon by the clock then takes over — left-click it for the
graphs, right-click it for the menu, and **Settings...** there to turn click-through off
again. While click-through is on, *Lock bars* is greyed out: it is implied.

**Read graphics card sensors.** Also under *Behaviour*, on by default. Tools that read the
graphics card at the same moment — AMD Adrenalin's own metrics, AIDA64, HWiNFO — have been
reported to clash on some drivers (stutter, a driver timeout, AMD's Bug Report Tool popping
up). If you ever see that while this app runs, untick it: the app then never touches the
card, the GPU and VRAM values disappear, and FPS keeps working, because it comes from
Windows rather than from the card. Raising *Update every* to 1–2 s is the milder first step.

**Colours.** Load and temperature values are drawn in one of three colours — green, yellow
or red:

| | Green | Yellow | Red |
|---|---|---|---|
| CPU, GPU, VRAM usage | below 60 % | 60–79 % | 80 % and up |
| RAM | below 60 % | 60–89 % | 90 % and up |
| Temperatures | below 60 °C | 60–79 °C | 80 °C and up |

RAM turns red later because Windows keeps memory well filled with caches, so 80 % is
ordinary there. The colour is judged on the rounded number shown in the bar (59.6 °C is
drawn as "60°C" and is yellow), and temperatures are judged in Celsius even when the bar
shows °F.

**Top row and bottom row.** The settings window lists every value twice, side by side:
under *Top row* and under *Bottom row* — CPU, CPU temperature, GPU, GPU temperature, RAM,
VRAM usage, VRAM temperature, FPS, Disk and Network. Tick a value in one list and it shows
on that row; ticking it in one list unticks it in the other, and a value ticked in neither
is hidden. The bottom row sits under the top one inside the same bar — the bar keeps its
height and both rows fit inside it, so it gets narrower rather than taller. Each value
picks its own row, so a temperature can go on the other row than its load; it then shows
there under the same label, for example `CPU 19%` on top and `CPU 56°C` below. With every
value in one list — all on the top row, or all on the bottom one — the bar is a single
row, exactly as before.

The shorter row is stretched to end exactly where the longer one ends, so the two read as
one block. If it has disk or network bars, those bars get longer; if not, its gaps get
wider instead — between its sections, each divider staying in the middle, and between the
▼ and ▲ halves of disk or network shown as numbers.

**Why the bars can look long.** When a row is stretched, its disk and network bars share
all of the width the longer row leaves over — the text and the gaps stay as they are. A
disk or network section alone on a row takes all of it, so when the other row is much
longer, its two bars get very long. To even things out, move a value or two between the
rows, or show disk and network as numbers.

**Row spacing** (under *Appearance*, 0–100 %) sets how far apart the two rows are: at 0 %
they sit close together in the middle of the bar, at 100 % against its top and bottom
edges, and either way both stay inside the bar. It is greyed out until something is on the
bottom row.

**Disk and network as numbers.** Under *Appearance*, **Numbers instead of bars** has a box
for Disk and one for Network, both off by default. Tick one and that section shows two
numbers instead of two bars — ▼ read/download and ▲ write/upload — each in its bar's
colour, the same as its arrow: disk read purple, disk write pink, network download orange,
network upload cyan. The unit switches by itself:

| | Counted in | Units | Step |
|---|---|---|---|
| Network | bits per second, the way connection speeds are quoted | `Kb/s`, `Mb/s`, `Gb/s` | 1 Mb/s = 1000 Kb/s |
| Disk | bytes per second, like disk speeds and Task Manager | `KB/s`, `MB/s`, `GB/s` | 1 MB/s = 1024 KB/s |

A small *b* means bits and a capital *B* bytes; 8 bits make a byte. A number never has
more than three digits: `999Kb/s` is followed by `1.0Mb/s`, one decimal up to `9.9Mb/s`,
then `10Mb/s` up to `999Mb/s`, then `1.0Gb/s` — and the same for disk. Each number keeps
room for its widest form, so the bar does not change width when the unit switches. The
numbers show the latest reading as it is, where the bars are smoothed.

**Tray-only mode.** Normally the bar has its own taskbar button, *SystemBar Indicator*
(and an Alt+Tab entry). Minimize it — click that button or choose **Minimize to Tray** —
and the button goes away: the bar itself stays on screen and works exactly as before
(always on top, click it for graphs, drag it, right-click menu), but besides the bar the
app is only the tray icon by the clock. Win+M, Win+D and the Show-desktop corner leave the
bar alone: it stays on screen, in whichever mode it is. Choose **Show on Taskbar**, or
launch the app again (Start menu or desktop shortcut) — the running copy gets its taskbar
button back and the second launch exits. (In the app's first 30 seconds a second launch
leaves the mode alone, so two autostart entries at sign-in cannot undo it.) A left-click on
the tray icon always opens/closes the graphs. The mode is remembered, so after a restart or
sign-in the app comes back the way you left it.

**Appearance** (`Settings...`, applied live):

- text opacity, 30–100 % — the numbers, load bars and chart lines
- background opacity, 0–100 % — at 0 % only the content is left, floating over whatever is
  behind it, and the bar still takes clicks and drags anywhere on it (unless click-through
  is on); the graph overlay follows it too, chart cards included
- theme: dark, light, or a custom background colour
- font scale, 75–175 %
- row spacing, 0–100 % — how far apart the two rows are (see above)
- numbers instead of bars, for disk and for network — see above
- top row and bottom row: which values to show, and on which row — CPU, CPU temperature,
  GPU, GPU temperature, RAM, VRAM usage, VRAM temperature, FPS, disk, network (FPS is
  marked `(n/a)` when the app is not elevated) — see above
- poll interval: 0.5 / 1 / 2 / 5 s — smoothing rates are recalibrated with it
- temperature in °C or °F
- automatic update installation on or off
- start with Windows on or off
- lock position on or off — see above
- click-through on or off — see above

**Start with Windows** adds a per-user startup entry, which also appears in Task Manager →
Startup apps — disabling it there unticks the box. If the app was installed with
temperatures (the setup's *Show CPU and GPU temperatures* option, or the install script), the
entry starts it elevated through the scheduled task; otherwise it starts the exe directly,
without temperatures. **Defaults** in the settings window leaves this option alone.

The settings window has its own taskbar button while it is open. Minimizing it closes it —
every change is already applied, so nothing is lost.

## Configuration files

| Path | Contents |
|------|----------|
| `%LOCALAPPDATA%\SystemBarIndicator\settings.json` | Settings — safe to edit by hand; invalid values are silently replaced with valid ones |
| `%LOCALAPPDATA%\SystemBarIndicator\app.log` | Application log |

Writes are atomic (temp file + move), and a corrupt or missing settings file falls back to
defaults rather than failing to start.

*Start with Windows* is not stored in `settings.json`: it is the `SystemBarIndicator` value
under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` — the same entry Task Manager's
Startup apps page shows and lets you disable.

## Troubleshooting

**CPU temperature reads 0.** The CPU temperature comes from LibreHardwareMonitor, which
reads it through the kernel-level [PawnIO](https://pawnio.eu) driver — on AMD as well as
Intel. Install PawnIO once and run the app elevated (the setup with *Show CPU and GPU
temperatures* ticked, or the install script — options 1 and 3 above). GPU temperature does
not need it and works without. If the app is not elevated, no temperature is available at
all.

**The FPS section is missing or `(n/a)`.** The frame rate comes from Windows' frame-present
events (ETW), and reading them needs administrator rights — the same as temperatures. Use
the setup with *Show CPU and GPU temperatures* ticked, or the install script, so the app
starts elevated. The figure follows the foreground app: clicking the bar or the taskbar does
not switch away from the game, and it reads `--` while that app is not drawing frames (a
desktop, a paused video).

**The disk section is missing, and `app.log` mentions performance counters.** Windows
performance counters are unavailable on the machine, so disk throughput cannot be read; the
section is hidden rather than drawn as permanently idle, and the settings window marks it
`(n/a)`. CPU load is unaffected — it falls back to a kernel call that needs no counters.

The counters can be *disabled* (a policy or registry setting) or *damaged* (broken
registration), and the two need different fixes — Microsoft's
[guide to rebuilding performance counters](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/manually-rebuild-performance-counters)
covers both. Check the disable flags first, and only then rebuild with `lodctr /R`;
rebuilding alone will not re-enable counters that are switched off.

**SmartScreen warns before the app or the setup starts.** The release builds and the setup
are not code-signed. Click "More info" → "Run anyway", or build from source yourself.

## Permissions and privacy

This app reads hardware sensors, so it is worth being explicit about what it does:

- **No network access at all.** The app makes no network requests: no update check, no
  telemetry, no analytics. The network figures are read locally from the OS's counters.
- **Why administrator rights.** Temperatures come from
  [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor),
  which reads CPU sensors through a kernel driver — that needs elevation. Load, RAM, disk
  and network figures do not; without elevation the app simply omits temperatures.
- **How FPS is measured.** The same way as Intel PresentMon: a small real-time ETW session
  ("SystemBarIndicator FPS") counts the frame-present events of the foreground app on a
  background thread. Nothing is injected into the game and no API is hooked — unlike
  overlays that inject (RivaTuner, for one) — so anti-cheat has nothing to object to. It
  needs the same elevation as temperatures and no extra install.
- **PawnIO instead of WinRing0.** LibreHardwareMonitor 0.9.5+ uses the signed
  [PawnIO](https://pawnio.eu) driver rather than WinRing0, which Microsoft Defender flags
  as vulnerable. PawnIO is installed separately and only once. Without it you lose CPU
  temperature on both AMD and Intel — and importantly, the vulnerable driver is never loaded.
- **The bundled manifest is `asInvoker`**, not `requireAdministrator`. Elevation is
  arranged by the setup (when *Show CPU and GPU temperatures* is ticked) or the install
  script through a scheduled task, so nothing silently elevates itself.

## Tech stack

| Layer | Technology |
|-------|------------|
| Language | C# |
| UI | Windows Forms |
| Runtime | .NET 10 (`net10.0-windows`) |
| Drawing | GDI+ (`System.Drawing`) |
| CPU / RAM / disk / network | `PerformanceCounter`, `GlobalMemoryStatusEx`, `NetworkInterface` |
| Temperatures and GPU | [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) 0.9.6 |
| CPU sensor access | [PawnIO](https://pawnio.eu) — signed kernel driver |

## Project layout

```
src/
├── SystemBarIndicator.Core/       # net10.0 — platform-independent, unit-tested
│   ├── Models/                    #   SensorData, DataPoint, DataHistory
│   ├── Monitoring/                #   Load levels and colour thresholds, FrameCounter
│   ├── Configuration/             #   AppSettings, SettingsStore, WindowPlacement, ColorCodec,
│   │                              #   StartupCommand
│   └── Util/                      #   Formatting, Ema, AutoScale, SmoothingRates
└── SystemBarIndicator.App/        # net10.0-windows — WinForms UI + Windows sensors
    ├── Program.cs                 #   Entry point + MainForm (the taskbar bar)
    ├── GraphOverlay.cs            #   History graph overlay
    ├── SettingsForm.cs            #   Appearance settings, live preview
    ├── BarTheme.cs                #   Swappable GDI+ resources (theme, font scale)
    ├── StartupRegistration.cs     #   Start with Windows (HKCU Run entry)
    ├── Sensors/                   #   Cpu, Ram, Disk, Network, Hardware (LHM), Fps
    └── Logging/Logger.cs          #   File logger

tests/SystemBarIndicator.Tests/    # net10.0 — xUnit, covers Core
deploy/                            # Install/Uninstall scripts (see deploy/README.md)
installer/                         # Inno Setup script + build.ps1 -> the setup wizard
```

Anything that does not depend on WinForms or on the OS lives in `Core` and is unit-tested;
UI and OS access (P/Invoke, `PerformanceCounter`, LHM) live in `App`. `CLAUDE.md` holds the
detailed architecture notes — the non-obvious constraints behind the current design.

## Build and test

```powershell
dotnet build -c Release      # warnings are errors — see Directory.Build.props
dotnet test  -c Release      # xUnit
```

CI runs the same two commands on `windows-latest` for every push and pull request. The
setup wizard is built separately, with `pwsh -File installer/build.ps1` (see
[Install](#option-1--setup-wizard-recommended)).

## Contributing

Bug reports and pull requests are welcome — see [CONTRIBUTING.md](CONTRIBUTING.md).
For anything security-related, see [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE)
