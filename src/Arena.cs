using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// Loads the visual engine from a private directory, independently of the
// system plugin. No window handle or graphics resources enter the audio DLL.
internal sealed class Arena:IDisposable {
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr LoadLibraryEx(string path,IntPtr file,uint flags);
    [DllImport("kernel32.dll",ExactSpelling=true)] static extern IntPtr GetProcAddress(IntPtr module,string name);
    [DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr module);
    [UnmanagedFunctionPointer(CallingConvention.Winapi,CharSet=CharSet.Unicode)]
    delegate int Start(float[] v,int count,int[] ix,int n,out IntPtr renderer,[Out] StringBuilder card);
    delegate int Draw(IntPtr scene,int w,int h,float[] uniforms,IntPtr hwnd,IntPtr bytes,int stride);
    delegate void Release(IntPtr scene);
    string folder,path;
    IntPtr dll,scene;
    Draw draw;
    Release release,unbind;
    internal string adapter;
    internal int frames,skipped;
    Bitmap map;
    internal readonly float[] frame=new float[256];
    Delegate Fn(string symbol,Type type){
        IntPtr ptr=GetProcAddress(dll,symbol);
        if(ptr==IntPtr.Zero)throw new EntryPointNotFoundException(symbol);
        return Marshal.GetDelegateForFunctionPointer(ptr,type);
    }
    internal Arena(Listener model){
        try{
            folder=Deploy.NewFolder(Path.GetTempPath());path=Path.Combine(folder,"Aurora.dll");
            Deploy.Extract(path,"visuals",null);
            dll=LoadLibraryEx(path,IntPtr.Zero,0x800);
            if(dll==IntPtr.Zero)throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            var start=(Start)Fn("ArenaStart",typeof(Start));
            draw=(Draw)Fn("ArenaDraw",typeof(Draw));
            release=(Release)Fn("ArenaEnd",typeof(Release));
            unbind=(Release)Fn("ArenaUnbind",typeof(Release));
            var name=new StringBuilder(160);
            float[] v;int[] ix;model.Mesh(out v,out ix);
            int result=start(v,v.Length/7,ix,ix.Length,out scene,name);
            if(result<0)Marshal.ThrowExceptionForHR(result);
            adapter=name.ToString();
        }catch{Dispose();throw;}
    }
    internal Bitmap DrawTo(int w,int h,IntPtr window){
        frame[0]=w;frame[1]=h;
        BitmapData data=null;
        try{
            if(window==IntPtr.Zero){
                if(map==null||map.Width!=w||map.Height!=h){
                    if(map!=null)map.Dispose();
                    map=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                }
                data=map.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
            }
            int hr=draw(scene,w,h,frame,window,data==null?IntPtr.Zero:data.Scan0,data==null?0:data.Stride);
            if(hr<0)Marshal.ThrowExceptionForHR(hr);
            if(hr==0)frames++;else skipped++;
        }finally{if(data!=null)map.UnlockBits(data);}
        return window==IntPtr.Zero?map:null;
    }
    internal void Unbind(){if(scene!=IntPtr.Zero)unbind(scene);}
    public void Dispose(){
        if(map!=null){map.Dispose();map=null;}
        if(scene!=IntPtr.Zero){release(scene);scene=IntPtr.Zero;}
        if(dll!=IntPtr.Zero){FreeLibrary(dll);dll=IntPtr.Zero;}
        try{
            if(path!=null&&File.Exists(path))File.Delete(path);
            if(folder!=null&&Directory.Exists(folder))Directory.Delete(folder);
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
}

internal sealed partial class Studio {
    Arena arena;
    string graphicsError="";
    double sceneTime;
    bool TryArena(){
        if(arena!=null)return true;
        if(graphicsError!="")return false;
        try{arena=new Arena(listener);return true;}
        catch(Exception e){Fallback(e);return false;}
    }
    void Fallback(Exception ex){
        if(arena!=null)arena.Dispose();
        arena=null;
        graphicsError=ex.GetType().Name+"  "+ex.Message;
        Say("显卡绘制不可用，已切换到兼容画面。按 F1 查看详情。",4800);
    }
    void FrameValues(float x,float y,float size,double pan,double tilt,bool cinema){
        var f=arena.frame;
        f[2]=x;f[3]=y;f[4]=size;f[5]=(float)(sceneTime%65536);
        f[6]=Appearance.Light?1:0;f[7]=1;
        f[8]=(float)Math.Cos(pan);f[9]=(float)Math.Sin(pan);f[10]=(float)Math.Cos(tilt);f[11]=(float)Math.Sin(tilt);
        f[12]=leftVol;f[13]=rightVol;f[14]=displayKick;f[15]=displayVol;
        int quiet=mix.solo!=0?(65535&~mix.solo):mix.mute;
        for(int i=0;i<16;i++)f[16+i]=!mix.Active(i)?-1:!motion||mix.p[0]<=0||(quiet&(1<<i))!=0?0:monitorDrive[i];
        f[244]=cinema?-1:focusSeat>=0?focusSeat:page==3?selected:-1;
        f[245]=mix.p[0];f[246]=quiet;
        Array.Copy(cycle,0,f,32,208);
        f[240]=motion?1:0;f[241]=HasInput?1:0;f[242]=phase;f[243]=impact;
    }
    bool RenderScene(RectangleF bounds){
        if(!TryArena())return false;
        try{
            var state=g.Save();
            try{
                int w=(int)Math.Round(bounds.Width*zoom),h=(int)Math.Round(bounds.Height*zoom);
                bool tween=expansion>0&&expansion<1;
                int rw=tween?(int)Math.Round(966*zoom):w,rh=tween?(int)Math.Round(448*zoom):h;
                float x=stageMidX-bounds.X,y=stageMidY-bounds.Y;
                FrameValues(x*zoom+(rw-w)*.5f,y*zoom+(rh-h)*.5f,Radius*enlarge*zoom,yaw,pitch,false);
                Bitmap image=arena.DrawTo(rw,rh,IntPtr.Zero);
                g.ResetTransform();
                int ox=(int)Math.Round(dx+bounds.X*zoom),oy=(int)Math.Round(dy+bounds.Y*zoom);
                g.CompositingMode=CompositingMode.SourceCopy;
                g.DrawImageUnscaled(image,ox-(rw-w)/2,oy-(rh-h)/2);
            }finally{g.Restore(state);}
            return true;
        }catch(Exception ex){Fallback(ex);return false;}
    }
}

