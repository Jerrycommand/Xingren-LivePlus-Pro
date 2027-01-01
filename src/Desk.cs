using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed partial class Studio {
    float focusNav,focusPatch,blendSlot,blendMatch=1,stageMidX,stageMidY;
    bool labelsVisible;
    static readonly string[] pages={"聆听","调音台","智能调音","声位","监听"};
    static readonly string[] pageIcons={"phones","mix","auto","space","monitor"};
    static readonly string[] presetTips={
        "人声和鼓组靠前，保留上方的空气感","突出鼓点和乐器的起音","保留音源的音色和宽度","增加前后与高度层次",
        "关闭空间发送，保留直达调音","暖厚的中频与集中人声","个人调音融合近场动态","轻调二代参数，保留个人音色"
    };
    const int railWidth=178;
    int page{get{return immersive?0:tab+1;}}
    void Navigate(int destination){
        if(compact)CompactMode();
        focusItem=-1;if(dirtyParam)FlushParam();
        immersive=destination<0;
        if(!immersive)tab=destination;
        sweep=0;hover=null;++revision;clock.Interval=16;Invalidate();
    }
    void ChoosePreset(int k){
        if(k<6)Change(Mix.Preset(k));else Personal(k==6);
        hover=null;
    }
    static readonly int[,] mini={
        {2,5,8,6,4,2},{4,9,4,7,2,3},{2,3,4,4,3,2},{7,5,2,2,5,7},
        {2,2,8,8,2,2},{3,6,7,5,6,3},{5,9,6,3,8,5},{4,6,3,7,4,3}
    };
    void Navigation(){
        Box(0,0,railWidth,H,0,Panel);
        Stroke(railWidth-1,0,railWidth-1,H,A(White,14));
        Brand.Draw(g,33,36,16,White,Green,0);
        T("星稔 Live+",55,16,100,37,18,White,0,true);
        Box(57,50,58,16,5,A(Green,31),A(Green,70));
        T("PRO G4",57,49,58,17,10.5f,Green,1,true,true);
        float stretch=Math.Min(9,Math.Abs(navSpeed)*.32f);
        Glass(12,88+focusNav*46-stretch/2,153,42+stretch,15,true,Over(12,88+focusNav*46,153,42));
        for(int j=0;j<pages.Length;j++){
            int n=j,y=88+46*j;
            bool over=Over(12,y,153,42),on=page==j;
            if(!on&&over)Box(12,y,153,42,13,A(White,12));
            Symbol(pageIcons[j],35,y+21,21,on?Green:Sub);
            T(pages[j],56,y,91,41,15,on||over?White:Sub,0,on);
            if(n>0)T(n.ToString(),134,y,20,42,11.5f,on?Green:Faint,1,false,true);
            Zone(12,y,153,42,delegate{Navigate(n-1);},-1,n==0?"聆听视图   ·   空格":pages[n]+"   ·   "+n);
        }
        Stroke(24,332,151,332,Edge);
        T("声音预设",24,343,74,27,13,Faint,0,true);
        if(bank<0)T("已调整",94,343,57,27,12,Faint,2);
        if(bank>=0){
            float y0=379+focusPatch*38;
            Glass(12,y0,153,36,13,true,Over(12,y0,153,36));
            Box(12,y0,153,36,13,A(Green,Appearance.Light?33:27),A(Green,45));
        }
        for(int j=0;j<(savedV2==null?6:8);j++){
            int n=j,y=379+38*j;bool on=bank==j,hotRow=Over(12,y,153,36);
            if(hotRow&&!on)Box(12,y,153,36,11,A(White,15));
            for(int k=0;k<6;k++){
                float h=mini[j,k]*.86f;
                Stroke(27+3*k,y+18-h,27+3*k,y+18+h,on?Green:Faint,1.72f);
            }
            T(Mix.Title(n),58,y-1,78,36,14,on?Green:hotRow?White:Sub,0,on);
            if(on)Symbol("check",143,y+18,16,Green);
            Zone(12,y,153,36,delegate{ChoosePreset(n);},-1,presetTips[n]);
        }
        Stroke(24,698,151,698,Edge);
        Glyph(Appearance.Light?"moon":"sun",38,738,"切换深浅色   ·   F2",Theme);
        Glyph("help",87,738,"快捷键和使用帮助   ·   F1",Info);
        Glyph("wave",137,738,Preview?"退出无声自检":connected?"刷新系统连接":"无声自检，使用内置插件，不影响系统输出",
            delegate{if(connected){Attach();HotKey();Say("已刷新连接");}else Demo();},Preview);
    }
    void MainBar(){
        bool installed=connected||Preview;
        bool over=Over(200,14,316,45);
        if(over)Box(200,14,316,45,14,Panel);
        Symbol("phones",224,36,22,White);
        T(Preview?"无声自检":old?"已有旧版   ·   "+device:device==""?"选择耳机输出":device,245,15,233,42,14,White,0,true);
        Symbol("down",494,36,16,Sub);
        Zone(200,14,316,45,SystemPage,-1,"选择耳机、接入系统或恢复旧版");
        // A/B is a temporary comparison, physically separate from the bypass.
        Glyph("mini",548,36,"迷你控制器    Ctrl + M",CompactMode);
        Glass(592,18,102,36,18,false,Over(592,18,102,36));
        float width=48+Math.Min(8,Math.Abs(slotSpeed));
        Box(619+48*blendSlot-width*.5f,21,width,30,15,A(Appearance.Light?Color.White:Bg,229),A(White,45));
        for(int j=0;j<2;j++){
            int n=j,x=595+j*48;
            T(j==0?"A":"B",x,18,48,34,15,slot==n?White:Sub,1,slot==n,true);
            Zone(x,17,48,37,delegate{Slot(n);},-1,"切换到对比槽 "+(n==0?"A":"B"));
        }
        Glyph("copy",718,36,slot==0?"复制 A 到 B，覆盖 B":"复制 B 到 A，覆盖 A",
            delegate{Remember(1-slot);Say(slot==0?"A 已复制到 B":"B 已复制到 A");});
        Stroke(754,25,754,47,Edge);
        Glyph("file",789,36,"载入预设    Ctrl + O",delegate{Profile(false);});
        Glyph("save",834,36,"导出预设    Ctrl + S",delegate{Profile(true);});
        bool active=installed&&mix.p[0]>0,hotBtn=Over(881,16,155,40);
        var ink=active||!installed?(Appearance.Light?Color.White:C(0x09271f)):White;
        Box(881,16,155,40,20,active||!installed?Green:Panel,active||!installed?Color.Empty:Edge);
        if(hotBtn)Box(881,16,155,40,20,A(ink,26));
        Symbol(installed?"power":"phones",905,36,17.5f,ink);
        string status=installed?active?(Preview?"自检开启":Displaying?"效果开启":"等待信号"):"原声旁路":old?"接入新版":"系统接入";
        T(status,924,16,86,39,14,ink,0,true);
        if(installed)T("B",996,16,25,40,12,A(ink,182),1,true,true);
        else Symbol("arrow",1010,36,17,ink);
        Zone(881,16,155,40,delegate{if(installed)Switch();else SystemPage();},-1,Preview?"B 切换无声测试状态，系统输出不变":installed?"按 B 切换，底栏显示插件回执":"连接系统输出和耳机");
    }
    void StageKey(string icon,float x,float y,Action action,string hint,bool active=false){
        bool high=Over(x-18,y-18,36,36);
        if(high||active)Round(x,y,16,A(White,active?46:25));
        Symbol(icon,x,y,18,active?Green:White);
        Zone(x-18,y-18,36,36,action,-1,hint);
    }
    void Scene(){
        float t=expansion,w=532+48*t,h=354+65*t;
        var b=new RectangleF(206,80,w,h);
        stageMidX=b.X+w*.5f;
        stageMidY=b.Y+h*.5f+12-24*AngleProgress;
        var cut=g.Save();
        using(var shape=Rect(b.X,b.Y,w,h,24)){
            g.SetClip(shape,CombineMode.Intersect);
            bool fallback=!RenderScene(b);
            if(fallback){
                Box(b.X,b.Y,w,h,24,Bg);
                var state=g.Save();
                g.TranslateTransform(SpaceX(0),SpaceY(0));g.ScaleTransform(enlarge,enlarge);
                OpticalScene();StageLights();g.Restore(state);
            }
            Zone(b.X,b.Y,b.Width,b.Height,null,Orbit,"点音响调整声位   ·   拖动旋转   ·   滚轮缩放   ·   双击回正");
            focusSeat=-1;
            if(expansion==0||expansion==1){
                var st=g.Save();g.TranslateTransform(SpaceX(0),SpaceY(0));g.ScaleTransform(enlarge,enlarge);
                inSpace=true;Monitors(fallback);
                if(page==3||labelsVisible){Seats(PlaneY);Direction();}
                inSpace=false;g.Restore(st);
            }
            g.Restore(cut);
            using(var p=new Pen(A(White,22),1))g.DrawPath(p,shape);
        }
        float x=b.X+24,y=b.Y+18;
        T(bank<0?"自定义":Mix.Title(bank),x,y,172,44,immersive?27:23,White,0,true);
        if(immersive)T("B I N A U R A L",x+2,y+40,144,20,10.5f,Sub,0,true,true);
        float right=b.Right-21;
        Glass(right-40,y+1,40,40,20,false,Over(right-40,y,40,40));
        StageKey("wide",right-20,y+21,OpenCinema,"全屏声场   ·   F11");
        float baseY=b.Bottom-40;
        Glass(right-121,baseY-20,121,40,20,false,false);
        StageKey("tag",right-100,baseY,delegate{if(page==3){labelsVisible=false;Navigate(-1);}else labelsVisible=!labelsVisible;},"显示或隐藏声位名称",page==3||labelsVisible);
        StageKey("top",right-61,baseY,delegate{View(!top);},top?"返回立体视角":"从上方观察",top);
        StageKey("home",right-22,baseY,delegate{View(false);},"恢复正前方");
        float width=immersive?59:51;
        Glass(x-4,baseY-20,width*4+8,40,20,false,false);
        for(int j=0;j<4;j++){
            int k=j;float left=x+j*width;
            bool chosen=mix.layout==k;
            if(chosen||Over(left,baseY-16,width,32))
                Box(left,baseY-16,width,32,16,chosen?White:A(White,27));
            T(Mix.Layouts[k],left,baseY-19,width,37,13,chosen?Bg:White,1,chosen,true);
            Zone(left,baseY-19,width,38,delegate{mix.Select(k);bank=Bank();sweep=0;Send();},-1,k==0?"仅保留直达调音":"选择 "+Mix.Layouts[k]+" 虚拟布局，输出为双声道");
        }
    }
    void ToggleLevel(){
        match=!match;Send();
        Say(match?"已跟随原声响度，旁路仍保持原始电平。":"使用各预设保存的输出微调，切换时音量可能变化。",2600);
    }
    void AutoSwitch(float x,float y){
        T("响度匹配",x-123,y-17,107,34,14,Sub,2);
        Zone(x-124,y-17,117,34,ToggleLevel,-1,"开启后统一各预设响度，自动调整处理声增益");
        Toggle(x,y-11,blendMatch,ToggleLevel,"按原声匹配处理响度，不改变原声");
    }
    string ValueText(int k,float v){
        if(k==2||k==3||k==4||k==13||k==Channel||k==Headroom)return Signed(v)+" dB";
        if(k==19)return Math.Abs(v)<.005?"居中":(v>0?"R ":"L ")+Math.Abs(v*100).ToString("0.#")+"%";
        return (v*100).ToString("0.#")+"%";
    }
    void TrackControl(int k,string title,float x,float y,float width,string hint,bool large=false){
        bool driving=drag!=null&&drag.key==k;
        float topY=y-(large?19:18),height=large?72:36;
        bool hoverRow=Over(x-7,topY,width+14,height);
        float val=Value(k),lo=Low(k),hi=High(k),v=k>=Headroom||driving?val:positions[k==Channel?20:k];
        float a=x+(large?0:102),len=width-(large?0:191),u=y+(large?32:0);
        float t=Sat((v-lo)/(hi-lo)),zero=k==9?1:k==Headroom||k==13?lo:lo<0?0:lo;
        float at=a+len*t,origin=a+len*Sat((zero-lo)/(hi-lo));
        float heat=k>=Headroom?(hoverRow?1:0):sliderHeat[k==Channel?20:k];
        if(!large&&heat>.02f)Box(x-8,y-17,width+16,34,10,A(White,(int)(15*heat)));
        if(large&&heat>.015f){
            Box(x-10,y-22,width+20,73,16,A(White,(int)(12*heat)),A(White,(int)(34*heat)));
            Pool(Clamp(px,x+12,x+width-12),y-21,24,2,A(White,(int)(90*heat)));
        }
        T(title,x,y-16,large?width-73:99,32,large?15:14,White,0,large);
        T(ValueText(k,val),x+width-85,y-16,85,32,large?15:14,driving||hoverRow?Green:Sub,2,true,true);
        Stroke(a,u,a+len,u,Edge,large?5:4.2f);
        Stroke(origin,u,at,u,driving?Green:White,large?5:4.2f);
        if(origin!=a)Stroke(origin,u-5,origin,u+5,A(White,147));
        float r=(large?7.7f:6.3f)+1.7f*heat;
        CrystalCap(at,u,r,heat,driving);
        Zone(x-7,topY,width+14,height,null,k,hint);
        Hit hit=items[items.Count-1];hit.rail=a;hit.len=len;
    }
    void LeftScope(){
        T("输出波形",207,451,142,38,17,White,0,true);
        if(page==3){
            Round(351,470,3.4f,Green);T("水平",360,457,45,26,12,Sub);
            Round(408,470,3.4f,Appearance.Light?C(0x1874ab):C(0x82c8ff));T("上方",417,457,45,26,12,Sub);
            Round(465,470,3.4f,Appearance.Light?C(0xaf5a0d):C(0xffbe75));T("低频",474,457,45,26,12,Sub);
        }
        T("4.16 s",611,451,124,38,13,Faint,2,false,true);
        Wave(207,516,528,15);
        Stroke(207,588,735,588,Edge);
        T("响度匹配",207,598,154,36,15,White,0,true);
        T(match?"跟随原声，所有预设共用输出余量":"使用预设自己的输出微调",207,630,393,23,13,Sub);
        Toggle(693,613,blendMatch,ToggleLevel,"切换自动响度匹配");
        if(match)TrackControl(Headroom,"输出余量",208,678,524,"所有预设共用。负值会主动降低处理后响度。");
        else TrackControl(13,"输出微调",208,678,524,"按本预设保存的数值衰减处理声");
    }
    void Wave(float x,float y,float w,float amp){
        for(int i=0;i<2;i++){
            float cy=y+i*(amp*2+12),startX=x+25,len=w-115;
            T(i==0?"L":"R",x,cy-13,20,26,12,Faint,0,true,true);
            Stroke(startX,cy,startX+len,cy,Edge);
            var sm=g.SmoothingMode;g.SmoothingMode=SmoothingMode.None;
            using(var p=new Pen(i==0?White:Sub,Math.Max(1,len/315))){
                for(int j=0;j<208;j++){
                    int k=TraceAt(j)+2*i;
                    float up=Clamp(trace[k+1],0,1),dn=Clamp(trace[k],-1,0);
                    if(up-dn<.0001f)continue;
                    float a=startX+j*len/208;
                    g.DrawLine(p,a,cy-amp*up,a,cy-amp*dn);
                }
            }
            g.SmoothingMode=sm;
            T(Displaying&&Number(26+i)>.00001?Db(Number(26+i)).ToString("0.0")+" dB":"—",x+w-85,cy-13,85,26,13,Sub,2,false,true);
        }
    }
    void Section(string heading,string desc,float y){
        T(heading,784,y-15,154,30,14,White,0,true);
        T(desc,938,y-15,230,30,12,Faint,2);
    }
    void Row(int k,string title,int y,string hint){TrackControl(k,title,784,y,384,hint);}
    void Tuning(){
        Section("力度与音色","滚轮调节   ·   双击复位",162);
        Row(1,"鼓点力度",203,"突出低频起音，持续的低音会收敛");
        Row(2,"低频下潜",244,"改变低频基准，音量较大时先减少下潜");
        Row(3,"乐器厚度",285,"调节 255 Hz 附近，影响乐器和人声厚度");
        Row(4,"人声前移",326,"调节中置存在感，同频乐器也会受影响");
        Row(5,"瞬态轮廓",367,"通过快速动态突出中高频起音");
        Row(6,"齿音抑制",408,"控制 7.4 kHz 附近的高频刺激");
        Stroke(784,440,1168,440,Edge);
        Section("空间与聚焦",mix.layout==0?"仅直达声":Mix.Layouts[mix.layout]+"    双耳声场",472);
        Row(12,"中央聚焦",511,"减少反射，让正中的人声和鼓点更近");
        Row(8,"空间发送",552,"统一调整布局中全部声位的发送量");
        Row(9,"左右宽度",593,"调整左右差声道，100% 为基准");
        Row(10,"顶部层",634,"调节上方的虚拟声位");
        Row(11,"侧后层",675,"调节侧面及后方的虚拟声位");
    }
    readonly float[] gestures=new float[8];
    static readonly string[] modelNames={"关闭","第一代","第二代","第三代","第四代·实验"};
    static readonly string[] modelHints={"关闭网络，保留手动调音与快速动态","使用 4 Preview 的网络权重","用现场配对样本学习强弱、主唱和起音","联合当前与两个历史时刻，跟随演奏强弱变化","实验模型。八项动态均为声学代理，中置乐器也会影响主唱读数"};
    static readonly string[] axisNames={"乐句起伏","人声聚焦","鼓点起音"};
    static readonly string[] g4Axes={"乐句力度","主唱聚焦","鼓点起音","积累","释放","密度","持续低频","空间变化"};
    static readonly string[] toneNames={"低频","厚度","中置","亮度","空气","宽度"};
    void G4Dynamics(float left,float top,float width,bool live){
        for(int i=0;i<g4Axes.Length;i++){
            bool primary=i<3;
            float cell=width/(primary?3:5),x=left+cell*((primary?i:i-3)+.5f),y=top+(primary?0:45);
            float limit=primary?1.5f:1f,v=live?Clamp(gestures[i],-limit,limit):0;
            T(g4Axes[i],x-cell/2,y,cell,19,12,Sub,1);
            float radius=cell*.33f;
            Stroke(x-radius,y+21,x+radius,y+21,Edge,2);
            Stroke(x,y+19,x,y+23,Grey);
            if(live)Stroke(x,y+21,x+radius*v/limit,y+21,v>=0?Green:DryInk,2);
            T(live?(100*v).ToString("+0;-0;0")+"%":"—",x-cell/2,y+23,cell,19,13,White,1,true,true);
        }
    }
    string EngineTitle(){
        if(network==0)return "神经网络已关闭";
        return modelNames[network]+(mix.ai[0]==0?"    ·    力度为零":network>=2?"    ·    情绪 "+Math.Round(expression*100)+"%":"    ·    音色校正");
    }
    void Intelligence(){
        bool g4=network==4;
        bool live=Displaying&&now.selectedNet==network&&mix.ai[0]>0&&network>0&&mix.p[0]>0;
        Section("神经网络",g4?"八项动态均为声学代理":network==3?"过去 1 秒  ·  本地推理":network>=2?"乐句与音色   ·   本地推理":network==1?"六项音色校正":"保留快速动态",155);
        Box(784,177,384,40,17,Panel);
        for(int j=0;j<modelNames.Length;j++){
            int k=j;float x=787+71*j,w=k==4?94:71;
            bool on=network==j,over=Over(x,180,w,34);
            if(on||over)Glass(x,180,w,34,15,on,over);
            T(modelNames[j],x,180,w,34,14,on?White:Sub,1,on);
            Zone(x,178,w,38,delegate{SelectNetwork(k);},-1,modelHints[k]);
        }
        if(network>0)Row(16,"网络力度",242,"同时影响音色和情绪，调到零将暂停网络推理");
        else T("网络校正已关闭。预设和快速动态仍可单独调整。",784,224,384,36,13,Sub);
        if(network>=2)Row(Emotion,"情绪力度",282,"调节模型对声学代理的响应，读数不代表人的情绪。双击恢复 100%");
        else T(network==1?"选择第二代及以上可调节乐句、人声和鼓点的动态表现。":"选择任一代网络恢复实时校正。",784,264,384,36,13,Faint);
        Box(784,308,384,131,16,Panel);
        if(g4)G4Dynamics(788,310,376,live);
        else for(int i=0;i<3;i++){
            int x=848+128*i;
            bool show=network>=2&&live;
            float v=show?Clamp(gestures[i],-1.5f,1.5f):0;
            T(axisNames[i],x-61,313,122,24,12,Sub,1);
            Stroke(x-45,344,x+45,344,Edge,3);
            Stroke(x,340,x,348,Grey);
            if(show)Stroke(x,344,x+v*30,344,v>=0?Green:Sub,3);
            T(show?(100*v).ToString("+0;-0;0")+"%":"—",x-58,350,116,22,13,White,1,true,true);
        }
        int divider=g4?398:378;
        Stroke(798,divider,1154,divider,Edge);
        for(int i=0;i<6;i++){
            int x=817+63*i;float v=live?Clamp(Number(i),-3,3):0;
            T(toneNames[i],x-29,g4?399:383,58,g4?18:22,12,Sub,1);
            T(live?Signed(v):"—",x-30,g4?417:406,60,g4?20:24,13,live&&v>.04?Green:White,1,true,true);
        }
        T(live?"音色修正 dB    ·    适用度 "+Math.Round(Sat(Number(22))*100)+"%":"音色修正 dB",785,441,214,26,12,Faint);
        T(network==0||mix.ai[0]==0?"已停用":mix.p[0]==0?"原声旁路":!Displaying?"等待输入":!live?"正在切换":"已评估 "+now.updates+" 次",999,441,169,26,12,Faint,2);
        Stroke(784,472,1168,472,Edge);
        T("快速动态",784,482,155,40,15,White,0,true);
        Toggle(1128,492,mix.p[14],delegate{mix.p[14]=1-mix.p[14];bank=Bank();Send();},"分别控制鼓点、密度保护和空间避让");
        Row(17,"密度保护",545,"持续出现限幅时，逐渐收回起音增强");
        Row(18,"空间避让",586,"强拍或侧声活跃时，暂时减少反射");
        T("保护 "+(Displaying?Number(23).ToString("0.00"):"—")+"      避让 "+(Displaying?Number(24).ToString("0.00"):"—"),784,611,384,30,13,Sub);
        Row(19,"左右平衡",675,"衰减相反一侧，原声旁路时不影响平衡");
    }
    void Channels(){
        bool active=mix.Active(selected);int bit=1<<selected;
        T(Mix.Full[selected],784,142,132,38,19,White,0,true);
        T(selected==1?"低频":Az[selected]+"°  /  "+El[selected]+"°",899,143,129,37,14,Sub,0,false,true);
        Btn("全部复原",1053,144,115,34,delegate{
            for(int i=0;i<16;i++)mix.gains[i]=1;
            mix.solo=mix.mute=0;bank=Bank();Send();
        },false,false,"清除独听与静音，并复原声位增益");
        if(active){
            Row(Channel,"发送电平",211,"该虚拟声位的增益");
            Btn((mix.mute&bit)!=0?"取消静音":"静音",784,245,185,36,delegate{
                mix.mute^=bit;mix.solo&=~bit;bank=Bank();Send();
            },(mix.mute&bit)!=0);
            Btn((mix.solo&bit)!=0?"结束独听":"独听   ·   8 秒",982,245,186,36,delegate{
                if(mix.p[0]==0){Say("旁路时无法独听。");return;}
                mix.Listen(selected);Send();
            },(mix.solo&bit)!=0,false,"独听暂时移除直达声，Esc 立即结束");
        }else T("当前布局未启用此声位，选择左侧其他布局可开启。",784,183,384,92,14,Sub);
        Stroke(784,304,1168,304,Edge);
        Section("虚拟发送",mix.solo==0?"M 静音   /   S 独听":"独听中   ·   Esc 退出",334);
        for(int j=0;j<16;j++){
            int k=j,x=783+(k/8)*199,y=360+k%8*37;
            bool enabled=mix.Active(k),chosen=selected==k;
            Color c=enabled?White:Faint;
            if(chosen||Over(x,y,187,33))Box(x,y,187,33,9,chosen?Block:Panel);
            T(Mix.Names[k],x+8,y,41,32,13,c,0,true,true);
            Box(x+51,y+15,64,4,2,Edge);Box(x+51,y+15,64*Level(k),4,2,Green);
            string flag=(mix.solo&(1<<k))!=0?"S":(mix.mute&(1<<k))!=0?"M":!enabled?"—":Signed(Db(mix.gains[k]));
            T(flag,x+120,y,56,32,13,c,2,false,true);
            Zone(x,y,187,33,delegate{Pick(k);},-1,Mix.Full[k]+"   ·   "+(enabled?"查看发送和独听":"当前布局未启用"));
        }
        T("独听时请保持系统音量不变。",784,661,383,29,13,Faint);
    }
    void DrawInspector(){
        Box(762,80,426,615,21,A(Panel,160),Edge);
        Symbol(pageIcons[tab+1],795,111,21,Green);T(pages[tab+1],814,86,200,49,21,White,0,true);
        T(Mix.Title(bank),993,90,169,42,14,Sub,2,true);
        if(tab==0)Tuning();else if(tab==1)Intelligence();else Channels();
    }
    string FeedbackLabel(){
        if(Preview)return "自检中，未输出";
        if(!connected)return old?"检测到旧版配置":"等待接入";
        if(!Running)return "等待音频回调";
        if(now.ack!=last)return drag!=null?"正在调音":"等待参数确认";
        if(!Signal)return Displaying?"正在同步":"已连接，暂无输入";
        if(mix.p[0]==0)return now.meter[0]>.00001?"正在旁路":now.meter[1]==0?"原声已回传":"旁路待确认";
        return now.meter[0]>.999f&&now.meter[1]>.000001?"处理生效":"等待处理差值";
    }
    void Ribbon(){
        Stroke(206,706,1172,706,Edge);
        bool ok=Signal&&connected&&mix.p[0]>0&&now.meter[0]>.999f&&now.meter[1]>.000001;
        Round(214,742,4,ok?Green:Faint);
        T(FeedbackLabel(),228,716,168,29,14,White,0,true);
        T(Running?Math.Round(now.rate/1000.0,1)+" kHz    /    2 ch":hot?"Ctrl + Alt + B":"Windows   /   2 ch",228,743,169,22,12,Faint,0,false,true);
        string info=tip!=""?tip:focusItem>=0&&focusItem<items.Count?items[focusItem].hint:hover!=null&&drag==null?hover.hint:"";
        if(info!="")T(info,395,714,505,54,13,Sub,1);
        else if(immersive)Wave(412,729,448,6);
        else{
            T("相关度   "+(Displaying?Number(25).ToString("+0.00;-0.00;0.00"):"—"),405,720,153,40,13,Sub);
            T("修正增益   "+(Displaying&&now.levelGain>0&&mix.p[0]>0?Signed(Db(now.levelGain))+" dB":"—"),571,720,217,40,13,Sub);
        }
        T("峰值   "+(Displaying?Signed(Db(Peak(3)))+" dBFS":"—"),891,720,143,40,13,Sub,2);
        T("保护   "+(Displaying&&mix.p[0]>0?Signed(Db(Peak(4)))+" dB":"—"),1039,720,131,40,13,Sub,2);
    }
    void Desk(){
        long id=((long)(bank+2)*4096+page*64+(Preview?8:0)+(Appearance.Light?4:0)+(savedV2!=null?2:0)+(connected?1:0));
        bool moving=focusNav!=page||bank>=0&&focusPatch!=bank;
        Cached(headLayer,new Rectangle(0,0,178,H),Navigation,id,moving||px<178&&px>=0);
        MainBar();
        if(page==4){
            focusSeat=-1;
            T("监听",204,75,115,43,24,White,0,true);
            T(Preview?"测试信号":Displaying?"实时分析   /   立体声":"等待信号",281,76,308,44,14,Sub);
            AutoSwitch(1126,99);ProMonitoring();Ribbon();return;
        }
        if(expansion<.999f){
            var save=g.Save();
            float off=expansion*58;
            g.TranslateTransform(off,0);
            if(expansion<.8f){
                int idx=items.Count;
                long tag=revision*64L+tab*4+(Appearance.Light?1:0);
                Cached(dockLayer,new Rectangle(755,74,440,630),DrawInspector,tag,tab!=0||px>754||expansion>0);
                if(expansion>.025f)items.RemoveRange(idx,items.Count-idx);
            }
            g.Restore(save);
            if(expansion<.12f)LeftScope();
        }
        Scene();
        if(expansion>=.999f&&immersive)Listening();
        Ribbon();
    }
}
