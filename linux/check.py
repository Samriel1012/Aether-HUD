from session import *
import tempfile
r=Reader()
def send(name,seconds=1,**props):
    r.event(dict(timestamp=datetime.datetime.fromtimestamp(r.start+seconds,datetime.timezone.utc).isoformat(),payload=dict(type=name,**props)))
    return r.state
assert send('task_complete',-1)=='IDLE'
assert send('task_started')=='ACTIVE'
assert send('function_call',name2='tool',arguments='exec_command')=='RUNNING'
assert send('custom_tool_call',input='apply_patch')=='CODING'
assert send('function_call_output',output='Exit code: 1')=='ERROR'
assert send('task_complete')=='DONE'
send('token_count',info={'model_context_window':1000,'last_token_usage':{'total_tokens':250}})
assert r.left==75
with tempfile.TemporaryDirectory() as tmp:
    p=Path(tmp)
    assert on_ac(p)
    (p/'type').write_text('Battery')
    # Simulated laptop power supply
    battery=p/'power'/'bat';battery.mkdir(parents=True)
    (battery/'type').write_text('Battery')
    assert not on_ac(p/'power')
    (battery/'online').write_text('1')
    assert on_ac(p/'power')
    r.root=p
    f=p/'2020/01/01'/'rollout-test.jsonl'
    f.parent.mkdir(parents=True)
    line=json.dumps({'timestamp':datetime.datetime.now(datetime.timezone.utc).isoformat(),'payload':{'type':'task_started'}})
    f.write_bytes(line.encode());assert r.read()=='IDLE'
    with f.open('ab') as w:w.write(b'\n')
    assert r.read()=='ACTIVE'
print('Aether session, power and log tests passed')

screen=(-1920,0,1920,1080)
for anchor in range(9):
    left,top=terminal_position((-1800,80,1000,700),screen,anchor)
    assert 120<=left<=800 and 80<=top<=436
    assert terminal_position((-1750,100,1000,700),screen,anchor)==(left+50,top+20)
assert terminal_position((0,0,320,344),(0,0,320,344),8)==(0,0)
print('Terminal placement PASS')

for percent in (50,75,100,125,150):
    size=hud_size(percent,screen)
    assert size==(round(3.2*percent),round(3.44*percent))
    for anchor in range(9):
        x,y=terminal_position((-1800,80,1000,700),screen,anchor,size)
        assert 120<=x<=1120-size[0] and 80<=y<=780-size[1]
assert hud_size(150,screen,(0,0,320,344))==(320,344)
print('Size and anchor checks PASS')
