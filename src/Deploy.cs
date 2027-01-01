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
    internal static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Front Row 2");
    internal static string Dll {get{return Path.Combine(Root,"FrontRow2.dll");}}
    internal static string Data {get{return Path.ChangeExtension(Dll,"bus");}}
    internal const string Setup="EqualizerAPO-x64-1.4.2.exe",Source="EqualizerAPO-src-1.4.2.zip";
    internal const string SetupHash="7403BE7427BBE1936A40DDED082829B6E217FC4F5990FEE5CBA501F0AE055AFA";
    internal const string SourceHash="BACD5C78BE71F3AAAB010684AB39F0E5C1BBB45FCD75CBB92C103A145A731DC4";
    const string Demo="6DCCCE92C8FE2E244CF7440CF51B4163F87E57BD3DFBF8E2CE7F2636F53AEF91";
    const string Start="# Front Row 2 BEGIN ",End="# Front Row 2 END";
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
        string path=Path.Combine(parent,"FrontRow-"+Guid.NewGuid().ToString("N").Substring(0,12));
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
                if(!File.Exists(Data))using(var b=new Bus(Data,true)){}
                Bus.Access(Data);
            }else{
                if(File.Exists(Dll)&&Hash(File.ReadAllBytes(Dll))!=Hash(Payload("effect")))throw new IOException("文件与当前版本不符，已保留。");
                if(File.Exists(Data)){using(var b=new Bus(Data)){}}
                if(File.Exists(Dll))File.Delete(Dll);
                if(File.Exists(Data))File.Delete(Data);
                if(Directory.Exists(Root)&&Directory.GetFileSystemEntries(Root).Length==0)Directory.Delete(Root);
            }
            return 0;
        }catch(Exception e){MessageBox.Show(e.Message,"Front Row · 系统组件");return 1;}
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
    internal static byte[] Edit(byte[] old,Guid id,string dll){
        string s=ByteText.GetString(old);
        if(s.Contains("\0"))throw new IOException("不支持 UTF-16 配置。原文件保持不变。");
        int i=s.IndexOf(Start,StringComparison.Ordinal),j=s.IndexOf(End,StringComparison.Ordinal);
        if(i>=0||j>=0){
            Guid g;
            if(i<0||j<=i||i+Start.Length+38>s.Length||!Guid.TryParse(s.Substring(i+Start.Length,38),out g))
                throw new IOException("配置块不完整，已保留现场。");
            bool demo=s.Substring(i,j-i).StartsWith(Start+g.ToString("B")+" DEMO",StringComparison.Ordinal);
            string orig=ByteText.GetString(Encoding.UTF8.GetBytes(Block(g,dll,demo)));
            if(!s.Substring(i).StartsWith(orig,StringComparison.Ordinal)||i<2||s.Substring(i-2,2)!="\r\n")
                throw new IOException("检测到配置块被手动编辑，已停止覆盖。请检查 config.txt。");
            s=s.Remove(i-2,orig.Length+2);
            if(s.Contains(Start)||s.Contains(End))throw new IOException("配置块重复");
            if(demo)s=ByteText.GetString(Payload("demo"))+s;
        }
        if(id!=Guid.Empty){
            if(s.IndexOf("FrontRow2.dll",StringComparison.OrdinalIgnoreCase)>=0)
                throw new IOException("已有手动加载项，为防止重复处理请先移除。");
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
