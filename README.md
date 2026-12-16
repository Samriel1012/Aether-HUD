# Aether HUD

A desktop overlay that turns local Codex activity into a moving glass globe. The core pulses while Codex works, and the globe shrinks when you switch away from the terminal. Hover to expand it again.

Open [the offline demo](demo/Aether%20Demo.html) in a browser for a simulated tour of the earlier 2D HUD. Keep the adjacent `demo/frames` folder with the HTML file. The 3D globe runs in the desktop app.

## Windows

Use 64-bit Windows with the .NET Framework 4.x compiler, WPF, System.Speech and Python 3.9 or newer. Run these commands from the project root in PowerShell.

```powershell
python windows/build.py
.\windows\build\AetherFlow.exe
```

Use the tray menu for 3D mode, battery behavior, sound, fullscreen hiding and voice input. Keep the Sounds folder next to the executable. The build directory also holds local preferences, so use a writable folder. Exit any existing Aether HUD instance before trying another build.

Run `AetherFlow.exe --start` to also start a background watcher that launches the HUD when Codex opens. Running the executable without arguments starts the HUD alone. The build script does not register anything at sign-in.

To compile the optional notification companion, run `python windows/build.py --alerts`. This requires Windows Runtime metadata. Compilation alone does not register the package or grant notification access.

## CachyOS with KDE Plasma and Wayland

From the project root, build and check the transferable installer with Python 3.

```sh
cd linux
python3 package.py
python3 ../Aether-CachyOS.pyz --check
```

See [Linux installation and feature differences](linux/README.md) before running the installer. Native testing on CachyOS is still pending.

## Data and controls

- The HUD reads local Codex session events under `CODEX_HOME/sessions`, defaulting to `~/.codex/sessions`. Status is inferred from recent activity. Simultaneous sessions may cause mismatches.
- Window focus and fullscreen detection use local window and process information. Music reactions use playback audio levels.
- On Windows, optional F8 voice input uses the microphone and can send recognized speech to Codex on release. Optional notification previews can display private messages on screen.
- Settings and device-specific audio timing belong on your machine. Avoid sharing logs or screenshots with personal content.

## Checks

Run `AetherFlow.exe --tracking` from the Windows build directory to check session tracking. It prints the local session filename. Redact that line before sharing test output. Use `--power-test` to exercise rendering and power transitions.

Inside `linux`, run `python3 check.py` and `node validate.js`. The JavaScript tests use mocked drawing contexts. Inside `demo`, run `node CheckDemo.js` to check the bundled demo.

## License and credits

Aether HUD is distributed under the [MIT License](LICENSE). Copyright (c) 2026 Samriel1012.

The logo outline comes from [Lobe Icons](https://github.com/lobehub/lobe-icons). Its [license](LobeIcons-LICENSE.txt) applies to that asset.
