using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;

[assembly:AssemblyTitle("星稔 Live+ • Headphone Studio")]
[assembly:AssemblyVersion("3.1.0.0")]

internal sealed partial class Studio:Frame {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    readonly SceneClock clock;
    readonly bool test;
    internal Mix mix=new Mix();
    Mix[] slots={Mix.Preset(0),Mix.Preset(5)};
    int slot,selected,tab,bank,last,stamp,tipUntil,previous,offset;
    bool hot,old,connected,received,match;
    Mix savedV2;
    internal override float ScaleForFrame(){return Math.Max(.5f,Math.Min(ClientSize.Width/(float)W,ClientSize.Height/(float)H));}
    internal override bool HeaderArea(Point p){
        float f=ScaleForFrame(),x=(p.X-(ClientSize.Width-W*f)/2)/f,y=p.Y/f;
        return y<68 && (x<505||x>990||y<12||y>56);
    }
    void ReloadV2(){
        savedV2=null;
        try{
            var path=Path.ChangeExtension(Deploy.V2Dll,"bus");
            if(!File.Exists(path))return;
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var b=new BinaryReader(f)){
                if(f.Length!=4096||b.ReadInt32()!=0x324f5246)return;
                int ver=b.ReadInt32();if((ver&1)!=0)return;
                var c=Mix.Preset(5);
                for(int j=0;j<16;j++)c.p[j]=b.ReadSingle();
                f.Position=4;if(b.ReadInt32()!=ver)return;
                c.p[0]=1;c.Select(c.p[7]>.5f?3:0);
                if(c.Valid())savedV2=c;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void Personal(bool adaptive){
        ReloadV2();
        if(savedV2==null){Say("未读到二代的参数。仍可用经典预设，或载入已保存的 .fr3 文件。");return;}
        Change(PersonalMix(adaptive));
        Say(adaptive?"保留你的二代调音，加入神经修正与动态保护。":"已读取二代保存值。关闭三项新增自适应。");
    }
    Mix PersonalMix(bool adaptive){
        var v=savedV2.Copy();
        if(adaptive){v.ai=new float[]{.72f,1.30f,1.35f,0};v.p[14]=1;v.Put(13,v.p[13]-1.6f);}
        return v;
    }
    string device="",tip="";
    Bus bus; Probe probe;
    Reading now=new Reading(),spare=new Reading();
    float yaw;
    bool top;
    float[] scratch=new float[3840];
    uint seed=1247;
    bool Running {get{return received&&unchecked(Environment.TickCount-stamp)<420;}}
    bool Signal {get{return Running&&now.ack==last&&now.meter[2]>1e-6f;}}
    bool Preview {get{return probe!=null;}}
    const int W=1136,H=752;
    internal Studio(bool isolated=false):base(true){
        test=isolated;clock=new SceneClock(this,delegate{Safe(Tick);});StartMotion();
        AutoScaleMode=AutoScaleMode.None;
        DoubleBuffered=true;ResizeRedraw=true;KeyPreview=true;
        BackColor=Bg;ForeColor=White;Text="星稔 Live+ 3.1     ·     耳机空间调音台";
        StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(890,620);
        var room=Screen.FromPoint(Cursor.Position).WorkingArea;
        float scale;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
        scale=Math.Min(scale,Math.Min((room.Width-64f)/W,(room.Height-96f)/H));
        ClientSize=new Size((int)(W*scale),(int)(H*scale));
        Shown+=delegate{
            int yes=Appearance.Light?0:1;try{DwmSetWindowAttribute(Handle,20,ref yes,4);}catch(EntryPointNotFoundException){}
            if(!test){Attach();HotKey();}else ReloadV2();
            if(!test)clock.Start();
        };
        FormClosing+=delegate{
            CloseCinema();clock.Stop();FlushParam();if(hot)UnregisterHotKey(Handle,303);Detach();
        };
    }
    void HotKey(){
        if(hot){UnregisterHotKey(Handle,303);hot=false;}
        if(!test&&bus!=null&&!Preview)hot=RegisterHotKey(Handle,303,0x4003,(uint)Keys.B);
    }
    void Say(string s,int time=3700){
        tip=s;tipUntil=unchecked(Environment.TickCount+time);Invalidate();
    }
    void Safe(Action act){
        try{act();}catch(Exception e){Say(e.Message,8000);}
    }
    static bool Same(Mix a,Mix b){
        if(a.layout!=b.layout||a.mute!=b.mute)return false;
        for(int i=1;i<20;i++)if(a.Get(i)!=b.Get(i))return false;
        for(int i=0;i<16;i++)if(a.gains[i]!=b.gains[i])return false;
        return true;
    }
    int Bank(){
        for(int i=0;i<Mix.Banks.Length;i++){
            var c=Mix.Preset(i);c.p[0]=mix.p[0];
            if(Same(mix,c))return i;
        }
        if(savedV2!=null)for(int k=6;k<=7;k++){
            var c=PersonalMix(k==6);c.p[0]=mix.p[0];
            if(Same(mix,c))return k;
        }
        return -1;
    }
    void Attach(){
        ++revision;Detach();ReloadV2();old=false;device="尚未配置耳机";match=false;
        try{
            string path=Deploy.Config;
            Guid id=Deploy.Bound(path);
            if(id==Guid.Empty){id=Deploy.Previous(path);old=id!=Guid.Empty;}
            if(id==Guid.Empty)return;
            device="配置中的耳机未连接";
            try{
                var names=Wasapi.Devices();
                for(int i=1;i<names.Length;i++)if(Wasapi.DeviceId(i).IndexOf(id.ToString("B"),StringComparison.OrdinalIgnoreCase)>=0)device=names[i];
            }catch(Exception){device="已保存的输出";}
            if(old)return;
            if(!File.Exists(Deploy.Dll)||Deploy.Hash(File.ReadAllBytes(Deploy.Dll))!=Deploy.Hash(Deploy.Payload("effect")))throw new IOException("系统插件版本不一致，请检查系统接入。");
            bus=new Bus(Deploy.Data);
            mix=bus.Current();match=bus.page.ReadSingle(72)>.24f&&bus.page.ReadSingle(72)<.99999f;
            last=bus.page.ReadInt32(4);previous=bus.page.ReadInt32(84);
            slot=0;slots[0]=mix.Copy();bank=Bank();connected=true;
            if(bus.page.ReadInt32(136)!=0||(last&1)!=0)Send();
        }catch(Exception e){Detach();Say(e.Message,9000);}
        finally{Invalidate();}
    }
    void Detach(){
        if(bus!=null){
            try{if(mix.solo!=0){mix.solo=0;bus.Send(mix,match);}}
            finally{if(Preview){probe.Dispose();probe=null;}else bus.Dispose();bus=null;}
        }
        ResetDisplay();received=connected=false;now=new Reading();previous=0;last=0;
    }
    void SystemPage(){
        if(test)return;
        Detach();HotKey();clock.Stop();
        try{using(var dlg=new Setup())dlg.ShowDialog(this);}
        finally{Attach();HotKey();clock.Start();}
    }
    void Demo(){
        if(Preview){
            Detach();match=false;Say("已结束无声自检，测试参数未写入系统。");
            if(!test){Attach();HotKey();}return;
        }
        if(connected){Say("已连接系统。请在常用播放器中播放音乐，观察真实回执。");return;}
        probe=new Probe();bus=probe.bus;Send();Say("独立插件正在处理测试信号。无声音输出，不影响当前系统。");
    }
    void Pulse(){
        // Diagnostic sweeps and gated noise are discarded. The UI only reads DLL telemetry.
        for(int i=0;i<scratch.Length;i+=2){
            double t=(offset++%480000)/48000.0;
            seed=unchecked(1664525*seed+1013904223);
            double noise=(seed/4294967296.0-.5)*(.06+.18*Math.Exp(-12*(t%.73)));
            double x=.38*Math.Sin(442*t)*Math.Exp(-9*(t%.53))+.115*Math.Sin(t*(2000+590*t))+.075*Math.Cos(t*(4600+870*t));
            scratch[i]=(float)(x+noise);scratch[i+1]=(float)(x-.61*noise+.05*Math.Sin(t*6376));
        }
        probe.Run(scratch,scratch.Length/2);
    }
    long lastSelf=-100;
    void Tick(){
        if(mix.solo!=0&&unchecked(Environment.TickCount-mix.until)>=0){mix.solo=0;Send();}
        if(tip!=""&&unchecked(Environment.TickCount-tipUntil)>=0){tip="";Invalidate();}
        FlushParam();
        long ms=elapsed.ElapsedMilliseconds;
        bool visible=WindowState!=FormWindowState.Minimized;
        if(bus!=null){
            if(!test&&connected&&ms>=nextConfig){
                nextConfig=ms+7000;
                if(!File.Exists(Deploy.Data)||Deploy.Bound(Deploy.Config)==Guid.Empty){Attach();HotKey();return;}
            }
            if(Preview&&visible&&(test||ms-lastSelf>=36)){Pulse();lastSelf=ms;}
            if(spare.Read(bus)&&spare.count!=previous&&(Preview||spare.audio)){
                previous=spare.count;var tmp=now;now=spare;spare=tmp;
                received=true;stamp=Environment.TickCount;
            }else if(!Running&&received){received=false;Invalidate();}
        }
        if(!visible){clock.Interval=240;return;}
        Animate();
        if(cinema!=null){cinema.Step();return;}
        if(bus!=null||motion)Invalidate();
    }
    void Send(){
        if(mix.p[0]==0){mix.solo=0;mix.p[15]=0;}
        ++revision;
        if(bus!=null)last=bus.Send(mix,match);
        Invalidate();
    }
    void Switch(){
        Trigger(885,34);
        if(bus==null){Say("还未连接三代。请先「系统接入」，或用无声自检验证开关。");return;}
        mix.p[0]=mix.p[0]>0?0:1;Send();
        Say(mix.p[0]==0?(match?"已请求补偿旁路，原声按估算衰减。":"已请求原声旁路，等待音频回执。"):"已请求开启。底栏显示音频回执。",1800);
    }
    void Change(Mix other){
        sweep=0;other.p[0]=mix.p[0];mix=other;bank=Bank();Send();
    }
    void Slot(int k){
        if(k==slot)return;
        slots[slot]=mix.Copy();slot=k;Change(slots[k].Copy());
    }
    void Profile(bool save){
        using(FileDialog f=save?(FileDialog)new SaveFileDialog():new OpenFileDialog()){
            f.Filter="星稔 Live+ 预设|*.fr3";f.DefaultExt="fr3";
            if(save)f.FileName=bank<0?"我的耳机":Mix.Banks[bank];
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            if(save){File.WriteAllText(f.FileName,mix.Encode());Say("已保存参数、声位电平与静音状态。");}
            else{
                if(new FileInfo(f.FileName).Length>8192)throw new InvalidDataException("配置文件过大。");
                var m=Mix.Decode(File.ReadAllText(f.FileName));Change(m);Say("预设已载入。保留了当前旁路状态。");
            }
        }
    }
    void Info(){
        MessageBox.Show(this,
            "星稔 Live+ 3.1    ·    "+(arena!=null?"Direct3D 11  /  "+arena.adapter:graphicsError==""?"初始化画面中":"兼容绘制  /  "+graphicsError)+"\n\n"+
            "F11 打开全屏声场，Esc 或 F11 返回。全屏按空格暂停运镜，拖动查看，滚轮缩放，双击恢复自动运镜。F3 可减少动效。\n\n"+
            "使用系统接入选择耳机。二代已经运行时，只需接入同一输出。请不要同时使用两个面板修改配置。\n\n"+
            "B 切换旁路。仅在回执显示「处理生效」或「原声已回传」时确认链路。补偿只粗略衰减原声，严格对照请用单独的盲听工具。\n\n"+
            "点击声位编辑，空格展开沉浸视图，拖动背景旋转与俯仰，滚轮缩放，双击复位。声位代表双声道派生的虚拟发送。静音不影响直达声，独听暂时移除直达声，8 秒后恢复。独听时切勿调高音量。\n\n"+
            "A 和 B 是临时参数槽。每次启动时 B 槽为经典。「我的二代」从本机读取上次调音，「现场+」为它加入三项自适应。点击预设会重置该槽的声位和调音。悬停参数行用滚轮调整，Shift 微调，双击恢复近场默认。F2 切换黑白，F3 切换动效。关闭窗口后系统保留最后一次参数。\n\n"+
            "网络使用最近的频带能量与空间比例，每 50 毫秒本地推理。拖到零单独关闭网络。快速动态另外控制瞬态、密度和空间避让。","星稔 Live+   ·   使用提示",MessageBoxButtons.OK,MessageBoxIcon.Information);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312&&m.WParam.ToInt32()==303){Safe(Switch);return;}
        base.WndProc(ref m);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys k){
        if(k==Keys.F11){
            if((msg.LParam.ToInt64()&0x40000000)==0)Safe(OpenCinema);
            return true;
        }
        if(k==Keys.Space||k==Keys.F2||k==Keys.F3||k==Keys.B||k==Keys.F1||k==Keys.D1||k==Keys.D2||k==Keys.D3||k==Keys.Escape){
            if((msg.LParam.ToInt64()&0x40000000)==0)Safe(delegate{
                if(k==Keys.B)Switch();
                else if(k==Keys.F1)Info();
                else if(k==Keys.Space){immersive=!immersive;sweep=0;Invalidate();}
                else if(k==Keys.F2)Theme();
                else if(k==Keys.F3){motion=!motion;Say(motion?"已开启动效":"已减少动效");}
                else if(k==Keys.Escape){immersive=false;mix.solo=0;Send();}
                else{immersive=false;tab=(int)k-(int)Keys.D1;Invalidate();}
            });return true;
        }
        return base.ProcessCmdKey(ref msg,k);
    }
    [STAThread]static int Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==1&&args[0]=="--component-add")return Deploy.Helper(true);
        if(args.Length==1&&args[0]=="--component-remove")return Deploy.Helper(false);
        bool theater=args.Length==1&&String.Equals(args[0],"--stage",StringComparison.OrdinalIgnoreCase);
        bool created;
        using(var guard=new System.Threading.Mutex(true,@"Local\XingrenLivePlusStudio",out created)){
            if(!created){MessageBox.Show("调音台已经打开。可用 Alt + Tab 切换。","星稔 Live+");return 0;}
            using(var studio=new Studio()){
                if(theater)studio.Shown+=delegate{studio.BeginInvoke((Action)delegate{studio.Safe(studio.OpenCinema);});};
                Application.Run(studio);
            }
        }
        return 0;
    }
}
