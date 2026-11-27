Azza's System Monitor @VERSION@
==============================

*** MAJOR UPDATE *** See patchnotes.txt for everything that is new: the bar is
now arranged by dragging, it has new looks, and the settings were rebuilt.

A small system monitor that sits on your taskbar: CPU, GPU, RAM, video memory,
disk and network usage, the FPS of the game in front, plus CPU and GPU
temperatures. Click it for history graphs.


INSTALL
-------
1. Double-click AzzaSystemMonitor-Setup-@VERSION@.exe.
   (It also works straight from the zip, or after "Extract All".)

2. Windows may say "Windows protected your PC". The setup is not code-signed,
   so SmartScreen does not know it yet. Click "More info", then "Run anyway".

3. Pick the options you want:
   - Start with Windows  - the monitor opens by itself when you sign in.
   - Show CPU/GPU temperatures and FPS  - these need administrator rights.
     The app gets them through a scheduled task, so it starts without asking
     every time.
   - Desktop shortcut (optional).
   - Install to  - the folder to install into; Browse... picks another.

Windows asks once (a "Yes / No" prompt) when the setup starts: the app is
installed into Program Files (C:\Program Files\AzzaSystemMonitor) unless
you picked another folder.


REQUIREMENTS
------------
- Windows 10 (version 2004 or later) or Windows 11, 64-bit.
- .NET 10 Desktop Runtime (free, from Microsoft). The setup checks for it and
  opens the download page if it is missing.
- For the CPU temperature only: the free PawnIO driver, https://pawnio.eu
  (install it once). Without it the CPU temperature stays empty; the GPU
  temperature and everything else work regardless.


USING IT
--------
- Click the bar to open or close the history graphs.
- Drag the bar to move it anywhere on screen.
- Load and temperature numbers change colour: green when low, yellow from 60
  (percent or C) and red from 80. For RAM, yellow starts at 60 percent and
  red at 90 percent, because Windows keeps memory well filled.
- FPS shows the frame rate of the program in front, e.g. your game. It is
  read from outside the game (nothing is injected, so anti-cheat is fine with
  it) and needs the "Show CPU and GPU temperatures" option from the setup.
  Without it the FPS section stays hidden. Clicking the bar or the taskbar
  does not switch away from the game. It shows "--" when nothing is drawing.
  Colours: 60 FPS or less is red, 61 to 119 yellow, 120 or more green.
- Arrange the bar in Settings, under "Layout": every value is a tile. Drag a
  tile along its row, to the other row, or to "Not shown" to hide it. Drag a
  tile's right edge to make it wider. Ctrl+click several tiles to resize them
  together to exactly the same width.
- The bottom row sits under the top one inside the same bar. Dividers of the
  two rows that come close to one another lock into line by themselves.
- "Bar 1 / Bar 2" under Layout picks which bar you are arranging. Bar 2 (the
  "Second Monitor" bar) follows bar 1 until you arrange it; "Import bar 1"
  copies bar 1's arrangement to it.
- "Look" under Layout changes how the whole bar is drawn: Classic (labels
  beside the values), Icons (small pictures instead of the labels, with their
  own colours under "Icons" if you like), or Stacked (label above the value,
  in one row only).
- "Row spacing" (under Appearance) sets how far apart the two rows are, from
  close together in the middle (0%) to the top and bottom edges of the bar
  (100%). It is greyed out until something is on the bottom row.
- "Disk & Network" (under Appearance, one choice per bar) shows disk and
  network as two bars or as two numbers: down arrow = read or download, up
  arrow = write or upload. The unit switches by itself: network in bits per
  second, like connection speeds (Mb/s, Gb/s), disk in bytes per second, like
  Task Manager (MB/s, GB/s).
- "Circle graphs" (under Values) shows the graphs as round dials.
- "Lock bars" in Settings stops the bar from being dragged. Clicking it
  still opens the graphs, and right-clicking it still opens the menu.
- "Second Monitor" in Settings shows a second bar that you can drag anywhere,
  for example onto another monitor. It remembers its own position and can
  have its own arrangement. "Lock bars" and "Click-through" apply to both bars, and
  the graphs open at the bar you click.
- "Click-through" in Settings makes the bar ignore the mouse completely: clicks
  go to whatever is underneath, handy over a game. To get back, use the tray
  icon next to the clock: right-click it > Settings... and untick
  "Click-through" (left-click it for the graphs).
- "Read graphics card sensors" in Settings is on by default. If AMD Adrenalin
  (or AIDA64, HWiNFO) ever stutters or shows a driver timeout while this app
  runs, untick it: the GPU and VRAM values disappear, FPS keeps working.
- Right-click the bar, or the tray icon next to the clock, for the menu:
  Graphs, Minimize to Tray (or Show on Taskbar), Settings..., Reset Positions
  and Exit.
- Click the tray icon to open or close the graphs too. Hover it to see the
  current load.
- Want the taskbar button gone? Minimize the bar (click its taskbar button, or
  choose "Minimize to Tray" in the menu). The bar stays on screen and works as
  usual, but the app now shows only the bar and the tray icon.
- To get the taskbar button back, choose "Show on Taskbar" in the same menu, or
  start the app again from the Start menu or desktop shortcut. Your choice is
  remembered after a restart.
- Settings... also has the colours (three ways to colour the values by load,
  disk and network colours, a theme for the app or one of your own under
  "Custom theme"), text and background opacity, font size, how often the
  values refresh, Celsius or Fahrenheit, "Start with Windows", "Lock bars"
  and "Click-through". Every colour is picked in the app's own colour picker.
  With the background at 0% only the readings are left, floating over
  whatever is behind them.
- The settings window can be resized and maximized; it scrolls when it is too
  small. Click a box's title to fold it away. The circling arrow next to the
  title puts that one box back to its defaults.

UPDATES
-------
The app does not update itself and never goes online. To update, run a newer
setup: it replaces the program and keeps your settings.


UNINSTALL
---------
Windows Settings > Apps > Installed apps > Azza's System Monitor > Uninstall.

Your settings and log are kept in %LOCALAPPDATA%\AzzaSystemMonitor. Delete
that folder by hand if you want them gone too.


Project page: https://github.com/coldneuro/SystemBarIndicator
