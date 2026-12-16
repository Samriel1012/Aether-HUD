import sys,os,json,time,subprocess,shutil,fcntl,math,array,collections
from pathlib import Path
from session import Reader,clients,on_ac,terminal_position,hud_size
import gi
for n,v in [('Gtk','3.0'),('Gdk','3.0'),('GtkLayerShell','0.1'),('WebKit2','4.1'),('AyatanaAppIndicator3','0.1')]:gi.require_version(n,v)
from gi.repository import Gtk,Gdk,GLib,Gio,GObject,GtkLayerShell as Layer,WebKit2 as Web,AyatanaAppIndicator3 as Tray
import dbus,dbus.service,cairo
from dbus.mainloop.glib import DBusGMainLoop
DBusGMainLoop(set_as_default=True)
HOME=Path.home()
ROOT=Path(__file__).resolve().parent
CFG=Path(os.getenv('XDG_CONFIG_HOME',HOME/'.config'))/'aether'
CFG.mkdir(exist_ok=True,parents=True)
prefs=CFG/'settings.json'
opts=dict(size=100,anchor=2,globe=True,battery3D=False,hover=True,compact=True,fullscreen=True,context=True,sound=False,music=True,tilt=True,energy=True,weather=True,label=True,delay=0,volume=35)
if prefs.exists():
    try:opts.update(json.loads(prefs.read_text()))
    except ValueError:pass
if type(opts["anchor"]) is not int or not 0<=opts["anchor"]<=8:opts["anchor"]=2
if type(opts["size"]) is not int or not 50<=opts["size"]<=150:opts["size"]=100
def save():prefs.write_text(json.dumps(opts,indent=2))
def spawn(argv):
    try:return subprocess.Popen(argv,stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL)
    except OSError:return None

