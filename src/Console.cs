using System;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Diagnostics;
[assembly:AssemblyTitle("Front Row • System Headphone Effects")]
[assembly:AssemblyVersion("2.0.0.0")]
internal sealed class Desk:Window,IMessageFilter {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    internal Bus bus;
    internal float[] p=(float[])Bus.Modes[0].Clone();
    readonly RangeBar[] bars=new RangeBar[16];
    readonly Label[] labels=new Label[16];
    readonly Button[] modes=new Button[5];
    readonly int[] lo=new int[16],scale=new int[16];
    readonly Timer timer=new Timer{Interval=85};
    readonly Label state,hint,meters,keyboard;
    readonly Button power,space,smart,matchBtn;
    readonly ComboBox solo;
    readonly bool test;
    bool match,hot,busy;
    int counter,last,stamp,signal,until;
    string reason="";
    internal Desk(Bus fake=null):base("Front Row   /   系统耳机效果器",798,586){
        test=fake!=null;
        L("FRONT ROW",26,15,172,39,17,Paper,true);
        L("02   /   耳机现场",202,18,180,33,11,Accent,true);
        B("模块自检",499,16,111,37,Check);
        B("系统接入与卸载",620,16,150,37,Manage,true);
        Line(68,742);
        state=L("",28,78,523,32,13,Paper,true);
        hint=L("",28,111,740,27,9,Sub);
        power=B("",568,79,202,33,Toggle);
        string[] bank={"前排","重击","贴近参考","环场","纯直达"};
        for(int i=0;i<5;i++){
            int k=i;modes[i]=B(bank[i],28+150*i,150,142,36,delegate{Preset(k);});
        }
        L("直达声",28,201,120,30,11,Cool,true);
        smart=B("",238,200,142,31,delegate{p[14]=1-p[14];Change();});
        L("双耳声场",423,201,110,30,11,Cool,true);
        space=B("",616,200,154,31,delegate{p[7]=1-p[7];p[15]=0;Change();});
        Row(1,"鼓点冲击",0,0,0,250,100,"提高低频起势，鼓尾过满可同时降低低频底色。");
        Row(2,"低频底色",0,1,-60,60,10,"调节约 130 Hz 以下的持续低音，单位 dB。");
        Row(3,"乐器厚度",0,2,-40,60,10,"保留两侧乐器的 255 Hz 附近能量。");
        Row(4,"人声靠前",0,3,-30,60,10,"提高中央约 1.8 kHz 的存在感，也会影响同频乐器。");
        Row(5,"拨弦鼓槌",0,4,0,200,100,"自适应开启时提高较高频的短瞬态。");
        Row(6,"齿音控制",0,5,0,200,100,"约 7.4 kHz，自动模式会跟踪高频密度。");
        Row(12,"中央聚焦",1,0,0,200,100,"收住左右中频及中央反射。数值越高越集中。");
        Row(8,"场馆送入",1,1,0,200,100,"控制进入全部虚拟声位的信号。");
        Row(9,"直达宽度",1,2,50,150,100,"调节直达声的左右差值分量。");
        Row(11,"侧后环绕",1,3,0,200,100,"调节侧后方四个虚拟声位。");
        Row(10,"上方六路",1,4,0,200,100,"调节上方六路 KEMAR 投射。");
        Row(13,"输出余量",1,5,-120,0,10,"效果开启时的输出增益。负值为峰值留出空间。");
        Line(455,742);
        solo=Box(28,472,168);solo.Items.AddRange(new object[]{"完整声场","只听侧后方","只听上方","只听低频通道"});
        solo.SelectionChangeCommitted+=delegate{p[15]=solo.SelectedIndex;until=Environment.TickCount+8000;Send();};
        Help.SetToolTip(solo,"只听模式约 8 秒后自动回到完整声场。");
        matchBtn=B("",207,469,173,34,delegate{match=!match;Change(false);});
        Help.SetToolTip(matchBtn,"开启后，旁路音量按默认预设估计值降低，便于听差异。关闭时 B 恢复原始样本。");
        keyboard=L("",422,468,347,34,9,Sub);
        meters=L("",28,512,741,27,10,Cool,true);
        L("调节会立即送往已接入的输出。关闭窗口保留效果，恢复原声请先旁路。",28,545,740,26,9,Sub);
        if(fake!=null){bus=fake;p=fake.Read();Change(false);}
        else OpenBus();
        timer.Tick+=delegate{Poll();};
        Shown+=delegate{
            Application.AddMessageFilter(this);
            if(!test)hot=RegisterHotKey(Handle,204,0x4003,(uint)Keys.B);
            keyboard.Text=hot?"窗口内 B 切换    /    全局 Ctrl + Alt + B":"窗口内 B 切换    /    全局快捷键未启用";
            timer.Start();Fit();
        };
        FormClosed+=delegate{
            timer.Stop();Application.RemoveMessageFilter(this);
            if(hot)UnregisterHotKey(Handle,204);
            if(p[15]!=0||match){p[15]=0;match=false;Send();}
            if(!test&&bus!=null)bus.Dispose();
        };
        EndLayout();
    }
    void Row(int j,string name,int col,int row,int min,int max,int factor,string tip){
        int x=28+col*395,y=239+row*35;lo[j]=min;scale[j]=factor;
        L(name,x,y,83,28,10,Paper,true);
        bars[j]=Slider(name,x+85,y,190,max-min,0,delegate{p[j]=(bars[j].Value+min)/(float)factor;Change();});
        Help.SetToolTip(bars[j],tip);
        labels[j]=L("",x+276,y,74,28,9,Accent,true);labels[j].TextAlign=ContentAlignment.MiddleRight;
    }
    void OpenBus(){
        reason="";counter=0;stamp=signal=Environment.TickCount-1000;
        try{
            if(!File.Exists(Deploy.Data)||Deploy.Bound(Deploy.Config)==Guid.Empty){
                reason="尚未接入系统输出。请点击右上角「系统接入与卸载」。";
            }else{
                bus=new Bus(Deploy.Data);p=bus.Read();counter=bus.page.ReadInt32(84);
            }
        }catch(Exception e){reason=e.Message;}
        p[15]=0;match=false;Change(false);
        for(int i=0;i<modes.Length;i++){
            bool equal=true;for(int k=1;k<15;k++)if(Math.Abs(p[k]-Bus.Modes[i][k])>.001)equal=false;
            Lit(modes[i],equal);
        }
    }
    void Manage(){
        if(test||busy)return;
        busy=true;
        try{
            if(bus!=null){p[15]=0;match=false;Send();bus.Dispose();bus=null;}
            using(var panel=new Setup())panel.ShowDialog(this);
        }finally{busy=false;OpenBus();}
    }
    void Check(){
        try{
            using(var probe=new Probe()){
                double a=probe.Test(true),b=probe.Test(false),c=probe.Test(true);
                MessageBox.Show(String.Format("离线模块自检通过   /   48 kHz 双声道\n\n开启最大样本差  {0:F5}\n旁路最大样本差  {1:F5}\n重开最大样本差  {2:F5}\n\n本次无声自检仅检查内置模块。实际接入请播放音乐并查看系统回执。",a,b,c),"Front Row");
            }
        }catch(Exception e){MessageBox.Show(e.Message,"模块自检未通过");}
    }
    internal void Preset(int id){
        p=(float[])Bus.Modes[id].Clone();Change(false);
        for(int j=0;j<modes.Length;j++)Lit(modes[j],id==j);
    }
    internal void Toggle(){if(!busy){p[0]=p[0]>.5?0:1;p[15]=0;Change(false);}}
    void Change(bool manual=true){
        if(manual)foreach(var b in modes)Lit(b,false);
        for(int j=0;j<bars.Length;j++)if(bars[j]!=null){
            bars[j].Value=(int)Math.Round(p[j]*scale[j])-lo[j];
            labels[j].Text=scale[j]==10?p[j].ToString("+0.0;-0.0;0.0")+" dB":Math.Round(p[j]*100)+"%";
            bars[j].Enabled=!((p[7]<.5&&(j==8||j==10||j==11))||(p[14]<.5&&j==5));
        }
        bool fx=p[0]>.5f,mat=p[7]>.5f;
        smart.Text=p[14]>.5?"自适应  ·  开":"自适应  ·  关";Lit(smart,p[14]>.5);
        space.Text=mat?"9.1.6  ·  开":"9.1.6  ·  关";Lit(space,mat);
        matchBtn.Text=match?"旁路  ·  近似等响":"旁路  ·  原始电平";Lit(matchBtn,match);
        solo.Enabled=fx&&mat&&bus!=null;solo.SelectedIndex=(int)Math.Max(0,Math.Min(3,p[15]));
        power.Text=fx?"B    切到旁路":"B    开启现场";
        power.Enabled=bus!=null;
        Send();Poll();
    }
    internal void Send(){if(bus!=null)last=bus.Send(p,match);}
    static string Db(float x){return x<1e-6?"−∞":(20*Math.Log10(x)).ToString("0.0");}
    internal void Poll(){
        if(busy)return;
        int now=Environment.TickCount;
        if(p[15]>0&&unchecked(now-until)>=0){p[15]=0;Change(false);return;}
        bool ack=false,alive=false,active=false;
        Lit(power,false);state.ForeColor=Warm;meters.Text="未收到音频数据";
        if(bus==null){state.Text="未接入   /   调音预览";hint.Text=reason;return;}
        var m=bus.page;int k=m.ReadInt32(84);
        bool actual=m.ReadInt32(124)==1;
        if(counter!=k){
            counter=k;
            if(actual){stamp=now;if(m.ReadSingle(104)>.00008f)signal=now;}
        }
        alive=actual&&unchecked(now-stamp)<520;
        active=alive&&unchecked(now-signal)<700;
        if(!alive){
            state.Text="等待系统音频回执";
            hint.Text="播放音乐后若仍无回执，请核对选中的耳机、音频增强、宿主设备选择器和共享模式。";return;
        }
        ack=m.ReadInt32(80)==last&&Math.Abs(m.ReadSingle(96)-p[0])<.001;
        if(!ack){state.Text="正在等待开关生效";hint.Text="已提交设置，尚未收到音频端确认。";return;}
        bool fx=p[0]>.5;
        state.Text=active?(fx?"现场处理中   /   已确认":match?"旁路   /   已衰减对比":"旁路   /   原始信号"):"输出已连接   /   暂无信号";
        state.ForeColor=active?(fx?Accent:Cool):Sub;Lit(power,active&&fx);
        hint.Text=p[15]>0?"正在单独监听选中的空间通道，8 秒后恢复。":!active?"请确认音乐软件正在向这副耳机输出。":fx?"调音已送达音频进程。用 B 在同一段音乐中切换。":match?"旁路保留对比衰减。要恢复原始电平，请关闭近似等响。":"效果已退出信号路径，B 可重新开启。";
        meters.Text=String.Format("{0:0.#} kHz     输入 {1} dBFS     输出 {2} dBFS     差值 {3} dB     限幅 {4:0.0} dB     鼓点 {5:0}%",
            m.ReadInt32(92)/1000.0,Db(m.ReadSingle(104)),Db(m.ReadSingle(108)),Db(m.ReadSingle(100)),
            fx?-20*Math.Log10(Math.Max(1e-7,m.ReadSingle(112))):0,100*m.ReadSingle(116));
    }
    public bool PreFilterMessage(ref Message msg){
        if(msg.Msg==0x100&&msg.WParam.ToInt32()==(int)Keys.B&&Form.ActiveForm==this&&ModifierKeys==Keys.None){
            if((msg.LParam.ToInt64()&0x40000000)==0&&bus!=null)Toggle();
            return true;
        }
        return false;
    }
    protected override void WndProc(ref Message msg){
        if(msg.Msg==0x312&&msg.WParam.ToInt32()==204&&bus!=null){Toggle();return;}
        base.WndProc(ref msg);
    }
    [STAThread]static int Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1&&(args[0]=="--component-add"||args[0]=="--component-remove"))return Deploy.Helper(args[0]=="--component-add");
        bool created;
        using(var mutex=new System.Threading.Mutex(true,@"Local\FrontRow2SystemDesk",out created)){
            if(!created){MessageBox.Show("调音窗口已打开。可按 Ctrl + Alt + B 切换。","Front Row");return 0;}
            using(var desk=new Desk())Application.Run(desk);
        }
        return 0;
    }
}
