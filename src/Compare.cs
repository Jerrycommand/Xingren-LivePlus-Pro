using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Threading;
[assembly:AssemblyTitle("星稔 Live+ • Listening Test")]
[assembly:AssemblyVersion("1.0.0.0")]

/* This is a separate program. There is no DSP reference or track matching in it.
   The listener explicitly opens the local, loudness-matched test stimuli. */
internal sealed class Trial
{
    readonly int device,section;
    readonly bool swapped,mute,legacy,personal;
    readonly float[][] tracks=new float[3][];
    readonly int[] heard=new int[3];
    readonly double[] weights=new double[3];
    readonly Thread thread;
    int length,fs,cursor;
    double gain,smooth;
    public volatile int Which,Heard;
    public volatile bool Stop,Paused,Ready,Done;
    public volatile float Volume;
    public volatile string Error;
    public double Position;
    public float Peak;
    public int Loops;
    public Trial(int deviceIndex,int group,bool swap,float volume,bool silent,bool old,bool custom){
        personal=custom;
        legacy=old;
        device=deviceIndex;section=group;swapped=swap;Volume=volume;mute=silent;
        thread=new Thread(Run){IsBackground=true};
        thread.Start();
    }
    float[] Read(string tag){
        string file=section.ToString("00")+"-"+tag+".wav";
        string path=Path.Combine(Path.GetDirectoryName(typeof(Trial).Assembly.Location),file);
        if(!File.Exists(path))throw new FileNotFoundException("请把对照程序和十八个 WAV 放在同一个目录。缺少 "+file);
        using(Decoder decoder=new Decoder(path,fs)){
            float[] data=new float[fs*30];
            int n=decoder.Read(data,data.Length/2);
            if(Math.Abs(n-14*fs)>fs*.025)throw new InvalidDataException("片段时长不正确，请重新生成 "+file);
            length=Math.Min(n,length);
            return data;
        }
    }
    void Run(){
        try{
            using(Wasapi output=new Wasapi(device)){
                fs=output.Rate;length=fs*14;
                smooth=1-Math.Exp(-1/(.003*fs));
                tracks[0]=Read("Live");if(Stop)return;
                var dry=Read(personal?"Mine":legacy?"Legacy":"Dry");if(Stop)return;
                var wet=Read(personal?"Plus":"Stage");
                tracks[1]=swapped?wet:dry;
                tracks[2]=swapped?dry:wet;
                weights[0]=1;Ready=true;
                if(!Stop)output.Run(Render);
            }
        }catch(Exception ex){Error=ex.Message;}
        finally{Done=true;}
    }
    bool Render(float[] dst,int n){
        bool end=Stop, pause=Paused;
        if(gain<.00001 && (end||pause)){
            if(end)return false;
            Array.Clear(dst,0,n*2);return true;
        }
        int k=Which;
        double target=pause||end?0:Volume;
        for(int i=0;i<2*n;i+=2){
            gain+=smooth*(target-gain);
            double l=0,r=0;
            for(int j=0;j<3;j++){
                double w=weights[j]+smooth*((k==j?1:0)-weights[j]);
                if(w<1e-14)w=0;
                weights[j]=w;l+=tracks[j][cursor*2]*w;r+=tracks[j][cursor*2+1]*w;
            }
            dst[i]=(float)(l*gain);dst[i+1]=(float)(r*gain);
            Peak=Math.Max(Peak,Math.Max(Math.Abs(dst[i]),Math.Abs(dst[i+1])));
            if(++cursor==length){cursor=0;++Loops;}
        }
        if(mute)Array.Clear(dst,0,n*2);
        Position=(double)cursor/fs;
        if(!pause&&!end&&target>0&&heard[k]<fs/2){
            heard[k]+=n;if(heard[k]>=fs/2)Heard|=1<<k;
        }
        return true;
    }
    public void Close(){Stop=true;thread.Join(250);}
}
internal sealed class Compare:Window
{
    readonly bool silent;
    readonly Random rng=new Random();
    readonly int[] groups=new int[12],keys=new int[12];
    readonly int[] score=new int[6];
    readonly System.Windows.Forms.Timer tick=new System.Windows.Forms.Timer{Interval=70};
    internal Trial player;
    internal int trial;
    internal bool custom;
    internal Button mode;
    int Total{get{return custom?6:12;}}
    internal Button go,refBtn,a,b,preferA,preferB,tie;
    Label title,number,help;
    internal Label status;
    RangeBar volume;
    ComboBox devices;
    internal Compare(bool mute):base("星稔 Live+    /    等响度盲听",656,456){
        silent=mute;
        L("星稔 Live+",65,18,142,36,15,Paper,true);
        L("等响度盲听",208,21,126,32,11,Accent,true);
        number=L("12 轮  /  3 个片段",328,21,261,32,10,Cool,true);
        number.TextAlign=System.Drawing.ContentAlignment.MiddleRight;
        Line(68,600);
        title=L("哪一版听起来更接近现场？",28,80,600,43,17,Paper,true);
        help=L("每轮先听 Live，再切到 A、B。留意鼓点起势、人声清晰度和空间远近。",28,125,600,26,10,Sub);
        refBtn=B("Live 参考    1",28,165,192,50,delegate{SelectTrack(0);});
        a=B("听 A    2",232,165,192,50,delegate{SelectTrack(1);});
        b=B("听 B    3",436,165,192,50,delegate{SelectTrack(2);});
        status=L("请先将系统效果器设为原声旁路，避免二次处理。",28,223,600,32,10,Cool);
        preferA=B("A 更接近",28,266,192,40,delegate{Vote(1);});
        tie=B("听不出差别",232,266,192,40,delegate{Vote(0);});
        preferB=B("B 更接近",436,266,192,40,delegate{Vote(2);});
        Line(333,600);
        go=B("开始盲听",28,353,134,39,Toggle,true);
        devices=Box(174,357,254);devices.DropDownWidth=410;
        L("音量",442,354,49,36,10,Sub);
        volume=Slider("音量",493,358,135,100,45,delegate{if(player!=null)player.Volume=volume.Value*.01f;});
        mode=B("改测个人调音",28,404,153,34,delegate{
            if(player!=null)return;
            trial=0;custom=!custom;mode.Text=custom?"改测默认调音":"改测个人调音";
            number.Text=custom?"个人调音    /    6 轮":"默认调音    /    12 轮";
            title.Text="哪一版听起来更接近现场？";
            help.Text=custom?"我的二代与现场+ 的盲测。各用制作试听包时的参数快照。":"原版、二代默认分别对比三代近场。先听参考，再听 A 和 B。";
            go.Text="开始盲听";status.Text="请先将系统效果器设为原声旁路，避免二次处理。";
        });
        L("同一时间点切换    /    每段 14 秒    /    空格暂停    /    最后揭晓",198,404,432,34,9,Sub);
        try{devices.Items.AddRange(Wasapi.Devices());devices.SelectedIndex=0;}catch(Exception e){status.Text=e.Message;}
        EnableTracks(false);EnableVote(false);
        tick.Tick+=delegate{Poll();};tick.Start();
        FormClosing+=delegate{tick.Stop();End();};
        EndLayout();
    }
    void EnableTracks(bool ready){refBtn.Enabled=a.Enabled=b.Enabled=ready;}
    void EnableVote(bool ready){preferA.Enabled=preferB.Enabled=tie.Enabled=ready;}
    void SelectTrack(int index){
        if(player==null||!player.Ready)return;
        player.Which=index;
        Lit(refBtn,index==0);Lit(a,index==1);Lit(b,index==2);
    }
    void End(){
        if(player!=null)player.Close();player=null;
        EnableTracks(false);EnableVote(false);devices.Enabled=true;
        Lit(refBtn,false);Lit(a,false);Lit(b,false);
    }
    void Randomize(){
        Array.Clear(score,0,score.Length);
        for(int i=0;i<12;i++){groups[i]=1+i%3;keys[i]=i%6<3?1:2;}
        for(int b=0;b<=6;b+=6)for(int i=b+5;i>b;i--){
            int j=rng.Next(b,i+1),t=groups[i];groups[i]=groups[j];groups[j]=t;
            t=keys[i];keys[i]=keys[j];keys[j]=t;
        }
    }
    void Toggle(){
        if(player!=null){player.Paused=!player.Paused;go.Text=player.Paused?"继续":"暂停";return;}
        if(trial==0||trial==Total){trial=0;Randomize();}
        StartTrial();
    }
    void StartTrial(){
        End();go.Text="暂停";mode.Enabled=false;devices.Enabled=false;
        string[] parts={"Attention","New Jeans","Super Shy"};
        title.Text="哪一版听起来更接近现场？";
        help.Text="每轮先听 Live，再切到 A、B。留意鼓点起势、人声清晰度和空间远近。";
        number.Text=string.Format("{0}    /    {1} · {2}",parts[groups[trial]-1],trial+1,Total);
        status.Text="正在载入三段对照…";
        player=new Trial(Math.Max(0,devices.SelectedIndex),groups[trial],keys[trial]==1,volume.Value*.01f,silent,trial>=6,custom);
        Lit(refBtn,true);
    }
    void Poll(){
        var p=player;if(p==null)return;
        if(p.Done){status.Text=p.Error??"输出已停止";End();mode.Enabled=true;go.Text="重试";return;}
        if(!p.Ready)return;
        EnableTracks(true);EnableVote(p.Heard==7);
        string state=p.Paused?"暂停":p.Which==0?"Live":p.Which==1?"A":"B";
        status.Text=string.Format("{0}    ·    {1:00.0} / 14 秒    ·    {2}",state,p.Position,
          p.Heard==7?"可反复切换，选出更接近参考的一版。":"三版各听至少半秒，再选择。");
    }
    void Vote(int which){
        if(player==null||player.Heard!=7)return;
        int result=which==0?0:which==keys[trial]?1:2;
        ++score[(trial<6?0:3)+result];++trial;
        if(trial<Total){StartTrial();return;}
        End();
        mode.Enabled=true;
        number.Text="12 轮已完成";title.Text=string.Format("三代 {0} 次    原版 {1} 次    难分 {2} 次",score[1],score[2],score[0]);
        help.Text=string.Format("另六轮    三代 {0} 次    二代 {1} 次    难分 {2} 次。仅记录这三首歌的现场相似度选择。",score[4],score[5],score[3]);
        if(custom){
            number.Text="个人调音    /    6 轮已完成";
            title.Text=string.Format("现场+ {0} 次    我的二代 {1} 次    难分 {2} 次",score[1],score[2],score[0]);
            help.Text="同一组作品内的重复比较，只反映这次选择。";
        }
        status.Text="还需留意长听时的疲劳、齿音和低频压迫。关闭后不保存选择。";
        go.Text="重新盲听";
    }
    protected override bool ProcessCmdKey(ref Message msg,Keys k){
        if(k==Keys.Space){Toggle();return true;}
        if(k>=Keys.D1&&k<=Keys.D3){SelectTrack((int)k-(int)Keys.D1);return true;}
        return base.ProcessCmdKey(ref msg,k);
    }
    [STAThread]static void Main(){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var app=new Compare(false))Application.Run(app);
    }
}
