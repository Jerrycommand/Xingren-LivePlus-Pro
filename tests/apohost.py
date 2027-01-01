"""Unregistered, in-process COM harness for the official Equalizer APO x64 DLL.
The isolated test process uses a temporary file-backed private app hive for synthetic device
properties. No real machine or audio endpoint registry writes, no registration.
Uses the layouts of Microsoft's audioenginebaseapo.h and audiomediatype.h.
CWD = project, original equalizer files extracted under work/apo.
"""
import contextlib
import ctypes as c
import hashlib
import mmap
import os
from pathlib import Path
import struct
import time
import uuid
import winreg
import numpy as np
from bench import I,L,P,preset,work
from perf4 import (ROOT,STAGED,TICK,Telemetry4,isolated,memory,metrics,read_i,report_row,
                   require,signal)
U=c.c_uint;ref=c.byref;addr=c.addressof;mem=c.memmove
adv=c.windll.advapi32;ole=c.windll.ole32;ole.CoTaskMemAlloc.restype=P
G=lambda s:uuid.UUID(s).bytes_le
cls=G('ec1cc9ce-faed-4822-828a-82a81a6f018f')
guid='{A54BC88D-C39E-4C54-A314-A4A1F3136259}'
config=work/'test config'
override=adv.RegOverridePredefKey
override.argtypes=[P,P]
hklm=P(-2147483646)
@contextlib.contextmanager
def registry():
    # An application-private file only, never create a key in HKCU/HKLM.
    f=(work/('offline-'+str(uuid.uuid4())+'.dat')).resolve()
    handle=P()
    load=adv.RegLoadAppKeyW
    load.argtypes=[c.c_wchar_p,c.POINTER(P),U,U,U]
    rc=load(str(f),ref(handle),winreg.KEY_ALL_ACCESS,1,0)
    if rc:raise OSError(rc,'application-private file unavailable')
    def add(k):return winreg.CreateKey(handle.value,k)
    def put(key,k,v):
        winreg.SetValueEx(key,k,0,winreg.REG_SZ if isinstance(v,str) else winreg.REG_DWORD,v)
    try:
        root=handle.value
        if root:
            with add(r'SOFTWARE\EqualizerAPO') as key:
                put(key,'ConfigPath',str(config.resolve()));put(key,'EnableTrace','false')
            dev='SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\MMDevices\\Audio\\Render\\'+guid
            with add(dev) as key:put(key,'DeviceState',1)
            with add(dev+'\\Properties') as key:
                put(key,'{a45c254e-df1c-4efd-8020-67d146a850e0},2','Test Headphones')
                put(key,'{b3f8fa53-0004-438e-9003-51a46e139bfc},6','Offline')
            with add(dev+'\\FxProperties') as key:put(key,'{d04e05a6-594b-4fb6-a80d-01af5eed7d1d},2','{ec1cc9ce-faed-4822-828a-82a81a6f018f}')
            if override(hklm,int(root)):raise OSError('temporary registry mapping unavailable')
            try:yield
            finally:override(hklm,None)
    finally:
        winreg.CloseKey(handle.value)
def fn(obj,k,*args,restype=I):
    vt=P.from_address(obj.value).value;f=c.CFUNCTYPE(restype,P,*args)(P.from_address(vt+8*k).value)
    return lambda *a:f(obj,*a)
def check(hr):
    if hr:raise RuntimeError('HRESULT %08x'%(hr&0xffffffff))
def get(obj,k,iid,outer=False):
    ptr=P();v=fn(obj,k,*([P]*int(outer)),P,P)
    check(v(*([None]*int(outer)),G(iid),ref(ptr)));return ptr
pin=[]
def mock(*methods):
    arr=(P*len(methods))()
    for i,(k,f) in enumerate(methods):
        m=c.CFUNCTYPE(P,*([P]*(k+1)))(f);pin.append(m);arr[i]=c.cast(m,P)
    p=P(addr(arr));pin.extend([p,arr]);return addr(p)
def props(_,key,dest):
    value=c.create_unicode_buffer(guid)
    p=ole.CoTaskMemAlloc(c.sizeof(value));mem(p,value,c.sizeof(value))
    mem(dest,struct.pack('<H6xQ8x',31,p),24);return 0
def med(_,out):
    mem(out,struct.pack('<16sIIIfI',G('00000003-0000-0010-8000-00aa00389b71'),2,4,32,48000.,3),36)
    return 0
def qi(this,iid,p):
    P.from_address(p).value=this;return 0
def equal(this,other,p):
    U.from_address(p).value=7;return 0
def uncomp(this,p):
    U.from_address(p).value=0;return 0
