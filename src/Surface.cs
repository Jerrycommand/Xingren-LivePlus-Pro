using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class Studio {
    static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    static Color A(Color c,int alpha){return Color.FromArgb(alpha,c);}
    Graphics g;
    float zoom,dx,dy;
    float px=-100,py=-100;
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
    readonly StringFormat[] formats={new StringFormat(),new StringFormat(),new StringFormat()};
    readonly List<Hit> items=new List<Hit>();
    class Hit {internal RectangleF r;internal Action a;internal int key;internal string hint;}
    Hit drag,hover;float start,origin;
    const int Orbit=100,Channel=101;
    void Zone(float x,float y,float w,float h,Action click,int key=-1,string hint=""){
        if(inSpace){x=SpaceX(x);y=SpaceY(y);w*=enlarge;h*=enlarge;}
        items.Add(new Hit{r=new RectangleF(x,y,w,h),a=click,key=key,hint=hint});
    }
    Hit Locate(){
        for(int i=items.Count-1;i>=0;i--)if(items[i].r.Contains(px,py))return items[i];
        return null;
    }
    void Track(MouseEventArgs e){
        px=(e.X-dx)/Math.Max(zoom,.001f);py=(e.Y-(e.Y<=68*zoom?0:e.Y>ClientSize.Height-58*zoom?2*dy:dy))/Math.Max(zoom,.001f);
        var h=Locate();Cursor=h==null?Cursors.Default:h.key==Orbit?Cursors.SizeAll:h.key>=0?Cursors.SizeWE:Cursors.Hand;
        if((h==null)!=(hover==null)||(h!=null&&hover!=null&&h.r!=hover.r)){hover=h;Invalidate();}
    }
    float Low(int k){return k==Channel?-24:Mix.Lo[k];}
    float High(int k){return k==Channel?6:Mix.Hi[k];}
    static float Db(double v){return (float)(20*Math.Log10(Math.Max(v,1e-7)));}
    float Value(int k){return k==Channel?Math.Max(-24,Db(mix.gains[selected])):mix.Get(k);}
    static string Signed(double v){return v.ToString("+0.0;-0.0;0.0");}
    void Apply(int k,float v){
        v=Math.Max(Low(k),Math.Min(High(k),v));
        if(k==Channel)mix.gains[selected]=(float)Math.Pow(10,v/20);
        else mix.Put(k,v);
        bank=Bank();Send();
    }
    void Adjust(){
        if(drag==null)return;
        int k=drag.key;
        if(k==Orbit){
            long t1=elapsed.ElapsedMilliseconds;
            long diff=Math.Max(7,t1-lastMove);
            coast=Clamp((px-previousX)*8f/diff,-3,3);
            previousX=px;lastMove=t1;
            targetYaw=yaw=origin+(px-start)*.008f;
            targetPitch=pitch=Clamp(pitchOrigin-(py-startY)*.007f,.19f,1.555f);
            top=pitch>1.23f;Invalidate();return;
        }
        float t=(px-803)/207;
        Scrub(k,Low(k)+t*(High(k)-Low(k)));
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
        Track(e);var q=Locate();if(q==null)return;
        Safe(delegate{
            if(q.a!=null){Trigger(px,py);q.a();hover=null;Invalidate();return;}
            if(e.Clicks>=2){
                if(q.key==Orbit){View(false);Invalidate();}
                else Apply(q.key,q.key==Channel?0:Mix.Preset(0).Get(q.key));
                return;
            }
            if(q.key!=Orbit&&(px<797||px>1016))return;
            drag=q;start=previousX=px;startY=py;origin=yaw;pitchOrigin=pitch;Capture=true;Adjust();
        });
    }
    int wheelBalance,wheelKey=-2;
    protected override void OnMouseWheel(MouseEventArgs e){
        Track(e);var q=Locate();if(q==null)return;
        if(q.key!=wheelKey){wheelKey=q.key;wheelBalance=0;}
        wheelBalance+=e.Delta;
        int notches=wheelBalance/120;wheelBalance%=120;
        if(notches==0)return;
        if(q.key==Orbit){
            targetDist=Clamp(targetDist+.04f*notches,.78f,1.105f);
            Say("视角缩放    "+Math.Round(targetDist*100)+"%",950);Invalidate();return;
        }
        if(q.key>=0){
            float step=q.key==Channel?.5f:High(q.key)-Low(q.key)>5?.1f:.01f;
            if((ModifierKeys&Keys.Shift)!=0)step*=.2f;
            if((ModifierKeys&Keys.Control)!=0)step*=5;
            Safe(delegate{Apply(q.key,Value(q.key)+notches*step);Trigger(1055,q.r.Y+q.r.Height/2);});
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){Track(e);if(drag!=null)Safe(Adjust);}
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture){drag=null;if(dirtyParam)Safe(FlushParam);}base.OnMouseCaptureChanged(e);}
    protected override void OnMouseUp(MouseEventArgs e){if(elapsed.ElapsedMilliseconds-lastMove>110)coast=0;if(dirtyParam)Safe(FlushParam);Capture=false;drag=null;base.OnMouseUp(e);}
    protected override void OnMouseLeave(EventArgs e){hover=null;px=py=-100;Invalidate();}
    static GraphicsPath Rect(float x,float y,float w,float h,float r){
        var p=new GraphicsPath();
        float d=Math.Min(r*2,Math.Min(w,h));
        if(d<=.2f){p.AddRectangle(new RectangleF(x,y,w,h));return p;}
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    void Box(float x,float y,float w,float h,float r,Color color,Color border=default(Color)){
        if(w<=0||h<=0)return;
        using(var path=Rect(x,y,w,h,r)){
            using(var b=new SolidBrush(color))g.FillPath(b,path);
            if(!border.IsEmpty)using(var p=new Pen(border,1))g.DrawPath(p,path);
        }
    }
    void Stroke(float x,float y,float X,float Y,Color c,float size=1){
        using(var pen=new Pen(c,size){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(pen,x,y,X,Y);
    }
    void Round(float x,float y,float r,Color c){
        using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,r*2,r*2);
    }
    void Ring(float x,float y,float w,float h,Color c,float size=1){
        using(var p=new Pen(c,size))g.DrawEllipse(p,x-w,y-h,w*2,h*2);
    }
    void T(string text,float x,float y,float w,float h,float size,Color color,int align=0,bool strong=false,bool mono=false){
        string key=size.ToString()+"-"+strong+"-"+mono;
        Font f;
        if(!fonts.TryGetValue(key,out f)){
            f=new Font(mono?"Segoe UI":"Microsoft YaHei UI",size,strong?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            fonts[key]=f;
        }
        using(var b=new SolidBrush(color))g.DrawString(text,f,b,new RectangleF(x,y,w,h),formats[align]);
    }
    bool Over(float x,float y,float w,float h){return shiftX>=x&&shiftX<x+w&&shiftY>=y&&shiftY<y+h;}
    void Btn(string caption,float x,float y,float w,float h,Action click,bool lit=false,bool primary=false,string hint="",float size=14){
        bool hit=Over(x,y,w,h);
        if(primary)Box(x,y,w,h,10,hit?Blend(White.ToArgb(),Bg.ToArgb(),.12f):White);
        else if(lit||hit)Glass(x,y,w,h,10,lit,hit);
        T(caption,x,y-1,w,h,size,primary?Bg:lit||hit?White:Sub,1,primary||lit);
        Zone(x,y,w,h,click,-1,hint);
    }
    void Header(){
        Brand.Draw(g,46,34,16,White,Green,motion?(float)(elapsed.ElapsedMilliseconds*.001):0);
        T("星稔 Live+",75,9,151,48,25,White,0,true);
        T("3.1",216,18,35,32,12,Faint,0,true,true);
        Color badge=Preview||!HasInput||mix.p[0]==0?Faint:Green;
        Round(258,34,3.5f,badge);
        string s=Preview?"无声自检 · 独立实例":old?"二代已配置    "+device:connected?device:"尚未接入耳机";
        T(s,271,16,232,36,14,Sub);
        ThemeKey();
        Btn("?",557,16,37,36,Info,false,false,"打开帮助与快捷键  ·  F1",16);
        if(!connected)Btn(Preview?"退出自检":"无声自检",598,16,98,36,Demo,Preview,false,"独立运行内嵌插件，不影响当前系统声音");
        else Btn("刷新连接",598,16,98,36,delegate{Attach();HotKey();});
        Btn("系统接入",700,16,112,36,SystemPage,false,!connected&&!Preview,"绑定耳机或还原二代配置");
        string on=bus==null?"待接入":!Preview&&!HasInput?(mix.p[0]==0?"请求旁路":"请求开启"):mix.p[0]==0?"已旁路":"已开启";
        Btn(on+"    B",821,16,130,36,Switch,false,bus!=null&&mix.p[0]>0,"切换原声与处理，实际状态以底部音频回执为准",14);
        Stroke(32,68,1104,68,Edge);
        T(bank<0?"自定":"预设",32,82,47,34,14,Faint);
        for(int i=0;i<Mix.Banks.Length;i++){
            int k=i;
            Btn(Mix.Banks[k],75+70*i,82,64,34,delegate{Change(Mix.Preset(k));},bank==k,false,
                new[]{"默认调音 · 直达鼓点和人声，保留上方细节","强化瞬态与乐器厚度、减少反射","较轻染色与较强网络校正","增大反射、后方和高度感","保留直达调音，关闭所有虚拟发送","二代前排参数，关闭神经修正、密度保护和空间避让"}[k]);
        }
        if(savedV2!=null){
            Btn("现场+",496,82,76,34,delegate{Personal(true);},bank==6,false,"从你的二代参数起步，加入网络修正、密度保护和空间避让");
            Btn("我的二代",575,82,90,34,delegate{Personal(false);},bank==7,false,"只读取上次二代参数，保留当前开关状态");
        }
        T("对比",685,82,54,34,14,Faint,2);
        Btn("A",751,82,42,34,delegate{Slot(0);},slot==0,false,"切换到 A 槽");
        Btn("B",799,82,42,34,delegate{Slot(1);},slot==1,false,"切换到 B 槽 · 初始为经典预设，键盘 B 为旁路");
        Btn(slot==0?"A → B":"B → A",849,82,78,34,delegate{slots[1-slot]=mix.Copy();Say("另一槽已保存当前参数。");},false,false,"将当前调音复制到另一槽");
        Btn("载入",937,82,84,34,delegate{Profile(false);});
        Btn("保存",1028,82,84,34,delegate{Profile(true);});
    }
    static readonly int[] Az={0,0,-30,30,-60,60,-90,90,-150,150,-32,32,-90,90,-148,148};
    static readonly int[] El={0,0,0,0,0,0,0,0,0,0,40,40,70,70,40,40};
    float Level(int k){return ChannelEnergy(k);}
    void Pick(int k){selected=k;tab=2;immersive=false;sweep=0;Invalidate();}
    void Seat(int k,PointF p,PointF label){
        float x=label.X,y=label.Y;
        bool active=mix.Active(k),off=(mix.mute&(1<<k))!=0,solo=(mix.solo&(1<<k))!=0;
        bool focus=tab==2&&selected==k;
        bool hit=Over(x-24,y-15,48,30);
        float lv=Level(k);
        if(!active){Ring(p.X,p.Y,2,2,Grey);return;}
        if(Math.Abs(p.Y-y)>6||Math.Abs(p.X-x)>6)Stroke(p.X,p.Y,x,y,A(Grey,162));
        if(hit)focusSeat=k;
        if(!hit&&!focus&&!solo&&!off){
            SeatLabel(k,x,y,lv);
            SeatZone(k,x,y);
            return;
        }
        if((hit||focus||solo)&&k!=1)Beam(label,hit?1:.65f,k);
        if(focus||solo||hit)Glass(x-26,y-14,52,28,13,true,hit);
        else Box(x-23,y-11,47,22,10,A(Bg,201));
        Pod(x-13,y,lv,k>=10,!off||solo,hit||focus);
        T(Mix.Names[k],x-8,y-13,32,26,12,off&&!solo?Faint:White,1,true,true);
        if(off&&!solo)Stroke(x-6,y,x+19,y,Faint,1.5f);
        SeatZone(k,x,y);
    }
    void SeatZone(int k,float x,float y){
        Zone(x-24,y-15,48,30,delegate{Pick(k);},-1,Mix.Full[k]+"  ·  "+(k==1?"独立低频发送":Az[k]+"° 方位  /  "+El[k]+"° 仰角")+"  ·  点击调整电平与独听");
    }
    readonly PointF[] places=new PointF[16],labels=new PointF[16];
    int seatLayout=-1;
    float seatYaw,seatPitch,seatZoom;
    void Seats(float cy){
        if(seatYaw==yaw&&seatPitch==pitch&&seatZoom==dist&&seatLayout==mix.layout){for(int k=1;k<16;k++)Seat(k,places[k],labels[k]);return;}
        seatYaw=yaw;seatPitch=pitch;seatZoom=dist;seatLayout=mix.layout;
        MarkBounds();
        for(int k=1;k<16;k++){
            var pos=k==1?new PointF(82,469):Place(Az[k],El[k]);
            labels[k]=places[k]=pos;
            if(!mix.Active(k))continue;
            double best=Double.MaxValue;
            for(int r=0;r<=15;r++){
                if(r*10>best)break;
                for(int t=0;t<(r==0?1:16);t++){
                    double a=t*Math.PI/8;
                    PointF p=new PointF(pos.X+(float)(10*r*Math.Cos(a)),pos.Y+(float)(10*r*Math.Sin(a)));
                    if(p.Y<204||p.Y>495||p.X<65||p.X>625||Reserved(p.X,p.Y))continue;
                    bool overlap=false;
                    for(int j=0;j<k;j++)if(mix.Active(j)&&Math.Abs(p.X-labels[j].X)<50&&Math.Abs(p.Y-labels[j].Y)<34){overlap=true;break;}
                    if(!overlap){
                        double d=r*10+Math.Abs(p.X-pos.X)*.08;
                        if(d<best){labels[k]=p;best=d;}
                    }
                }
            }
        }
        for(int k=1;k<16;k++)Seat(k,places[k],labels[k]);
    }
    void Scope(){
        Stroke(45,566,644,566,Edge);
        T("输出波形",45,584,109,26,15,White,0,true);
        T("4.16 s",138,584,75,27,13,Faint,0,false,true);
        T("相关度",307,584,53,26,12,Sub);
        T(Displaying?Number(25).ToString("+0.00;-0.00;0.00"):"—",362,584,59,27,14,Displaying&&Number(25)<0?Sub:White,0,true,true);
        T("衰减",446,584,50,26,12,Sub);
        T(Displaying&&mix.p[0]>0?Signed(Db(Peak(4)))+" dB":"—",490,584,84,27,14,Sub,0,true,true);
        T("RMS",578,584,66,26,13,Faint,2,false,true);
        for(int i=0;i<2;i++){
            int y=628+33*i;var accent=i==0?White:Sub;
            T(i==0?"L":"R",45,y-12,26,24,13,accent,0,true,true);
            Stroke(72,y,565,y,Edge);
            if(sourceCursor>=0){
                var aMode=g.SmoothingMode;
                g.SmoothingMode=SmoothingMode.None;
                using(var p=new Pen(accent,1.5f)){
                    for(int j=0;j<208;j++){
                        int k=TraceAt(j)+i*2;float x=72+j*2.38f;
                        float max=Math.Min(1,trace[k+1]),min=Math.Max(-1,trace[k]);
                        if(max-min>.0001f)g.DrawLine(p,x,y-14*max,x,y-14*min);
                    }
                }
                g.SmoothingMode=aMode;
            }
            T(Displaying&&Number(26+i)>.00001f?Db(Number(26+i)).ToString("0.0")+" dB":"—",567,y-12,78,24,13,Sub,2,false,true);
        }
        if(sourceCursor<0)T(connected?"等待系统音频":"接入后显示左右声道的峰值包络",106,631,434,28,13,Faint,1);
    }

    bool litValue(int k){return sliderHeat[k==Channel?20:k]>.01f;}
    void Slider(int k,string caption,int y,Color tint,string hint=""){
        if(k==missingRow){
            drawRow=delegate{Slider(k,caption,y,tint,hint);};
            return;
        }
        float x=803,len=207,v=Value(k),t=Math.Max(0,Math.Min(1,(v-Low(k))/(High(k)-Low(k))));
        bool numeric=k==2||k==3||k==4||k==13||k==Channel;
        string val=numeric?(litValue(k)?v.ToString("+0.0#;-0.0#;0.0"):Signed(v))+" dB":k==19?(Math.Abs(v)<.005?"居中":(v>0?"R ":"L ")+(Math.Abs(v)*100).ToString("0.#")+"%"):(v*100).ToString("0.#")+"%";
        bool lit=Over(699,y-15,398,30)||drag!=null&&drag.key==k;
        if(drag==null)t=Clamp((positions[k==Channel?20:k]-Low(k))/(High(k)-Low(k)),0,1);
        float knob=x+len*t;
        float center=k==2||k==3||k==4||k==19||k==Channel?x+len*(-Low(k))/(High(k)-Low(k)):k==9?x+len*.5f:x;
        float heat=sliderHeat[k==Channel?20:k];
        if(heat>.015f)Box(695,y-15,404,30,10,A(White,(int)(15*heat)),A(White,(int)(26*heat)));
        T(caption,705+2*heat,y-16,94,30,14,lit?White:Sub,0,lit);
        Stroke(x,y,x+len,y,Appearance.Light?C(0xbcbcbc):C(0x424242),4);
        Stroke(center,y,knob,y,tint,4);
        if(center!=x)Stroke(center,y-5,center,y+5,A(White,124));
        Knob(knob,y,lit,heat);
        T(val,1015,y-15,75,30,14,lit?tint:White,2,true,true);
        Zone(699,y-15,398,30,null,k,hint);
    }
    void LineLabel(string title,string side,int y){
        T(title,705,y,149,23,13,White,0,true);
        T(side,855,y,235,23,12,Faint,2);
    }
    void TuneSection(){
        LineLabel("直达与冲击","滚轮微调   /   双击复位",201);
        Slider(1,"鼓点力度",243,White,"跟随低频起音增强冲击。持续的低音会自动收敛。");
        Slider(2,"低频下潜",277,White,"低频基准，配合鼓点力度调节，避免持续低音掩蔽人声。");
        Slider(3,"乐器厚度",311,White,"着重调整 255 Hz 周围的厚度。");
        Slider(4,"人声前移",345,White,"增强中置存在感，人声和同频乐器都会受影响。");
        Slider(5,"瞬态轮廓",379,White,"快速动态开启时跟随中高频起音。");
        Slider(6,"齿音抑制",413,White,"根据 7.4 kHz 一带的能量调节明亮度。");
        Stroke(706,437,1089,437,Edge);
        LineLabel("声场与输出",mix.layout==0?"直达模式 · 空间发送关闭":"空间处理仅用于耳机",445);
        Slider(12,"中央聚焦",486,White,"提高直达声相对反射的比例，收拢偏散的人声与鼓点。");
        Slider(8,"空间发送",520,White,"统一控制 16 个虚拟声位。空间过远时适当降低。");
        Slider(9,"左右宽度",554,White,"调节差声道的相对电平。");
        Slider(10,"顶部层",588,White,"缩放高度层的虚拟发送。");
        Slider(11,"侧后层",622,White,"缩放侧方和后方的虚拟发送。");
        Slider(13,"输出微调",656,White,"作用在限幅之前。原声旁路不受输出微调影响。");
    }
    void Smart(){
        LineLabel("神经音色校正","14  →  32  →  20  →  12  →  6",201);
        Slider(16,"网络力度",246,White,"设为零后停用推理，系数平滑回零。无需联网。");
        T("信号适用度",705,269,100,30,13,Sub);
        float q=Displaying&&mix.ai[0]>0?Math.Min(1,Math.Max(0,Number(22))):0;
        Box(805,282,204,4,2,Edge);Box(805,282,204*q,4,2,Green);
        T(mix.ai[0]==0?"关闭":Displaying?Math.Round(100*q)+"%":"—",1013,268,76,30,14,White,2,true);
        Box(705,313,384,124,12,Bg);
        string[] tag={"低频","厚度","中置","亮度","空气","宽度"};
        for(int k=0;k<6;k++){
            int x=738+k*63;
            float v=Displaying?Number(k):0;v=Math.Min(3,Math.Max(-3,v));
            T(tag[k],x-27,322,54,24,12,Sub,1);
            Stroke(x-18,373,x+18,373,Grey);
            if(Math.Abs(v)>.02)Box(x-5,373-Math.Max(0,v*10),10,Math.Abs(v)*10,3,v>=0?White:Sub);
            T(Displaying?Signed(v):"—",x-27,400,54,25,14,v>0?White:Sub,1,true,true);
        }
        T("平滑后的修正建议 · dB",705,441,220,24,12,Faint);
        T(Running?"推理累计   "+now.updates:"等待输入",925,441,163,24,12,Sub,2);
        Stroke(706,474,1089,474,Edge);
        T("快速动态",705,485,111,34,14,White,0,true);
        Btn(mix.p[14]>0?"开启":"关闭",1011,484,78,32,delegate{mix.p[14]=1-mix.p[14];bank=Bank();Send();},mix.p[14]>0,false,"单独控制瞬态、密度保护和空间避让，网络力度独立生效。");
        Slider(17,"密度保护",542,White,"持续触发限幅时减小瞬态增强。");
        Slider(18,"空间避让",579,White,"强鼓点和侧声道活跃时降低反射，留出人声空间。");
        T("保护系数    "+(Displaying?Number(23).ToString("0.00"):"—")+"          避让系数    "+(Displaying?Number(24).ToString("0.00"):"—"),705,597,380,28,13,Faint);
        Slider(19,"左右平衡",655,White,"衰减相反一侧。原声旁路不受平衡影响。");
    }
    void Positions(){
        bool on=mix.Active(selected);
        T(Mix.Names[selected],705,201,67,37,21,White,0,true,true);
        T(Mix.Full[selected]+"  ·  "+(selected==1?"低频发送":Az[selected]+"°  /  "+El[selected]+"°"),774,202,213,35,14,Sub,0,true);
        Btn("全部复原",998,203,91,31,delegate{
            for(int i=0;i<16;i++)mix.gains[i]=1;
            mix.solo=mix.mute=0;bank=Bank();Send();
        },false,false,"仅复原全部声位的电平、独听、静音");
        if(on){
            Slider(Channel,"发送电平",263,White,"单个虚拟方向的发送量。静音只关闭该发送。");
            Btn((mix.mute&(1<<selected))!=0?"取消静音":"静音",705,289,182,34,delegate{
                mix.mute^=1<<selected;mix.solo&=~(1<<selected);bank=Bank();Send();
            },(mix.mute&(1<<selected))!=0);
            Btn((mix.solo&(1<<selected))!=0?"结束独听":"独听  ·  8 秒",896,289,193,34,delegate{
                if(mix.p[0]==0){Say("当前处于旁路，请先按 B 恢复处理。");return;}
                mix.Listen(selected);Send();
            },(mix.solo&(1<<selected))!=0,false,"可多选。临时移除直达声，请勿调高音量。Esc 立即退出。");
        }else T("当前布局未启用此声位。请选择亮起的声位或切换布局。",704,242,386,71,13,Sub);
        Stroke(705,337,1089,337,Edge);
        LineLabel("发送监听",mix.solo!=0?"独听中   ·   Esc 全部退出":"M 静音   /   S 独听",345);
        for(int i=0;i<16;i++){
            int k=i,x=705+(k/8)*198,y=376+(k%8)*33;
            bool active=mix.Active(k),chosen=selected==k;
            var color=!active?Faint:White;
            bool hit=Over(x,y,185,28);
            Box(x,y,185,28,6,chosen?Block:hit?Edge:Panel,chosen?Grey:Color.Empty);
            T(Mix.Names[k],x+9,y,40,28,13,color,0,true,true);
            Box(x+49,y+12,67,4,2,Edge);
            Box(x+49,y+12,67*Level(k),4,2,Green);
            string flag=(mix.solo&(1<<k))!=0?"S":(mix.mute&(1<<k))!=0?"M":!active?"—":Signed(Db(mix.gains[k]));
            T(flag,x+121,y,53,28,12,active?White:Grey,1,false,true);
            Zone(x,y,185,28,delegate{Pick(k);},-1,Mix.Full[k]+"  ·  点击编辑该声位");
        }
        T("静音保留直达声。独听音量较小，请勿提高系统音量。",704,647,388,23,12,Sub);
    }
    void Inspector(){
        Box(682,134,430,555,19,Panel,A(White,26));
        Stroke(712,134,1036,134,A(White,29));
        var captions=new[]{"调音","智能","声位"};
        Glass(695+135*pageX,146,133,36,12,true,false);
        for(int i=0;i<3;i++){
            int k=i,x=695+135*i;
            T(captions[k],x,145,133,37,15,tab==k?White:Over(x,146,133,36)?White:Sub,1,true);
            Zone(x,144,133,40,delegate{tab=k;});
        }
        Stroke(705,192,1089,192,Edge);
        var st=g.Save();g.TranslateTransform(Clamp(tab-tabTravel,-1,1)*9,0);
        if(tab==0)TuneSection();else if(tab==1)Smart();else Positions();
        g.Restore(st);
    }
    void Footer(){
        string status=Preview?"自检  ·  未输出":!connected?"三代未接入":!Running?"等待系统回调":now.ack!=last?"等待参数确认":!Signal?"已回调  ·  无输入":
            mix.p[0]==0?(now.meter[0]>.00001?"正在旁路":match?"补偿旁路中":now.meter[1]==0?"原声已回传":"旁路未核实"):
            now.meter[0]>.999f&&now.meter[1]>.000001?"处理生效":"等待处理差值";
        Color tint=Preview||mix.p[0]==0?Sub:Signal?Green:Sub;
        Round(31,720,4,tint);T(status,45,703,146,32,13,White,0,true);
        T(Running?Math.Round(now.rate/1000.0,1)+" kHz  ·  2 ch":"— kHz  ·  2 ch",188,703,145,33,13,Sub,0,false,true);
        T(Displaying?"差值  "+(now.meter[1]==0?"0":Signed(Db(Peak(1)))+" dB"):"差值  —",331,703,133,33,13,Sub);
        T(Displaying?"峰值  "+Signed(Db(Peak(3)))+" dBFS":"峰值  —",463,703,151,33,13,Sub);
        T(hot?"Ctrl + Alt + B   全局旁路":"B   窗口旁路",621,702,306,35,13,Faint,2);
        Btn(match?"旁路  ·  估算补偿":"旁路  ·  原始电平",944,703,168,33,delegate{match=!match;Send();},match,false,"估算补偿会改变旁路音量。按 B 验证原始信号时请选择原始电平。");
        string info=tip!=""?tip:hover!=null&&drag==null?hover.hint:"";
        if(info!=""&&tip==""&&Displaying){
            Box(623,701,305,37,8,Bg);
            T(info,626,700,300,36,12,Faint,2);
        }else if(info!=""){
            Box(178,698,754,42,10,Block,Grey);
            T(info,191,698,728,42,13,White,1);
        }
    }
    protected override void OnPaint(PaintEventArgs e){
        if(ClientSize.Width<2||ClientSize.Height<2)return;
        if(cinema!=null)return;
        items.Clear();
        g=e.Graphics;g.Clear(Bg);
        zoom=Math.Min(ClientSize.Width/(float)W,ClientSize.Height/(float)H);
        dx=(ClientSize.Width-W*zoom)*.5f;dy=(ClientSize.Height-H*zoom)*.5f;
        g.TranslateTransform(dx,0);g.ScaleTransform(zoom,zoom);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        for(int i=0;i<3;i++){
            var f=formats[i];f.Alignment=(StringAlignment)i;f.LineAlignment=StringAlignment.Center;
            f.FormatFlags=StringFormatFlags.NoWrap;f.Trimming=StringTrimming.EllipsisCharacter;
        }
        TopRow();g.TranslateTransform(0,dy/zoom);if(!immersive){Scope();Dashboard();}Stage();Feedback();g.TranslateTransform(0,dy/zoom);Footer();
        Reveal();g=null;
        // Painting never resets the telemetry or display clock.
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            CloseCinema();if(arena!=null){arena.Dispose();arena=null;}
            ClearReveal();ClearSeats();headLayer.Dispose();dockLayer.Dispose();DropLens();listener.Dispose();clock.Dispose();foreach(Font f in fonts.Values)f.Dispose();foreach(var f in formats)f.Dispose();
        }
        base.Dispose(disposing);
    }
}
