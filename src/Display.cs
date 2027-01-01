using System;
using System.Drawing;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;
using System.Runtime.InteropServices;

// WM_TIMER is a low priority message. During scrubbing there can be an endless
// stream of mouse moves. Post at most one callback at a time, and skip late
// deadlines. No audio callback ever posts a message or waits on this thread.
sealed class SceneClock:IDisposable {
    [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
    [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
    readonly Control owner;
    readonly Action callback;
    readonly AutoResetEvent changed=new AutoResetEvent(false);
    readonly Thread thread;
    volatile bool active,disposed;
    int pending;
    volatile int period=75;
    internal int Interval {
        get{return period;}
        set{if(!disposed&&period!=value){period=value; changed.Set();}}
    }
    internal SceneClock(Control owner,Action tick){
        this.owner=owner;callback=tick;
        thread=new Thread(Run){IsBackground=true,Name="Live+ display clock"};
        thread.Start();
    }
    void Dispatch(){
        try{if(!disposed&&active&&!owner.IsDisposed)callback();}
        finally{Interlocked.Exchange(ref pending,0);}
    }
    void Run(){
        bool precise=false;
        var timer=Stopwatch.StartNew();
        double next=0;
        try{
            while(!disposed){
                int interval=period;
                bool need=active&&interval<35;
                if(precise!=need){
                    if(need)precise=timeBeginPeriod(1)==0;
                    else {timeEndPeriod(1);precise=false;}
                }
                if(!active){changed.WaitOne();next=0;continue;}
                double now=timer.Elapsed.TotalMilliseconds;
                if(next>now+.5){
                    if(changed.WaitOne(Math.Max(1,(int)(next-now+.5))))next=0;
                    continue;
                }
                double step=interval==16?1000.0/60:interval;
                next=next<=0||now-next>step*.8?now+step:next+step;
                if(Interlocked.CompareExchange(ref pending,1,0)==0){
                    try{owner.BeginInvoke((Action)Dispatch);}
                    catch(InvalidOperationException){Interlocked.Exchange(ref pending,0);}
                }
            }
        }finally{if(precise)timeEndPeriod(1);}
    }
    internal void Start(){if(!disposed){active=true;changed.Set();}}
    internal void Stop(){if(!disposed){active=false;changed.Set();}}
    public void Dispose(){
        if(disposed)return;
        disposed=true;changed.Set();thread.Join();changed.Dispose();
    }
}

internal sealed partial class Studio {
    // Independent of acknowledgements. A parameter can be in flight while the
    // last complete callback still provides a valid level and waveform.
    bool HasInput {get{return Running&&now.meter[2]>1e-6f;}}
    bool Displaying {get{return displayOn&&received;}}
    bool displayOn;
    long nextNumbers,lastPeak=-10000,lastSweep,nextConfig;
    float displayVol,displayKick,leftVol,rightVol;
    readonly float[] numbers=new float[35],average=new float[35];
    readonly float[] trace=new float[832],cycle=new float[208];
    int traceCursor,sourceCursor=-1,traceCount;
    float Number(int i){return numbers[i];}
    float Peak(int i){return numbers[i+28];}
    int TraceAt(int k){return ((traceCursor+k)%208)*4;}
    readonly float[] monitorDrive=new float[16],slowDrive=new float[16];
    float ChannelEnergy(int i){
        return mix.p[0]>0&&mix.Active(i)&&((mix.solo!=0)?(mix.solo&(1<<i))!=0:(mix.mute&(1<<i))==0)?energy[i]:0;
    }
    void PushTrace(int k){
        int dst=traceCursor*4;
        for(int j=0;j<4;j++)trace[dst+j]=k<0?0:now.wave[k*4+j];
        traceCursor=(traceCursor+1)%208;
    }
    // If a communications stream suspends callbacks entirely, push silence
    // across the history at its real 20 ms spacing. Never replay old peaks.
    void ReadTrace(long ms){
        if(Running&&traceCount!=now.count){
            int count=sourceCursor<0?208:(now.cursor-sourceCursor+208)%208;
            for(int j=count;j>0;j--)PushTrace((now.cursor+208-j)%208);
            sourceCursor=now.cursor;traceCount=now.count;lastSweep=ms;
        }else if(sourceCursor>=0&&ms-lastSweep>=60){
            int n=(int)Math.Min(208,(ms-lastSweep)/20);
            for(int j=0;j<n;j++)PushTrace(-1);
            lastSweep+=n*20;
        }
    }
    void ResetDisplay(){
        lastPeak=-10000;displayOn=false;sourceCursor=-1;traceCount=0;traceCursor=0;
        displayVol=displayKick=leftVol=rightVol=0;
        holdPlot=false;
        foreach(float[] a in new[]{magnitudes,frozen,highs,frozenHigh,trace,cycle,gestures,energy,monitorDrive,slowDrive,numbers,average})Array.Clear(a,0,a.Length);
    }
    void UpdateDisplay(long ms,float dt){
        bool input=HasInput&&unchecked(Environment.TickCount-stamp)<85;
        StepProMeters(dt,input);
        if(input)lastPeak=ms;
        displayOn=ms-lastPeak<330;
        ReadTrace(ms);
        float follow=1-(float)Math.Exp(-dt*12);
        for(int j=0;j<3;j++)To(ref gestures[j],input?now.movement[j]:0,follow);
        for(int j=0;j<5;j++){
            if(now.selectedNet!=4||network!=4)gestures[3+j]=0;
            else To(ref gestures[3+j],input?now.dynamics[j]:0,follow);
        }
        float rise=(float)(1-Math.Exp(-dt*24)),fall=(float)(1-Math.Exp(-dt*6.6));
        float L=input?Sat(now.v[26]*3):0,R=input?Sat(now.v[27]*3):0;
        To(ref leftVol,L,L>leftVol?rise:fall);
        To(ref rightVol,R,R>rightVol?rise:fall);
        float kick=input?Sat(now.meter[5]):0;
        To(ref displayKick,kick,kick>displayKick?rise:fall);
        displayVol=(leftVol+rightVol)*.5f;
        for(int i=0;i<16;i++){
            energyGoal[i]=!input?0:Clamp(1+Db(now.v[i+6])/70,0,1);
            To(ref energy[i],energyGoal[i],energyGoal[i]>energy[i]?rise:fall);
            float fast=energyGoal[i];
            To(ref slowDrive[i],fast,1-(float)Math.Exp(-dt*3.1));
            float goal=Sat(.69f*fast+3.8f*Math.Max(0,fast-slowDrive[i]));
            To(ref monitorDrive[i],goal,1-(float)Math.Exp(-dt*(goal>monitorDrive[i]?74:9.5)));
        }
        float smooth=(float)(1-Math.Exp(-dt*13));
        for(int i=0;i<35;i++){
            float raw=i>=28?now.meter[i-28]:now.v[i];
            if(!input)raw=i==32?1:0;
            if(i==32)raw=Math.Max(1e-7f,raw);
            To(ref average[i],raw,smooth,.000001f);
        }
        if(ms>=nextNumbers){
            nextNumbers=ms+80;
            Array.Copy(average,numbers,numbers.Length);
        }
        for(int j=0;j<208;j++){
            int k=TraceAt(j);
            float v=Clamp(Math.Max(trace[k+1]-trace[k],trace[k+3]-trace[k+2]),0,1.55f);
            To(ref cycle[j],v,smooth);
        }
    }
    bool dirtyParam;
    void FlushParam(){
        if(!dirtyParam)return;
        dirtyParam=false;bank=Bank();Send();
    }
    void Scrub(int key,float v){
        v=Clamp(v,Low(key),High(key));
        if(key==Emotion)expression=v;
        else if(key==Headroom)levelTrim=v;
        else if(key==Channel)mix.gains[selected]=(float)Math.Pow(10,v/20);
        else mix.Put(key,v);
        dirtyParam=true;clock.Interval=16;
    }
}
