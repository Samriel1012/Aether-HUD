"""Run Aether HUD's automated release checks in a temporary workspace."""
import argparse
import hashlib
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
from zipfile import BadZipFile, ZipFile

ROOT = Path(__file__).resolve().parent


def run(name, directory, *command, expected=(), environment=None):
    result = subprocess.run(
        [str(part) for part in command], cwd=directory, env=environment,
        capture_output=True, encoding="utf-8", errors="replace", timeout=90,
    )
    output = result.stdout + result.stderr
    missing = [line for line in expected if line not in output]
    if result.returncode or missing:
        print(f"FAIL {name}\n{output.rstrip()}", flush=True)
        if missing:
            print("Missing expected output:", ", ".join(missing), flush=True)
        return False
    print(f"PASS {name}", flush=True)
    return True


def copy_project(workspace):
    for name in ("linux", "chromebook", "demo"):
        shutil.copytree(ROOT / name, workspace / name,
                        ignore=shutil.ignore_patterns("__pycache__", "*.pyc", "demo-frame.jpg"))
    for name in ("LICENSE", "LobeIcons-LICENSE.txt", "VERSION"):
        shutil.copyfile(ROOT / name, workspace / name)
    if sys.platform == "win32":
        windows = workspace / "windows"
        windows.mkdir()
        for path in ROOT.joinpath("windows").glob("*.cs"):
            shutil.copyfile(path, windows / path.name)
        for name in ("build.py", "Setup.cs.txt", "Aether.ico"):
            shutil.copyfile(ROOT / "windows" / name, windows / name)
        for name in ("Sounds", "Alerts"):
            shutil.copytree(ROOT / "windows" / name, windows / name,
                            ignore=shutil.ignore_patterns("*.exe", "*.pfx"))


def verify_release_assets(directory, version):
    checksums = directory / "SHA256SUMS.txt"
    expected_assets = {
        f"Aether-HUD-v{version}-Windows-Setup-x64.exe",
        f"Aether-HUD-v{version}-CachyOS.pyz",
        f"Aether-HUD-v{version}-source.zip",
        "Aether-HUD-Chromebook-ARM64-preview.pyz",
    }
    actual = set()
    for line in checksums.read_text(encoding="ascii").splitlines():
        digest, filename = line.split(maxsplit=1)
        if (filename not in expected_assets or filename in actual
                or not re.fullmatch(r"[0-9a-fA-F]{64}", digest)):
            raise ValueError(f"Unexpected checksum entry: {filename}")
        actual.add(filename)
        path = directory / filename
        with path.open("rb") as stream:
            sha = hashlib.sha256()
            for chunk in iter(lambda: stream.read(65536), b""):
                sha.update(chunk)
        if sha.hexdigest() != digest.lower():
            raise ValueError(f"Checksum mismatch: {filename}")
        if path.suffix in (".zip", ".pyz"):
            with ZipFile(path) as archive:
                marker = ("Aether-HUD/VERSION" if path.suffix == ".zip" else
                          "VERSION" if "Chromebook" in filename else "app/version.txt")
                if marker not in archive.namelist() or archive.read(marker).decode("utf-8-sig").strip() != version:
                    raise ValueError(f"Version mismatch: {filename}")
                if archive.testzip() is not None:
                    raise ValueError(f"Damaged archive: {filename}")
        print(f"PASS release checksum and file integrity: {filename}", flush=True)
    if actual != expected_assets:
        raise ValueError("Missing release assets: " + ", ".join(sorted(expected_assets - actual)))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--artifacts", type=Path, help="also verify an existing release folder")
    args = parser.parse_args()
    node = shutil.which("node")
    if not node:
        parser.error("Node.js is required for the renderer and demo tests")
    version = (ROOT / "VERSION").read_text(encoding="utf-8-sig").strip()
    results = []
    with tempfile.TemporaryDirectory(prefix="aether-verify-") as temp:
        workspace = Path(temp)
        copy_project(workspace)
        # The test harness uses synthetic Codex events without reading real prompts.
        env = dict(os.environ, CODEX_HOME=str(workspace / "test-codex"))
        py = sys.executable
        linux = workspace / "linux"
        results.append(run("Linux session and activity checks", linux, py, "-B", "check.py",
                           expected=("Activity history persistence, cap and reset PASS",)))
        results.append(run("Linux update and checksum checks", linux, py, "-B", "updates.py",
                           expected=("GitHub update selection and checksum checks passed",)))
        results.append(run("2D and 3D renderer dispatch", linux, node, "validate.js",
                           expected=("2D draw dispatch PASS", "GL draw dispatch PASS")))
        results.append(run("KWin script syntax", linux, node, "--check", "kwin.js"))
        if run("CachyOS package build", linux, py, "-B", "package.py"):
            results.append(run("CachyOS installer payload", workspace, py, "-B",
                               "Aether-CachyOS.pyz", "--check", expected=("Aether HUD | verified",)))
        else:
            results.append(False)
        if run("Chromebook package build", workspace, py, "-B", "chromebook/package.py", "Chromebook.pyz"):
            results.append(run("Chromebook installer and simulated states", workspace, py, "-B",
                               "Chromebook.pyz", "--check",
                               expected=("Chromebook package, renderer and session transitions PASS",)))
        else:
            results.append(False)
        results.append(run("Offline demo frames", workspace / "demo", node, "CheckDemo.js",
                           expected=("PASS",)))

        if sys.platform == "win32":
            if run("Windows builds and setup payload", workspace, py, "-B",
                   "windows/build.py", "--alerts", "--setup", workspace / "Setup.exe",
                   expected=("Built build\\AetherFlow.exe", "Built build\\Alerts\\Alerts.exe")):
                build = workspace / "windows" / "build"
                executable = build / "AetherFlow.exe"
                tests = {
                    "--experience-test": ("Focused idle, compact, demo and experience preferences PASS",),
                    "--activity-test": ("Activity window, persistence, limit and reset PASS",),
                    "--colors-test": ("State colors save, reload and reset PASS",),
                    "--size-test": ("Size slider preview and persistence PASS",),
                    "--position-test": ("HUD size, terminal position, move and hover PASS",),
                    "--history-test": ("Previous completion IDLE", "New task ACTIVE", "New completion DONE"),
                    "--tracking": ("Resume, split record, completion and session switching PASS",),
                    "--power-test": ("Battery Power saving", "Power saving"),
                    "--restart-test": ("Restart PASS",),
                    "--update-test": ("Windows update selection checks passed", f"Aether HUD v{version}"),
                }
                for flag, expected in tests.items():
                    results.append(run(f"Windows {flag[2:]}", build, executable, flag,
                                       expected=expected, environment=env))
            else:
                results.append(False)
        else:
            print("SKIP Windows desktop checks. Run this command on Windows to include them.")

    if args.artifacts:
        try:
            verify_release_assets(args.artifacts.resolve(), version)
        except (OSError, ValueError, BadZipFile) as error:
            print(f"FAIL release files: {error}")
            results.append(False)

    print("\nDevice checks before a stable release:")
    print("- Windows: clean account install, live GitHub update, wake and peek behavior.")
    print("- KDE Wayland and ARM64 Chromebook: native launch and live Codex state changes.")
    print("- Actual hardware: Bluetooth sync and sustained frame pacing on AC and battery.")
    print("\nAutomated checks " + ("passed" if all(results) else "failed") + ".")
    return 0 if all(results) else 1


if __name__ == "__main__":
    sys.exit(main())
