using System;
using System.Runtime.CompilerServices;

// All state is private to one stream. The reference files have no role here.
internal sealed class Stage
{
    struct Biquad
    {
        double a,b,c,d,e,x,y;
        public Biquad(double fs,double f,double q,double gain,string kind)
        {
            double w=2*Math.PI*f/fs, cs=Math.Cos(w), sn=Math.Sin(w);
            double A=Math.Pow(10,gain/40), alpha=sn/(2*q), k=2*Math.Sqrt(A)*alpha;
            double z=1+alpha/A;
            a=1+alpha*A; b=-2*cs; c=1-alpha*A; d=b; e=1-alpha/A;
            if(kind=="low"){
                a=A*((A+1)-(A-1)*cs+k); b=2*A*((A-1)-(A+1)*cs); c=A*((A+1)-(A-1)*cs-k);
                z=(A+1)+(A-1)*cs+k; d=-2*((A-1)+(A+1)*cs); e=A+1+(A-1)*cs-k;
            }else if(kind=="high"){
                a=A*((A+1)+(A-1)*cs+k); b=-2*A*((A-1)+(A+1)*cs); c=A*((A+1)+(A-1)*cs-k);
                z=A+1-(A-1)*cs+k; d=2*((A-1)-(A+1)*cs); e=A+1-(A-1)*cs-k;
            }else if(kind=="hp"){
                a=c=(1+cs)/2; b=-(1+cs); d=-2*cs; e=1-alpha; z=1+alpha;
            }
            a/=z;b/=z;c/=z;d/=z;e/=z;x=y=0;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Clean(){x=FloorTiny(x);y=FloorTiny(y);}
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public double Tick(double v){
            double u=v*a+x;
            x=v*b-d*u+y; y=v*c-e*u; return u;
        }
    }
    sealed class Line
    {
        double[] buf; int p; double damper;
        public Line(int fs,double ms){buf=new double[(int)Math.Round(fs*ms/1000.0)];}
        public double Read(){return buf[p];}
        public void Put(double x){buf[p]=x;if(++p==buf.Length)p=0;}
        public void Clean(){damper=FloorTiny(damper);}
        public void Diffuse(double x,double a){damper+=a*(x-damper); Put(FloorTiny(damper));}
    }
    readonly Line e1,e2,e3,e4,h1,h2,h3,h4;
    Biquad infra,weight,body,clarity,air,edge,sideBody,sideAir,sideHp,kick,plus,minus;
    double contour;
    public volatile float BassDb;
    readonly double lowK,fastK,slowK,medK,dcK,roomK,dampK,smoothK,releaseK;
    double low,fast,slow,wide,treble,roomLow,roomHi,roomSide,env,lowSide;
    double amount=1,bass=1,space=1,lim=1,vol=1,sendBase=0;
    public volatile float Mix=1, Punch=1, Room=1, Volume=1;
    public float Attack, Density, Reduction, Peak;
    public long Protected;
    readonly bool adaptive;
    static double Tau(int fs,double ms){return 1-Math.Exp(-1000.0/(ms*fs));}
    static double LP(int fs,double hz){return 1-Math.Exp(-2*Math.PI*hz/fs);}
    static double Clamp(double x,double top){return x<0?0:(x>top?top:x);}
    public Stage(int fs,bool smart=true)
    {
        adaptive=smart;
        infra=new Biquad(fs,18,.707,0,"hp");
        weight=new Biquad(fs,135,.707,-2.25,"low");
        plus=new Biquad(fs,92,.707,3,"low");
        minus=new Biquad(fs,92,.707,-3,"low");
        kick=new Biquad(fs,73,.78,5,"peak");
        body=new Biquad(fs,245,.9,-1.15,"peak");
        clarity=new Biquad(fs,1540,.65,1.15,"peak");
        air=new Biquad(fs,5520,.707,-1.9,"high");
        sideHp=new Biquad(fs,55,.707,0,"hp");
        sideBody=new Biquad(fs,780,.83,-.84,"peak");
        sideAir=new Biquad(fs,5700,.707,-1.64,"high");
        edge=new Biquad(fs,7100,.8,-3,"peak");
        lowK=LP(fs,116);fastK=Tau(fs,8);slowK=Tau(fs,165);medK=Tau(fs,36);
        smoothK=Tau(fs,4); releaseK=Tau(fs,95);
        dcK=LP(fs,185);roomK=LP(fs,6900);dampK=LP(fs,4200);
        e1=new Line(fs,11.3);e2=new Line(fs,16.7);e3=new Line(fs,23.1);e4=new Line(fs,31.9);
        h1=new Line(fs,37.1);h2=new Line(fs,43.7);h3=new Line(fs,53.3);h4=new Line(fs,61.1);
    }
    public void Snap(){amount=Mix;bass=Punch;space=Room;vol=Volume;contour=BassDb;}
    public const double Headroom=.5011872336272722;
    
