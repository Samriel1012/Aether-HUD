<h1 align="center"><img src="media/aether-core.png" alt="" width="84"><br>Aether HUD</h1>

A desktop overlay for Codex CLI that shows live activity as a glass globe or a lightweight 2D dial.

**[Download Aether HUD v0.4.0-beta](https://github.com/Samriel1012/Aether-HUD/releases/tag/v0.4.0-beta)**

<p align="center">
  <a href="media/aether-hud-v0.4.mp4"><img src="media/aether-hud-v0.4.gif" width="304" alt="Aether HUD changes from blue Active to gold Running, revealing a glowing star inside the glass globe."></a>
  <br>
  <a href="media/aether-hud-v0.4.mp4">View the six-second recording (MP4)</a>
</p>

## Install

| Platform | Download and run |
| --- | --- |
| Windows x64 | Open Setup to install Aether for your account. It adds a Start menu shortcut and offers an optional watcher at sign-in. [Windows Setup](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.4.0-beta/Aether-HUD-v0.4.0-Windows-Setup-x64.exe) |
| CachyOS with KDE Plasma Wayland | Run `python3 Aether-HUD-v0.4.0-CachyOS.pyz` from a terminal. The installer uses Pacman for missing desktop dependencies. [CachyOS installer](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.4.0-beta/Aether-HUD-v0.4.0-CachyOS.pyz) |
| ARM64 Chromebook | Run the 2D companion preview inside the ChromeOS Linux development environment. Setup instructions are in `chromebook/README.md` in the source archive. [Chromebook preview](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.4.0-beta/Aether-HUD-Chromebook-ARM64-preview.pyz) |

[Matching source archive](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.4.0-beta/Aether-HUD-v0.4.0-source.zip) · [SHA-256 checksums](https://github.com/Samriel1012/Aether-HUD/releases/download/v0.4.0-beta/SHA256SUMS.txt)

The Windows installer is unsigned. SmartScreen may warn or block it under your Windows policy. [Microsoft’s SmartScreen guidance](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation)

Windows and CachyOS include **Check for updates** in the tray. Aether checks for a newer compatible GitHub release, asks before downloading, and verifies the installer against GitHub’s SHA-256 digest.

## What the HUD shows

- During a command, a pulse travels into the core, the shell opens into three tumbling pieces, and the star inside brightens.
- When Codex needs input, the strands retract to reveal the core. When a job completes, a wave expands outward and **Job completed** appears.
- Startup particles gather as the globe assembles. During quiet idle, the visible globe settles into a smaller breathing orb.
- The 2D mode uses a layered dial with state symbols and a completion pulse. The 3D mode uses lighter strand geometry when compact.

## Controls

- **Settings → Display** changes the size and idle ring speed on Windows. On KDE Plasma, use **Settings → General**.
- **Settings → State colors** lets you pick colors for individual states.
- **Terminal position** anchors the overlay to the Codex window. Windows supports custom mouse placement.
- After five seconds away from Codex, the HUD slides away. Hover over the rounded peek tab to reopen it, or drag the tab to move it. Returning to Codex, a state change, or detected playback audio can also bring the HUD back.
- **Recent activity** shows the last 50 detected Codex state changes and their timestamps. The history stays on the device and can be cleared from the same window.

## Build and test

Use the **matching source archive** linked above for v0.4.0-beta builds.

On 64-bit Windows with the .NET Framework compiler and Python 3.9 or later, run:

```powershell
python windows/build.py
.\windows\build\AetherFlow.exe
```

To build for CachyOS, run `python3 package.py` from the `linux` directory. To run the automated release checks, install Node.js and run `python verify.py` from the source root.

The Windows build, package checks, and simulated renderer tests passed. Native KDE Wayland and ARM64 Chromebook behavior, a live GitHub upgrade, and sustained frame pacing still need device testing.

The older [offline demo](demo/Aether%20Demo.html) shows the original 2D HUD. Keep the adjacent `demo/frames` directory with the HTML file.

## Data and credits

Aether reads local Codex session events under `CODEX_HOME/sessions`, defaulting to `~/.codex/sessions`. Simultaneous Codex sessions can affect which activity is shown. Music reactions use playback audio levels, and activity history stores state labels and times.

Aether HUD is released under the [MIT License](LICENSE). The logo outline comes from [Lobe Icons](https://github.com/lobehub/lobe-icons) and retains its [license notice](LobeIcons-LICENSE.txt).
