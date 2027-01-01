using System;
using System.Threading;
using System.Diagnostics;

// Single producer/single consumer. Only undecorated source frames are queued.
// The consumer reads all UI controls at the device callback, after the FIFO.
internal sealed class StreamPlayer
{
    public volatile bool Paused, Stop, Done, Finished;
    public volatile float Mix=1, Punch=1, Room=1, Volume=.4f, BassDb;
    public volatile string Error;
    public volatile Stage Dsp;
    public volatile Wasapi Device;
    public double Duration, Position, PeakBeforeMute, MaxCost, TotalCost;
    public long Played, Starved, Blocks, OverBudget;
    public int Loops;
    readonly int index;
    readonly string path;
    readonly double start;
    readonly bool mute, loop,steady;
    float[] buffer;
    int capacity,fs;
    long write,read;
    volatile bool eof;
    int tail;
    double fade;
    Thread worker,producer;
    public StreamPlayer(string file,int endpoint,double seconds,bool dryRun=false,bool repeat=false,bool extra=false)
    { path=file;index=endpoint;start=Position=seconds;mute=dryRun;loop=repeat;steady=extra; }
    public void Start(){
        worker=new Thread(Play){IsBackground=true,Name="Stage WASAPI"};
        worker.Start();
    }
    public bool Join(int ms){return worker==null||worker.Join(ms);}
    void Fill(){
        try {
            using(Decoder decoder=new Decoder(path,fs)){
                Duration=decoder.Duration;
                decoder.CancelSeek=delegate {return Stop;}; if(start>0)decoder.Seek(start);
                const int size=2048;
                float[] x=new float[size*2];
                while(!Stop){
                    long w=write;
                    if(w-Interlocked.Read(ref read)+size>capacity){Thread.Sleep(8);continue;}
                    int n=decoder.Read(x,size);
                    if(n==0){
                        if(loop && w!=0){decoder.Seek(0);++Loops;continue;}
                        break;
                    }
                    int pos=(int)(w%capacity), first=Math.Min(n,capacity-pos);
                    Array.Copy(x,0,buffer,pos*2,first*2);
                    if(first<n)Array.Copy(x,first*2,buffer,0,(n-first)*2);
                    Interlocked.Exchange(ref write,w+n);
                }
            }
        }catch(Exception ex){Error=ex.Message;}
        finally{eof=true;}
    }
    void Play(){
        try {
            using(Wasapi output=new Wasapi(index,steady)){
                Device=output; fs=output.Rate;
                capacity=Math.Max(fs,8192); buffer=new float[capacity*2];
                Dsp=new Stage(fs); SetControls(); Dsp.Snap();
                producer=new Thread(Fill){IsBackground=true,Name="Stage decode"};
                producer.Start();
                while(!Stop&&!eof&&Interlocked.Read(ref write)<fs/5)Thread.Sleep(3);
                if(!Stop&&Error==null)output.Run(Render);
            }
        }catch(Exception ex){Error=ex.Message;}
        finally{
            Stop=true;
            if(producer!=null&&producer.IsAlive)producer.Join(2000);
            Done=true;
        }
    }
    void SetControls(){Dsp.Mix=Mix;Dsp.Punch=Punch;Dsp.Room=Room;Dsp.Volume=Volume;Dsp.BassDb=BassDb;}
    bool Render(float[] x,int n){
        bool stop=Stop, pause=Paused;
        if(stop&&fade<=0)return false;
        if(tail>=fs*.42){Finished=Error==null;return false;}
        if(pause&&fade<=0){Array.Clear(x,0,n*2);return true;}
        long t=Stopwatch.GetTimestamp();
        bool end=eof;
        long r=read,w=Interlocked.Read(ref write);
        int take=(int)Math.Min(w-r,n),pos=(int)(r%capacity), first=Math.Min(take,capacity-pos);
        Array.Copy(buffer,pos*2,x,0,first*2);
        if(first<take)Array.Copy(buffer,0,x,2*first,2*(take-first));
        Interlocked.Exchange(ref read,r+take);
        if(take<n){
            Array.Clear(x,take*2,(n-take)*2);
            if(end){
                tail+=n-take;
            } else ++Starved;
        }
        Played+=take;
        Position=start+Played/(double)fs;
        SetControls();
        Dsp.Process(x,n);
        PeakBeforeMute=Math.Max(PeakBeforeMute,Dsp.Peak);
        double delta=(pause||stop?-1:1)/(fs*.005);
        for(int i=0;i<2*n;i+=2){
            fade=Math.Min(1,Math.Max(0,fade+delta));
            double level=fade;
            if(tail!=0)level*=Math.Max(0,Math.Min(1,(fs*.42-(tail-n+i/2+1))/(fs*.08)));
            x[i]*=(float)level;x[i+1]*=(float)level;
        }
        if(mute)Array.Clear(x,0,n*2);
        double cost=(Stopwatch.GetTimestamp()-t)*1000.0/Stopwatch.Frequency;
        // Prefill runs before the device is started. Report subsequent callbacks.
        if(Blocks++!=0){
            if(cost>MaxCost)MaxCost=cost;
            TotalCost+=cost;
            if(cost>n*1000.0/fs)++OverBudget;
        }
        return true;
    }
}

