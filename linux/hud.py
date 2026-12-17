import sys,os,json,time,subprocess,shutil,fcntl,math,array,collections
from pathlib import Path
from session import Reader,clients,on_ac,terminal_position,hud_size
import gi
import threading
from updates import find_update,install_download
from activity import Activity
for n,v in [('Gtk','3.0'),('Gdk','3.0'),('GtkLayerShell','0.1'),('WebKit2','4.1'),('AyatanaAppIndicator3','0.1')]:gi.require_version(n,v)
from gi.repository import Gtk,Gdk,GLib,Gio,GObject,GtkLayerShell as Layer,WebKit2 as Web,AyatanaAppIndicator3 as Tray
import dbus,dbus.service,cairo
from dbus.mainloop.glib import DBusGMainLoop
DBusGMainLoop(set_as_default=True)
HOME=Path.home()
ROOT=Path(__file__).resolve().parent
def installed_version():
    for marker in (ROOT/'version.txt',ROOT.parent/'VERSION'):
        try:return marker.read_text(encoding='utf-8-sig').strip()
        except (OSError,UnicodeError):pass
    return None
VERSION=installed_version()
CFG=Path(os.getenv('XDG_CONFIG_HOME',HOME/'.config'))/'aether'
CFG.mkdir(exist_ok=True,parents=True)
prefs=CFG/'settings.json'
opts=dict(size=100,idleSpeed=35,anchor=2,tab_x=500,tab_y=452,globe=True,battery3D=False,hover=True,compact=True,hideAway=True,idleSleep=False,neuralSignals=True,fullscreen=True,context=True,sound=False,music=True,tilt=True,energy=True,weather=True,label=True,delay=0,volume=35)
if prefs.exists():
    try:
        stored=json.loads(prefs.read_text(encoding='utf-8'))
        if isinstance(stored,dict):opts.update(stored)
    except (OSError,ValueError):pass
