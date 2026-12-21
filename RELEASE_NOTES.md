## Show Desktop on One Monitor [[VERSION]]

A maintained fork of [ruzrobert/ShowDesktopOneMonitor](https://github.com/ruzrobert/ShowDesktopOneMonitor), rebuilt on .NET 8 because the original .NET Framework project no longer builds on modern machines. The app now ships as a self-contained single exe: no runtime install and no administrator rights needed.

### Fixes

- **Crash on monitor change (upstream #22, and the reported screenshot crash):** the monitor index was cached and used to index an array, which threw `IndexOutOfRangeException` when displays changed or the cursor was on a monitor missing from the cached list. Screens are now resolved fresh on every press, previous state is keyed by monitor device name, and any bad window is skipped instead of crashing the app. Unhandled errors no longer show the localized Windows crash dialog; they are logged in English to `%LocalAppData%\ShowDesktopOneMonitor\error.log`.
- **Shortcut degraded to plain Shift+D after Win+L (#20):** the default shortcut now uses `RegisterHotKey` with no hand-tracked modifier state, resets hook state on unlock, and re-registers after unlock for the Win+D mode.
- **Desktop did not show when a window had a modal prompt open (#21):** windows disabled by a modal dialog are enumerated again and the modal prompt itself is minimized. Windows refuses to minimize the prompt's owner (even native Win+D leaves that owner on screen), so the owner stays put; verified live on Windows 11 that the prompt minimizes and restores with the toggle.
- **Odd Alt+Tab after showing the desktop (#17):** after minimizing, activation is handed to the desktop on that monitor, so Alt+Tab starts from the desktop as expected.
- **Administrator rights (#2):** no longer required. The app runs as the invoking user with an `asInvoker` manifest. Windows of programs running elevated still cannot be minimized unless this app is also started as administrator.
- **Start with Windows on Windows 11 (#19):** replaced the old Task Scheduler instructions with a built-in per-user Run key setting, enabled from Settings or the tray menu. No scheduled task and no elevation needed.

### New

- **Configurable shortcut (#1, #15, #18):** Settings let you pick Win+Shift+D (default), Win+D (override, optional and off by default), Alt+1, Ctrl+Shift+D, or a custom combination such as a touchpad gesture binding.
- **Installer (#7, #15):** an Inno Setup installer is attached below, alongside the portable zip.
- **Tray menu:** manual "Show desktop on current monitor", Settings, Start with Windows toggle, and Exit. Double-clicking the tray icon opens Settings.
- **Single instance:** starting the app twice no longer registers the shortcut twice.
- **Settings file:** `%LocalAppData%\ShowDesktopOneMonitor\settings.json`. A corrupt file falls back to defaults instead of breaking startup. Settings from v1 (the old .NET Framework user settings) are not migrated; the defaults match v1.

### Downloads

- `ShowDesktopOneMonitor-Setup-v[[VERSION]].exe` — installer (per-user, no admin needed), with optional desktop shortcut and start-with-Windows options.
- `ShowDesktopOneMonitor-v[[VERSION]]-win-x64.zip` — portable version. Extract anywhere and run the exe.

### Notes

- The Win+D override mode uses a low-level keyboard hook and is only installed when you select it in Settings.
- The taskbar "show desktop" button still minimizes all monitors; Windows does not offer a per-monitor hook for it. The tray menu item and shortcut cover that case.
- GPL-3.0, same as upstream. Original project and the FrigoTab window-enumeration core credited in the README.
