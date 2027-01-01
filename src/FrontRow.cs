using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;
[assembly:AssemblyTitle("Front Row • Headphone Player")]
[assembly:AssemblyVersion("1.0.0.0")]

internal sealed class FrontRow:Window
{
    readonly Timer tick=new Timer{Interval=100};
    internal StreamPlayer player;
    readonly bool mute;
    string[] queue=new string[0];
    int track;
    bool busy,fx=true,extra;
    internal Label status,now,count,elapsed,total,mode,meters,lowNumber,punchNumber,roomNumber,masterNumber;
    internal Button play,switchFx,next,previous,load,reset,bufferMode;
    internal ComboBox devices,songs;
    internal RangeBar progress,low,punch,room,master;
    const string Welcome="选择耳机输出，再打开音乐。支持拖入多个本地文件。";
    internal FrontRow(bool silent):base("Front Row    /    耳机现场",732,562)
    {
        mute=silent;
        L("FRONT ROW",28,18,172,38,17,Paper,true);
        L("耳机现场",200,24,125,30,11,Accent,true);
        load=B("打开音乐    Ctrl+O",522,20,182,38,Choose,true);
        Line(74,676);
        count=L("播放队列",28,86,110,32,9,Sub);
        songs=Box(144,89,560);
        songs.SelectionChangeCommitted+=delegate{if(!busy&&songs.SelectedIndex>=0)StartTrack(songs.SelectedIndex,0,false);};
        now=L("把一首歌拖到这里",28,128,676,42,17,Paper,true);
        elapsed=L("00:00",28,176,60,28,9,Sub,true);
        total=L("00:00",646,176,58,28,9,Sub,true);total.TextAlign=ContentAlignment.MiddleRight;
        progress=Slider("进度",87,176,557,10000,0,delegate{
            if(player!=null)elapsed.Text=Clock(player.Duration*progress.Value/10000);
        });
        progress.Commit=delegate{if(player!=null&&player.Duration>0)StartTrack(track,Math.Min(player.Duration-.1,player.Duration*progress.Value/10000),player.Paused);};
        previous=B("上一首",28,217,80,36,delegate{Step(-1);});
        play=B("播放",116,217,100,36,Toggle,true);
        next=B("下一首",224,217,80,36,delegate{Step(1);});
        L("音量",392,217,52,36,10,Sub);
        master=Slider("播放器音量",443,221,203,100,40,UpdateFx);
        masterNumber=L("40%",648,217,56,36,10,Paper,true);masterNumber.TextAlign=ContentAlignment.MiddleRight;
        Line(272,676);
        switchFx=B("现场开启    B",28,289,154,37,Bypass,true);
        mode=L("自适应鼓点   /   中置人声   /   早期反射",202,289,392,37,10,Sub);
        reset=B("恢复默认",600,289,104,37,delegate{low.Value=6;punch.Value=room.Value=100;UpdateFx();});
        int[] ys={343,383,423};
        string[] names={"耳机低频","鼓点冲击","空间反射"};
        string[] hints={"按耳机低频量感微调，正负 3 dB。","控制低音起势，数值越大，鼓点与底音的对比越强。","减少可让干声更贴近，增加可让反射更明显。"};
        RangeBar[] bars=new RangeBar[3]; Label[] ns=new Label[3];
        for(int k=0;k<3;++k){
            L(names[k],28,ys[k],116,28,10,Paper,true);
            bars[k]=Slider(names[k],144,ys[k],462,k==0?12:160,k==0?6:100,UpdateFx);
            Help.SetToolTip(bars[k],hints[k]);
            ns[k]=L("",608,ys[k],96,28,10,Accent,true);ns[k].TextAlign=ContentAlignment.MiddleRight;
        }
        low=bars[0];punch=bars[1];room=bars[2];lowNumber=ns[0];punchNumber=ns[1];roomNumber=ns[2];
        Line(466,676);
        L("耳机输出",28,479,83,30,10,Sub);
        devices=Box(110,482,249);devices.DropDownWidth=400;
        B("刷新",366,479,58,30,RefreshDevices);
        bufferMode=B("低延迟",431,479,80,30,delegate{
            extra=!extra;bufferMode.Text=extra?"长缓冲":"低延迟";Lit(bufferMode,extra);
            if(player!=null&&!player.Done)StartTrack(track,player.Position,player.Paused);
        });
        Help.SetToolTip(bufferMode,"单击切换缓冲模式。出现卡顿时选长缓冲。切换会重新打开音乐，响应约慢两个设备周期。");
        meters=L("WASAPI  ·  双声道",515,478,189,32,9,Cool);
        meters.TextAlign=ContentAlignment.MiddleRight;
        status=L(Welcome,28,518,676,27,9,Sub);
        devices.SelectionChangeCommitted+=delegate{
            if(!busy&&player!=null&&!player.Done)StartTrack(track,player.Position,player.Paused);
        };
        AllowDrop=true;
        DragEnter+=delegate(object s,DragEventArgs a){if(a.Data.GetDataPresent(DataFormats.FileDrop))a.Effect=DragDropEffects.Copy;};
        DragDrop+=delegate(object s,DragEventArgs a){LoadFiles((string[])a.Data.GetData(DataFormats.FileDrop));};
        Help.SetToolTip(play,"空格 播放或暂停"); Help.SetToolTip(switchFx,"B 在相同播放位置切换。旁路保留音量与峰值保护。");
        UpdateFx();RefreshDevices();progress.Enabled=false;
        tick.Tick+=delegate{Poll();};tick.Start();
        FormClosing+=delegate{tick.Stop();StopStream();};
        EndLayout();
    }
    void RefreshDevices(){
        busy=true;
        try{
            string old=devices.Text;
            string[] all=Wasapi.Devices();
            devices.Items.Clear();devices.Items.AddRange(all);
            int i=Array.IndexOf(all,old);devices.SelectedIndex=Math.Max(0,i);
            if(i<0&&old.Length>0){
                StopStream();play.Text="播放";Warn("之前选择的设备已断开，请重新选择耳机。");
            }
        }catch(Exception e){Warn(e.Message);}
        finally{busy=false;}
    }
    void Warn(string text){status.Text=text;status.ForeColor=Warm;Help.SetToolTip(status,text);}
    void Choose(){
        using(var f=new OpenFileDialog{Title="选择本地音乐，可多选",Multiselect=true,
               Filter="音频文件|*.flac;*.wav;*.mp3;*.m4a;*.aac;*.wma|所有文件|*.*"}){
            if(f.ShowDialog()==DialogResult.OK)LoadFiles(f.FileNames);
        }
    }
    internal void LoadFiles(string[] files){
        if(files==null)return;
        List<string> list=new List<string>();
        foreach(string path in files){
            if(File.Exists(path)&&!Path.GetFullPath(path).StartsWith(@"\\",StringComparison.Ordinal)) list.Add(path);
        }
        if(list.Count==0){Warn("未找到本地音乐文件。");return;}
        queue=list.ToArray();busy=true;songs.BeginUpdate();songs.Items.Clear();
        foreach(string item in queue)songs.Items.Add(Path.GetFileName(item));
        songs.EndUpdate();busy=false;StartTrack(0,0,false);
    }
    internal void StopStream(){
        if(player!=null){player.Stop=true;player.Join(220);player=null;}
    }
    internal void StartTrack(int index,double seconds,bool paused){
        if(index<0||index>=queue.Length)return;
        StopStream();track=index;busy=true;songs.SelectedIndex=track;busy=false;
        count.Text=string.Format("队列  {0} / {1}",track+1,queue.Length);
        now.Text=Path.GetFileNameWithoutExtension(queue[track]);Help.SetToolTip(now,queue[track]);
        elapsed.Text=Clock(seconds);total.Text="--:--";progress.Value=0;progress.Enabled=false;
        play.Text=paused?"播放":"暂停";status.ForeColor=Sub;status.Text=seconds>0?"正在定位音频…":"正在打开本地音乐…";
        player=new StreamPlayer(queue[track],Math.Max(0,devices.SelectedIndex),Math.Max(0,seconds),mute,false,extra);
        player.Paused=paused;UpdateFx();player.Start();
    }
    void Step(int by){if(queue.Length>0)StartTrack((track+queue.Length+by)%queue.Length,0,false);}
    void Toggle(){
        if(queue.Length==0){Choose();return;}
        if(player==null||player.Done){StartTrack(track,0,false);return;}
        player.Paused=!player.Paused;play.Text=player.Paused?"播放":"暂停";
    }
    internal void Bypass(){
        fx=!fx;Lit(switchFx,fx);switchFx.Text=fx?"现场开启    B":"已旁路    B";
        mode.Text=fx?"自适应鼓点   /   中置人声   /   早期反射":"原声对照   /   保留音量和峰值保护";
        low.Enabled=punch.Enabled=room.Enabled=fx;UpdateFx();
    }
    internal void UpdateFx(){
        float bass=(low.Value-6)*.5f;
        lowNumber.Text=bass.ToString("+0.0;-0.0;0.0")+" dB";
        punchNumber.Text=punch.Value+"%";roomNumber.Text=room.Value+"%";
        masterNumber.Text=master.Value+"%";
        if(player!=null){
            player.Mix=fx?1:0;player.Punch=punch.Value*.01f;player.Room=room.Value*.01f;
            player.BassDb=bass;player.Volume=master.Value*.01f;
        }
    }
    internal void Poll(){
        var p=player;if(p==null)return;
        if(p.Done){
            if(p.Error!=null)Warn("播放失败，请检查输出设备和文件格式。  "+p.Error);
            else if(p.Finished&&track+1<queue.Length){StartTrack(track+1,0,false);return;}
            else {status.Text="队列播放完毕";progress.Value=progress.Max;}
            play.Text="播放";progress.Enabled=false;player=null;return;
        }
        var d=p.Device;if(d==null||p.Blocks==0&&!p.Paused)return;
        progress.Enabled=p.Duration>0;
        if(!progress.Dragging){
            elapsed.Text=Clock(p.Position);total.Text=Clock(p.Duration);
            if(p.Duration>0)progress.Value=(int)(p.Position*10000/p.Duration);
        }
        meters.Text=string.Format("{0:0.#} kHz    /    {1:0.#} ms 队列",d.Rate/1000.0,d.BufferFrames*1000.0/d.Rate);
        long risks=d.Underruns+p.Starved;
        string state=p.Paused?"暂停":(fx?"现场":"旁路");
        string s=state+"    ·    "+d.Name;
        if(risks>0)s+="    ·    缓冲告警 "+risks+(extra?"":"，可切到长缓冲");
        if(p.Dsp!=null&&p.Dsp.Reduction>.1)s+="    ·    峰值保护";
        if(status.Text!=s){status.Text=s;status.ForeColor=risks>0?Warm:Sub;Help.SetToolTip(status,s);}
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys key){
        if(key==Keys.Space&&!songs.DroppedDown&&!devices.DroppedDown){Toggle();return true;}
        if(key==Keys.B){Bypass();return true;}
        if(key==(Keys.Control|Keys.O)){Choose();return true;}
        if(key==(Keys.Control|Keys.Right)){Step(1);return true;}
        if(key==(Keys.Control|Keys.Left)){Step(-1);return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    [STAThread]static void Main(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var app=new FrontRow(false)){
            if(args.Length>0)app.Shown+=delegate{app.LoadFiles(args);};
            Application.Run(app);
        }
    }
}

