## Show Desktop on One Monitor [[VERSION]]

### New in this release

- **Always run as administrator (opt-in):** a new Settings checkbox. Enabling it relaunches the app elevated with one UAC consent and creates a "Run with highest privileges" scheduled task at logon, so the app starts elevated at every logon with no further prompts and can show the desktop on elevated programs too. Disabling it removes the task and the Run key stays off while admin mode is on, so only one instance ever starts. The installer also offers this as an optional during-setup choice (one UAC prompt while installing). Declining the UAC prompt simply turns the setting back off.
- **Installer now asks about your data on uninstall:** uninstalling removes the program files, shortcuts, startup entries, and the administrator task if present, then asks whether to also delete settings and the error log from `%LocalAppData%\ShowDesktopOneMonitor`. Silent uninstalls keep the data.

### Fixes and hardening since v2.0.0

- First launch after installing with the startup option no longer deletes the installer's startup entry: the app now treats the registry Run key as the startup truth on launch.
- Unlock recovery (the Win+L case from upstream #20) now re-registers the hotkey on the UI thread that owns the hotkey window instead of a thread-pool thread.
- The Win+D hook no longer runs the whole toggle inline; it queues it to the UI thread so Windows cannot time the hook out and leak the Win key into the Start menu.
- A failed shortcut registration no longer resurrects a stale shortcut after unlock; recovery retries the configured one.
- Fixed a broken DWM cloaked-window check inherited from the original code (wrong buffer size meant windows on other virtual desktops were not filtered).
- Desktop-focus fallbacks now match the correct monitor on multi-monitor setups and verify the desktop actually took foreground.
- Custom shortcut capture now explains when a bare key needs a modifier instead of silently changing it on save.

### Downloads

- `ShowDesktopOneMonitor-Setup-v[[VERSION]].exe` — installer (per-user, no admin needed to install). You can choose the install folder during setup; optional desktop shortcut, start-with-Windows, and administrator-task options.
- `ShowDesktopOneMonitor-v[[VERSION]]-win-x64.zip` — portable version. Extract anywhere and run the exe.

### Notes

- Administrator mode is off by default. Normal windows never need it.
- The taskbar "show desktop" button still minimizes all monitors; Windows does not offer a per-monitor hook for it.
- GPL-3.0, same as upstream. Original project and the FrigoTab window-enumeration core credited in the README.
- For the full list of upstream bug fixes (crash on monitor change, modal prompts, Shift+D after unlock, Windows 11 startup, Alt+Tab focus, admin rights, configurable shortcut, installer), see the v2.0.0 release notes.
