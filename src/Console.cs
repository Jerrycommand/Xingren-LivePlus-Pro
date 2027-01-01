using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed partial class Studio {
    bool compact;
    int ViewW {get{return compact?540:W;}}
    int ViewH {get{return compact?262:H;}}
    Rectangle normalBounds;
    bool wasMax;
    void CompactMode(){
        FlushParam();focusItem=-1;hover=null;ClearReveal();
        if(!compact){
            wasMax=WindowState==FormWindowState.Maximized;
            if(wasMax)WindowState=FormWindowState.Normal;
            normalBounds=Bounds;
            var screen=Screen.FromControl(this).WorkingArea;
            float scale=Math.Min(1.55f,Math.Max(.9f,ScaleForFrame()));
            compact=true;MinimumSize=new Size(462,224);
            Size=new Size((int)(ViewW*scale),(int)(ViewH*scale));
            Location=new Point(Math.Max(screen.Left,Math.Min(screen.Right-Width,normalBounds.Right-Width)),
                               Math.Max(screen.Top,Math.Min(screen.Bottom-Height,normalBounds.Top)));
        }else{
            WindowState=FormWindowState.Normal;
            compact=false;MinimumSize=new Size(960,624);Bounds=normalBounds;
            if(wasMax)MaxRestore();
        }
        Arrange();Trigger(80,34);Invalidate();
    }
    void CompactDesk(){
        Brand.Draw(g,31,34,14,White,Green,0);T("星稔 Live+",52,15,119,38,18,White,0,true);
        T("G4",151,16,38,37,12,Green,0,true,true);
        Glyph("wide",212,34,"返回完整控制台   Ctrl + M",CompactMode);
        Glyph("moon",253,34,"深浅色   F2",Theme);
        bool active=bus!=null&&mix.p[0]>0;
        Box(282,16,105,36,18,active?Green:Block);
        T(bus==null?"系统接入":active?"开启  ·  B":"旁路  ·  B",282,15,105,36,14,active?Bg:White,1,true);
        Zone(282,16,105,36,delegate{if(bus==null)SystemPage();else Switch();},-1,"切换效果");
        T(Mix.Title(bank),21,61,130,47,23,White,0,true);
        T(FeedbackLabel(),143,65,186,42,13,Sub);
        string status=Displaying?Signed(Db(Peak(3)))+" dBFS":"—";
        T(status,359,65,161,42,14,Green,2,true,true);
        for(int i=0;i<6;i++){
            int n=i,x=22+i*84;
            if(n==bank||Over(x,112,76,35))Box(x,112,76,35,12,n==bank?A(Green,35):Panel);
            T(Mix.Title(n),x,111,76,35,14,n==bank?Green:Sub,1,n==bank);
            Zone(x,112,76,35,delegate{ChoosePreset(n);},-1,Mix.Title(n));
        }
        TrackControl(1,"鼓点力度",26,176,485,"调节鼓点起音");
        TrackControl(4,"人声前移",26,211,485,"调节中置存在感");
        T(tip!=""?tip:EngineTitle()+"     /     "+Mix.Layouts[mix.layout],22,231,490,25,12,Faint);
    }

    static readonly int[] quickKeys={1,4,3,8};
    static readonly string[] quickNames={"鼓点力度","人声前移","乐器厚度","空间发送"};
    static readonly string[] quickHelp={"突出鼓点起音，持续低音会收敛","增强中置存在感，同频乐器也会受影响","调节 255 Hz 附近的厚度","调节全部虚拟声位的发送量"};
    static readonly string[] quickUnits={"IMPACT","PRESENCE","BODY","SPACE"};
    void Dial(int i,float x,float y){
        int k=quickKeys[i];
        float value=Value(k);bool live=drag!=null&&drag.key==k,hot=Over(x-51,y-53,219,108);
        float f=Sat(((live?value:positions[k])-Low(k))/(High(k)-Low(k)));
        float a=135+270*f; double r=a*Math.PI/180;
        Color ink=live||hot?Green:White;
        if(hot)Box(x-51,y-54,220,108,18,A(Green,11));
        using(var p=new Pen(A(Faint,90),1.3f)){
            for(int j=0;j<=30;j++){
                double v=Math.PI*(135+9*j)/180;float u=(float)Math.Cos(v),w=(float)Math.Sin(v);
                float outer=j%5==0?48:45;
                g.DrawLine(p,x+u*42,y+w*42,x+u*outer,y+w*outer);
            }
        }
        using(var p=new Pen(Edge,3.5f){StartCap=LineCap.Round,EndCap=LineCap.Round}){
            g.DrawArc(p,x-37,y-37,74,74,135,270);
            p.Color=Green;if(f>.001)g.DrawArc(p,x-37,y-37,74,74,135,270*f);
        }
        bool light=Appearance.Light;
        Round(x,y+2,31,light?C(0xc9d4d8):C(0x0a0c0f));
        using(var brush=new LinearGradientBrush(new RectangleF(x-31,y-31,62,62),
            light?Color.White:C(0x47525d),light?C(0xe9eff1):C(0x20252b),86f)){
            g.FillEllipse(brush,x-30,y-30,60,60);
        }
        Ring(x,y,30,30,A(White,48));
        float cs=(float)Math.Cos(r),sn=(float)Math.Sin(r);
        Stroke(x+cs*16,y+sn*16,x+cs*25,y+sn*25,ink,3.2f);
        T(quickUnits[i],x+61,y-43,108,20,10.5f,Faint,0,true,true);
        T(quickNames[i],x+60,y-21,111,30,15,Sub,0,true);
        T(ValueText(k,value),x+59,y+8,111,37,21,ink,0,true,true);
        Zone(x-51,y-53,219,108,null,k,quickHelp[i]+"   ·   拖动或滚轮调节");
        items[items.Count-1].knob=true;
    }
    void Listening(){
        const int x=807;
        bool live=Displaying&&network>=2&&mix.ai[0]>0&&now.selectedNet==network&&mix.p[0]>0;
        Box(x,80,365,184,20,Panel,Edge);
        Symbol("auto",837,111,21,Green);
        T("智能调音",855,92,149,38,17,White,0,true);
        T(modelNames[network],1021,92,97,38,14,Green,2,true);
        Symbol("arrow",1142,111,18,Sub);
        Zone(x,80,365,55,delegate{Navigate(1);},-1,"选择网络代际，调节动态响应。读数为声学代理");
        if(network==4)G4Dynamics(x+5,135,355,live);
        else for(int i=0;i<3;i++){
            int cx=x+64+i*118;
            float v=live?Clamp(gestures[i],-1.5f,1.5f):0;
            T(axisNames[i],cx-51,139,102,25,13,Sub,1);
            for(int j=-9;j<=9;j++){
                bool lit=j==0||j<0&&j>=v*6||j>0&&j<=v*6;
                int h=j==0?9:5;
                Stroke(cx+4.55f*j,180-h,cx+4.55f*j,180+h,lit&&live?(v>=0?Green:C(0x77ade8)):j==0?Faint:Edge,2.6f);
            }
            T(live?(v*100).ToString("+0;-0;0")+"%":"—",cx-53,193,106,28,17,White,1,true,true);
        }
        string reason=network==0?"手动调音":mix.ai[0]==0?"网络力度为零":network==1?"六项音色校正":mix.p[0]==0?"原声旁路":!Displaying?"等待音频输入":!live?"等待插件回传":network==4?"八项动态均为声学代理":network==3?"跟随过去一秒的变化":"跟随当前乐句";
        T(reason,828,227,190,24,12,Faint);
        if(network>=2)T("情绪力度   "+Math.Round(expression*100)+"%",1011,227,137,24,12,Sub,2);
        ProMini(x,280,365,150);
        Zone(x,280,365,150,delegate{Navigate(3);},-1,"在监听页比较处理前后的频谱和电平");
        T("响度匹配",818,447,120,30,15,White,0,true);
        T(match?"跟随原声    "+Signed(levelTrim)+" dB":"由预设控制输出",818,473,235,23,12,Faint);
        Toggle(1125,458,blendMatch,ToggleLevel,"按原声匹配处理响度");
        Stroke(206,520,1172,520,Edge);
        T("快速调音",206,532,137,38,18,White,0,true);
        T("拖动或滚轮调节    ·    双击复位",319,533,352,36,12,Faint);
        Glyph("undo",949,551,"撤销   Ctrl + Z",delegate{RestoreEdit(false);});
        Glyph("redo",990,551,"重做   Ctrl + Y",delegate{RestoreEdit(true);});
        T("全部参数",1038,533,92,36,14,Sub,2,true);Symbol("arrow",1152,551,18,Sub);
        Zone(1046,532,123,38,delegate{Navigate(0);},-1,"前往调音台");
        for(int i=0;i<4;i++){
            if(i!=0)Stroke(202+245*i,598,202+245*i,670,Edge);
            Dial(i,265+i*245,633);
        }
    }
}
