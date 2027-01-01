using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Threading;
internal sealed class Mix {
    internal static readonly string[] Banks={"近场","重击","原色","环场","直达","经典"};
    internal static readonly string[] Layouts={"2.0","5.1.2","7.1.4","9.1.6"};
    internal static readonly int[] Masks={0,0x30cf,0xcfcf,65535};
    internal static readonly string[] Names={"C","LFE","FL","FR","WL","WR","SL","SR","BL","BR","TFL","TFR","TML","TMR","TBL","TBR"};
    internal static readonly string[] Full={"中央","低频","左前","右前","左宽","右宽","左侧","右侧","左后","右后","左前上","右前上","左中上","右中上","左后上","右后上"};
    internal static readonly float[] Lo={0,0,-6,-4,-3,0,0,0,0,.5f,0,0,0,-12,0,0,0,0,0,-1};
    internal static readonly float[] Hi={1,2.5f,6,6,6,2,2,1,2,1.5f,2,2,2,0,1,3,1.5f,1.5f,1.5f,1};
    internal float[] p=(float[])Bus.Modes[0].Clone(),ai={1,1,1,0},gains=Enumerable.Repeat(1f,16).ToArray();
    internal int mute,solo,until,layout=3;
    internal bool Active(int k){return (Masks[layout]&(1<<k))!=0;}
    internal void Select(int k){layout=k;p[7]=k>0?1:0;solo=0;p[15]=0;}
    internal void Listen(int k){
        if(!Active(k))return;
        solo^=1<<k;until=unchecked(Environment.TickCount+8000);p[15]=0;p[0]=1;
    }
    internal Mix Copy(){
        var c=(Mix)MemberwiseClone();c.p=(float[])p.Clone();c.ai=(float[])ai.Clone();c.gains=(float[])gains.Clone();c.solo=0;c.p[15]=0;return c;
    }
    internal static Mix Preset(int i){
        var c=new Mix{p=(float[])Bus.Modes[i].Clone()};
        if(i==4)c.Select(0);
        if(i==5)c.ai=new float[4];
        if(i==1){c.ai[0]=.68f;c.ai[1]=1.2f;}
        if(i==2)c.ai[0]=1.22f;
        if(i==3)c.ai[2]=.72f;
        return c;
    }
    internal float Get(int i){return i<16?p[i]:ai[i-16];}
    internal void Put(int i,float v){v=Math.Min(Hi[i],Math.Max(Lo[i],v));if(i<16)p[i]=v;else ai[i-16]=v;}
    internal bool Valid(){
        for(int i=0;i<20;i++)if(!(Get(i)>=Lo[i]&&Get(i)<=Hi[i]))return false;
        return (p[0]==0||p[0]==1)&&(p[14]==0||p[14]==1)&&layout>=0&&layout<=3&&p[7]==(layout==0?0:1)&&mute>=0&&mute<=65535&&gains.All(v=>v>=0&&v<=2);
    }
    internal string Encode(){
        var m=Copy();
        return "FrontRow3 "+m.layout+" "+m.mute+" "+String.Join(" ",m.p.Concat(m.ai).Concat(m.gains).Select(v=>v.ToString("R",CultureInfo.InvariantCulture)));
    }
    internal static Mix Decode(string raw){
        var v=raw.Trim().Split(' ');
        if(v.Length!=39||v[0]!="FrontRow3")throw new InvalidDataException("请选择星稔 Live+ 的 .fr3 配置。");
        Mix m=new Mix{layout=int.Parse(v[1]),mute=int.Parse(v[2])};int n=3;
        foreach(var a in new[]{m.p,m.ai,m.gains})for(int j=0;j<a.Length;j++)a[j]=float.Parse(v[n++],CultureInfo.InvariantCulture);
        m.p[15]=0;
        if(!m.Valid())throw new InvalidDataException("配置数值超出范围，未应用。");return m;
    }
}
internal sealed class Reading {
    internal readonly float[] meter=new float[7],v=new float[28],wave=new float[832];
    internal int ack,count,rate,cursor,updates;
    internal bool audio;
    internal bool Read(Bus bus){
        var f=bus.page;
        if(f.ReadInt32(424)!=0)return false;
        count=f.ReadInt32(84);Thread.MemoryBarrier();
        ack=f.ReadInt32(80);rate=f.ReadInt32(92);audio=f.ReadInt32(124)==1;
        f.ReadArray(96,meter,0,7);f.ReadArray(224,v,0,28);updates=f.ReadInt32(336);cursor=f.ReadInt32(340);
        f.ReadArray(428,wave,0,832);
        Thread.MemoryBarrier();
        if(f.ReadInt32(424)!=0||f.ReadInt32(84)!=count||cursor<0||cursor>=208)return false;
        for(int i=0;i<meter.Length;i++)if(!(Math.Abs(meter[i])<10000))meter[i]=0;
        for(int i=0;i<v.Length;i++)if(!(Math.Abs(v[i])<100))v[i]=0;
        for(int i=0;i<wave.Length;i++)if(!(Math.Abs(wave[i])<20))wave[i]=0;
        return true;
    }
}
