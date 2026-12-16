"""Build the Windows HUD using the installed .NET Framework compiler."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess

parser = argparse.ArgumentParser()
parser.add_argument("--alerts", action="store_true", help="also compile the notification companion")
args = parser.parse_args()
os.chdir(Path(__file__).resolve().parent)
windows = Path(os.environ["WINDIR"])
framework = windows / "Microsoft.NET" / "Framework64" / "v4.0.30319"
out = Path("build")
out.mkdir(exist_ok=True)
sources = sorted(Path(".").glob("*.cs"))

def assembly(name):
    folder = windows / "Microsoft.NET" / "assembly" / "GAC_MSIL" / name
    matches = sorted(folder.glob("*/" + name + ".dll"))
    if not matches:
        raise SystemExit("Missing .NET Framework assembly " + name)
    return matches[-1]

refs = [assembly("System.Speech"), "System.Xaml.dll"]
refs.extend(framework / "WPF" / (name + ".dll")
            for name in ["WindowsBase", "PresentationCore", "PresentationFramework"])

def compile_app(target, extra=(), libraries=()):
    flags = ["/r:" + str(p) for p in [*refs, *libraries]]
    subprocess.run([framework / "csc.exe", "/nologo", "/optimize+", "/target:winexe",
                    "/out:" + str(target), *flags, *sources, *extra], check=True)
    print("Built", target)

compile_app(out / "AetherFlow.exe")
shutil.copytree("Sounds", out / "Sounds", dirs_exist_ok=True)
if args.alerts:
    alerts = out / "Alerts"
    alerts.mkdir(exist_ok=True)
    libs = [assembly("System.Runtime"), assembly("System.Runtime.WindowsRuntime")]
    libs.extend((windows / "System32" / "WinMetadata").glob("*.winmd"))
    compile_app(alerts / "Alerts.exe", ["/define:ALERTS", Path("Alerts") / "Alerts.cs"], libs)
    for name in ["AppxManifest.xml", "Logo.png", "Small.png"]:
        shutil.copyfile(Path("Alerts") / name, alerts / name)
