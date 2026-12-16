<h1 align="center"><img src="media/aether-core.png" alt="" width="84"><br>Aether HUD</h1>

A desktop overlay that turns local Codex activity into a moving glass globe. The core pulses while Codex works, and the globe shrinks when you switch away from the terminal. Hover to expand it again.

**[Download Aether HUD v0.2.0-beta](https://github.com/Samriel1012/Aether-HUD/releases/tag/v0.2.0-beta)**

<p align="center">
  <a href="media/aether-hud.mp4"><img src="media/aether-hud.gif" width="280" alt="Aether HUD in the Active state, with glowing blue glass strands rotating around a pulsing core"></a>
  <br>
  <a href="media/aether-hud.mp4">View the 5-second recording (MP4)</a>
</p>

Open [the offline demo](demo/Aether%20Demo.html) in a browser for a simulated tour of the earlier 2D HUD. Keep the adjacent `demo/frames` folder with the HTML file. The 3D globe runs in the desktop app.

## Download v0.2.0-beta

- Extract the ZIP and run `AetherFlow.exe`. [Windows x64](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.2.0-beta/Aether-HUD-v0.2.0-Windows-x64.zip)
- Run the installer with `python3` from a KDE Plasma Wayland session. [CachyOS](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.2.0-beta/Aether-HUD-v0.2.0-CachyOS.pyz)
- Run the 2D companion preview inside the ChromeOS Linux environment. Setup instructions are in `chromebook/README.md` inside the source archive. Native Chromebook testing is pending. [ARM64 Chromebook preview](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.2.0-beta/Aether-HUD-Chromebook-ARM64-preview.pyz)

[Release page](https://github.com/Samriel1012/Aether-HUD/releases/tag/v0.2.0-beta) · [Matching source archive](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.2.0-beta/Aether-HUD-v0.2.0-source.zip) · [SHA-256 checksums](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.2.0-beta/SHA256SUMS.txt)

In this beta, **Settings → State colors** lets you customize the palette. The glass strands move aside on **Job completed**, and the HUD slides away after five seconds outside the Codex terminal. Hover over the rounded peek tab to bring it back, or drag the tab to reposition it.

## Resize the HUD

On Windows, open **Settings** from the tray icon and move **Size**. On KDE Plasma, choose **HUD size** in the tray menu. Preview 50% to 150%, use **100%** to reset, and select **Done** to save. The HUD can shrink temporarily to fit the terminal and restores the chosen size when space permits. The minimum size is 50%.

## Position the HUD

Focus the terminal running Codex, then open **Terminal position** from the Aether tray icon. Choose one of nine positions. **Top right** restores the default. Aether remembers the choice across restarts and follows the terminal as it moves or resizes.

On Windows, choose **Place with mouse** and click inside the highlighted terminal to set a custom position. Press Esc to cancel. The HUD remains click-through during normal use. Leave at least 288 by 312 pixels of client space for the expanded HUD.

On KDE Plasma, the presets use the most recent Codex terminal geometry reported by KWin. Allow at least 320 by 344 logical pixels. Without KWin integration, the HUD uses its usual top-right screen position. Terminals with multiple tabs or windows sharing a process may be indistinguishable.

## Build Windows from the main branch

Use 64-bit Windows with the .NET Framework 4.x compiler, WPF, System.Speech and Python 3.9 or newer. Run these commands from the project root in PowerShell.

```powershell
python windows/build.py
.\windows\build\AetherFlow.exe
```

Use the tray menu for 3D mode, battery behavior, sound, fullscreen hiding and voice input. Keep the Sounds folder next to the executable. The build directory also holds local preferences, so use a writable folder. Exit any existing Aether HUD instance before trying another build.

Run `AetherFlow.exe --start` to also start a background watcher that launches the HUD when Codex opens. Running the executable without arguments starts the HUD alone. The build script does not register anything at sign-in.

To compile the optional notification companion, run `python windows/build.py --alerts`. This requires Windows Runtime metadata. Compilation alone does not register the package or grant notification access.

## Build for CachyOS from the main branch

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
