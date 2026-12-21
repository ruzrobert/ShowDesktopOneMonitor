# Show Desktop on One Monitor

Show the desktop (minimize or restore windows) **only on the monitor where
your cursor is**, the same way Win+D works, but per monitor.

This project began as a maintained fork of
[ruzrobert/ShowDesktopOneMonitor](https://github.com/ruzrobert/ShowDesktopOneMonitor)
and is now the standalone continuation of it, rebuilt on .NET 8 and
published as a self-contained single exe. It fixes every open upstream
bug report and adds the long-requested configurable shortcut and installer.

*Per-monitor show desktop for Windows 11 and Windows 10: a Win+D that
only affects the current monitor. Also described as show desktop on one
screen, minimize windows on the current monitor only, or multi-monitor
show desktop.*

## Features

- Press the shortcut to minimize every window on the cursor's monitor.
  Press it again to restore the windows it minimized. Windows opened in
  the meantime stay open, and windows that cannot be minimized from this
  process (for example programs running as administrator) do not block
  restoring the rest. If you manually change one of the minimized
  windows in between, the next press minimizes again, like Win+D.
- Works when a window has a modal prompt open: the prompt itself is
  minimized. Windows refuses to minimize the prompt's disabled owner
  window (even native Win+D leaves that owner on screen), so that owner
  stays put behind the minimized prompt.
- Hands activation to the desktop after minimizing, so Alt+Tab after
  showing the desktop behaves normally.
- Survives monitor changes, disconnects, and Win+L lock/unlock.
- **No administrator rights needed.** The app runs as your user. Only
  windows belonging to programs that run as administrator cannot be
  minimized by a normal launch. If you need those too, enable
  **"Always run as administrator"** in Settings: it asks once (UAC),
  then creates a scheduled task that starts the app elevated at every
  logon with no further prompts. Disabling it removes the task.
  (A manifest demanding admin on every launch would prompt at every
  single start, which is why v1's approach was removed.)
- **Start with Windows** is a built-in setting (Settings dialog or tray
  menu). It uses the per-user Run key at logon, so it works on
  Windows 11 with no Task Scheduler setup.
- Configurable shortcut (see below).
- Tray icon with a menu: manual trigger, Settings, Start with Windows, Exit.
  Double-click the tray icon to open Settings.
- Errors are logged in English to
  `%LocalAppData%\ShowDesktopOneMonitor\error.log` instead of showing
  the Windows crash dialog.

## Installation

Requirements: Windows 10 or 11, 64-bit. Nothing else to install: the exe
is self-contained.

- **Installer:** download `ShowDesktopOneMonitor-Setup-<version>.exe` from
  the [releases page](https://github.com/DetectiveLon/ShowDesktopOneMonitor/releases).
  It installs per-user (no admin needed); setup lets you choose the install
  folder (default `%LocalAppData%\Programs\ShowDesktopOneMonitor`) and
  offers optional desktop shortcut, start-with-Windows, and
  always-run-as-administrator (logon task, one UAC prompt during setup)
  options. Uninstalling removes the program files, shortcuts, the startup
  entries, and the administrator task if one was created, and asks whether
  to also delete your settings and error log.
- **Portable:** download the zip, extract it anywhere, run
  `ShowDesktopOneMonitor.exe`.

Only one instance runs at a time; launching it again does nothing.

## Usage

Default shortcut: **Win + Shift + D**

Open Settings (tray icon menu, or double-click the tray icon) to change it:

| Preset | Notes |
| --- | --- |
| Win + Shift + D | Default. Registered with Windows, no hook. |
| Win + D | Optional override of the system shortcut on the cursor's monitor only. Uses a low-level keyboard hook, installed only when you select it. |
| Alt + 1 | Handy for touchpad gesture bindings. |
| Ctrl + Shift + D |  |
| Custom... | Capture any Ctrl/Alt/Shift combination. Windows-key combinations are offered as presets because the shell owns them before apps can capture them. |

If another app already uses your shortcut, the tray icon warns you at
startup and the shortcut simply will not register.

Settings live in `%LocalAppData%\ShowDesktopOneMonitor\settings.json`.
If that file is corrupt or hand-edited into nonsense, the app falls back
to the defaults (Win+Shift+D) instead of failing to start.
Settings from the old v1 (.NET Framework user settings) are not migrated;
the defaults are the same as v1.

## Troubleshooting

- **Nothing happens when you press the shortcut:** move the cursor onto
  the monitor whose windows you want to toggle (the monitor under the
  cursor is the one that acts), and check the tray warning described above.
- **An elevated (administrator) window does not minimize:** expected
  without elevation. Enable "Always run as administrator" in Settings
  (one UAC prompt, then a logon task handles it), or start the app
  manually with right-click, "Run as administrator".
- **Something crashed:** check
  `%LocalAppData%\ShowDesktopOneMonitor\error.log`.
- **The taskbar show-desktop button still affects all monitors:** Windows
  has no per-monitor hook for that button. Use the shortcut or the tray
  menu item instead.

## Building

Requirements: .NET 8 SDK (Windows), and Inno Setup 6 if you want the
installer.

```powershell
# Tests + self-contained publish + zip (+ installer if Inno Setup is found)
.\build.ps1
```

Individual steps:

```powershell
dotnet test ShowDesktopOneMonitor.sln
dotnet publish ShowDesktopOneMonitor\ShowDesktopOneMonitor.csproj `
  -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o publish
```

Pushing a `v*` tag runs `.github/workflows/release.yml`, which builds the
zip and the installer and attaches them to a GitHub release using the
notes in `RELEASE_NOTES.md`.

## What changed in v2 (upstream issue map)

- #22 crash on monitor change: fresh screen resolution, state keyed by
  monitor device name, per-window error isolation, English error log.
- #21 modal prompt blocked show desktop: disabled owners with a visible
  popup are minimized again.
- #20 Shift+D fired without Win after unlock: RegisterHotKey for the
  default shortcut, hook state reset and hotkey re-registration on unlock,
  live modifier queries in Win+D mode.
- #19 start with Windows on Windows 11: built-in per-user Run key setting
  instead of Task Scheduler instructions.
- #17 Alt+Tab picked the wrong window: desktop receives activation after
  minimizing.
- #2 administrator rights: removed; `asInvoker` manifest, documented
  elevation limitation. v2.1 adds the opt-in always-admin logon task
  for users who need elevated windows too.
- #1, #15, #18 configurable shortcut / Win+D: Settings dialog with presets
  and a custom capture. Win+D is optional and off by default.
- #7, #15 installer: Inno Setup installer plus portable zip.
- #10 quicklaunch tip: superseded. The tray menu can trigger show desktop,
  and the installer can put a shortcut on the desktop.

## Credits

Original project by Robert Ruzin (ruzrobert), 2019. The window enumeration
core is @FrigoCoder's FrigoTab code, which lists windows the way Alt+Tab
does. The standalone continuation is maintained by DetectiveLon.

## License

GPL-3.0. See `LICENSE`. Copyright (c) 2019 Robert Ruzin and contributors.
