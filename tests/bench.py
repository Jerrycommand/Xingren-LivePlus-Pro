"""Call the exact planar VST entry point with the shipping control page."""
import ctypes as c,struct,time,mmap,sys,shutil
from pathlib import Path
import numpy as np
work=Path('work')
import json,os
legacy=[1,1.1,-1.9,2.1,3.6,1.2,.95,1,.75,1,1,1,1.4,-4.5,1,0]
preset=[1,0.93,-1.32,0.71,1.23,0.87,0.68,1,0.67,1.04,0.93,1.03,1.31,-3.26,1,0]
P=c.c_void_p;I=c.c_int;L=c.c_ssize_t
dispatch=c.CFUNCTYPE(L,P,I,I,L,P,c.c_float)
render=c.CFUNCTYPE(None,P,P,P,I)
class Host:
 def __init__(s,fs,params=preset,lib='FrontRow3',block=480):
    dll=work/(lib+'.dll')
    bus=dll.with_suffix('.bus')
    bus.write_bytes(bytes(4096));s.file=bus.open('r+b')
    s.map=mmap.mmap(s.file.fileno(),4096)
    struct.pack_into('<i',s.map,0,0x324f5246 if lib=='FrontRow2' else 0x334f5246)
    s.options=[65535,0,0,3,1.,1.,1.,0.]+[1.]*16
    s.gen=0;s.set(params)
    s.lib=c.CDLL(str(dll.resolve()));s.lib.VSTPluginMain.argtypes=[P];s.lib.VSTPluginMain.restype=P
    s.e=s.lib.VSTPluginMain(None);assert I.from_address(s.e).value==0x56737450
    assert I.from_address(s.e+48).value==I.from_address(s.e+52).value==2
    assert I.from_address(s.e+80).value==0
    s.f=dispatch(P.from_address(s.e+8).value);s.run=render(P.from_address(s.e+120).value)
    for cmd,val,opt in [(0,0,0),(10,0,fs),(11,block,0),(12,1,0),(71,0,0)]:s.f(s.e,cmd,0,val,None,opt)
 def set(s,p,net=1,guard=1,duck=1,bal=0,mask=65535,mute=0,solo=0,gains=None,until=None):
    s.options=[mask,mute,solo,3,net,guard,duck,bal]+([1.]*16 if gains is None else list(gains))
    s.gen+=2;struct.pack_into('<i',s.map,4,s.gen-1)
    struct.pack_into('<16f',s.map,8,*p)
    struct.pack_into('<4I20f',s.map,128,*s.options)
    struct.pack_into('<I',s.map,76,(c.windll.kernel32.GetTickCount()+8500)&0xffffffff if until==None else until)
    struct.pack_into('<i',s.map,4,s.gen)
 def do(s,x,block=441,log=False,alias=False):
    a=np.ascontiguousarray(x.T,dtype=np.float32);b=a if alias else np.empty_like(a);t=[];stats=[]
    for pos in range(0,len(x),block):
        j=pos*4;ip=(P*2)(a.ctypes.data+j,a.ctypes.data+j+a.strides[0])
        op=(P*2)(b.ctypes.data+j,b.ctypes.data+j+b.strides[0])
        n=min(block,len(x)-pos);ts=time.perf_counter_ns()
        s.run(s.e,ip,op,n)
        t.append((time.perf_counter_ns()-ts)*1e-6)
        if log:stats.append(struct.unpack_from('<7f',s.map,96)+struct.unpack_from('<28f',s.map,224))
    assert struct.unpack_from('<i',s.map,80)[0]==s.gen
    s.times=np.array(t);s.stats=np.array(stats)
    return b.T.copy()
 def close(s):
    for cmd in [72,12,1]:s.f(s.e,cmd,0,0,None,0)
    s.map.close();s.file.close()
