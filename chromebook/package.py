"""Build the Chromebook preview from the shared Linux renderer and reader."""
import argparse
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("output", type=Path)
output = parser.parse_args().output
root = Path(__file__).resolve().parent.parent
assets = ("session.py", "activity.py", "index.html", "logo.js", "globe.js", "draw.js")
with ZipFile(output, "w", ZIP_DEFLATED) as archive:
    archive.write(root / "chromebook/companion.py", "__main__.py")
    for name in assets:
        archive.write(root / "linux" / name, name)
    for name in ("LICENSE", "LobeIcons-LICENSE.txt", "VERSION"):
        archive.write(root / name, name)
    archive.write(root / "chromebook/README.md", "README.md")
print(output)
