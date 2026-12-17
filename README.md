<h1 align="center"><img src="media/aether-core.png" alt="" width="84"><br>Aether HUD</h1>

A desktop overlay for Codex CLI that shows live activity as a glass globe or a lightweight 2D dial.

**[Download Aether HUD on GitHub](https://github.com/Samriel1012/Aether-HUD/releases)**

This source tree contains **v0.5.0**. It adds a neural core, smoother transitions, terminal position sliders, and optional Windows taskbar docking. Choose the same release for all downloads.

<p align="center">
  <a href="media/aether-hud-v0.4.mp4"><img src="media/aether-hud-v0.4.gif" width="304" alt="Aether HUD changes from blue Active to gold Running, revealing a glowing star inside the glass globe."></a>
  <br>
  <a href="media/aether-hud-v0.4.mp4">Watch the v0.4.0 preview (MP4)</a>
</p>

## Install

| Platform | Download and run |
| --- | --- |
| Windows x64 | Open the Windows Setup EXE for your version. Setup adds a Start menu shortcut and offers an optional watcher at sign-in. |
| CachyOS with KDE Plasma Wayland | Run `python3 Aether-HUD-v0.5.0-CachyOS.pyz` from a terminal, substituting the downloaded filename. The installer uses Pacman for missing desktop dependencies. |
| ARM64 Chromebook | Run the [2D companion preview](chromebook/README.md) inside the ChromeOS Linux development environment. |

The [releases page](https://github.com/Samriel1012/Aether-HUD/releases) lists installers, source archives and SHA-256 checksums under **Assets**.

The Windows installer is unsigned. SmartScreen may warn or block it under your Windows policy. [Microsoft’s SmartScreen guidance](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/smartscreen-reputation)

Open Aether settings on Windows or the tray menu on CachyOS and choose **Check for updates**. Aether checks for a newer compatible GitHub release, asks before downloading, and verifies the installer against GitHub’s SHA-256 digest.

## What the HUD shows

- The neural core fires occasional bursts in idle. During a command, faster cascades travel along its connections and light up neighboring nodes.
- When Codex needs input, the strands retract to reveal the core. When a job completes, a wave expands outward and **Job completed** appears.
- Startup particles gather as the globe assembles. Enable **Shrink during quiet idle** to let the globe settle into a smaller breathing orb after 14 seconds.
- The 2D mode uses a layered dial with state symbols and a completion pulse. The 3D mode uses lighter strand geometry when compact.

## Controls

- **Settings → Display** changes the size and idle ring speed on Windows. On KDE Plasma, use **Settings → General**.
- **Settings → State colors** lets you pick colors for individual states.
- **Settings → Position** lets you slide the HUD horizontally and vertically inside the Codex terminal. Windows also supports mouse placement. Choose a preset in the Windows Position tab or the Linux tray menu.
- On Windows, enable **Dock in empty taskbar space when hiding** in **Position** to shrink the globe onto the taskbar after five seconds away. The slider sets the preferred spot. Select **Test dock** for a three-second preview. Aether uses the nearest clear gap and falls back to sliding away if it cannot find one.
- By default, the HUD slides away after five seconds outside Codex. Hover over the rounded peek tab to reopen it, or drag the tab to move it. Returning to Codex, a state change, or detected playback audio can also bring the HUD back.
- On Windows, **Audio** contains bass sync and sound effects. **Effects** controls neural firing, cursor tilt and fullscreen behavior. **Codex status** and **Check for updates** are available at the bottom of every tab.
- **Recent activity** shows the last 50 detected Codex state changes and their timestamps. The history stays on the device and can be cleared from the same window.

## Build and test

Build from the repository root or extract the source archive for the release you want.

On 64-bit Windows with the .NET Framework compiler and Python 3.9 or later, run these commands in PowerShell.

```powershell
python windows/build.py
.\windows\build\AetherFlow.exe
```

To build for CachyOS, run `python3 package.py` from the `linux` directory. To run the automated release checks, install Node.js and run `python verify.py` from the source root.

The Windows build, package checks, and simulated renderer tests passed. Native KDE Wayland and ARM64 Chromebook behavior, a live GitHub upgrade, and sustained frame pacing still need device testing.

Select **Play demo** in Aether settings on Windows or **Play HUD demo** in the Linux tray to preview all states for 28 seconds. Stop the demo at any time to return to live activity. The HUD stays at its selected size while you are in the Codex terminal. Settings let you opt into idle shrinking or switch off auto-hide and neural firing.

The older [offline demo](demo/Aether%20Demo.html) shows the original 2D HUD. Keep the adjacent `demo/frames` directory with the HTML file.

## Data and credits

Aether reads local Codex session events under `CODEX_HOME/sessions`, defaulting to `~/.codex/sessions`. Simultaneous Codex sessions can affect which activity is shown. Music reactions use playback audio levels, and activity history stores state labels and times.

Aether HUD is released under the [MIT License](LICENSE). The logo outline comes from [Lobe Icons](https://github.com/lobehub/lobe-icons) and retains its [license notice](LobeIcons-LICENSE.txt).
