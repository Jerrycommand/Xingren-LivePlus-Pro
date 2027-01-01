using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Diagnostics;
using Microsoft.Win32;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Windows.Forms;
internal static class Deploy {
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Xingren Live+ G4");
    internal static readonly string ProDll=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Xingren Live+ Pro","XingrenPro.dll");
    internal static readonly string V4Dll=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Xingren Live+ 4","Xingren4.dll");
    internal static readonly string PreviewDll=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Xingren Live+ Preview","XingrenPreview.dll");
    internal static readonly string V3Dll=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Xingren Live+","XingrenLive.dll");
    internal static string Dll {get{return Path.Combine(Root,"XingrenG4.dll");}}
    internal static readonly string V2Dll=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Front Row 2","FrontRow2.dll");
    internal static string Data {get{return Path.ChangeExtension(Dll,"bus");}}
    internal const string Setup="EqualizerAPO-x64-1.4.2.exe",Source="EqualizerAPO-src-1.4.2.zip";
    internal const string SetupHash="7403BE7427BBE1936A40DDED082829B6E217FC4F5990FEE5CBA501F0AE055AFA";
    internal const string SourceHash="BACD5C78BE71F3AAAB010684AB39F0E5C1BBB45FCD75CBB92C103A145A731DC4";
    const string Demo="6DCCCE92C8FE2E244CF7440CF51B4163F87E57BD3DFBF8E2CE7F2636F53AEF91";
    const string Start="# Front Row G4 BEGIN ",End="# Front Row G4 END";
    internal static string Config {get{
        string d=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\EqualizerAPO","ConfigPath",null) as string;
        return String.IsNullOrEmpty(d)?null:Path.Combine(d,"config.txt");
    }}
    internal static string Host(string name){
        string path=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\EqualizerAPO","InstallPath",null) as string;
        if(String.IsNullOrEmpty(path))return null;
        string p=Path.Combine(path,name);return File.Exists(p)?p:null;
    }
    internal static byte[] Payload(string key){
        using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream(key)){
            if(s==null)throw new IOException("缺少内嵌文件 "+key);
            using(var f=new MemoryStream()){s.CopyTo(f);return f.ToArray();}
        }
    }
    internal static string Hash(byte[] data){
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(data)).Replace("-","");
    }
    internal static void Extract(string path,string name,string digest){
        var b=Payload(name);if(digest!=null&&Hash(b)!=digest)throw new InvalidDataException("文件校验失败");
        using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))f.Write(b,0,b.Length);
        if(Hash(File.ReadAllBytes(path))!=Hash(b))throw new IOException("写入校验失败");
    }
    internal static string NewFolder(string parent){
        string path=Path.Combine(parent,"XingrenLive-"+Guid.NewGuid().ToString("N").Substring(0,12));
        Directory.CreateDirectory(path);return path;
    }
    internal static string Export(string parent){
        var path=NewFolder(parent);
        Extract(Path.Combine(path,Setup),Setup,SetupHash);
        Extract(Path.Combine(path,Source),Source,SourceHash);
        Extract(Path.Combine(path,"GPL-2.txt"),"GPL",null);
        Extract(Path.Combine(path,"说明.md"),"credits",null);
        return path;
    }
    internal static Process Launch(string exe,string args,bool admin){
        var p=new ProcessStartInfo(exe,args){UseShellExecute=true,WorkingDirectory=Path.GetDirectoryName(exe)};
        if(admin)p.Verb="runas";return Process.Start(p);
    }
    internal static void CheckPath(string path){
        if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
            throw new IOException("路径为链接，停止写入 "+path);
    }
    // The privileged helper accepts no target directory and no library path.
    // It only writes its own binary and a fixed-size data page in Program Files.
    internal static int Helper(bool add){
        try{
            if(!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))return 5;
            CheckPath(Root);CheckPath(Dll);CheckPath(Data);
            if(add){
                Directory.CreateDirectory(Root);
                if(!File.Exists(Dll))Extract(Dll,"effect",null);
                if(Hash(File.ReadAllBytes(Dll))!=Hash(Payload("effect")))throw new IOException("已安装其他版本。请先移除旧版，再接入。");
                if(!File.Exists(Data))using(var b=new Bus(Data,true)){
                    bool match;float offset;var saved=ImportPrevious(out match,out offset);
                    if(saved!=null)b.Send(saved,match,offset);
                }
                Bus.Access(Data);
            }else{
                if(File.Exists(Dll)&&Hash(File.ReadAllBytes(Dll))!=Hash(Payload("effect")))throw new IOException("文件与当前版本不符，已保留。");
                if(File.Exists(Data)){using(var b=new Bus(Data)){}}
                if(File.Exists(Dll))File.Delete(Dll);
                if(File.Exists(Data))File.Delete(Data);
                if(Directory.Exists(Root)&&Directory.GetFileSystemEntries(Root).Length==0)Directory.Delete(Root);
            }
            return 0;
        }catch(Exception e){MessageBox.Show(e.Message,"星稔 Live+ Pro G4 · 系统组件");return 1;}
    }
    internal static Mix ImportPrevious(){
        bool match;float offset;return ImportPrevious(out match,out offset);
    }
    static Mix ImportPrevious(out bool match,out float offset){
        match=true;offset=0;
        int version;
        if(FindPrevious(Config,out version)==Guid.Empty||version==2)return null;
        return ReadPrevious(Path.ChangeExtension(LegacyDll(version),"bus"),version,out match,out offset);
    }
    static Mix ReadPrevious(string page,int version,out bool match,out float offset){
        match=true;offset=0;
        if(!File.Exists(page))return null;
        try{
            using(var f=new FileStream(page,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var b=new BinaryReader(f)){
                if(f.Length!=4096||b.ReadInt32()!=Bus.Magic)return null;
                int seq=b.ReadInt32();if((seq&1)!=0)return null;
                var m=new Mix();
                for(int j=0;j<16;j++)m.p[j]=b.ReadSingle();
                f.Position=128;
                m.layout=Array.IndexOf(Mix.Masks,b.ReadInt32());
                m.mute=b.ReadInt32();b.ReadInt32();if(b.ReadInt32()!=3)return null;
                for(int i=0;i<4;i++)m.ai[i]=b.ReadSingle();
                for(int i=0;i<16;i++)m.gains[i]=b.ReadSingle();
                if(version>=4){
                    f.Position=3756;match=b.ReadInt32()!=1;
                    float trim=b.ReadSingle();if(trim>=-12&&trim<=0)offset=trim;
                }
                m.p[15]=0;f.Position=4;
                if(b.ReadInt32()!=seq||!m.Valid())return null;
                return version==4?Studio.Migrate(m,Studio.ReadV2()):m;
            }
        }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
    }
    internal static string Block(Guid id,string dll,bool sample){
        return Start+id.ToString("B")+(sample?" DEMO":"")+"\r\nDevice: "+id.ToString("B")+
            "\r\nStage: post-mix\r\nChannel: L R\r\nVSTPlugin: Library \""+dll+"\"\r\nDevice: all\r\n"+End+"\r\n";
    }
    // Work with raw bytes for non-UTF8 legacy configs. Our own block is UTF-8.
    static readonly Encoding ByteText=Encoding.GetEncoding(28591);
    internal static Guid Bound(string path){
        if(!File.Exists(path))return Guid.Empty;
        string t=ByteText.GetString(File.ReadAllBytes(path));int i=t.IndexOf(Start,StringComparison.Ordinal);
        Guid result;return i>=0&&t.Length>=i+Start.Length+38&&Guid.TryParse(t.Substring(i+Start.Length,38),out result)?result:Guid.Empty;
    }
    // Keep older restore records intact, including Pro's suspended v4 route.
    const string Hold="# XingrenG4-restore ";
    static readonly int[] LegacyVersions={6,5,4,3,2};
    static string Tag(int version){return version==6?"Pro":version==5?"4":version==4?"4 Preview":version.ToString();}
    static string LegacyDll(int version){return version==6?ProDll:version==5?V4Dll:version==4?PreviewDll:version==3?V3Dll:V2Dll;}
    static string StartOf(int version){return "# Front Row "+Tag(version)+" BEGIN ";}
    internal static Guid Previous(string path){
        int version;return FindPrevious(path,out version);
    }
    static Guid FindPrevious(string path,out int selected){
        selected=0;
        if(!File.Exists(path))return Guid.Empty;
        string s=ByteText.GetString(File.ReadAllBytes(path));
        foreach(int version in LegacyVersions){
            var start=StartOf(version);int i=s.IndexOf(start,StringComparison.Ordinal);Guid key;
            if(i>=0&&i+start.Length+38<=s.Length&&Guid.TryParse(s.Substring(i+start.Length,38),out key)){selected=version;return key;}
        }
        return Guid.Empty;
    }
    internal static string Legacy(int version,Guid id,bool demo){
        string body=Block(id,LegacyDll(version),demo).Replace("# Front Row G4 ","# Front Row "+Tag(version)+" ");
        return ByteText.GetString(Encoding.UTF8.GetBytes(body));
    }
    static string Transfer(string s,bool pause){
        if(pause){
            foreach(int version in LegacyVersions){
                string find=StartOf(version);int i=s.IndexOf(find,StringComparison.Ordinal);
                if(i<0)continue;
                if(s.Contains(Hold))throw new IOException("旧版还原记录冲突，已取消操作。");
                foreach(bool demo in new[]{false,true}){
                    Guid id;
                    if(i+find.Length+38>s.Length||!Guid.TryParse(s.Substring(i+find.Length,38),out id))break;
                    string line=Legacy(version,id,demo);
                    if((i==0||s[i-1]=='\n')&&s.Substring(i).StartsWith(line,StringComparison.Ordinal)){
                        s=s.Remove(i,line.Length).Insert(i,Hold+version+" "+id.ToString("B")+(demo?" DEMO":"")+"\r\n");
                        if(s.Contains(find))throw new IOException("旧版有多个配置块，已取消接入。");
                        break;
                    }
                }
                if(s.Contains(find))throw new IOException("旧版配置有自定义修改，已保留。");
            }
        }else{
            int i=s.IndexOf(Hold,StringComparison.Ordinal);
            if(i<0)return s;
            int end=s.IndexOf("\r\n",i,StringComparison.Ordinal);
            if(end<0||i!=s.LastIndexOf(Hold,StringComparison.Ordinal)||(i!=0&&s[i-1]!='\n'))throw new IOException("还原标记异常。");
            string line=s.Substring(i+Hold.Length,end-i-Hold.Length);
            string[] v=line.Split(' ');Guid id;
            int version;
            if((v.Length!=2&&v.Length!=3)||v[0].Length!=1||!int.TryParse(v[0],out version)||Array.IndexOf(LegacyVersions,version)<0||!Guid.TryParseExact(v[1],"B",out id)||
               (v.Length==3&&v[2]!="DEMO"))throw new IOException("还原标记内容已变更。");
            s=s.Remove(i,end+2-i).Insert(i,Legacy(version,id,v.Length==3));
        }
        return s;
    }
    internal static byte[] Edit(byte[] old,Guid id,string dll){
        string s=ByteText.GetString(old);
        if(s.Contains("\0"))throw new IOException("不支持 UTF-16 配置，已保留原文件。");
        int i=s.IndexOf(Start,StringComparison.Ordinal),j=s.IndexOf(End,StringComparison.Ordinal);
        bool has=i>=0||j>=0;
        if(has){
            Guid g;
            if(i<2||j<=i||i+Start.Length+38>s.Length||!Guid.TryParse(s.Substring(i+Start.Length,38),out g))
                throw new IOException("G4 配置块不完整。");
            bool demo=s.Substring(i,j-i).StartsWith(Start+g.ToString("B")+" DEMO",StringComparison.Ordinal);
            string orig=ByteText.GetString(Encoding.UTF8.GetBytes(Block(g,dll,demo)));
            if(!s.Substring(i).StartsWith(orig,StringComparison.Ordinal)||s.Substring(i-2,2)!="\r\n")
                throw new IOException("G4 配置块已被编辑，请检查 config.txt。");
            s=s.Remove(i-2,orig.Length+2);
            if(s.Contains(Start)||s.Contains(End))throw new IOException("G4 配置块重复。");
            if(demo)s=ByteText.GetString(Payload("demo"))+s;
        }else if(id==Guid.Empty)return old;
        else if(s.Contains(Hold))throw new IOException("检测到孤立的还原记录。");
        if(!has)s=Transfer(s,true);
        foreach(string name in new[]{"FrontRow2.dll","XingrenLive.dll","XingrenPreview.dll","Xingren4.dll","XingrenPro.dll","XingrenG4.dll"})
            if(s.IndexOf(name,StringComparison.OrdinalIgnoreCase)>=0)throw new IOException("检测到额外的插件加载行，已取消操作。");
        if(id==Guid.Empty)s=Transfer(s,false);
        else{
            bool demo=Hash(ByteText.GetBytes(s))==Demo;
            if(demo)s="";
            s+="\r\n"+ByteText.GetString(Encoding.UTF8.GetBytes(Block(id,dll,demo)));
        }
        return ByteText.GetBytes(s);
    }
    internal static void Route(string path,Guid id,string dll,string backup){
        if(String.IsNullOrEmpty(path)||!File.Exists(path))throw new IOException("尚未找到宿主 config.txt");
        CheckPath(path);
        var old=File.ReadAllBytes(path);var data=Edit(old,id,dll);
        if(Hash(old)==Hash(data))return;
        Directory.CreateDirectory(backup);
        string save=Path.Combine(backup,"config-"+Hash(old).Substring(0,16)+".bak");
        if(!File.Exists(save))File.WriteAllBytes(save,old);
        string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(tmp,data);
            if(Hash(old)!=Hash(File.ReadAllBytes(path)))throw new IOException("配置刚被其他程序修改，请重试。");
            File.Replace(tmp,path,null);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
}
