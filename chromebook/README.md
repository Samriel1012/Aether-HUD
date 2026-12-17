# Aether HUD for ARM64 Chromebooks

This preview runs as a resizable 2D companion window in the ChromeOS Linux development environment. It reads local Codex session events from the same Linux container.

In the Chromebook's Linux Terminal, install the dependencies once.

```sh
sudo apt update
sudo apt install python3-gi gir1.2-gtk-3.0 gir1.2-webkit2-4.1
```

Copy the .pyz into **Linux files** and open the Linux Terminal there. Preview the animation with simulated states.

```sh
/usr/bin/python3 Aether-HUD-Chromebook-ARM64-preview.pyz --demo
```

Close the demo, launch the same command without `--demo`, and start Codex in another Linux Terminal tab. Submit a prompt and check that the HUD switches from Idle to an active state, shows Job completed, and returns to Idle. Use `--check` to test the package and session reader without a graphical session.

The first preview uses an ordinary application window. Terminal anchoring, global overlay behavior and 3D are outside this preview. Native Chromebook verification is pending.

## Build from source

Run `python3 chromebook/package.py Aether-HUD-Chromebook-ARM64-preview.pyz` from the project root.
