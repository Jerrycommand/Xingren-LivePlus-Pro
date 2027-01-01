using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Security.AccessControl;
using System.Security.Principal;
internal sealed class Bus:IDisposable {
    internal const int Magic=0x324f5246;
    internal static readonly float[][] Modes={
        new float[]{1,1.1f,-1.9f,2.1f,3.6f,1.2f,.95f,1,.75f,1,1,1,1.4f,-4.5f,1,0},
        new float[]{1,1.72f,.2f,3.4f,4.2f,1.55f,1.05f,1,.58f,.98f,.86f,.95f,1.7f,-6,1,0},
        new float[]{1,.58f,-3.65f,-.15f,2.4f,.55f,.8f,1,.55f,1,1,1,1.4f,-4.5f,1,0},
        new float[]{1,1.18f,-1.5f,2.1f,3.7f,1.15f,1,1,1.35f,1.08f,1.45f,1.38f,1.2f,-5,1,0},
        new float[]{1,1.2f,-1,1.8f,3.4f,1.1f,.88f,0,0,1,1,1,1.38f,-4,1,0}
    };
    internal MemoryMappedViewAccessor page;
    MemoryMappedFile map;
    FileStream file;
    public Bus(string path,bool create=false) {
        try{
            file=new FileStream(path,create?FileMode.CreateNew:FileMode.Open,FileAccess.ReadWrite,
                FileShare.ReadWrite|FileShare.Delete);
            if(create)file.SetLength(4096);
            if(file.Length!=4096)throw new IOException("控制文件长度有误");
            map=MemoryMappedFile.CreateFromFile(file,null,4096,MemoryMappedFileAccess.ReadWrite,HandleInheritability.None,true);
            page=map.CreateViewAccessor(0,4096);
            if(create){page.Write(0,Magic);Send(Modes[0],false);page.Flush();}
            if(page.ReadInt32(0)!=Magic)throw new IOException("控制文件版本不匹配");
        }catch{Dispose();throw;}
    }
    public static void Access(string path){
        var acl=File.GetAccessControl(path);
        foreach(string sid in new[]{"S-1-5-19","S-1-5-18","S-1-5-32-545"}){
            var who=new SecurityIdentifier(sid);
            acl.AddAccessRule(new FileSystemAccessRule(who, FileSystemRights.Read|FileSystemRights.Write|FileSystemRights.Synchronize,AccessControlType.Allow));
        }
        File.SetAccessControl(path,acl);
    }
    internal float[] Read(){
        float[] p=new float[16];page.ReadArray(8,p,0,16);
        for(int i=0;i<p.Length;i++)if(float.IsInfinity(p[i])||float.IsNaN(p[i])||Math.Abs(p[i])>60)return (float[])Modes[0].Clone();
        return p;
    }
    internal int Send(float[] p,bool match){
        int g=unchecked((page.ReadInt32(4)&~1)+2);if(g==0)g=2;
        page.Write(4,g-1);Thread.MemoryBarrier();page.WriteArray(8,p,0,16);
        page.Write(72,match?(float)Math.Min(1,Math.Pow(10,(p[13]+1.3)/20)):1f);
        page.Write(76,unchecked(Environment.TickCount+8500));
        Thread.MemoryBarrier();page.Write(4,g);return g;
    }
    public void Dispose(){
        if(page!=null)page.Dispose();if(map!=null)map.Dispose();if(file!=null)file.Dispose();page=null;map=null;file=null;
    }
}
