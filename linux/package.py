from pathlib import Path
import zipfile,hashlib,json,ast
root=Path.cwd()
files=['session.py','hud.py','updates.py','activity.py','check.py','index.html','logo.js','globe.js','draw.js','kwin.js','icon.png','LobeIcons-LICENSE.txt','README.md']
files+=[p.as_posix() for p in Path('Sounds').glob('*.wav') if 'Preview' not in p.name]
for p in Path('.').glob('*.py'):ast.parse(p.read_text(encoding='utf-8-sig'))
out=root.parent/'Aether-CachyOS.pyz'
with zipfile.ZipFile(out,'w',compression=zipfile.ZIP_DEFLATED) as z:
    z.writestr('__main__.py',Path('installer.py').read_text(encoding='utf-8-sig'))
    h={}
    for f in files:
        data=Path(f).read_bytes()
        if not f.endswith(('.wav','.png')):data=data.decode('utf-8-sig').replace('\r\n','\n').encode()
        h['app/'+f]=hashlib.sha256(data).hexdigest()
        z.writestr('app/'+f,data)
    for name in ('version.txt','LICENSE'):
        data=(root.parent / ('VERSION' if name=='version.txt' else name)).read_bytes()
        h['app/'+name]=hashlib.sha256(data).hexdigest()
        z.writestr('app/'+name,data)
    z.writestr('manifest.json',json.dumps(h))
print(out, out.stat().st_size)
