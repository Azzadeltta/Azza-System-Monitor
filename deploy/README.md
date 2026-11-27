# Deployment

A reproducible desktop install: publish, icon, and **elevated launch with no UAC prompt**
on every double-click.

For users, the recommended route is the setup wizard in [`installer/`](../installer) — build
it with `pwsh -File installer/build.ps1` (see the main [README](../README.md#install)); its
*Show CPU and GPU temperatures* option sets up the same scheduled task and launcher described
here. `Install.ps1` is the developer route: it publishes straight from a clone, with no setup
to build first. Both install into the same folder, so the setup upgrades a copy made by
`Install.ps1` in place.

## Why it works this way

The app needs administrator rights to read CPU sensors (the **PawnIO** kernel driver, via
LibreHardwareMonitor). Its manifest is `asInvoker`, so a shortcut with the "run as
administrator" flag would prompt for UAC **every single time**. Instead:

- a **scheduled task** is registered (Task Scheduler) with `RunLevel=Highest`;
- the shortcut does not point at the exe but at a silent `launch.vbs`, which triggers that
  task (`wscript` → `schtasks /run`);
- triggering **your own** task does not require elevation → no UAC prompt.

Administrator rights are needed only to *register* the task, so the script self-elevates
for exactly that step — one UAC prompt for the whole installation.

## Install

```powershell
pwsh -File deploy/Install.ps1
```

With auto-start at Windows sign-in (also without UAC):

```powershell
pwsh -File deploy/Install.ps1 -AutoStart
```

What the script does:

1. `dotnet publish` into `%LOCALAPPDATA%\Programs\SystemBarIndicator` (flat layout — LHM
   0.9.6 ships as a RID-split package).
2. Writes `launch.vbs` (the hidden task launcher).
3. Registers the `SystemBarIndicator` task with highest privileges (**the one UAC prompt**).
4. Creates a `SystemBar Indicator` desktop shortcut with the app icon and the "run as
   administrator" flag explicitly **cleared**.

After that, double-clicking the shortcut starts the indicator elevated, with no prompt.

Instead of `-AutoStart` you can tick *Start with Windows* in the app's settings: because
`launch.vbs` sits next to the exe, that entry also starts the app through the task, elevated.
Using both does no harm — the second launch exits on the single-instance mutex.

## Uninstall

```powershell
pwsh -File deploy/Uninstall.ps1               # remove task, shortcut, launch.vbs and startup entry
pwsh -File deploy/Uninstall.ps1 -RemoveFiles  # also delete the install directory
```

The startup entry is the *Start with Windows* value `SystemBarIndicator` under
`HKCU\...\CurrentVersion\Run`, plus Task Manager's disable marker of the same name under
`Explorer\StartupApproved\Run`; each is removed if present. A copy installed by the setup
wizard is uninstalled from Windows Settings → Apps → Installed apps instead.

## Requirements

- .NET 10 SDK (for `dotnet publish`).
- **PawnIO** — for CPU temperature, installed once from [pawnio.eu](https://pawnio.eu).
  Without it everything works except CPU temperature, and the vulnerable WinRing0 driver is
  never loaded.

## Note on encoding

`Install.ps1` and `Uninstall.ps1` (and the elevated scripts in `installer/`) are
deliberately **ASCII-only**. A script containing
non-ASCII characters, saved as UTF-8 without a BOM and re-read by `powershell.exe`
(Windows PowerShell 5.1) under the ANSI code page, gets corrupted — that once caused the
task to be registered under a mojibake folder name. Keep executable `.ps1` text ASCII.

## Releasing

A release is a new setup, installed by hand over the previous one: the app has no
auto-update and makes no network requests.

1. Bump `<Version>` in `Directory.Build.props`. It stamps the assembly and names the setup.
2. In [PATCHNOTES.txt](../PATCHNOTES.txt), add a `Version X.Y.Z  (YYYY-MM-DD)` section **at the
   top** with what changed since the previous version (plain ASCII text). The build refuses
   to run if the first section is not the version being built. `CHANGELOG.md` is frozen
   history and is no longer added to.
3. `dotnet build -c Release` and `dotnet test -c Release` must both pass — the build fails
   on any warning.
4. Build the setup (needs Inno Setup 6 — `winget install JRSoftware.InnoSetup`):

   ```powershell
   pwsh -File ..\installer\build.ps1   # -> ..\installer\out\SystemBarIndicator-Setup-X.Y.Z.exe and .zip
   ```

   The zip holds the setup, a `README.txt` made from `installer/README-setup.txt`, and a
   `patchnotes.txt`, a copy of `PATCHNOTES.txt`.
5. Run the new setup. It closes the running copy, replaces the program files and keeps
   `%LOCALAPPDATA%\SystemBarIndicator` (settings and log).