if type(opts["anchor"]) is not int or not 0<=opts["anchor"]<=8:opts["anchor"]=2
for key,default in (('terminalX',opts['anchor']%3*50),('terminalY',opts['anchor']//3*50)):
    if type(opts.get(key)) is not int or not 0<=opts[key]<=100:opts[key]=default
if type(opts["idleSpeed"]) is not int or not 0<=opts["idleSpeed"]<=100:opts["idleSpeed"]=35
if type(opts["size"]) is not int or not 50<=opts["size"]<=150:opts["size"]=100
for key,default in (('tab_x',500),('tab_y',452)):
    if type(opts[key]) is not int or not 0<=opts[key]<=1000:opts[key]=default
def valid_colors(values):
    if not isinstance(values,dict):return {}
    return {key:value for key,value in values.items()
            if isinstance(value,list) and len(value)==3 and
            all(type(channel) is int and 0<=channel<=255 for channel in value)}
opts['colors']=valid_colors(opts.get('colors'))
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
        if cmd=='demo':self.owner.start_demo()
        if cmd=='stop':GLib.idle_add(Gtk.main_quit)
        if cmd=='open':self.owner.force=True;self.owner.paused=False

class Aether:
    def __init__(self,bus,cmd):
        self.tab_grip=None;self.tab_hover_since=None;self.tab_input=None
        self.position_sliders={}
        self.lost_focus_at=None
        self.last_bands=None
        self.was_fullscreen=False
        self.away_peek=False;self.slide_started=None;self.visible_until=time.monotonic()+5;self.away_hidden=False;self.size_dialog=None;self.display_size=(320,344);self.terminal=None;self.placement=None;self.bus=bus;self.focus=None;self.ready=False;self.running=False;self.opened=0;self.music=Music();self.reader=Reader()
        self.demo=0 if cmd=='demo' else None
        self.activity=Activity(CFG/'recent-activity.tsv');self.activity_dialog=None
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
    def tab_bounds(self):
        width,height=self.display_size
        return (max(0,width-24)*opts['tab_x']//1000,
                max(0,height-10)*opts['tab_y']//1000,24,10)
    def enable_tab(self,enabled):
        bounds=self.tab_bounds() if enabled else None
        if self.tab_input!=bounds and self.win.get_realized():
            region=cairo.Region(cairo.RectangleInt(*bounds)) if bounds else cairo.Region()
            self.win.get_window().input_shape_combine_region(region,0,0)
            self.tab_input=bounds
            if bounds:self.push({'peekPosition':bounds[:2],'peekTab':True})
        if not enabled:self.tab_hover_since=None
    def tab_press(self,_view,event):
        if self.tab_input is None or event.button!=1:return False
        tx,ty,_,_=self.tab_input
        self.tab_grip=(event.x-tx,event.y-ty)
        self.tab_hover_since=None
        return True
    def tab_move(self,_view,event):
        if self.tab_grip is None:return False
        if not event.state & Gdk.ModifierType.BUTTON1_MASK:
            self.finish_tab_drag()
            return False
        width,height=self.display_size
        for key,offset,span in (('tab_x',event.x-self.tab_grip[0],width-24),
                                ('tab_y',event.y-self.tab_grip[1],height-10)):
            if span>0:opts[key]=round(min(1,max(0,offset/span))*1000)
        self.enable_tab(True)
        return True
    def finish_tab_drag(self):
        if self.tab_grip is None:return False
        self.tab_grip=None
        self.tab_hover_since=None
        save()
        return True
    def setup(self):
        if self.web:return
        self.web=Web.WebView();v=self.web
        v.set_size_request(*self.display_size);v.set_can_focus(False);v.set_background_color(Gdk.RGBA(0,0,0,0))
        v.get_settings().set_enable_webgl(True)
        v.add_events(Gdk.EventMask.BUTTON_PRESS_MASK|Gdk.EventMask.BUTTON_RELEASE_MASK|Gdk.EventMask.POINTER_MOTION_MASK)
        v.connect('button-press-event',self.tab_press)
        v.connect('motion-notify-event',self.tab_move)
        v.connect('button-release-event',lambda *_:self.finish_tab_drag())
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
        dialog=self.size_dialog=Gtk.Dialog(title='Aether HUD settings'+('  v'+VERSION if VERSION else ''))
        dialog.set_border_width(12)
        slider=Gtk.Scale.new_with_range(Gtk.Orientation.HORIZONTAL,50,150,1)
        slider.set_size_request(300,-1)
        slider.set_value(opts['size'])
        slider.connect('format-value',lambda _,n:str(round(n))+'%')
        slider.connect('value-changed',lambda w:opts.update(size=round(w.get_value())))
        tabs=Gtk.Notebook()
        general=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=8)
        general.pack_start(Gtk.Label(label='HUD size'),False,False,0)
        general.pack_start(slider,False,False,0)
        idle_speed=Gtk.Scale.new_with_range(Gtk.Orientation.HORIZONTAL,0,100,1)
        idle_speed.set_value(opts['idleSpeed'])
        idle_speed.connect('format-value',lambda _,n:str(round(n))+'%')
        idle_speed.connect('value-changed',lambda w:opts.update(idleSpeed=round(w.get_value())))
        general.pack_start(Gtk.Label(label='Idle ring speed'),False,False,0)
        general.pack_start(idle_speed,False,False,0)
        tabs.append_page(general,Gtk.Label(label='General'))
        position=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=8)
        def moved(bar,key):
            opts[key]=round(bar.get_value())
        for key,label in [('terminalX','Horizontal'),('terminalY','Vertical')]:
            bar=Gtk.Scale.new_with_range(Gtk.Orientation.HORIZONTAL,0,100,1)
            bar.set_value(opts[key])
            bar.connect('format-value',lambda _,value:str(round(value))+'%')
            bar.connect('value-changed',moved,key)
            self.position_sliders[key]=bar
            position.pack_start(Gtk.Label(label=label),False,False,0)
            position.pack_start(bar,False,False,0)
        reset_position=Gtk.Button(label='Top right')
        reset_position.connect('clicked',lambda _:self.place(2))
        position.pack_start(reset_position,False,False,0)
        tabs.append_page(position,Gtk.Label(label='Position'))
        colors=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=5)
        defaults={'IDLE':(108,111,119),'ACTIVE':(0,192,255),'WORKING':(45,154,255),
                  'CODING':(24,170,255),'INPUT':(255,207,54),'RUNNING':(255,149,27),
                  'ERROR':(255,80,52),'DONE':(34,255,146),'OFFLINE':(230,100,80)}
        buttons={}
        def set_color(button,key):
            rgba=button.get_rgba()
            opts['colors'][key]=[round(channel*255) for channel in (rgba.red,rgba.green,rgba.blue)]
            save()
        def refresh_colors():
            for key,button in buttons.items():
                rgb=opts['colors'].get(key,defaults[key])
                button.set_rgba(Gdk.RGBA(*(channel/255 for channel in rgb),1))
        for key,name in [('IDLE','Idle'),('ACTIVE','Thinking'),('WORKING','Working'),
                         ('CODING','Coding'),('RUNNING','Running'),('INPUT','Waiting for input'),
                         ('DONE','Job completed'),('ERROR','Error'),('OFFLINE','Offline')]:
            row=Gtk.Box(spacing=8)
            row.pack_start(Gtk.Label(label=name,xalign=0),True,True,0)
            picker=Gtk.ColorButton()
            picker.set_title(name+' color')
            picker.connect('color-set',set_color,key)
            buttons[key]=picker
            row.pack_end(picker,False,False,0)
            colors.pack_start(row,False,False,0)
        reset=Gtk.Button(label='Reset default colors')
        def reset_colors(_button):
            opts['colors']={}
            save()
            refresh_colors()
        reset.connect('clicked',reset_colors)
        colors.pack_start(reset,False,False,0)
        refresh_colors()
        tabs.append_page(colors,Gtk.Label(label='State colors'))
        dialog.get_content_area().add(tabs)
        dialog.add_button('Reset to 100%',1)
        dialog.add_button('Done',Gtk.ResponseType.CLOSE)
        def response(_,code):
            if code==1:slider.set_value(100);return
            self.size_dialog=None
            self.position_sliders.clear()
            dialog.destroy()
            save()
        dialog.connect('response',response)
        dialog.show_all()
    def menu(self):
        menu=Gtk.Menu()
        def add(label,fn,parent=menu):
            item=Gtk.MenuItem(label=label);item.connect('activate',fn);parent.append(item);return item
        self.demo_item=add('Stop HUD demo' if self.demo is not None else 'Play HUD demo',self.toggle_demo)
        add('Show / hide HUD',self.toggle)
        add('Settings...',self.adjust_size)
        item=Gtk.MenuItem(label='Terminal position');menu.append(item)
        sub=Gtk.Menu();item.set_submenu(sub)
        for val,label in enumerate(['Top left','Top center','Top right (default)','Middle left','Center','Middle right','Bottom left','Bottom center','Bottom right']):
            add(label,lambda _,anchor=val:self.place(anchor),sub)
        groups=(
            ('Display and visibility',(
                ('3D on AC power','globe'),('Allow 3D on battery','battery3D'),('Expand on hover','hover'),
                ('Compact outside Codex','compact'),('Hide after 5 seconds away','hideAway'),
                ('Shrink during quiet idle','idleSleep'),('Hide in fullscreen','fullscreen'),
                ('Context remaining','context'),('Status label','label'))),
            ('Visual effects',(
                ('Neural firing and cascades','neuralSignals'),('Cursor tilt','tilt'),
                ('Energy pulses','energy'),('Error sparks','weather'))),
            ('Audio',(('Sound effects','sound'),('React to playback audio','music'))),
        )
        for category,toggles in groups:
            item=Gtk.MenuItem(label=category);menu.append(item)
            sub=Gtk.Menu();item.set_submenu(sub)
            for label,key in toggles:
                check=Gtk.CheckMenuItem(label=label);check.set_active(opts[key])
                check.connect('toggled',self.option,key);sub.append(check)
        for label,key,values in [('Visual delay (ms)','delay',range(0,501,20)),('Sound volume (%)','volume',[10,20,35,50,65,80,100])]:
            item=Gtk.MenuItem(label=label);menu.append(item);sub=Gtk.Menu();item.set_submenu(sub)
            group=None
            for val in values:
                r=Gtk.RadioMenuItem.new_with_label_from_widget(group,str(val));group=r;r.set_active(opts[key]==val)
                r.connect('toggled',self.choose,key,val);sub.append(r)
        add('Recent activity...',self.open_activity)
        add('Check for updates...',self.check_updates)
        add('Restart HUD',lambda _:self.restart());add('Quit watcher',lambda _:Gtk.main_quit())
        menu.show_all();self.tray.set_menu(menu);self.traymenu=menu
    def open_activity(self,_item):
        if self.activity_dialog:
            self.activity_dialog.present()
            return
        self.activity_dialog=self.activity.show()
        self.activity_dialog.connect('destroy',lambda *_:setattr(self,'activity_dialog',None))
    def check_updates(self,item):
        item.set_sensitive(False)
        def notify(message,question=False):
            buttons=Gtk.ButtonsType.YES_NO if question else Gtk.ButtonsType.OK
            dialog=Gtk.MessageDialog(message_type=Gtk.MessageType.QUESTION if question else Gtk.MessageType.INFO,
                                     buttons=buttons,text=message)
            dialog.set_title('Aether HUD updates')
            response=dialog.run()
            dialog.destroy()
            return response==Gtk.ResponseType.YES
        def failed(error):
            item.set_sensitive(True)
            notify('Update failed. '+str(error))
            return False
        def offer(update):
            if update and notify('Download and install '+update.tag+'?',question=True):
                def apply():
                    try:install_download(update)
                    except Exception as error:GLib.idle_add(failed,error)
                threading.Thread(target=apply,daemon=True).start()
            else:
                item.set_sensitive(True)
                if update is None:notify('No newer compatible CachyOS installer found.')
            return False
        def look_up():
            try:
                if not VERSION:raise ValueError('Could not determine the installed version.')
                GLib.idle_add(offer,find_update(VERSION))
            except Exception as error:GLib.idle_add(failed,error)
        threading.Thread(target=look_up,daemon=True).start()
    def option(self,item,key):opts[key]=item.get_active();save()
    def place(self,anchor):
        opts.update(anchor=anchor,terminalX=anchor%3*50,terminalY=anchor//3*50)
        for key,bar in self.position_sliders.items():bar.set_value(opts[key])
        save()
    def choose(self,item,key,val):
        if item.get_active():opts[key]=val;save()
    def start_demo(self):
        self.demo=0
        self.paused=False
        if hasattr(self,'demo_item'):self.demo_item.set_label('Stop HUD demo')
    def stop_demo(self):
        self.demo=None
        if hasattr(self,'demo_item'):self.demo_item.set_label('Play HUD demo')
    def toggle_demo(self,_):
        if self.demo is None:self.start_demo()
        else:self.stop_demo()
    def toggle(self,_):
        if self.running:self.paused=True;self.force=False;self.stop_demo()
        else:self.paused=False;self.force=True;self.visible_until=time.monotonic()+5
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
        away=bool(self.parents and self.focus and self.focus[0] not in self.parents)
        if not (self.running or self.away_hidden) or not opts["music"] or (self.last!="IDLE" and not away) or self.demo is not None:
            self.music.stop();self.audio_id=None;self.last_bands=None
            self.push({"bands":[0,0,0]});return False
        self.music.tick(time.monotonic())
        bands=tuple(round(value,3) for value in self.music.out)
        if self.running and self.last_bands!=bands:
            self.last_bands=bands
            self.push({"bands":bands})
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
        if not self.parents and not self.force and self.demo is None and not self.web:return True
        if self.parents and now>=self.read_at:
            self.read_at=now+.35
            try:self.reader.read()
            except OSError:pass
        if self.demo and now-self.demo>=28:self.stop_demo()
        if self.demo is None:
            self.activity.record(self.reader.state if self.parents else 'IDLE')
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
        linked=self.terminal and self.demo is None
        position=(opts['terminalX'],opts['terminalY']) if linked else (100,0)
        compact_x,compact_y=(91*(value/50-1) for value in position)
        left,top=10,44
        if g:
            surface=hud_size(opts['size'],(g.x,g.y,g.width,g.height),self.terminal[1] if self.terminal and self.demo is None else None)
            if surface!=self.display_size:
                self.display_size=surface
                if self.web:self.web.set_size_request(*surface)
                self.win.resize(*surface)
            left,top=max(0,g.width-surface[0]-10),44
            if self.terminal and self.demo is None:
                left,top=terminal_position(self.terminal[1],(g.x,g.y,g.width,g.height),opts['anchor'],surface,position)
            if self.placement!=(left,top):
                Layer.set_margin(self.win,Layer.Edge.LEFT,left);Layer.set_margin(self.win,Layer.Edge.TOP,top)
                self.placement=(left,top)
        same=g and g.x==ox and g.y==oy
        hidden=bool(full and same and opts['fullscreen'])
        if not wanted or hidden:
            self.was_fullscreen=hidden and wanted
            self.pointer=False
            if self.away_hidden:
                self.finish_tab_drag()
                self.enable_tab(False)
                self.win.hide()
            self.away_hidden=False
            self.away_peek=False
            self.slide_started=None
            if self.running:
                if hidden or not self.stopat:
                    self.push({'exit':True});self.stopat=now+(.0 if hidden else .85)
                    if not hidden:self.cue('Shutdown')
                if now>=self.stopat:
                    self.win.hide();self.music.stop();self.running=False;self.stopat=None;self.webIdle=now
            if not wanted and self.web and not self.running and now-self.webIdle>4:self.release()
            return True
        if not self.ready:return True
        if self.demo==0:self.demo=now
        dx=(x-g.x-left)*320/self.display_size[0]-160 if g else 0;dy=(y-g.y-top)*344/self.display_size[1]-160 if g else 0
        if not self.parents or not self.focus or pid in self.parents:
            self.lost_focus_at=None
        elif self.lost_focus_at is None:self.lost_focus_at=now
        away=self.lost_focus_at is not None and now-self.lost_focus_at>=.14
        compact=bool(away and opts['compact'] and self.demo is None and not self.size_dialog)
        on_compact=(dx-compact_x)**2+(dy-compact_y)**2<42**2
        on_expanded=abs(dx)<144 and -144<dy<170
        self.pointer=bool(opts['hover'] and self.focus and not self.away_hidden and
                          ((compact and on_compact) or (on_expanded and (self.pointer or not compact))))
        if not self.away_hidden and now>=self.statsat:self.metrics();self.statsat=now+1
        state=self.reader.state if self.parents else 'IDLE'
        if self.demo!=None:
            state=['IDLE','ACTIVE','WORKING','CODING','RUNNING','INPUT','ERROR','ACTIVE','DONE','IDLE'][sum(now-self.demo>=s for s in [4,6,8,11,14,16,18,21,25])]
        changed=state!=self.last
        if changed:
            self.cue({'DONE':'Completed','ERROR':'Error','INPUT':'Input','ACTIVE':'Active' if self.last=='IDLE' else None}.get(state));self.last=state
        if self.audio_id is None and (state=="IDLE" or away) and opts["music"] and self.demo is None:self.audio_id=GLib.timeout_add(35,self.audio)
        audible=opts["music"] and max(self.music.out)>.035
        tx,ty,tw,th=self.tab_bounds()
        px=x-g.x-left if g else math.inf
        py=y-g.y-top if g else math.inf
        if not opts['hover'] or pid in self.parents:
            self.away_peek=False
        elif self.away_hidden:
            inside=tx<=px<tx+tw and ty<=py<ty+th
            if not inside or self.tab_grip is not None:self.tab_hover_since=None
            elif self.tab_hover_since is None:self.tab_hover_since=now
            elif now-self.tab_hover_since>=.35:self.away_peek=True
        elif abs(dx)>160 or dy < -160 or dy > 184:self.away_peek=False
        if (not opts['hideAway'] or not away or self.demo is not None or self.size_dialog
                or self.pointer or changed or audible or self.away_peek):
            self.visible_until=now+5
        sliding=now>=self.visible_until
        if sliding:
            if self.slide_started is None:self.slide_started=now
            if not self.running or now-self.slide_started>=.5:
                if opts['hover']:
                    self.win.show_all()
                    self.enable_tab(True)
                else:
                    self.finish_tab_drag()
                    self.enable_tab(False)
                    if self.running:self.push({'park':True})
                    self.win.hide()
                self.running=False
                self.away_hidden=True
                self.stopat=None
                return True
        else:self.slide_started=None
        edge=[1,0]
        if g:
            sw,sh=self.display_size
            edge=min([(left,[-1,0]),(g.width-left-sw,[1,0]),
                      (top,[0,-1]),(g.height-top-sh,[0,1])],key=lambda item:item[0])[1]
        if not self.running or self.stopat:
            self.finish_tab_drag()
            self.enable_tab(False)
            self.win.show_all()
            self.opened=now
            self.stopat=None
            self.running=True
            if not self.away_hidden and not self.was_fullscreen:self.cue('Startup')
            self.push({'launch':True,'returning':self.away_hidden,'resume':self.was_fullscreen,
                       'awayEdge':edge,'peekTab':False})
            self.was_fullscreen=False
            self.last_bands=None
            self.away_hidden=False
            self.payload=None
        data=dict(status=state,demo=self.demo is not None,preview=self.size_dialog is not None,
                  command=self.reader.command if self.parents and self.demo is None else 0,
                  colors=opts["colors"],away=sliding,awayEdge=edge,compactX=compact_x,compactY=compact_y,
                  opts=opts,stats=self.stats,context=self.reader.left if self.parents else -1,ac=self.ac,
                  hover=self.pointer,dx=dx,dy=dy,compact=compact and not self.away_peek and not self.pointer)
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
        if self.activity_dialog:self.activity_dialog.destroy()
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
