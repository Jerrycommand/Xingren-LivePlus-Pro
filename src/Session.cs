using System;
using System.IO;
using System.Globalization;
using System.Text;
internal sealed partial class Studio {
    // A Pro preset restores the sound design. Power, solo, listening level,
    // device and the global automatic level preference are intentionally local.
    static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
    static string EncodePro(Mix m,int net,float amount){
        if(!m.Valid()||net<0||net>4||!(amount>=0&&amount<=1.5f))throw new InvalidDataException("预设参数超出范围");
        return "XingrenPro/1 "+net+" "+amount.ToString("R",Inv)+"\n"+m.Encode();
    }
    static Mix ReadPro(string path,out int net,out float amount){
        if(new FileInfo(path).Length>8192)throw new InvalidDataException("预设大于 8 KB");
        var lines=File.ReadAllLines(path,Encoding.UTF8);
        if(lines.Length!=2)throw new InvalidDataException("预设结构无效");
        var head=lines[0].Split(' ');
        if(head.Length!=3||head[0]!="XingrenPro/1"||!int.TryParse(head[1],out net)||net<0||net>4||
            !float.TryParse(head[2],NumberStyles.Float,Inv,out amount)||!(amount>=0&&amount<=1.5f))
            throw new InvalidDataException("无法识别网络代际或情绪力度");
        return Mix.Decode(lines[1]);
    }
    void WritePro(string path){
        var encoded=EncodePro(mix,network,expression);
        var temp=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path)),Guid.NewGuid().ToString("N")+".part");
        try{
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using(var w=new StreamWriter(f,new UTF8Encoding(false)))w.Write(encoded);
            int n;float v;Mix m=ReadPro(temp,out n,out v);
            if(EncodePro(m,n,v)!=encoded)throw new IOException("预设复读校验失败");
            if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    void LoadSound(string path){
        int n=network;float v=expression;
        bool full=String.Equals(Path.GetExtension(path),".xrp",StringComparison.OrdinalIgnoreCase);
        var m=full?ReadPro(path,out n,out v):Mix.LoadPreset(path);
        network=n;expression=v;Change(m);
        Say(full?(n==4?"已载入第四代实验网络，保留当前开关和响度设置":"已载入调音与网络，保留当前开关和响度设置"):"已载入旧版调音，保留当前网络与开关");
    }
}
