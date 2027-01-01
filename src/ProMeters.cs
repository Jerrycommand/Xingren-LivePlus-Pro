using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO.MemoryMappedFiles;
internal sealed partial class Studio {
    const int bins=28;
    static readonly string[] centres={"31.5","40","50","63","80","100","125","160","200","250","315","400","500","630","800","1k","1.25k","1.6k","2k","2.5k","3.15k","4k","5k","6.3k","8k","10k","12.5k","16k"};
    static readonly int[] ticks={0,3,6,9,12,15,18,21,24,27};
    readonly float[] magnitudes=new float[56],frozen=new float[56],highs=new float[bins],frozenHigh=new float[bins];
    bool holdPlot,plotPeaks,showDelta;
    static internal void ReadProMeters(Reading target,MemoryMappedViewAccessor f){
        f.ReadArray(3804,target.spectrum,0,56);
        for(int i=0;i<56;i++)if(!(target.spectrum[i]>=0&&target.spectrum[i]<1000))target.spectrum[i]=0;
    }
    void StepProMeters(float dt,bool input){
        float up=1-(float)Math.Exp(-dt*27),down=1-(float)Math.Exp(-dt*6.8);
        for(int i=0;i<56;i++){
            float v=input?Sat((Db(Math.Sqrt(now.spectrum[i]))+72)/72):0;
            To(ref magnitudes[i],v,v>magnitudes[i]?up:down);
            if(i>=bins)highs[i-bins]=Math.Max(magnitudes[i],highs[i-bins]-.052f*dt);
        }
    }
    void HoldPlot(){
        holdPlot=!holdPlot;
        if(holdPlot){Array.Copy(magnitudes,frozen,56);Array.Copy(highs,frozenHigh,28);}
        Invalidate();
    }
    Color DryInk{get{return Appearance.Light?C(0x375b96):C(0x99bdf8);}}
    void Plot(float x,float y,float w,float h,bool big){
        float[] values=big&&holdPlot?frozen:magnitudes;
        bool delta=big&&showDelta;
        float bottom=y+h,dx0=w/(bins-1);
        for(int i=0;i<=6;i++){
            float row=y+h*i/6;int db=delta?12-4*i:-12*i;
            Stroke(x,row,x+w,row,i==3&&delta?Faint:A(White,24));
            if(big)T(db.ToString(),x-48,row-10,36,20,12,Faint,2,false,true);
        }
        foreach(int tick in ticks){
            float u=x+tick*dx0;
            if(big)Stroke(u,y,u,bottom,A(White,20));
            if(big||tick%9==0)T(centres[tick],u-21,bottom+3,42,22,11.7f,Faint,1,false,true);
        }
        var st=g.Save();
        g.SetClip(new RectangleF(x-2,y-1,w+4,h+2),CombineMode.Intersect);
        for(int side=delta?1:0;side<2;side++){
            var pts=new PointF[bins];var c=side==0?DryInk:Green;
            for(int i=0;i<bins;i++){
                float v=delta?.5f+Clamp(values[bins+i]-values[i],-1/6f,1/6f)*3:values[bins*side+i];
                pts[i]=new PointF(x+i*dx0,bottom-h*v);
                if(big&&!delta&&side==1&&plotPeaks){
                    float at=bottom-h*(holdPlot?frozenHigh:highs)[i];
                    Stroke(pts[i].X-5,at,pts[i].X+5,at,A(Green,165),2);
                }
            }
            using(var path=new GraphicsPath()){
                path.AddCurve(pts,.32f);
                using(var pen=new Pen(A(c,side==1?243:193),side==1?(big?2.4f:1.9f):1.45f))g.DrawPath(pen,path);
                if(!delta){
                    path.AddLine(x+w,bottom,x,bottom);path.CloseFigure();
                    using(var brush=new LinearGradientBrush(new RectangleF(x,y,w,h+1),A(c,side==1?95:42),A(c,0),90f))g.FillPath(brush,path);
                }
            }
        }
        g.Restore(st);
        if(big&&Over(x,y,w,h)){
            int n=Math.Max(0,Math.Min(27,(int)Math.Round((px-x)/dx0)));float u=x+dx0*n;
            Stroke(u,y,u,bottom,A(White,120));
            string s=centres[n]+" Hz   "+(values[n]<=0?"—":Signed((values[n]-1)*72))+"  /  "+(values[n+28]<=0?"—":Signed((values[n+28]-1)*72))+" dBFS";
            float left=Clamp(u-124,x,x+w-248);
            Box(left,y+9,248,32,11,Bg,Edge);T(s,left,y+9,248,32,13,White,1,true,true);
        }
    }
    void ProMini(float x,float y,float w,float h){
        Box(x,y,w,h,19,Panel,Edge);
        T("频谱",x+20,y+10,82,32,16,White,0,true);
        Round(x+193,y+27,3,DryInk);T("输入",x+200,y+12,47,30,12,Sub);
        Round(x+249,y+27,3,Green);T("输出",x+256,y+12,47,30,12,Sub);
        Symbol("arrow",x+w-30,y+27,17,Sub);
        Plot(x+30,y+51,w-60,h-85,false);
    }
    void ProMonitoring(){
        Box(205,131,965,346,21,Panel,Edge);
        T(showDelta?"频带变化   /   dB":"频带电平   /   dBFS",225,143,180,37,16,White,0,true);
        if(!showDelta){
            Round(431,162,3.6f,DryInk);T("输入",440,146,64,31,13,Sub);
            Round(512,162,3.6f,Green);T("输出",521,146,64,31,13,Sub);
            Btn("峰值轨迹",795,145,104,33,delegate{plotPeaks=!plotPeaks;},plotPeaks,false,"约每秒回落 3.7 dB，显示近期频带峰值");
        }else T("输出减输入   ·   低于底噪范围按 −72 dBFS 计",415,146,359,31,13,Sub);
        Btn(showDelta?"显示电平":"显示差值",904,145,111,33,delegate{showDelta=!showDelta;},showDelta,false,"查看各频带电平变化");
        Btn(holdPlot?"继续绘制":"冻结频谱",1027,145,121,33,HoldPlot,holdPlot,false,"只暂停频谱曲线，声音和下方电平继续运行");
        Plot(266,202,866,223,true);
        T("立体声均方功率    /    约 1/3 倍频程    /    80 ms",227,447,456,25,12,Faint);
        T(holdPlot?"频谱已冻结":Displaying?"实时   ·   移入查看频点":"等待音频信号",795,447,346,25,12,holdPlot?Green:Faint,2);
        Box(205,493,583,196,20,Panel,Edge);Box(804,493,366,196,20,Panel,Edge);
        T("输出波形",226,506,148,38,17,White,0,true);T("4.16 s",638,506,131,38,13,Sub,2,false,true);
        Wave(227,583,540,24);
        T("立体声相关度",827,507,170,35,16,White,0,true);
        T(Displaying?Number(25).ToString("+0.00;-0.00;0.00"):"—",1017,507,126,35,19,Green,2,true,true);
        Stroke(832,563,1140,563,Edge,5);
        if(Displaying){float u=986+154*Clamp(Number(25),-1,1);Stroke(986,563,u,563,Green,5);Round(u,563,5.5f,Green);}
        T("−1",824,570,36,24,12,Faint);T("0",968,570,36,24,12,Faint,1);T("+1",1114,570,34,24,12,Faint,2);
        for(int i=0;i<2;i++){
            int y=617+i*35;float v=Peak(i+2);
            T(i==0?"输入":"输出",826,y-15,65,30,13,Sub);
            Stroke(878,y,1044,y,Edge,5);
            if(Displaying)Stroke(878,y,878+166*Sat(Db(v)/60+1),y,i==0?DryInk:Green,5);
            T(Displaying?Signed(Db(v))+" dBFS":"—",1049,y-15,98,30,13,White,2,false,true);
        }
    }
}
