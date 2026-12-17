"""Opt-in update downloads for the installed CachyOS HUD."""
from dataclasses import dataclass
import hashlib
import json
from pathlib import Path
import re
from urllib.parse import urlsplit
from urllib.request import Request, urlopen

REPOSITORY = "Samriel1012/Aether-HUD"
RELEASES = f"https://api.github.com/repos/{REPOSITORY}/releases?per_page=30"
MAX_BYTES = 32 * 1024 * 1024


@dataclass(frozen=True)
class Update:
    version: tuple
    tag: str
    url: str
    digest: str
    size: int


def select_update(releases, installed):
    current = tuple(map(int, installed.split(".")))
    best = None
    for release in releases:
        tag = release["tag_name"]
        match = re.fullmatch(r"v([0-9]+\.[0-9]+\.[0-9]+)(?:-beta(?:\.[0-9]+)?)?", tag)
        if release.get("draft") or not match:
            continue
        version = tuple(map(int, match[1].split(".")))
        if version <= current or (best and version <= best.version):
            continue
        name = f"Aether-HUD-v{match[1]}-CachyOS.pyz"
        url = f"https://github.com/{REPOSITORY}/releases/download/{tag}/{name}"
        for asset in release.get("assets", []):
            digest = asset.get("digest") or ""
            size = asset.get("size", 0)
            if (asset.get("state") == "uploaded" and asset.get("name") == name
                    and asset.get("browser_download_url") == url
                    and type(size) is int and 0 < size <= MAX_BYTES
                    and re.fullmatch(r"sha256:[0-9a-fA-F]{64}", digest)):
                best = Update(version, tag, url, digest[7:].lower(), size)
                break
    return best


def find_update(installed):
    request = Request(RELEASES, headers={"User-Agent": "Aether-HUD",
                                         "Accept": "application/vnd.github+json"})
    with urlopen(request, timeout=12) as response:
        return select_update(json.load(response), installed)


def download_update(update, path):
    request = Request(update.url, headers={"User-Agent": "Aether-HUD"})
    digest = hashlib.sha256()
    total = 0
    with urlopen(request, timeout=20) as response, Path(path).open("xb") as output:
        if urlsplit(response.geturl()).scheme != "https":
            raise ValueError("Update download did not use HTTPS")
        for chunk in iter(lambda: response.read(65536), b""):
            total += len(chunk)
            if total > update.size:
                raise ValueError("Update size mismatch")
            output.write(chunk)
            digest.update(chunk)
    if total != update.size or digest.hexdigest() != update.digest:
        raise ValueError("GitHub checksum mismatch")


def install_download(update):
    # Keep the updater alive after the installer asks the HUD to exit.
    import subprocess
    import sys
    from tempfile import mkdtemp
    import shutil
    import os

    folder = Path(mkdtemp(prefix="aether-update-"))
    installer = folder / "Aether-CachyOS.pyz"
    try:
        download_update(update, installer)
        # The installer removes its temporary copy after applying this update.
        config=Path(os.getenv("XDG_CONFIG_HOME", Path.home()/".config"))/"aether"
        config.mkdir(parents=True, exist_ok=True)
        with (config/"update.log").open("a", encoding="utf-8") as log:
            subprocess.Popen([sys.executable, str(installer), "--update"],
                             stdout=log, stderr=log, start_new_session=True)
    except BaseException:
        shutil.rmtree(folder)
        raise


def check_selection():
    asset = {"name": "Aether-HUD-v1.2.0-CachyOS.pyz", "digest": "sha256:" + "a" * 64,
             "size": 1024, "state": "uploaded",
             "browser_download_url": f"https://github.com/{REPOSITORY}/releases/download/v1.2.0-beta/Aether-HUD-v1.2.0-CachyOS.pyz"}
    release = {"tag_name": "v1.2.0-beta", "draft": False, "assets": [asset]}
    assert select_update([release], "1.1.0").version == (1, 2, 0)
    assert select_update([release], "1.2.0") is None
    assert select_update([dict(release, draft=True)], "1.1.0") is None
    assert select_update([dict(release, assets=[dict(asset, digest=None)])], "1.1.0") is None
    assert select_update([dict(release, assets=[dict(asset, browser_download_url="https://example.org")])], "1.1.0") is None
    from io import BytesIO
    from tempfile import TemporaryDirectory
    from unittest.mock import patch

    class Response(BytesIO):
        def geturl(self):
            return "https://release-assets.githubusercontent.com/sample"

    payload = b"test installer"
    update = Update((1, 2, 0), "v1.2.0", asset["browser_download_url"],
                    hashlib.sha256(payload).hexdigest(), len(payload))
    with TemporaryDirectory() as tmp:
        target = Path(tmp)/"installer"
        with patch(__name__+".urlopen", return_value=Response(payload)):
            download_update(update, target)
        assert target.read_bytes()==payload
        with patch(__name__+".urlopen", return_value=Response(b"X"+payload[1:])):
            try:
                download_update(update, Path(tmp)/"invalid")
            except ValueError:
                pass
            else:
                raise AssertionError("Modified download passed verification")
    print("GitHub update selection and checksum checks passed")


if __name__ == "__main__":
    check_selection()
