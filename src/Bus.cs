using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Threading;
using System.Security.AccessControl;
using System.Security.Principal;
internal sealed class Bus:IDisposable {
    internal const int Magic=0x334f5246;
    internal static readonly float[][] Modes={
        new float[]{1,0.93f,-1.32f,0.71f,1.23f,0.87f,0.68f,1,0.67f,1.04f,0.93f,1.03f,1.31f,-3.26f,1,0},
        new float[]{1,1.94f,-0.59f,2.14f,2.84f,1.42f,0.89f,1,0.61f,1.01f,0.83f,0.88f,1.68f,-4.87f,1,0},
        new float[]{1,0.34f,-0.42f,0.27f,0.57f,0.39f,0.48f,1,0.34f,1.017f,0.72f,0.73f,0.59f,-2.45f,1,0},
        new float[]{1,1.03f,-1.33f,1.02f,1.92f,1.01f,0.73f,1,1.5f,1.09f,1.41f,1.33f,1.04f,-4.24f,1,0},
        new float[]{1,0.98f,-1.19f,0.76f,1.86f,0.88f,0.67f,0,0,1,1,1,1.12f,-3.11f,1,0},
        new float[]{1,1.11f,-1.94f,1.89f,3.18f,1.13f,0.94f,1,0.79f,1.012f,0.95f,1.04f,1.34f,-4.24f,1,0}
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
            if(create){page.Write(0,Magic);Send(Modes[0],true);page.Flush();}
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
    internal int Send(float[] p,bool match){return Send(new Mix{p=p},match);}
    internal int Send(Mix mix,bool match,float offset=0,int network=3,float expression=1){
        float[] p=mix.p;
        int g=unchecked((page.ReadInt32(4)&~1)+2);if(g==0)g=2;
        page.Write(4,g-1);Thread.MemoryBarrier();page.WriteArray(8,p,0,16);
        page.Write(72,1f);
        page.Write(3756,match?0:1);
        page.Write(3760,offset>=-12&&offset<=0?offset:0f);
        page.Write(3768,network==0?-1:network>=1&&network<=4?network:3);
        page.Write(3772,expression>=0&&expression<=1.5f?expression:1f);
        page.Write(76,mix.until);
        page.Write(128,Mix.Masks[mix.layout]);page.Write(132,mix.mute);page.Write(136,mix.solo);page.Write(140,3);
        page.WriteArray(144,mix.ai,0,4);page.WriteArray(160,mix.gains,0,16);
        Thread.MemoryBarrier();page.Write(4,g);return g;
    }
    internal Mix Current(){
        Mix m=new Mix{p=Read()};m.p[15]=0;
        if(page.ReadInt32(140)==3){
            m.layout=Array.IndexOf(Mix.Masks,page.ReadInt32(128));
            m.mute=page.ReadInt32(132);
            page.ReadArray(144,m.ai,0,4);page.ReadArray(160,m.gains,0,16);
        }
        if(!m.Valid())return new Mix();
        return m;
    }
    public void Dispose(){
        if(page!=null)page.Dispose();if(map!=null)map.Dispose();if(file!=null)file.Dispose();page=null;map=null;file=null;
    }
}
