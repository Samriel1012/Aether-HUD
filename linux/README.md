# Aether HUD for CachyOS - Plasma 6 / Wayland

Use **Check for updates** in the tray to look for newer CachyOS installers on GitHub. After you confirm, Aether checks the published SHA-256 digest and runs the installer. The update log is in `~/.config/aether/update.log` by default. Initial installation and removal use the terminal commands below.


Transfer Aether-CachyOS.pyz to your Linux desktop. In a regular Konsole session in the directory containing the file run

    python3 Aether-CachyOS.pyz

The installer uses pacman and sudo only for missing dependencies. Run the installer as your normal user. It installs into ~/.local/share/aether-hud and adds an XDG login entry and two launcher entries. Settings are in ~/.config/aether/settings.json. The first launch runs a simulated demo. Start codex normally. Aether watches for local Codex clients and hides after they exit. Use the tray to replay the demo, change settings or quit. To remove the app, keep the installer and run

    python3 Aether-CachyOS.pyz --uninstall

The watcher reads process names, process ancestry, and recent local Codex session events. Status and context remaining are estimates from the most recently changed session. Concurrent sessions and terminal multiplexers can affect matching. A temporary local KWin script reports window PID, screen geometry, fullscreen flag and cursor coordinates over session D-Bus. If unavailable the overlay stays expanded. The visualizer reads the default playback monitor with parec when idle. No audio is saved or uploaded. The default sound volume is 35%, effects initially muted. Set visual delay manually in the tray for Bluetooth. Monitor devices may need a toggle off and on after switching outputs.

The tray settings for 3D on AC power and Allow 3D on battery are independent. Battery mode defaults to off. Enabling it increases battery use.

3D uses WebGL 2 via WebKitGTK, with flat canvas fallback. A desktop with no system battery uses AC mode. No driver changes. If GPU compositing is unavailable turn off 3D. Check startup.log in the installation folder for errors. To run interactively after quitting the tray watcher

    GDK_BACKEND=wayland python3 ~/.local/share/aether-hud/hud.py demo

Linux scope: the Windows notification companion is available on Windows. The compact HUD uses your terminal process's focus, not its selected tab. Use the horizontal and vertical sliders in the Position tab for fine control, or choose one of nine presets in the tray menu. Both follow the last focused Codex window reported by KWin. The overlay appears on one screen at a time. The 3D renderer and animations are a Linux adaptation. Logo outline from Lobe Icons, license included.
