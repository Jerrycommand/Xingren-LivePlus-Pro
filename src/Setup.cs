using System;
using System.Windows.Forms;
using System.IO;
using System.Diagnostics;
using System.Drawing;
internal sealed class Setup:Window {
    readonly ComboBox devices;
    Label state,note,one,detail;Button step1,step2;bool waiting;
    internal static string Saved=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XingrenLive","Backup");
    internal Setup():base("星稔 Live+    /    系统接入",676,522){
        L("系统接入",66,15,141,40,17,Paper,true);
        state=L("",205,19,394,34,10,Cool,true);state.TextAlign=ContentAlignment.MiddleRight;
        Line(69,620);
        one=L("01   安装音频宿主",28,82,300,34,12,Paper,true);
        step1=B("安装原版宿主",471,81,177,35,delegate{Guard(Install);},true);
        detail=L("内含 Equalizer APO 1.4.2 x64。原版向导要求管理员权限，可能中断声音或要求重启。\n它会修改全机音频进程保护设置。请只勾选耳机播放设备，录音设备保持原状。",28,120,620,52,9,Sub);
        L("02   选择同一副耳机",28,180,295,34,12,Paper,true);
        step2=B("宿主设备选择器",471,180,177,35,delegate{Guard(Selector);});
        devices=Box(28,223,370);devices.DropDownWidth=510;
        B("刷新",410,221,68,33,delegate{Guard(RefreshList);});
        B("接入此耳机",487,221,161,33,delegate{Guard(Connect);},true);
        L("支持双声道共享模式。请确认耳机已连接并选为 Windows 输出，保留设备音频增强。",28,260,620,29,9,Sub);
        note=L("",28,293,620,68,10,Warm);
        Line(369,620);
        B("移除本效果器",28,384,144,35,delegate{Guard(Remove);});
        B("卸载宿主",181,384,132,35,delegate{Guard(Uninstall);});
        B("导出宿主与源码",323,384,160,35,delegate{Guard(Export);});
        B("返回调音",493,384,155,35,Close);
        L("安装后系统会保留上次设置。只想临时恢复原声时，请用 B 旁路。\n双耳测量数据由 Bill Gardner 与 Keith Martin 提供，MIT Media Laboratory，1994。",28,434,620,64,9,Sub);
        Guard(RefreshList);
        FormClosing+=delegate(object s,FormClosingEventArgs a){if(waiting)a.Cancel=true;};
        Shown+=delegate{Fit();};EndLayout();
    }
    void Guard(Action fn){
        try{fn();}catch(Exception e){note.Text=e.Message;Help.SetToolTip(note,note.Text);}
    }
    static bool Ok(string s){return MessageBox.Show(s,"星稔 Live+",MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)==DialogResult.OK;}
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
        state.Text=found?(active==Guid.Empty?"已找到宿主   /   等待接入":"已有配置   /   回调请看调音页"):"尚未安装宿主";
        step1.Enabled=step1.Visible=!found;
        step2.Enabled=found;
        one.Text=found?"01   已找到 Equalizer APO":"01   安装音频宿主";
        if(found)detail.Text="已有宿主可直接复用，接入时保留其他处理。\n如需更换耳机，请在宿主设备选择器中检查播放设备。";
        if(old&&found){
            state.Text="二代已配置   /   可原位切换";
            note.Text=devices.SelectedIndex==0?"二代耳机未连接。请先连接原耳机，或选择已启用宿主的其他耳机。":"可直接接入选中耳机。二代设置会保留，移除三代时自动恢复二代配置。";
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
        if(!Ok("请确认这是耳机的双声道输出\n\n"+devices.Text+"\n"+id.ToString("B")+"\n\n将备份宿主配置并只接入所选输出。已有二代会暂停，移除三代时恢复。其他自定义处理仍会叠加。需要管理员确认。"))return;
        if(!File.Exists(Deploy.Dll)||!File.Exists(Deploy.Data)||Deploy.Hash(File.ReadAllBytes(Deploy.Dll))!=Deploy.Hash(Deploy.Payload("effect")))Helper("--component-add");
        Deploy.Route(cfg,id,Deploy.Dll,Saved);
        RefreshList();Close();
    }
    void Remove(){
        if(!Ok("将移除三代插件，恢复由三代暂停的二代配置。保留宿主与备份。"))return;
        string cfg=Deploy.Config;
        if(File.Exists(cfg))Deploy.Route(cfg,Guid.Empty,Deploy.Dll,Saved);
        if(Directory.Exists(Deploy.Root))Helper("--component-remove");
        RefreshList();note.Text="已移除三代。原有二代配置如有则已恢复。";
    }
    void Uninstall(){
        if(File.Exists(Deploy.Dll)||Deploy.Bound(Deploy.Config)!=Guid.Empty)throw new IOException("请先移除本效果器。");
        if(Deploy.Previous(Deploy.Config)!=Guid.Empty)throw new IOException("二代仍在使用宿主，请先通过二代面板处理。");
        var path=Deploy.Host("Uninstall.exe");
        if(path==null)throw new IOException("未找到卸载程序。可在 Windows 的已安装应用中检查。");
        if(Ok("宿主可能同时被其他音效使用。确定要启动原版卸载向导吗？请先备份需要保留的配置。"))Wait(Deploy.Launch(path,"",true));
    }
}
