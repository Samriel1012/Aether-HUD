"""Build the Windows HUD using the installed .NET Framework compiler."""
import argparse
import os
import re
from pathlib import Path
import shutil
import subprocess

parser = argparse.ArgumentParser()
parser.add_argument("--alerts", action="store_true", help="also compile the notification companion")
parser.add_argument("--setup", type=Path, help="write a Windows setup executable")
parser.add_argument("--sign-thumbprint", help="sign Windows binaries with a certificate in the current-user store")
parser.add_argument("--signtool", type=Path, help="path to Windows SDK SignTool")
args = parser.parse_args()
setup = args.setup.resolve() if args.setup else None
signer = args.signtool.resolve() if args.signtool else shutil.which("signtool")
if args.sign_thumbprint and not signer:
    parser.error("Signing requires SignTool from the Windows SDK")
if args.sign_thumbprint and (len(args.sign_thumbprint) != 40 or
                            any(c not in "0123456789abcdefABCDEF" for c in args.sign_thumbprint)):
    parser.error("Use the 40-character certificate thumbprint")
os.chdir(Path(__file__).resolve().parent)
windows = Path(os.environ["WINDIR"])
framework = windows / "Microsoft.NET" / "Framework64" / "v4.0.30319"
out = Path("build")
out.mkdir(exist_ok=True)
version = Path("../VERSION").read_text(encoding="utf-8-sig").strip()
if not re.fullmatch(r"[0-9]+[.][0-9]+[.][0-9]+", version):
    raise SystemExit("Expected a three-part numeric VERSION")
metadata = out / "Version.cs"
metadata.write_text(
    'using System.Reflection;\n'
    '[assembly: AssemblyProduct("Aether HUD")]\n'
    f'[assembly: AssemblyVersion("{version}.0")]\n'
    f'[assembly: AssemblyFileVersion("{version}.0")]\n'
    f'[assembly: AssemblyInformationalVersion("{version}")]\n',
    encoding="utf-8",
)
sources = sorted(Path(".").glob("*.cs")) + [metadata]
icon = Path("Aether.ico").resolve()

def sign(file):
    if not args.sign_thumbprint:
        return
    subprocess.run([signer, "sign", "/sha1", args.sign_thumbprint, "/fd", "sha256",
                    "/tr", "http://timestamp.digicert.com", "/td", "sha256", file], check=True)
    subprocess.run([signer, "verify", "/pa", file], check=True)

def assembly(name):
    folder = windows / "Microsoft.NET" / "assembly" / "GAC_MSIL" / name
    matches = sorted(folder.glob("*/" + name + ".dll"))
    if not matches:
        raise SystemExit("Missing .NET Framework assembly " + name)
    return matches[-1]

refs = ["System.Xaml.dll", "System.Web.Extensions.dll"]
refs.extend(framework / "WPF" / (name + ".dll")
            for name in ["WindowsBase", "PresentationCore", "PresentationFramework",
                         "UIAutomationClient", "UIAutomationTypes"])

def compile_app(target, extra=(), libraries=()):
    flags = ["/r:" + str(p) for p in [*refs, *libraries]]
    subprocess.run([framework / "csc.exe", "/nologo", "/optimize+", "/target:winexe",
                    "/out:" + str(target), "/win32icon:" + str(icon),
                    "/resource:" + str(icon) + ",AetherAppIcon",
                    *flags, *sources, *extra], check=True)
    sign(target)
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

if setup:
    import tempfile
    import zipfile

    setup.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as folder:
        work = Path(folder)
        payload = work / 'payload.zip'
        with zipfile.ZipFile(payload, 'w', zipfile.ZIP_DEFLATED) as z:
            z.write(out / 'AetherFlow.exe', 'AetherFlow.exe')
            z.writestr('version.txt', version + '\n')
            for name in ('Active', 'Completed', 'Error', 'Input', 'Shutdown', 'Startup'):
                z.write(out / 'Sounds' / (name + '.wav'), 'Sounds/' + name + '.wav')
            for name in ('LICENSE', 'LobeIcons-LICENSE.txt'):
                z.write(Path('..') / name, name)
        source = work / 'Setup.cs'
        shutil.copyfile('Setup.cs.txt', source)
        subprocess.run([framework / 'csc.exe', '/nologo', '/optimize+', '/target:winexe',
                        '/platform:x64', '/r:System.IO.Compression.dll', '/win32icon:' + str(icon),
                        '/resource:' + str(payload) + ',AetherPayload',
                        '/out:' + str(setup), source, metadata], check=True)
        sign(setup)
        subprocess.run([setup, '--check'], check=True)
