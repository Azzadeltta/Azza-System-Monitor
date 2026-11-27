# Azza's System Monitor

[![License: MIT](https://img.shields.io/badge/license-MIT-yellow.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-10.0-512BD4)](https://dotnet.microsoft.com/)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D6)](#requirements)

A small system monitor that lives on the Windows taskbar. It shows what your PC is doing at
a glance — CPU, GPU, RAM, video memory, power, FPS, disk and network, with temperatures —
and you arrange it yourself by dragging: what is shown, in which order, on which row, and
how wide. Based on: https://github.com/coldneuro/SystemBarIndicator

It makes no network requests at all: no update check, no telemetry.

![The bar on the taskbar in the Icons look: CPU load and temperature, GPU load and temperature, RAM and VRAM in GB, power in watts, then disk and network bars and the FPS on a second row](docs/bar.png)

The bar above uses the **Icons** look with two rows. Everything on it is placed and sized
in the settings window, in the **Layout** box:

<img src="docs/settings.png" alt="The settings window: Appearance, Values, Layout with its draggable tiles, Behaviour, Colours and Icons boxes, the live graphs underneath, and the row of themes at the bottom" width="760">

Click the bar and it opens the history graphs:

<img src="docs/graphs.png" alt="The graph pop-up: charts for CPU, CPU temperature, GPU, GPU temperature, VRAM, RAM, power, disk read and write, network download and upload" width="420">

## What it shows

| Value | What you see |
|---|---|
| **CPU** | load and temperature |
| **GPU** | load and temperature of the graphics card (NVIDIA / AMD / Intel) |
| **RAM** | memory in use, as a percentage or in GB |
| **VRAM** | video memory in use (percentage or GB) and its temperature |
| **Power** | watts drawn by the processor and graphics card together |
| **FPS** | frame rate of the game or app in front; the monitor's refresh rate while nothing is drawing |
| **Disk** | read and write, as bars or as numbers |
| **Network** | download and upload, as bars or as numbers |

Values change colour with their load — green, yellow, red by default — and click the bar
for history graphs of everything on it.

## Arranging the bar

Open **Settings** (right-click the bar or the tray icon) and use the **Layout** box. Every
value is a tile:

- **Drag a tile** along its row, to the other row, or to *Not shown* to hide it.
- **Drag a tile's right edge** to make it wider. Disk and network bars get longer; other
  values get room after them.
- **Ctrl+click several tiles** to resize them together to exactly the same width.
- **Snapping**: dividers on the two rows that come within a few pixels of each other lock
  into line.
- **Bar 1 / Bar 2**: each bar has its own arrangement. *Import bar 1* copies the first
  bar's arrangement to the second.
- **CPU and GPU** are one tile each with their temperature; click the tile to choose load,
  temperature, or both.

Both rows fit inside the same bar, so a second row makes the bar narrower, not taller.

### Looks

| Look | What it does |
|---|---|
| **Classic** | label beside its value, thin dividers between tiles |
| **Icons** | small solid pictures instead of the text labels, in the label colour or each in a colour of your own |
| **Stacked** | the label above its value, in narrower tiles — one row only |

## Colours and themes

- **Value colours**: by load in green / yellow / red, in the theme's colours, or in three
  colours of your own. *High always in* forces one colour for anything in its high state.
- **Disk and network**: the theme's colours, the classic ones, or four of your own.
- **Themes**: thirteen built in (Aurora is the default), each in dark or light, plus a
  **Custom theme** where you pick the six colours yourself. The theme colours the settings
  window, the menu, the graphs and the app's taskbar and tray icon.
- **Colour picker**: the app's own — a colour wheel, brightness, transparency, a HEX box,
  and your recent colours.

## Graphs

- **Click the bar** for a pop-up with a history chart per value, naming your processor,
  graphics card and memory.
- **Live graphs** sit inside the settings window too.
- **Circle graphs** (Settings → Values) shows them all as round dials instead of charts.

## More

- **Second bar** for another monitor, with its own position, spacing and arrangement.
- **Lock bars** so they cannot be dragged, or **Click-through** so they ignore the mouse
  entirely (the tray icon keeps the menu within reach).
- **Minimize to tray**: the bar stays on screen but loses its taskbar button.
- **Start with Windows**, elevated without a prompt each time when installed with
  temperatures.
- **Settings window**: resizable, scrolls when small, every box folds away with a click on
  its title and has its own reset.
- Text and background opacity (down to fully transparent), font size, row spacing,
  horizontal spacing per bar, update rate, °C or °F, decimal comma.

## Requirements

- Windows 10 (version 2004 or later) or Windows 11, 64-bit
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download) — the setup checks for
  it and opens the download page if it is missing
- Administrator rights for **temperatures, FPS and power** — arranged once by the setup
- [PawnIO](https://pawnio.eu) for **CPU temperature and CPU power** only. Without it those
  two stay empty; everything else works

## Install

Run `AzzaSystemMonitor-Setup-<version>.exe` from the release zip.

1. Windows may say *"Windows protected your PC"* — the setup is not code-signed. Click
   **More info**, then **Run anyway**.
2. Pick your options:
   - **Start with Windows**
   - **Show CPU/GPU temperatures and FPS** — registers a scheduled task that starts the
     app elevated without asking every time
   - **Desktop shortcut**
   - **Install to** — the folder, `C:\Program Files\AzzaSystemMonitor` unless you choose
     another
3. Windows asks for permission once, when the setup starts.

**Updating**: run a newer setup. It replaces the program and keeps your settings; the app
never updates itself. What changed in each version is in [PATCHNOTES.txt](PATCHNOTES.txt).

**Uninstalling**: Windows Settings → Apps → Installed apps → *Azza's System Monitor* →
Uninstall. Your settings stay in `%LOCALAPPDATA%\AzzaSystemMonitor`; delete that folder by
hand to remove every trace.

## Using it

| Do this | To |
|---|---|
| Click the bar | open or close the graphs |
| Drag the bar | move it anywhere; it remembers the spot |
| Right-click the bar or the tray icon | open the menu: Graphs, Minimize to Tray, Settings, Reset Positions, Exit |
| Click the tray icon | open or close the graphs |

If the bar is set to click-through, use the tray icon next to the clock to get back to the
settings.

## Troubleshooting

**CPU temperature is empty.** It needs the [PawnIO](https://pawnio.eu) driver (install it
once) and the setup's *temperatures and FPS* option. GPU temperature works without PawnIO.

**FPS is missing.** It needs the same administrator option as temperatures. It follows the
app in front and shows the monitor's refresh rate (or `--`) while nothing is drawing.

**GPU values are missing.** Check that *Read GPU sensors* is ticked under Behaviour. It is
a compatibility switch: untick it only if AMD Adrenalin, AIDA64 or HWiNFO stutter while
this app runs.

**The disk tile is missing.** Windows performance counters are unavailable on the machine,
so disk speed cannot be read; `app.log` says so. Microsoft's
[guide to rebuilding performance counters](https://learn.microsoft.com/en-us/troubleshoot/windows-server/performance/manually-rebuild-performance-counters)
covers the fix.

## Privacy and permissions

- **No network access.** The network figures are read locally from Windows.
- **Why administrator rights.** Temperatures and power come from
  [LibreHardwareMonitorLib](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor),
  which reads CPU sensors through a kernel driver. Without elevation the app simply leaves
  those values out.
- **How FPS is measured.** From Windows' own frame-present events (ETW), from outside the
  game: nothing is injected or hooked, so anti-cheat has nothing to object to.
- **PawnIO, not WinRing0.** The signed PawnIO driver is used for CPU sensors; the
  vulnerable WinRing0 driver is never loaded.
- **Nothing elevates itself.** The app's manifest is `asInvoker`; elevation is set up by
  the installer through a scheduled task, and only if you tick the option.

## Files

| Path | Contents |
|---|---|
| `%LOCALAPPDATA%\AzzaSystemMonitor\settings.json` | your settings; invalid values are replaced with valid ones |
| `%LOCALAPPDATA%\AzzaSystemMonitor\app.log` | the application log |

## Building from source

Needs the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/Azzadeltta/Azza-s-System-Monitor.git
cd Azza-s-System-Monitor
dotnet build -c Release                          # warnings are errors
dotnet test  -c Release                          # unit tests
dotnet run --project src/SystemBarIndicator.App  # run it (not elevated: no temperatures)
```

The setup needs [Inno Setup 6](https://jrsoftware.org/isinfo.php) once
(`winget install JRSoftware.InnoSetup`), then:

```powershell
pwsh -File installer/build.ps1    # -> installer/out/AzzaSystemMonitor-Setup-<version>.zip
```

### Layout of the code

```
src/
├── SystemBarIndicator.Core/    # platform-independent rules, unit-tested
├── SystemBarIndicator.App/     # the WinForms app: bar, settings, graphs, sensors
└── SystemBarIndicator.Setup/   # the setup window around the Inno Setup installer
tests/SystemBarIndicator.Tests/ # xUnit, covers Core
installer/                      # Inno Setup script and build.ps1
deploy/                         # developer install scripts
```

Built with C#, Windows Forms and GDI+ on .NET 10. The folder and project names still say
*SystemBarIndicator*; only the app itself was renamed. `CLAUDE.md` holds the detailed
architecture notes.

## Credits

Azza's System Monitor continues from
[SystemBar Indicator](https://github.com/coldneuro/SystemBarIndicator) by its contributors
(forked at its version 1.2.0), under the same licence. Hardware readings come from
[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor).

## License

[MIT](LICENSE)