class Music:
    def __init__(self):
        self.proc=None;self.next=0;self.q=collections.deque(maxlen=90);self.peak=.025
        self.l=self.h=self.dc=0.;self.out=[0.,0.,0.]
    def stop(self):
        if self.proc:
            self.proc.terminate()
            try:self.proc.wait(timeout=.18)
            except subprocess.TimeoutExpired:self.proc.kill();self.proc.wait()
            self.proc.stdout.close();self.proc=None
        self.q.clear();self.out=[0.,0.,0.]
    def tick(self,now):
        if self.proc and self.proc.poll()!=None:self.stop()
        if not self.proc and now>=self.next:
            self.next=now+5
            try:
                self.proc=subprocess.Popen(['parec','--device=@DEFAULT_MONITOR@','--raw','--rate=16000','--channels=1','--format=s16le','--latency-msec=35'],stdout=subprocess.PIPE,stderr=subprocess.DEVNULL)
                os.set_blocking(self.proc.stdout.fileno(),False)
            except OSError:return
        if not self.proc:return
        try:data=self.proc.stdout.read(16000)
        except (BlockingIOError,OSError):return
        samples=array.array('h',data[:len(data)//2*2]) if data else []
        lo=mid=hi=0.
        for val in samples:
            x=val/32768;self.dc+=.012*(x-self.dc);self.l+=.059*(x-self.dc-self.l);self.h+=.6*(x-self.h)
            lo+=self.l*self.l;mid+=(self.h-self.l)**2;hi+=(x-self.h)**2
        n=max(1,len(samples));low=math.sqrt(lo/n);self.peak=max(.025,low,self.peak*.98)
        self.q.append((now,[low/self.peak,math.sqrt(mid/n)*7,math.sqrt(hi/n)*16]))
        while self.q and self.q[0][0]<=now-opts['delay']/1000:
            levels=self.q.popleft()[1];self.out=[min(1,max(v,p*.76)) for p,v in zip(self.out,levels)]

class Bridge(dbus.service.Object):
    @dbus.service.method('org.aether.Hud',in_signature='s',out_signature='')
    def Focus(self,values):
        try:
            a=json.loads(values)
            if len(a)==12 and all(isinstance(x,(float,int)) for x in a):self.owner.focus=a
        except (ValueError,TypeError):pass
    @dbus.service.method('org.aether.Hud',in_signature='s',out_signature='')
    def Action(self,cmd):
        if cmd=='demo':self.owner.demo=time.monotonic();self.owner.paused=False
        if cmd=='stop':GLib.idle_add(Gtk.main_quit)
        if cmd=='open':self.owner.force=True;self.owner.paused=False

class Aether:
    def __init__(self,bus,cmd):
        self.size_dialog=None;self.display_size=(320,344);self.terminal=None;self.placement=None;self.bus=bus;self.focus=None;self.ready=False;self.running=False;self.opened=0;self.music=Music();self.reader=Reader()
        self.demo=time.monotonic() if cmd=='demo' else None
        self.force=cmd=='open';self.paused=False;self.last='IDLE';self.read_at=0;self.next=0;self.payload=None;self.parents=set();self.ac=True;self.stopat=None;self.sfx=None;self.gone=0;self.pointer=False;self.lastcpu=None;self.stats=[0,0];self.statsat=0
        self.bridge=Bridge(bus,'/Hud');self.bridge.owner=self
        self.win=Gtk.Window();w=self.win;w.set_decorated(False)
        Layer.init_for_window(w);Layer.set_namespace(w,'aether-hud');Layer.set_layer(w,Layer.Layer.OVERLAY)
        for edge,margin in [(Layer.Edge.TOP,44),(Layer.Edge.LEFT,10)]:
            Layer.set_anchor(w,edge,True);Layer.set_margin(w,edge,margin)
        Layer.set_keyboard_mode(w,Layer.KeyboardMode.NONE)
        w.set_default_size(320,344);w.set_app_paintable(True)
        visual=w.get_screen().get_rgba_visual()
        if visual:w.set_visual(visual)
        w.connect('realize',lambda win:win.get_window().input_shape_combine_region(cairo.Region(),0,0))
        self.tray=Tray.Indicator.new('aether-hud',str(ROOT/'icon.png'),Tray.IndicatorCategory.APPLICATION_STATUS)
        self.tray.set_status(Tray.IndicatorStatus.ACTIVE)
        self.menu()
        GLib.timeout_add(100,self.tick);self.audio_id=None
        self.web=None;self.kwin=None;self.webIdle=0
    def setup(self):
        if self.web:return
        self.web=Web.WebView();v=self.web
        v.set_size_request(*self.display_size);v.set_can_focus(False);v.set_background_color(Gdk.RGBA(0,0,0,0))
        v.get_settings().set_enable_webgl(True)
        v.connect('load-changed',lambda w,e:setattr(self,'ready',e==Web.LoadEvent.FINISHED))
        self.win.add(v)
        html=(ROOT/'index.html').read_text().replace("default-src 'self'","default-src 'none'; script-src 'unsafe-inline'")
        for js in ['logo.js','globe.js','draw.js']:
            html=html.replace('<script src="'+js+'"></script>','<script>'+(ROOT/js).read_text()+'</script>')
        v.load_html(html,None)
        try:
            self.kwin=dbus.Interface(self.bus.get_object('org.kde.KWin','/Scripting'),'org.kde.kwin.Scripting')
            try:self.kwin.unloadScript('aether-local-hud')
            except dbus.DBusException:pass
            sid=self.kwin.loadScript(str(ROOT/'kwin.js'),'aether-local-hud')
            if sid<0:raise RuntimeError('KWin refused the integration script')
            self.bus.get_object('org.kde.KWin','/Scripting/Script'+str(sid)).run()
        except Exception as ex:print('KWin integration unavailable:',ex,file=sys.stderr)
    def adjust_size(self,_):
        if self.size_dialog:
            self.size_dialog.present()
            return
        dialog=self.size_dialog=Gtk.Dialog(title='Aether HUD size')
        dialog.set_border_width(12)
        slider=Gtk.Scale.new_with_range(Gtk.Orientation.HORIZONTAL,50,150,1)
        slider.set_size_request(300,-1)
        slider.set_value(opts['size'])
        slider.connect('format-value',lambda _,n:str(round(n))+'%')
        slider.connect('value-changed',lambda w:opts.update(size=round(w.get_value())))
        dialog.get_content_area().add(slider)
        dialog.add_button('Reset to 100%',1)
        dialog.add_button('Done',Gtk.ResponseType.CLOSE)
        def response(_,code):
            if code==1:slider.set_value(100);return
            self.size_dialog=None
            dialog.destroy()
            save()
        dialog.connect('response',response)
        dialog.show_all()
    def menu(self):
        menu=Gtk.Menu()
        def add(label,fn,parent=menu):
            item=Gtk.MenuItem(label=label);item.connect('activate',fn);parent.append(item);return item
        add('Play 28-second demo',lambda _:setattr(self,'demo',time.monotonic()))
        add('Show / hide HUD',self.toggle)
        add('HUD size...',self.adjust_size)
        item=Gtk.MenuItem(label='Terminal position');menu.append(item)
        sub=Gtk.Menu();item.set_submenu(sub);group=None
        for val,label in enumerate(['Top left','Top center','Top right (default)','Middle left','Center','Middle right','Bottom left','Bottom center','Bottom right']):
            r=Gtk.RadioMenuItem.new_with_label_from_widget(group,label);group=r
            r.set_active(opts['anchor']==val);r.connect('toggled',self.choose,'anchor',val);sub.append(r)
        for label,key in [('3D on AC power','globe'),('Allow 3D on battery','battery3D'),('Expand on hover','hover'),('Compact outside Codex','compact'),('Hide in fullscreen','fullscreen'),('Context remaining','context'),('Cursor tilt','tilt'),('Energy pulses','energy'),('Error sparks','weather'),('Status label','label'),('Sound effects','sound'),('React to playback audio','music')]:
            i=Gtk.CheckMenuItem(label=label);i.set_active(opts[key]);i.connect('toggled',self.option,key);menu.append(i)
        for label,key,values in [('Visual delay (ms)','delay',range(0,501,20)),('Sound volume (%)','volume',[10,20,35,50,65,80,100])]:
            item=Gtk.MenuItem(label=label);menu.append(item);sub=Gtk.Menu();item.set_submenu(sub)
            group=None
            for val in values:
                r=Gtk.RadioMenuItem.new_with_label_from_widget(group,str(val));group=r;r.set_active(opts[key]==val)
                r.connect('toggled',self.choose,key,val);sub.append(r)
        add('Restart HUD',lambda _:self.restart());add('Quit watcher',lambda _:Gtk.main_quit())
        menu.show_all();self.tray.set_menu(menu);self.traymenu=menu
    def option(self,item,key):opts[key]=item.get_active();save()
    def choose(self,item,key,val):
        if item.get_active():opts[key]=val;save()
    def toggle(self,_):
        if self.running:self.paused=True;self.force=False;self.demo=None
        else:self.paused=False;self.force=True
    def restart(self):
        self.cleanup();os.execv(sys.executable,[sys.executable,str(ROOT/'hud.py'),'open'])
    def cue(self,key):
        if not opts['sound'] or not key:return
        if self.sfx and self.sfx.poll() is None:self.sfx.terminate()
        self.sfx=spawn(['paplay','--volume='+str(int(65536*opts['volume']/100)),str(ROOT/'Sounds'/(key+'.wav'))])
    def push(self,data):
        if self.ready:
            js='receive('+json.dumps(data)+')'
            self.web.evaluate_javascript(js,-1,None,None,None,None,None)
    def audio(self):
        if not self.running or not opts["music"] or self.last!="IDLE" or self.demo is not None:
            self.music.stop();self.audio_id=None;self.push({"bands":[0,0,0]});return False
        self.music.tick(time.monotonic());self.push({"bands":self.music.out})
        return True
    def metrics(self):
        try:
            c=list(map(int,Path('/proc/stat').open().readline().split()[1:9]));total=sum(c);idle=sum(c[3:5])
            if self.lastcpu:
                self.stats[0]=round(100*(1-(idle-self.lastcpu[1])/max(1,total-self.lastcpu[0])))
            self.lastcpu=(total,idle)
            m={l.split(':')[0]:int(l.split()[1]) for l in Path('/proc/meminfo').read_text().splitlines()}
            self.stats[1]=round(100*(1-m['MemAvailable']/m['MemTotal']))
        except (OSError,ValueError,KeyError):pass
    def tick(self):
        now=time.monotonic()
        if now>=self.next:
            self.next=now+1.4;old=self.parents;self.parents=clients();self.ac=on_ac()
            if self.parents:self.gone=0;self.force=False
            if old and not self.parents:self.force=False;self.paused=False;self.gone=now
        if self.parents and now>=self.read_at:
            self.read_at=now+.35
            try:self.reader.read()
            except OSError:pass
        if self.demo!=None and now-self.demo>=28:self.demo=None
        wanted=(bool(self.parents) or self.force) and not self.paused or self.demo!=None
        if wanted and not self.web:self.setup()
        pid,full,x,y,ox,oy,width,height,*frame=self.focus or [0,False,0,0,0,0,0,0,0,0,0,0]
        if pid in self.parents and frame[2]>0 and frame[3]>0 and self.demo is None:
            self.terminal=(pid,frame,ox,oy,width,height)
        elif self.terminal and self.terminal[0] not in self.parents:self.terminal=None
        monitor=self.win.get_display().get_monitor_at_window(self.win.get_window()) if self.win.get_realized() else self.win.get_display().get_monitor(0)
        g=monitor.get_geometry() if monitor else None
        if self.terminal and self.demo is None:
            _,_,tx,ty,tw,th=self.terminal
            if tw>0 and th>0:
                target=self.win.get_display().get_monitor_at_point(int(tx+tw/2),int(ty+th/2))
                if target and (not g or (g.x,g.y)!=(tx,ty)):
                    Layer.set_monitor(self.win,target);g=target.get_geometry()
                    self.placement=None
        anchor=opts['anchor'] if self.terminal and self.demo is None else 2
        left,top=10,44
        if g:
            surface=hud_size(opts['size'],(g.x,g.y,g.width,g.height),self.terminal[1] if self.terminal and self.demo is None else None)
            if surface!=self.display_size:
                self.display_size=surface
                if self.web:self.web.set_size_request(*surface)
                self.win.resize(*surface)
            left,top=max(0,g.width-surface[0]-10),44
            if self.terminal and self.demo is None:
                left,top=terminal_position(self.terminal[1],(g.x,g.y,g.width,g.height),anchor,surface)
            if self.placement!=(left,top):
                Layer.set_margin(self.win,Layer.Edge.LEFT,left);Layer.set_margin(self.win,Layer.Edge.TOP,top)
                self.placement=(left,top)
        same=g and g.x==ox and g.y==oy
        hidden=bool(full and same and opts['fullscreen'])
        if not wanted or hidden:
            if self.running:
                if hidden or not self.stopat:
                    self.push({'exit':True});self.stopat=now+(.0 if hidden else .85)
                    if not hidden:self.cue('Shutdown')
                if now>=self.stopat:
                    self.win.hide();self.music.stop();self.running=False;self.stopat=None;self.webIdle=now
            if not wanted and self.web and not self.running and now-self.webIdle>4:self.release()
            return True
        if not self.ready:return True
        if not self.running or self.stopat:
            self.win.show_all();self.opened=now;self.stopat=None;self.running=True;self.cue('Startup');self.push({'launch':True});self.payload=None
        dx=(x-g.x-left)*320/self.display_size[0]-160 if g else 0;dy=(y-g.y-top)*344/self.display_size[1]-160 if g else 0
        self.pointer=bool(opts['hover'] and self.focus and ((dx-91*(anchor%3-1))**2+(dy-91*(anchor//3-1))**2<42**2 or ((self.pointer or pid in self.parents) and abs(dx)<144 and -144<dy<170)))
        if now>=self.statsat:self.metrics();self.statsat=now+1
        state=self.reader.state if self.parents else 'IDLE'
        if self.demo!=None:
            state=['IDLE','ACTIVE','WORKING','CODING','RUNNING','INPUT','ERROR','ACTIVE','DONE','IDLE'][sum(now-self.demo>=s for s in [4,6,8,11,14,16,18,21,25])]
        if state!=self.last:
            self.cue({'DONE':'Completed','ERROR':'Error','INPUT':'Input','ACTIVE':'Active' if self.last=='IDLE' else None}.get(state));self.last=state
        if self.audio_id is None and state=="IDLE" and opts["music"] and self.demo is None:self.audio_id=GLib.timeout_add(35,self.audio)
        data=dict(status=state,anchor=anchor,opts=opts,stats=self.stats,context=self.reader.left if self.parents else -1,ac=self.ac,hover=self.pointer,dx=dx,dy=dy,compact=bool(not self.size_dialog and self.parents and self.focus and pid not in self.parents and opts['compact'] and not self.pointer and self.demo==None))
        key=json.dumps(data)
        if key!=self.payload:self.push(data);self.payload=key
        return True
    def release(self):
        self.ready=False;self.focus=None;self.pointer=False
        if self.web:self.web.destroy();self.web=None
        if self.kwin is not None:
            try:self.kwin.unloadScript('aether-local-hud')
            except dbus.DBusException:pass
            self.kwin=None
    def cleanup(self):
        self.music.stop();self.release();self.tray.set_status(Tray.IndicatorStatus.PASSIVE)

if __name__=='__main__':
    cmd=sys.argv[1] if len(sys.argv)>1 else 'open'
    bus=dbus.SessionBus()
    if bus.name_has_owner('org.aether.Hud'):
        if cmd!='watch':dbus.Interface(bus.get_object('org.aether.Hud','/Hud'),'org.aether.Hud').Action(cmd)
        sys.exit()
    if cmd=='stop':sys.exit()
    if not Layer.is_supported():sys.exit('Start Aether inside KDE Plasma Wayland.')
    name=dbus.service.BusName('org.aether.Hud',bus,do_not_queue=True)
    app=Aether(bus,cmd)
    try:Gtk.main()
    finally:app.cleanup()
