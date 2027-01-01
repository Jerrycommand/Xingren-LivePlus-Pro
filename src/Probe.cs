using System;
using System.IO;
using System.Runtime.InteropServices;
// Separate private instance for a deterministic, inaudible verification.
// The test never claims that a real endpoint has been bound.
internal sealed class Probe:IDisposable {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string path,IntPtr file,int flags);
    [DllImport("kernel32.dll",ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr module,string name);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
    delegate IntPtr Entry(IntPtr host);
    delegate IntPtr Dispatch(IntPtr e,int op,int index,IntPtr value,IntPtr ptr,float opt);
    unsafe delegate void Render(IntPtr e,float** input,float** output,int n);
    string dir,path;IntPtr dll,e;Dispatch dispatch;Render render;
    internal Bus bus;
    float[] a=new float[8192],b=new float[8192];
    internal Probe(){
        try{
            dir=Deploy.NewFolder(Path.GetTempPath());path=Path.Combine(dir,"FrontRow3.dll");
            Deploy.Extract(path,"effect",null);
            bus=new Bus(Path.ChangeExtension(path,"bus"),true);
            dll=LoadLibraryEx(path,IntPtr.Zero,0x800);
            if(dll==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            var open=(Entry)Marshal.GetDelegateForFunctionPointer(GetProcAddress(dll,"VSTPluginMain"),typeof(Entry));
            e=open(IntPtr.Zero);
            if(e==IntPtr.Zero||Marshal.ReadInt32(e)!=0x56737450)throw new Exception("音频模块初始化失败");
            dispatch=(Dispatch)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(e,8),typeof(Dispatch));
            render=(Render)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(e,120),typeof(Render));
            Cmd(0);Cmd(10,0,48000);Cmd(11,8192);Cmd(12,1);Cmd(71);
        }catch{Dispose();throw;}
    }
    void Cmd(int op,int val=0,float f=0){dispatch(e,op,0,new IntPtr(val),IntPtr.Zero,f);}
    internal unsafe void Run(float[] x,int n){
        if(n>8192||n*2>x.Length||n<1)throw new ArgumentOutOfRangeException();
        for(int i=0;i<n;i++){a[i]=x[i*2];b[i]=x[i*2+1];}
        fixed(float* l=a,r=b){
            float** buf=stackalloc float*[2];buf[0]=l;buf[1]=r;render(e,buf,buf,n);
        }
        for(int i=0;i<n;i++){x[i*2]=a[i];x[i*2+1]=b[i];}
    }
    internal double Test(bool on){
        var p=(float[])Bus.Modes[0].Clone();p[0]=on?1:0;
        int g=bus.Send(p,false);
        float[] x=new float[960];float[] dry=new float[960];double sum=0;
        for(int k=0;k<35;k++){
            for(int i=0;i<480;i++){
                double t=(480*k+i)/48000.0;
                float m=(float)(.19*Math.Sin(390*t)*Math.Exp(-12*(t%.15))+.14*Math.Sin(10030*t));
                dry[2*i]=m+.08f*(float)Math.Cos(4101*t);dry[2*i+1]=m;
            }
            dry.CopyTo(x,0);Run(x,480);
            if(k>=3)for(int i=0;i<960;i++)sum=Math.Max(sum,Math.Abs(x[i]-dry[i]));
        }
        if(bus.page.ReadInt32(80)!=g||!(on?sum>.01:sum==0))throw new Exception("DSP 未返回预期音频。");
        return sum;
    }
    public void Dispose(){
        if(dispatch!=null){Cmd(72);Cmd(12);Cmd(1);dispatch=null;}
        if(dll!=IntPtr.Zero){FreeLibrary(dll);dll=IntPtr.Zero;}
        if(bus!=null){bus.Dispose();bus=null;}
        try{if(path!=null){File.Delete(path);File.Delete(Path.ChangeExtension(path,"bus"));}if(dir!=null)Directory.Delete(dir);}catch(IOException){}
    }
}
