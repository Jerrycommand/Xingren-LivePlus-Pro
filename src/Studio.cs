using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Collections.Generic;

[assembly:AssemblyTitle("星稔 Live+ Pro G4 • Headphone Studio")]
[assembly:AssemblyVersion("5.1.0.0")]
[assembly:AssemblyFileVersion("5.1.0.0")]

internal sealed partial class Studio:Frame {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attr,ref int value,int size);
    readonly SceneClock clock;
    readonly bool test;
    internal Mix mix=new Mix();
    Mix[] slots={Mix.Preset(0),Mix.Preset(5)};
    int slot,selected,tab,bank,last,stamp,tipUntil,previous,offset;
    bool hot,old,connected,received,match=true;
    float levelTrim;
    int network=3;
    float expression=1;
    readonly int[] nets={3,3};
    readonly float[] amounts={1,1};
    void Remember(int index){nets[index]=network;amounts[index]=expression;slots[index]=mix.Copy();}
    void SelectNetwork(int n){
        network=n;
        if(n>0&&mix.ai[0]<=0){mix.ai[0]=1;bank=Bank();}
        Send();Say(n==4?"第四代实验模型   ·   八项读数均为声学代理，不判断人的情绪":n==3?"第三代   ·   结合过去一秒的音乐变化":n==2?"第二代   ·   跟随乐句、主唱与鼓点":n==1?"第一代   ·   六项音色校正":"神经网络已关闭，保留手动调音与快速动态");
    }
    Mix savedV2;
    internal override float ScaleForFrame(){return Math.Max(.5f,Math.Min(ClientSize.Width/(float)ViewW,ClientSize.Height/(float)ViewH));}
    internal override bool HeaderArea(Point p){
        if(compact)return p.Y<56*ScaleForFrame()&&p.X<185*ScaleForFrame();
        float f=ScaleForFrame(),x=(p.X-(ClientSize.Width-W*f)/2)/f,y=p.Y/f;
        y-=(ClientSize.Height-H*f)/2/f;
        return y<72 && (x<185||x>1055||y<10||y>62);
    }
    void ReloadV2(){savedV2=ReadV2();}
    internal static Mix ReadV2(){
        try{
            var path=Path.ChangeExtension(Deploy.V2Dll,"bus");
            if(!File.Exists(path))return null;
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var b=new BinaryReader(f)){
                if(f.Length!=4096||b.ReadInt32()!=0x324f5246)return null;
                int ver=b.ReadInt32();if((ver&1)!=0)return null;
                var c=Mix.Preset(5);
                for(int j=0;j<16;j++)c.p[j]=b.ReadSingle();
                f.Position=4;if(b.ReadInt32()!=ver)return null;
                c.p[0]=1;c.Select(c.p[7]>.5f?3:0);
                if(c.Valid())return c;
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return null;
    }
    void Personal(bool adaptive){
        ReloadV2();
        if(savedV2==null){Say("未读到二代的参数。仍可用经典预设，或载入已保存的 .fr3 文件。");return;}
        Change(PersonalMix(adaptive));
        Say(adaptive?"以你的二代参数为底，增加近场聚焦与动态保护。":"轻调二代参数，保留个人音色。");
    }
    Mix PersonalMix(bool adaptive){return BlendPersonal(savedV2,adaptive);}
    static Mix BlendPersonal(Mix previous,bool adaptive){
        var v=previous.Copy();
        var target=Mix.Preset(adaptive?0:5);
        float w=adaptive?.48f:.21f; // derive from the original copy on every load; never cumulatively blend
        for(int k=1;k<=13;k++)if(k!=7)v.Put(k,v.p[k]+w*(target.p[k]-v.p[k]));
        v.ai=adaptive?new float[]{1.12f,1.24f,1.28f,0}:new float[]{.58f,1.05f,.91f,0};
        v.Put(13,v.p[13]-(adaptive?.94f:.54f));
        v.p[14]=1;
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
    const int W=1200,H=780;
    internal Studio(bool isolated=false):base(true){
        test=isolated;immersive=true;expansion=1;clock=new SceneClock(this,delegate{Safe(Tick);});StartMotion();
        AutoScaleMode=AutoScaleMode.None;
        DoubleBuffered=true;ResizeRedraw=true;KeyPreview=true;
        BackColor=Bg;ForeColor=White;Text="星稔 Live+ Pro G4    ·    耳机调音台（实验版）";
        StartPosition=FormStartPosition.CenterScreen;
        MinimumSize=new Size(960,624);
        var room=Screen.FromPoint(Cursor.Position).WorkingArea;
        float scale;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))scale=g.DpiX/96f;
        scale=Math.Min(scale,Math.Min((room.Width-64f)/W,(room.Height-96f)/H));
        ClientSize=new Size((int)(W*scale),(int)(H*scale));
        Shown+=delegate{
            int yes=Appearance.Light?0:1;try{DwmSetWindowAttribute(Handle,20,ref yes,4);}catch(EntryPointNotFoundException){}
            if(!test){Attach();HotKey();}else ReloadV2();
            ResetHistory();if(!test)clock.Start();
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
        ++revision;Detach();ReloadV2();old=false;device="尚未配置耳机";match=true;levelTrim=0;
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
            if(old){
                var saved=Deploy.ImportPrevious();
                if(saved!=null){mix=saved;slot=0;Remember(0);bank=Bank();}
                return;
            }
            if(!File.Exists(Deploy.Dll)||Deploy.Hash(File.ReadAllBytes(Deploy.Dll))!=Deploy.Hash(Deploy.Payload("effect")))throw new IOException("系统插件版本不一致，请检查系统接入。");
            bus=new Bus(Deploy.Data);
            mix=bus.Current();match=bus.page.ReadInt32(3756)!=1;levelTrim=bus.page.ReadSingle(3760);
            if(!(levelTrim>=-12&&levelTrim<=0))levelTrim=0;
            int choice=bus.page.ReadInt32(3768);
            network=choice==-1?0:choice>=1&&choice<=4?choice:3;
            expression=bus.page.ReadSingle(3772);
            if(choice==0||!(expression>=0&&expression<=1.5f))expression=1;
            last=bus.page.ReadInt32(4);previous=bus.page.ReadInt32(84);
            slot=0;Remember(0);bank=Bank();connected=true;
            if(bus.page.ReadInt32(136)!=0||(last&1)!=0)Send();
        }catch(Exception e){Detach();Say(e.Message,9000);}
        finally{ResetHistory();Invalidate();}
    }
    void Detach(){
        if(bus!=null){
            try{if(mix.solo!=0){mix.solo=0;bus.Send(mix,match,levelTrim,network,expression);}}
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
            Detach();match=true;Say("已结束无声自检，测试参数未写入系统。");
            if(!test){Attach();HotKey();}return;
        }
        if(connected){Say("已连接系统。请在常用播放器中播放音乐，观察真实回执。");return;}
        probe=new Probe();bus=probe.bus;ResetHistory();Send();Say("独立插件正在处理测试信号。无声音输出，不影响当前系统。");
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
        RecordHistory();
        if(mix.p[0]==0){mix.solo=0;mix.p[15]=0;}
        ++revision;
        if(bus!=null)last=bus.Send(mix,match,levelTrim,network,expression);
        Invalidate();
    }
    void Switch(){
        Trigger(968,35);
        if(bus==null){Say("尚未接入 G4。请先「系统接入」，或用无声自检验证开关。");return;}
        mix.p[0]=mix.p[0]>0?0:1;Send();
        Say(mix.p[0]==0?"已请求原声旁路，等待音频回执。":"已请求开启。底栏显示音频回执。",1800);
    }
    void Change(Mix other){
        sweep=0;other.p[0]=mix.p[0];mix=other;bank=Bank();Send();
    }
    void Slot(int k){
        if(k==slot)return;
        Remember(slot);slot=k;network=nets[k];expression=amounts[k];Change(slots[k].Copy());
    }
    static string PresetFilename(int id){return Mix.Title(id)+".fr3";}
    static FileDialog Picker(bool save,int preset){
        FileDialog f=save?(FileDialog)new SaveFileDialog():new OpenFileDialog();
        f.Title=save?"导出预设":"载入预设";
        f.Filter=save?"Pro 预设，第四代需使用 G4 打开|*.xrp|兼容旧版，只保存调音|*.fr3":"星稔 Live+ 预设|*.xrp;*.fr3";f.DefaultExt="";
        f.AddExtension=true;f.RestoreDirectory=true;
        if(save)f.FileName=Mix.Title(preset);
        return f;
    }
    void Profile(bool save){
        FlushParam();
        using(FileDialog f=Picker(save,bank)){
            if(f.ShowDialog(this)!=DialogResult.OK)return;
            if(save){
                string ext=Path.GetExtension(f.FileName).ToLowerInvariant();
                if(ext==".fr3")mix.Export(f.FileName);
                else if(ext==".xrp")WritePro(f.FileName);
                else throw new InvalidDataException("请选择 .xrp 或 .fr3 文件名");
                Say("已保存并复核  "+Path.GetFileName(f.FileName));
            }else LoadSound(f.FileName);
        }
    }
    void Info(){
        string renderer=arena!=null?"Direct3D 11   ·   "+arena.adapter:graphicsError==""?"初始化画面中":"兼容绘制   ·   "+graphicsError;
        using(var help=new QuickGuide(renderer,connected,Preview))help.ShowDialog(this);
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x312&&m.WParam.ToInt32()==303){Safe(Switch);return;}
        base.WndProc(ref m);
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys k){
        if(ProKey(k,(msg.LParam.ToInt64()&0x40000000)!=0))return true;
        if(k==(Keys.Control|Keys.S)||k==(Keys.Control|Keys.O)){
            if((msg.LParam.ToInt64()&0x40000000)==0)Safe(delegate{Profile(k==(Keys.Control|Keys.S));});
            return true;
        }
        if(k==Keys.F11){
            if((msg.LParam.ToInt64()&0x40000000)==0)Safe(OpenCinema);
            return true;
        }
        if(k==Keys.Space||k==Keys.F2||k==Keys.F3||k==Keys.B||k==Keys.F1||k==Keys.D1||k==Keys.D2||k==Keys.D3||k==Keys.D4||k==Keys.Escape){
            if((msg.LParam.ToInt64()&0x40000000)==0)Safe(delegate{
                if(k==Keys.B)Switch();
                else if(k==Keys.F1)Info();
                else if(k==Keys.Space){Navigate(-1);}
                else if(k==Keys.F2)Theme();
                else if(k==Keys.F3){ReduceMotion(motion);Say(motion?"已开启动效":"已减少动效");}
                else if(k==Keys.Escape){if(mix.solo!=0){mix.solo=0;Send();}else Navigate(-1);}
                else{Navigate((int)k-(int)Keys.D1);}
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
            if(!created){MessageBox.Show("已有调音台打开。请用 Alt + Tab 切换。请先关闭旧版控制台再打开 G4，系统音效会保留。","星稔 Live+ Pro G4");return 0;}
            using(var studio=new Studio()){
                if(theater)studio.Shown+=delegate{studio.BeginInvoke((Action)delegate{studio.Safe(studio.OpenCinema);});};
                Application.Run(studio);
            }
        }
        return 0;
    }
}