    static double FloorTiny(double x){return Math.Abs(x)<1e-50 ? 0 : x;}
    int ticks;
    void FlushTiny(){
        infra.Clean();weight.Clean();body.Clean();clarity.Clean();air.Clean();
        plus.Clean();minus.Clean();contour=FloorTiny(contour);
        edge.Clean();sideBody.Clean();sideAir.Clean();sideHp.Clean();kick.Clean();
        h1.Clean();h2.Clean();h3.Clean();h4.Clean();
        low=FloorTiny(low);fast=FloorTiny(fast);slow=FloorTiny(slow);wide=FloorTiny(wide);
        treble=FloorTiny(treble);roomLow=FloorTiny(roomLow);roomHi=FloorTiny(roomHi);
        roomSide=FloorTiny(roomSide);env=FloorTiny(env);lowSide=FloorTiny(lowSide);
        amount=FloorTiny(amount);bass=FloorTiny(bass);space=FloorTiny(space);
        vol=FloorTiny(vol);sendBase=FloorTiny(sendBase);
    }
    public void Process(float[] data,int frames)
    {
        double target=Clamp(Mix,1), hit=Clamp(Punch,1.6), ambience=Clamp(Room,1.6), volume=Clamp(Volume,1);
        double lowTrim=Clamp(BassDb+3,6)-3;
        double peak=0;
        for(int i=0;i<frames*2;i+=2)
        {
            if(++ticks==128){ticks=0;FlushTiny();}
            double l=data[i],r=data[i+1];
            if(!(l>=-8 && l<=8))l=0;
            if(!(r>=-8 && r<=8))r=0;
            amount+=smoothK*(target-amount);bass+=smoothK*(hit-bass);
            space+=smoothK*(ambience-space);vol+=smoothK*(volume-vol);
            double m=(l+r)*.5,s=(l-r)*.5;
            double v=infra.Tick(m);
            low+=lowK*(v-low);
            double p=low*low;
            fast+=fastK*(p-fast); slow+=slowK*(p-slow);
            wide+=slowK*(v*v+s*s-wide);
            // Relative detectors, regularized near silence. No future samples.
            double depth=Clamp((slow/(wide+1e-7)-.18)*2,1);
            double onset=Clamp((fast-slow)/(slow*1.8+.000001),1);
            env+=smoothK*(onset-env);
            double strength=adaptive?env*(1-.32*depth):.2;
            double mid=air.Tick(clarity.Tick(body.Tick(weight.Tick(v))));
            double band=kick.Tick(mid)-mid;
            mid+=band*(bass*(.43*strength+.15)-.13-(adaptive?.09*depth:0));
            // Two fixed stable shelves. Interpolate outputs, never filter coefficients.
            contour+=smoothK*(lowTrim-contour);
            double up=plus.Tick(mid),down=minus.Tick(mid);
            mid+=(contour>=0 ? up-mid : mid-down)*(contour/3);
            double damped=edge.Tick(mid);
            treble+=medK*((mid-damped)*(mid-damped)-treble);
            double glare=adaptive?Clamp(treble/(wide+.000001)*130-.36,.65):0;
            mid+=(damped-mid)*glare;
            double side=sideAir.Tick(sideBody.Tick(sideHp.Tick(s)));
            // Band-limit the send; critical bass and centre transients stay direct.
            roomLow+=dcK*(mid-roomLow); sendBase+=dcK*(mid-roomLow-sendBase); roomHi+=roomK*(mid-roomLow-sendBase-roomHi);
            lowSide+=dcK*(side-lowSide); roomSide+=roomK*(side-lowSide-roomSide);
            double a=e1.Read(),b=e2.Read(),c=e3.Read(),d=e4.Read();
            e1.Put(roomHi+.66*roomSide);e2.Put(roomHi-.66*roomSide);
            e3.Put(roomHi+.38*roomSide);e4.Put(roomHi-.38*roomSide);
            double A=h1.Read(),B=h2.Read(),C=h3.Read(),D=h4.Read();
            // Orthonormal Hadamard network, loop gain .61, damping below unity.
            h1.Diffuse(a+.305*(A+B+C+D),dampK);
            h2.Diffuse(b+.305*(A-B+C-D),dampK);
            h3.Diffuse(c+.305*(A+B-C-D),dampK);
            h4.Diffuse(d+.305*(A-B-C+D),dampK);
            double early=.044*(a+b)-.023*(c+d);
            double lateral=.071*(a-b)+.048*(c-d)+.039*(A-B+C-D);
            double send=space*(adaptive?1-.24*env:1);
            double wmid=mid+send*(early+.022*(A+B-C-D));
            double wside=side+send*lateral;
            double trim=1.055;
            double gain=Headroom*vol;
            l=gain*(l+amount*((wmid+wside)*trim-l));
            r=gain*(r+amount*((wmid-wside)*trim-r));
            double max=Math.Max(Math.Abs(l),Math.Abs(r));
            lim+=releaseK*(1-lim);
            if(max*lim>.78){lim=.78/max;Protected++;}
            peak=Math.Max(peak,max*lim);
            data[i]=(float)(l*lim);data[i+1]=(float)(r*lim);
        }
        Attack=(float)env; Density=(float)(slow/(wide+1e-7));
        Reduction=(float)(-20*Math.Log10(lim));Peak=(float)peak;
    }
}


