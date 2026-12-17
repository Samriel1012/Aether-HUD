import json,os,datetime,time,re
from pathlib import Path

def hud_size(percent,screen,frame=None):
    w,h=screen[2:]
    if frame:w,h=min(w,frame[2]),min(h,frame[3])
    value=max(50,min(percent,int(w*100/320),int(h*100/344)))
    return round(320*value/100),round(344*value/100)

def terminal_position(frame, screen, anchor, size=(320,344), position=None):
    sw,sh=size
    # Coordinates are logical pixels relative to the layer surface output.
    x,y,w,h=frame
    ox,oy,width,height=screen
    horizontal,vertical=position if position is not None else ((anchor%3)*50,(anchor//3)*50)
    top=min(44,max(0,h-sh-8))
    left=min(10,max(0,(w-sw)//2))
    px=x-ox+left+max(0,w-sw-2*left)*horizontal/100
    py=y-oy+top+max(0,h-sh-top-8)*vertical/100
    return round(max(0,min(width-sw,px))),round(max(0,min(height-sh,py)))

def clients(proc=Path('/proc')):
    result=set()
    for p in proc.iterdir():
        if not p.name.isdigit(): continue
        try:
            if p.stat().st_uid!=os.getuid() or (p/'comm').read_text().strip()!='codex': continue
            args=(p/'cmdline').read_bytes().split(b'\0')
            if b'app-server' in args or b'app-server-daemon' in args[0] or b'exec-server' in args: continue
            result.add(int(p.name))
            for _ in range(16):
                parent=int((p/'stat').read_text().rsplit(')',1)[1].split()[1])
                if parent<=1:break
                p=proc/str(parent)
                result.add(parent)
        except (OSError,ValueError,IndexError): pass
    return result

def on_ac(root=Path('/sys/class/power_supply')):
    try:
        sources=list(root.iterdir())
        batteries=[p for p in sources if (p/'type').read_text().strip()=='Battery' and
                   (not (p/'scope').exists() or (p/'scope').read_text().strip()!='Device')]
        if not batteries:return True
        return any((p/'online').exists() and (p/'online').read_text().strip()=='1' for p in sources)
    except OSError:return False

class Reader:
    def __init__(self):
        self.root=Path(os.getenv('CODEX_HOME',Path.home()/'.codex'))/'sessions'
        self.file=None; self.offset=0;self.start=time.time();self.left=-1;self.state='IDLE';self.changed=self.start;self.scan=0;self.command=0
    def event(self,e):
        p=e.get('payload') or {}
        if not isinstance(p,dict):return
        t=p.get('type')
        if t=='token_count':
            info=p.get('info') or {};w=info.get('model_context_window');n=(info.get('last_token_usage') or {}).get('total_tokens')
            if isinstance(w,int) and w>0 and isinstance(n,int):self.left=max(0,min(100,round(100-100*n/w)))
            return
        name={'task_started':'ACTIVE','reasoning':'ACTIVE','turn_aborted':'IDLE','task_complete':'DONE','error':'ERROR','function_call_output':'ACTIVE','custom_tool_call_output':'ACTIVE'}.get(t)
        if t in ('function_call','custom_tool_call'):
            args=str(p.get('name'))+' '+str(p.get('arguments',''))+str(p.get('input',''))
            name='INPUT' if 'request_user_input' in args else 'CODING' if re.search(r'apply_patch|write_file|cat >',args) else 'RUNNING' if 'exec_command' in args else 'WORKING'
        if name=='ACTIVE' and re.search(r'exit_code.?.?:\s*[1-9]|Exit code: [1-9]',str(p.get('output',''))):name='ERROR'
        if not name:return
        try:when=datetime.datetime.fromisoformat(e['timestamp'].replace('Z','+00:00')).timestamp()
        except (KeyError,ValueError,AttributeError):return
        if when<self.start and name in ('DONE','ERROR'):name='IDLE'
        if name=="RUNNING" and when>=self.start:self.command=when
        self.state=name;self.changed=when
    def read(self):
        now=time.time()
        if now>=self.scan:
            self.scan=now+2
            choices=self.root.rglob('rollout*.jsonl')
            f=max(choices,key=lambda p:p.stat().st_mtime,default=None)
            if f!=self.file:self.file=f;self.offset=0;self.state='IDLE';self.left=-1
        if self.file:
            size=self.file.stat().st_size
            if size<self.offset:self.offset=0
            if size!=self.offset:
                with self.file.open('rb') as f:
                    f.seek(max(self.offset,size-524288))
                    for line in iter(f.readline,b''):
                        if not line.endswith(b'\n'):break
                        self.offset=f.tell()
                        try:self.event(json.loads(line))
                        except (ValueError,TypeError,AttributeError):continue
        if now-self.changed>(4 if self.state in ('DONE','ERROR') else 180):self.state='IDLE'
        return self.state
