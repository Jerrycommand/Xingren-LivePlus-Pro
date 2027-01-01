using System;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using System.Drawing;
internal sealed class Setup:Window {
    readonly ComboBox devices;
    Label state,note,one,detail;Button step1,step2;bool waiting;
    internal static string Saved=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XingrenLive","Backup");
    internal Setup():base("星稔 Live+ Pro G4   ·   系统接入",702,548){
        L("系统接入",66,15,145,40,16,Paper,true);
        state=L("",214,18,415,36,10,Cool,true);state.TextAlign=ContentAlignment.MiddleRight;
        Line(70,646);
        one=L("安装音频宿主",28,87,368,36,13,Paper,true);
        step1=B("安装原版宿主",491,87,181,36,delegate{Guard(Install);},true);
        detail=L("",28,128,646,54,9.6f,Sub);
        Line(197,646);
        L("耳机输出",28,213,315,34,13,Paper,true);
        step2=B("宿主设备选择器",491,212,181,36,delegate{Guard(Selector);});
        devices=Box(28,266,383);devices.DropDownWidth=590;
        B("刷新",422,263,77,34,delegate{Guard(RefreshList);});
        B("接入此耳机",511,263,161,34,delegate{Guard(Connect);},true);
        L("请在 Windows 选择同一双声道耳机，使用共享模式并保留设备音频增强。",28,305,646,31,9.5f,Sub);
        note=L("",28,341,646,65,10,Warm);
        Line(415,646);
        B("移除 G4",28,433,144,36,delegate{Guard(Remove);});
        B("卸载宿主",182,433,129,36,delegate{Guard(Uninstall);});
        B("导出宿主与源码",321,433,178,36,delegate{Guard(Export);});
        B("返回调音",511,433,161,36,Close);
        L("按 B 可临时切换原声。关闭调音台后，系统继续使用最后的设置。\n双耳数据由 Bill Gardner 和 Keith Martin 提供，MIT Media Laboratory，1994。",28,479,646,54,9,Sub);
        Guard(RefreshList);
        FormClosing+=delegate(object s,FormClosingEventArgs a){if(waiting)a.Cancel=true;};
        Shown+=delegate{Fit();};EndLayout();
    }
    void Guard(Action fn){
        try{fn();}catch(Exception e){note.Text=e.Message;Help.SetToolTip(note,note.Text);}
    }
    static bool Ok(string s){return MessageBox.Show(s,"星稔 Live+ Pro G4",MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)==DialogResult.OK;}
    void RefreshList(){
        devices.Items.Clear();
        string[] names=Wasapi.Devices();Guid active=Deploy.Bound(Deploy.Config);
        bool old=active==Guid.Empty&&Deploy.Previous(Deploy.Config)!=Guid.Empty;
        if(old)active=Deploy.Previous(Deploy.Config);
        devices.Items.Add("请选择实际的耳机输出");devices.SelectedIndex=0;
        for(int i=1;i<names.Length;i++){
            devices.Items.Add(names[i]);if(Key(i)==active)devices.SelectedIndex=i;
        }
        bool found=Deploy.Host("EqualizerAPO.dll")!=null;
        state.Text=found?(active==Guid.Empty?"已找到宿主   ·   等待接入":"已配置 G4   ·   请在底栏确认信号"):"尚未安装宿主";
        step1.Enabled=step1.Visible=!found;
        step2.Enabled=found;
        one.Text=found?"Equalizer APO 已就绪":"安装音频宿主";
        detail.Text=found?"可以直接使用已安装的宿主。切换到 G4 时会备份配置并保留其他处理。\n如需更换耳机，请先在宿主设备选择器中确认播放设备。":"内含 Equalizer APO 1.4.2 x64。安装会更改全机音频进程保护设置，需要管理员权限。\n只勾选耳机播放设备，录音设备保持原状。安装可能中断声音或要求重启。";
        if(old&&found){
            state.Text="已识别旧版   ·   可切换到 G4";
            note.Text=devices.SelectedIndex==0?"未找到原耳机。请先连接原耳机，或选择另一副已启用宿主的耳机。":"已选中旧版输出。请确认它连接的是耳机，先调低音量。\n接入后暂停旧版，点击「移除 G4」可恢复原配置。";
            return;
        }
        note.Text=!found?"请先阅读安装提示，再运行内置的官方向导。完成后点「刷新」。":
          active==Guid.Empty?"在设备选择器中确认耳机启用，再选中同一输出。此操作不改变 Windows 默认设备。":
          "已写入配置。播放音乐后返回调音页，只有音频进程收到信号才会显示生效。";
    }
    Guid Key(int i){string id=Wasapi.DeviceId(i);return new Guid(id.Substring(id.LastIndexOf('{')));}
    void Export(){
        using(var f=new FolderBrowserDialog{Description="选择导出位置，包含原版安装程序、源码及许可证"}){
            if(f.ShowDialog()==DialogResult.OK){string d=Deploy.Export(f.SelectedPath);note.Text="已导出到 "+d;Help.SetToolTip(note,d);}
        }
    }
    void Wait(Process proc){
        waiting=true;Enabled=false;
        try{using(proc)while(!proc.WaitForExit(80))Application.DoEvents();}
        finally{waiting=false;Enabled=true;RefreshList();}
    }
    void Install(){
        if(!Ok("将打开原版 Equalizer APO 1.4.2 安装向导（未签名，已核对内嵌包）。\n\n官方宿主会为全机设置 DisableProtectedAudioDG，影响音频进程保护。安装后即使只绑定一副耳机，这项改动仍是全机范围。若不接受请取消。\n\n只在设备选择器中选择耳机。可能短暂断音或需要重启，请先保存其他工作。"))return;
        string dir=Deploy.Export(Path.GetTempPath());
        try{Wait(Deploy.Launch(Path.Combine(dir,Deploy.Setup),"",true));}
        finally{
            try{foreach(string name in new[]{Deploy.Setup,Deploy.Source,"GPL-2.txt","说明.md"})File.Delete(Path.Combine(dir,name));Directory.Delete(dir);}catch(IOException){}
        }
    }
    void Selector(){
        var path=Deploy.Host("DeviceSelector.exe");if(path==null)throw new IOException("此宿主没有设备选择器，请先核对宿主版本。");
        Wait(Deploy.Launch(path,"",true));
    }
    void Helper(string arg){
        using(var proc=Deploy.Launch(Application.ExecutablePath,arg,true)){
            proc.WaitForExit();if(proc.ExitCode!=0)throw new IOException("系统组件操作未完成。可在关闭占用程序或重启后重试。");
        }
    }
    void Connect(){
        int k=devices.SelectedIndex;
        if(k<1)throw new IOException("请先选择耳机。");
        Guid id=Key(k);
        if(Deploy.Host("EqualizerAPO.dll")==null||!File.Exists(Deploy.Config))throw new IOException("请先完成宿主安装。");
        using(var output=new Wasapi(k)){}
        var cfg=Deploy.Config;
        Deploy.Edit(File.ReadAllBytes(cfg),id,Deploy.Dll);
        if(!Ok("请确认这是耳机的双声道输出\n\n"+devices.Text+"\n"+id.ToString("B")+"\n\n将备份宿主配置并只接入所选输出。已有旧版会暂停，移除 G4 时恢复。其他自定义处理仍会叠加。需要管理员确认。\n\n首次接入时，尝试沿用 Pro 或 v4 的调音与响度设置。默认第三代，第四代实验网络需手动选择。请先调低系统音量。"))return;
        if(!File.Exists(Deploy.Dll)||!File.Exists(Deploy.Data)||Deploy.Hash(File.ReadAllBytes(Deploy.Dll))!=Deploy.Hash(Deploy.Payload("effect")))Helper("--component-add");
        Deploy.Route(cfg,id,Deploy.Dll,Saved);
        RefreshList();Close();
    }
    void Remove(){
        if(!Ok("将移除 G4 插件，恢复切换前的旧版配置。保留宿主与备份。"))return;
        string cfg=Deploy.Config;
        if(File.Exists(cfg))Deploy.Route(cfg,Guid.Empty,Deploy.Dll,Saved);
        if(Directory.Exists(Deploy.Root))Helper("--component-remove");
        RefreshList();note.Text="已移除 G4。之前暂停的旧版配置已恢复。";
    }
    void Uninstall(){
        if(File.Exists(Deploy.Dll)||Deploy.Bound(Deploy.Config)!=Guid.Empty)throw new IOException("请先移除 G4。");
        if(Deploy.Previous(Deploy.Config)!=Guid.Empty)throw new IOException("旧版仍在使用宿主，请先通过旧版面板处理。");
        var path=Deploy.Host("Uninstall.exe");
        if(path==null)throw new IOException("未找到卸载程序。可在 Windows 的已安装应用中检查。");
        if(Ok("宿主可能同时被其他音效使用。确定要启动原版卸载向导吗？请先备份需要保留的配置。"))Wait(Deploy.Launch(path,"",true));
    }
}

