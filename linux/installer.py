import sys,os,platform,subprocess,shutil,tempfile,zipfile,hashlib,json,time
from pathlib import Path
ROOT=Path.home()/'.local/share/aether-hud'
APPS=Path.home()/'.local/share/applications'
AUTO=Path(os.getenv('XDG_CONFIG_HOME',Path.home()/'.config'))/'autostart'
DEPS='python python-gobject python-cairo python-dbus gtk3 gtk-layer-shell webkit2gtk-4.1 libayatana-appindicator libpulse'.split()
def verified(z):
    index=json.loads(z.read('manifest.json'))
    for name,digest in index.items():
        if '..' in Path(name).parts or Path(name).is_absolute() or not name.startswith('app/'):raise ValueError('Invalid package path')
        if hashlib.sha256(z.read(name)).hexdigest()!=digest:raise ValueError('Damaged file '+name)
    return index
def entry(name,cmd):
    return ('[Desktop Entry]\nType=Application\nName='+name+'\nIcon='+str(ROOT/'icon.png')+
        '\nExec=/usr/bin/env GDK_BACKEND=wayland /usr/bin/python3 "'+str(ROOT/'hud.py').replace('%','%%')+'" '+cmd+
        '\nTerminal=false\nCategories=Utility;\n')
def stop():
    if (ROOT/'hud.py').exists():
        subprocess.run(['/usr/bin/python3',str(ROOT/'hud.py'),'stop'],timeout=10)
        time.sleep(.6)
def main():
    mode=sys.argv[1] if len(sys.argv)>1 else 'install'
    with zipfile.ZipFile(sys.argv[0]) as z:
        index=verified(z)
        print('Aether HUD | verified',len(index),'files',flush=True)
        if mode=='--check':return
        if mode not in ('install','--uninstall','--update'):sys.exit('Use install, --check or --uninstall')
        if platform.system()!='Linux' or not shutil.which('pacman'):sys.exit('Run this on CachyOS in Plasma.')
        if os.geteuid()==0:sys.exit('Run as your regular desktop user, without sudo.')
        if not os.environ.get('WAYLAND_DISPLAY'):sys.exit('Run inside your Wayland session.')
        if ROOT.is_symlink() or ROOT.exists() and not (ROOT/'.aether-managed').exists():sys.exit('Existing unrecognized folder: '+str(ROOT))
        files=[APPS/'org.aether.Hud.desktop',APPS/'org.aether.Demo.desktop',AUTO/'org.aether.Hud.desktop']
        if mode=='--uninstall':
            stop()
            for p in files:p.unlink(missing_ok=True)
            if ROOT.exists():shutil.rmtree(ROOT)
            print('Removed HUD. Preferences and system packages retained.');return
        missing=[p for p in DEPS if subprocess.run(['pacman','-Qq',p],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode]
        if missing and mode=='--update':sys.exit('Missing dependencies. Run the installer from the terminal to install them.')
        if missing:
            print('Installing required packages:',*missing,flush=True)
            subprocess.run(['sudo','pacman','-S','--needed',*missing],check=True)
        ROOT.parent.mkdir(parents=True,exist_ok=True)
        with tempfile.TemporaryDirectory(dir=ROOT.parent) as temp:
            stage=Path(temp)/'app'
            for name in index:z.extract(name,temp)
            (stage/'.aether-managed').touch()
            env=dict(os.environ,GDK_BACKEND='wayland')
            subprocess.run(['/usr/bin/python3','-B','check.py'],cwd=stage,check=True,env=env)
            subprocess.run(['/usr/bin/python3','-B','-c','import hud; assert hud.Layer.is_supported(), "Wayland layer shell unavailable"; assert hud.Web.WebView and hud.Tray.Indicator'],cwd=stage,env=env,check=True)
            stop()
            old=Path(temp)/'old'
            if ROOT.exists():ROOT.rename(old)
            try:stage.rename(ROOT)
            except Exception:
                if old.exists():old.rename(ROOT)
                raise
        for path,caption,cmd in zip(files,['Aether HUD','Aether Demo','Aether HUD'],['open','demo','watch']):
            path.parent.mkdir(parents=True,exist_ok=True)
            path.write_text(entry(caption,cmd))
        log=ROOT/'startup.log'
        with log.open('w') as out:
            p=subprocess.Popen(['/usr/bin/python3',str(ROOT/'hud.py'),'open' if mode=='--update' else 'demo'],env=env,stdout=out,stderr=out,start_new_session=True)
        time.sleep(2)
        if p.poll() not in (None,0):sys.exit('Launch failed. See '+str(log))
        print('Installed. Look for Aether HUD in the tray and Aether Demo in the app menu.')
        print('Uninstall with python3 "'+sys.argv[0]+'" --uninstall')
if __name__=='__main__':
    try:
        main()
    finally:
        if '--update' in sys.argv:
            downloaded=Path(sys.argv[0]).resolve()
            if downloaded.name=='Aether-CachyOS.pyz' and downloaded.parent.parent==Path(tempfile.gettempdir()).resolve() and downloaded.parent.name.startswith('aether-update-'):
                downloaded.unlink(missing_ok=True)
                downloaded.parent.rmdir()