unk=[(2,qi),(0,lambda _:2),(0,lambda _:1)]
prop=mock(*unk,(1,lambda *_:0),(2,lambda *_:0),(2,props))
wave=c.create_string_buffer(struct.pack('<HHIIHHH',3,2,48000,384000,8,32,0))
fmt=mock(*unk,(1,uncomp),(2,equal),(0,lambda _:addr(wave)),(1,med))
def host(lib,pg,mode,loops,gen):
    path=STAGED.resolve()
    dev=guid if mode=='match' else '{aaaaaaaa-0000-0000-0000-000000000000}'
    txt=f'Device: {dev}\nStage: post-mix\nChannel: L R\nVSTPlugin: Library "{path}"\nDevice: all\n'
    (config/'config.txt').write_text(txt,encoding='utf8')
    def setfx(on):
        val=struct.unpack_from('<i',pg,4)[0]+2
        struct.pack_into('<i',pg,4,val-1)
        struct.pack_into('<16f',pg,8,on,*preset[1:])
        struct.pack_into('<if',pg,3768,gen,1.)
        struct.pack_into('<i',pg,4,val)
        return val
    # Clear telemetry before opening a new instance so a stale ack cannot pass.
    pg[:]=struct.pack('<I',0x334f5246)+bytes(4092)
    struct.pack_into('<4I20f',pg,128,65535,0,0,3,1.,1.,1.,0.,*([1.]*16))
    expected=setfx(1)
    fac=P()
    check(lib.DllGetClassObject(cls,G('00000001-0000-0000-c000-000000000046'),ref(fac)))
    obj=get(fac,3,'fd7f2b29-24d0-4b5c-b177-592c39f9ca10',True)
    cfg=get(obj,0,'0e5ed805-aba6-49c3-8f9a-2b8c889c4fa8')
    rt=get(obj,0,'9e1d6a6d-ddbc-4e95-a4c7-ad64ba37846c')
    init=struct.pack('<I16s4x4Q',56,cls,prop,0,0,0)
    check(fn(obj,6,U,P)(len(init),init))
    def block(x):
        d=c.create_string_buffer(struct.pack('<I4xQI4xQI4x',1,x.ctypes.data,480,fmt,0x41434453))
        b=c.create_string_buffer(struct.pack('<QIII4x',x.ctypes.data,480,1,0x41435053))
        pin.extend((d,b));return P(addr(d)),P(addr(b))
    a=np.zeros((480,2),np.float32);b=a.copy();di,bi=block(a);do,bo=block(b)
    check(fn(cfg,3,U,P,U,P)(1,ref(di),1,ref(do)))
    latency=L();check(fn(obj,4,P)(ref(latency)))
    call=fn(rt,3,U,P,U,P,restype=None);aa,bb=ref(bi),ref(bo)
    x=signal(48000,48000*5).reshape(-1,480,2)
    x[0:10]=0
    x[0,0]=.15
    y=np.empty_like(x)
    count=np.full(loops,-1,'i8')
    counter=read_i(pg,84)
    peak=0.
    samples=[memory()]
    telemetry=Telemetry4(gen) if mode=='match' else None
    start=time.process_time_ns()
    try:
        for i in range(loops):
            if i==140:expected=setfx(0)
            if i==330:expected=setfx(1)
            j=i%len(x);a[:]=x[j]
            b.fill(np.nan)
            ts=TICK();call(1,aa,1,bb);count[i]=TICK()-ts
            if i<len(x):y[i]=b
            require(np.isfinite(b).all(),'nonfinite APO output',i)
            peak=max(peak,float(np.abs(b).max()))
            if mode=='match':
                require(read_i(pg,80)==expected,'missed control write',i)
                if i>=10:require(read_i(pg,3776)==gen,'wrong generation',i,read_i(pg,3776))
                if i%100==99 or i==loops-1:telemetry.sample(pg)
            if i%1000==999:samples.append(memory())
        cpu=time.process_time_ns()-start
        samples.append(memory())
    finally:
        check(fn(cfg,4)())
        for p in [rt,cfg,obj,fac]:fn(p,2)()
    diff=np.abs(x-y)
    num=read_i(pg,84)-counter
    onset=[int(np.flatnonzero(np.abs(ch)>1e-8)[0]) for ch in y[0].T]
    require(x[150:325].tobytes()==y[150:325].tobytes(),'dry path changed')
    errors=[float(u.max()) for u in (diff[40:120],diff[150:325],diff[340:490])]
    require(latency.value==0 and peak<1,'APO latency/level',latency.value,peak)
    if mode=='match':
        require(num==loops and min(errors[0],errors[2])>.01,'APO activation',num,errors)
        require(onset==[15,15] and read_i(pg,336)>0,'APO onset/inference',onset)
    else:
        require(num==0 and onset==[0,0] and x.tobytes()==y.tobytes(),'routing leak')
    row=metrics(count,48000,480,cpu,samples)
    if telemetry is not None:row.update(telemetry.report())
    row.update(generation=gen,case='apo_'+mode,peak=peak,plugin_callbacks=num,
               model_updates=read_i(pg,336),onset_samples_lr=onset,
               reported_latency_100ns=latency.value,max_abs_diff_on_off_on=errors)
    report_row(row)
    return row


def run_apo(args):
    config.mkdir()
    page=STAGED.with_suffix('.bus')
    page.write_bytes(bytes(4096))
    apo=ROOT/'work'/'apo'/'EqualizerAPO.dll'
    rows=[]
    loops=500 if args.quick else 180000 if args.mode=='long' else 18000
    gens=[args.generation] if args.generation else [3,4]
    hr=ole.CoInitializeEx(None,0)
    require(hr in (0,1),'COM initialization failed',hr)
    try:
        with os.add_dll_directory(str(apo.parent)),page.open('r+b') as f,mmap.mmap(f.fileno(),4096) as pg:
            lib=c.WinDLL(str(apo))
            with registry():
                rows.append(host(lib,pg,'other',500,gens[-1]))
                for gen in gens:rows.append(host(lib,pg,'match',loops,gen))
    finally:
        ole.CoUninitialize()
    return rows,dict(apo_sha256=hashlib.sha256(apo.read_bytes()).hexdigest(),
                     endpoint='simulated, isolated process-private application hive',
                     path='Xingren Live+ G4/XingrenG4.dll')


if __name__=='__main__':
    isolated('apo4',run_apo)
