using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;

// Build on Windows. The end user needs only the precompiled shader bytecode.
static class CompileScene {
    [DllImport("d3dcompiler_47.dll", CallingConvention=CallingConvention.StdCall, ExactSpelling=true)]
    static extern int D3DCompile(byte[] data, IntPtr length, string src, IntPtr defs, IntPtr inc,
        string entry, string profile, uint flags, uint more, out IntPtr code, out IntPtr errors);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate IntPtr BlobMethod(IntPtr self);
    static IntPtr Invoke(IntPtr obj,int index) {
        IntPtr ptr=Marshal.ReadIntPtr(Marshal.ReadIntPtr(obj),index*IntPtr.Size);
        return ((BlobMethod)Marshal.GetDelegateForFunctionPointer(ptr,typeof(BlobMethod)))(obj);
    }
    static void Main(){
        byte[] data=File.ReadAllBytes(@"src\Aurora.hlsl");
        using(var file=new StreamWriter(@"work\shaders.h",false,Encoding.ASCII)){
            foreach(string entry in new[]{"ScreenVS","SkyPS","ModelVS","ModelPS","ShellPS","GleamVS","GleamPS"}){
                IntPtr code,err;
                int hr=D3DCompile(data,(IntPtr)data.Length,"Aurora.hlsl",IntPtr.Zero,IntPtr.Zero,entry,
                    entry.EndsWith("VS")?"vs_5_0":"ps_5_0",1u<<15,0,out code,out err);
                if(err!=IntPtr.Zero){Console.WriteLine(Marshal.PtrToStringAnsi(Invoke(err,3)));Marshal.Release(err);}
                if(hr<0)Marshal.ThrowExceptionForHR(hr);
                int len=Invoke(code,4).ToInt32();
                byte[] bytes=new byte[len];Marshal.Copy(Invoke(code,3),bytes,0,len);
                Marshal.Release(code);
                file.WriteLine("static const unsigned char {0}[] = {{",entry);
                for(int i=0;i<len;i++){file.Write(bytes[i]); file.Write(','); if((i&63)==63)file.WriteLine();}
                file.WriteLine("};");
                Console.WriteLine("{0} {1} bytes",entry,len);
            }
        }
    }
}