internal sealed class QuickGuide:Window {
    internal QuickGuide(string renderer,bool connected,bool preview):base("星稔 Live+ Pro G4   ·   使用帮助",734,566){
        L("使用帮助",67,14,174,41,16,Paper,true);
        var header=L("星稔 Live+    /    PRO G4 实验版",307,18,346,34,10,Sub);
        header.TextAlign=ContentAlignment.MiddleRight;
        Line(70,678);
        L("确认音效已生效",28,82,641,37,13,Paper,true);
        L(preview?"目前为无声自检。左下角波形键可退出，测试参数不会发送到系统。":
            connected?"播放音乐后观察左下角。出现「处理生效」或「原声已回传」即可确认。":
            "点击顶部耳机，选择已启用宿主的耳机输出。左下角波形键可先做无声自检。",28,120,678,29,10,Sub);
        L("Tab 切换焦点，方向键微调，回车确认。双击参数可复位，Esc 结束独听。",28,148,678,27,10,Sub);
        Line(190,678);
        L("调音与对比",28,203,316,37,12,Paper,true);
        L("舞台与视角",382,203,324,37,12,Paper,true);
        AddRow(28,250,"B","切换处理和原声");
        AddRow(28,287,"顶部 A / B","对比两套调音与网络");
        AddRow(28,324,"Ctrl + S / O","导出或载入预设");
        AddRow(28,361,"滚轮","调节参数，按 Shift 微调");
        AddRow(28,398,"Ctrl + Z / Y","撤销或重做调音");
        AddRow(28,435,"1 / 2 / 3 / 4","调音、智能、声位、监听");
        AddRow(382,250,"F11","进出全屏声场");
        AddRow(382,287,"拖动 / 滚轮","旋转或缩放，点音响调声位");
        AddRow(382,324,"Ctrl + M","切换迷你控制器");
        AddRow(382,361,"空格","切换聆听，全屏暂停运镜");
        AddRow(382,398,"F4","打开原生数值调音面板");
        AddRow(382,435,"F2 / F3","切换深浅色或减少动效");
        Line(483,678);
        L("第四代为实验模型。动态读数均为声学代理，无法识别人的情绪。\n"+renderer,28,494,498,50,9,Sub);
        var done=B("知道了",551,502,154,36,Close,true);AcceptButton=done;CancelButton=done;
        Shown+=delegate{Fit();};EndLayout();
    }
    void AddRow(int x,int y,string key,string caption){
        L(key,x,y,105,30,9.8f,Paper,true);
        L(caption,x+109,y,219,30,9.6f,Sub);
    }
}

