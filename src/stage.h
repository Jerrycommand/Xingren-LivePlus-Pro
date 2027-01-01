/* Front Row 2. Stereo in -> direct stereo + symmetric 9.1.6 binaural sends.
   No DSP allocations, file access, locks, FFT blocks or future samples. */
#include <math.h>
#include <stdint.h>
#include <string.h>
#include <xmmintrin.h>
#include "kemar.h"
#define TAPS 576
#define RING 8192
#define PI 3.141592653589793
enum {ON, PUNCH, SUB, BODY, VOICE, SNAP, TAME, MATRIX, ROOM, WIDTH, HEIGHT, REAR, FOCUS, TRIM, AUTO, SOLO, COUNT};
static const float standard[COUNT]={1,1.1,-1.9,2.1,3.6,1.2,.95,1,.75,1,1,1,1.4,-4.5,1,0};
static const float lowLimit[COUNT]={0,0,-6,-4,-3,0,0,0,0,.5,0,0,0,-12,0,0};
static const float highLimit[COUNT]={1,2.5,6,6,6,2,2,1,2,1.5,2,2,2,0,1,3};
static inline float clip(float a,float lo,float hi){return a<lo?lo:(a>hi?hi:a);}
static inline float sat(float a){return clip(a,0,1);}
static inline float clean(float v){return isfinite(v)?clip(v,-16,16):0;}
static float coeff(int fs,double t){return 1-exp(-1000/(fs*t));}
typedef struct {double b0,b1,b2,a1,a2,s1,s2;} BQ;
static BQ eq(int fs,double f,double q,double db,int mode){
    double t=2*PI*f/fs,z=cos(t),a=sin(t)/(2*q),k=pow(10,db/40),g=1+a/k;
    double x=1+a*k,y=-2*z,u=1-a*k,v=y,w=1-a/k;
    if(mode==1){x=u=(1+z)*.5;y=-2*x;g=1+a;w=1-a;}
    if(mode==2){x=u=(1-z)*.5;y=2*x;g=1+a;w=1-a;}
    if(mode==3){
        double j=2*sqrt(k)*a;
        x=k*(k+1-(k-1)*z+j);y=2*k*(k-1-(k+1)*z);u=k*(k+1-(k-1)*z-j);
        g=k+1+(k-1)*z+j;v=-2*(k-1+(k+1)*z);w=k+1+(k-1)*z-j;
    }
    return (BQ){x/g,y/g,u/g,v/g,w/g,0,0};
}
static inline float step(BQ *b,double x){
    double y=b->b0*x+b->s1;
    b->s1=b->b1*x-b->a1*y+b->s2;b->s2=b->b2*x-b->a2*y;return (float)y;
}
typedef struct {
    BQ dc,kick,chest,presence,edge,highpass,lp;
} Bands;
typedef struct {
    int fs,ptr,n,delay[8],ready;
    float h[8][2][TAPS],ring[2][RING*2];
    float goal[COUNT],v[COUNT],dryTarget,dry,kr,ka,ks,kt,kd,kg,kl;
    float fast,slow,mid,all,glare,early,reservoir,thrust,transient,gate,wet,lim,solo[4];
    BQ detect,down,up;
    Bands b[2];
} Dsp;
typedef struct {float mix,delta,inpk,outpk,red,kick,attention;} Meter;
static double sinc(double x){return fabs(x)<1e-7?1:sin(PI*x)/(PI*x);}
static void init(Dsp *d,int fs){
    memset(d,0,sizeof *d);
    if(fs<32000||fs>192000)return;
    d->fs=fs;d->lim=1;
    for(int c=0;c<2;c++){
        Bands *b=&d->b[c];
        b->dc=eq(fs,c?44:16,.707,0,1);
        b->kick=eq(fs,78,.86,6,0);
        b->chest=eq(fs,255,.80,6,0);
        b->presence=eq(fs,1830,.79,6,0);
        b->edge=eq(fs,7400,.72,-5,0);
        b->highpass=eq(fs,335,.707,0,1);
        b->lp=eq(fs,88,.707,0,2);
    }
    d->detect=eq(fs,138,.71,0,2);
    d->down=eq(fs,129,.707,-6,3);d->up=eq(fs,129,.707,6,3);
    d->kr=coeff(fs,4);d->ka=coeff(fs,3.5);d->ks=coeff(fs,115);
    d->kt=coeff(fs,1.1);d->kd=coeff(fs,38);d->kg=coeff(fs,14);d->kl=coeff(fs,48);
    double scale=fs/44100.,delay[]={0,1.3,3.1,6.8,13.7,4.6,9.9,17.3};
    d->n=((int)ceil(128*scale)+3)&~3;
    /* Resample diffuse-field responses once. Mirrored pairs have matrix
       [near far; far near], diagonal in M/S with gains near+far, near-far. */
    for(int k=0;k<8;k++){
        d->delay[k]=(int)(delay[k]*fs/1000+.5);
        for(int j=0;j<d->n;j++){
            double t=j/scale,nearEar=0,farEar=0;
            for(int i=(int)t-11;i<=(int)t+12;i++)if(i>=0&&i<128){
                double q=t-i,cut=scale<1?scale:1.;
                double a=sinc(q*cut)*sinc(q/12)*cut/(32768*scale);
                nearEar+=hrir[k][0][i]*a;farEar+=hrir[k][1][i]*a;
            }
            d->h[k][0][j]=(nearEar+farEar)*(k?1:.5);
            d->h[k][1][j]=nearEar-farEar;
        }
    }
}
static inline float dot(const float *x,const float *h,int n){
    __m128 a=_mm_setzero_ps();
    for(int j=0;j<n;j+=4)a=_mm_add_ps(a,_mm_mul_ps(_mm_loadu_ps(x+j),_mm_loadu_ps(h+j)));
    a=_mm_add_ps(a,_mm_movehl_ps(a,a));return _mm_cvtss_f32(_mm_add_ss(a,_mm_shuffle_ps(a,a,1)));
}
static void target(Dsp *d,const float *p){
    for(int j=0;j<COUNT;j++){
        float v=p[j];d->goal[j]=isfinite(v)?clip(v,lowLimit[j],highLimit[j]):standard[j];
    }
    /* Signed controls interpolate between stable filter outputs. */
    for(int j=BODY;j<=VOICE;j++)d->goal[j]=powf(10,d->goal[j]*.05f)-1;
    d->goal[TRIM]=powf(10,d->goal[TRIM]*.05f);
    if(!d->ready){
        memcpy(d->v,d->goal,sizeof d->v);d->wet=d->v[ON];
        d->solo[(int)d->v[SOLO]]=1;d->ready=1;
    }
}
static void process(Dsp *d,float *il,float *ir,float *ol,float *orr,int n,Meter *m){
    unsigned saved=_mm_getcsr();_mm_setcsr(saved|0x8040);
    float *p=d->v,span=1.f/(.012f*d->fs),inpk=0,outpk=0,least=1,high=0;
    double delta=0,energy=0;
    for(int i=0;i<n;i++){
        float l=clean(il[i]),r=clean(ir[i]);
        float mid=(l+r)*.5f,side=(l-r)*.5f;
        for(int j=1;j<COUNT;j++)p[j]+=d->kr*(d->goal[j]-p[j]);
        d->wet+=clip(d->goal[ON]-d->wet,-span,span);
        for(int j=0;j<4;j++)d->solo[j]+=d->kr*((j==(int)d->goal[SOLO])-d->solo[j]);
        float x=step(&d->b[0].dc,mid),y=step(&d->b[1].dc,side);
        float up=step(&d->up,x),down=step(&d->down,x);
        x+=p[SUB]*(p[SUB]>0?up-x:x-down)/6;
        float low=step(&d->detect,x),e=low*low,ene=x*x+y*y;
        d->fast+=d->ka*(e-d->fast);d->slow+=d->ks*(e-d->slow);d->all+=d->ks*(ene-d->all);
        float onset=sat((d->fast-.87f*d->slow)/(1.18f*d->slow+1e-7f));
        d->thrust+=(onset>d->thrust?d->kt:d->kg)*(onset-d->thrust);
        float mhi=step(&d->b[0].highpass,x),shi=step(&d->b[1].highpass,y);
        float tre=mhi*mhi+shi*shi;
        d->early+=d->kt*(tre-d->early);d->reservoir+=d->kd*(tre-d->reservoir);
        d->transient+=d->ka*(sat((d->early-1.2f*d->reservoir)/(2*d->reservoir+2e-7f))-d->transient);
        float depth=sat((d->slow/(d->all+1e-7f)-.25f)*1.8f);
        float hit=p[AUTO]*d->thrust+(1-p[AUTO])*.22f;
        float edge=step(&d->b[0].edge,x)-x,edgeS=step(&d->b[1].edge,y)-y;
        d->glare+=d->kg*(edge*edge+edgeS*edgeS-d->glare);
        float tame=p[TAME]*(.20f+.39f*p[AUTO]*sat(68*d->glare/(d->all+1e-6f)-.30f));
        float drive=p[SNAP]*p[AUTO]*d->transient;
        float kick=step(&d->b[0].kick,x)-x, bass=step(&d->b[0].lp,x);
        float body=step(&d->b[0].chest,x)-x,vocal=step(&d->b[0].presence,x)-x;
        float bside=step(&d->b[1].chest,y)-y,vside=step(&d->b[1].presence,y)-y;
        /* Direct centre is never sent through a delayed cross-channel path. */
        float attack=p[PUNCH]*hit*(.82f-.15f*depth)-.12f*depth*p[AUTO];
        float main=x+kick*attack+body*(.65f*p[BODY]+.15f*drive)
                  +vocal*(p[VOICE]+.24f*drive)+tame*edge;
        float lateral=(y*(1-.055f*p[FOCUS])+bside*(1.6f*p[BODY]+.32f*drive)
                      +vside*(.48f*p[VOICE]-.105f*p[FOCUS]+.22f*drive)+tame*edgeS)*p[WIDTH];
        d->ptr=(d->ptr-1)&(RING-1);int idx=d->ptr;
        d->ring[0][idx]=d->ring[0][idx+RING]=mhi;
        d->ring[1][idx]=d->ring[1][idx+RING]=shi;
        float ambM=0,ambS=0,backM=0,backS=0,topM=0,topS=0;
        if(p[MATRIX]>.0001f){
            const float mg[]={.077f,.038f,.027f,.019f,.014f,.022f,.016f,.012f};
            const float sg[]={0,.22f,.19f,.155f,.118f,.116f,.107f,.092f};
            for(int k=0;k<8;k++){
                int u=idx+d->delay[k];
                float f=mg[k]*dot(d->ring[0]+u,d->h[k][0],d->n);
                float g=k?sg[k]*dot(d->ring[1]+u,d->h[k][1],d->n):0;
                if(k>=5){topM+=f;topS+=g;}
                else if(k>=3){backM+=f;backS+=g;}
                else{ambM+=f;ambS+=g;}
            }
        }
        float nearGain=(1-.36f*p[FOCUS])*(1-.63f*drive-.21f*hit);
        float wet=p[MATRIX]*p[ROOM]*(1-.28f*drive);
        ambM+=p[HEIGHT]*topM+p[REAR]*backM;
        ambS+=p[HEIGHT]*topS+p[REAR]*backS;
        /* LFE is the centre low-band send. Solo modes never boost above full scale. */
        float lfe=.16f*kick+.032f*bass;
        float mm=d->solo[0]*(main+wet*(nearGain*ambM+lfe))
                 +p[MATRIX]*(d->solo[1]*backM+d->solo[2]*topM+d->solo[3]*lfe);
        float ss=d->solo[0]*(lateral+wet*ambS)
                 +p[MATRIX]*(d->solo[1]*backS+d->solo[2]*topS);
        float a=(mm+ss)*p[TRIM],b=(mm-ss)*p[TRIM];
        float peak=fmaxf(fabsf(a),fabsf(b));
        d->lim+=d->kl*(1-d->lim);
        if(peak*d->lim>.81f)d->lim=.81f/peak;
        float q=d->wet;
        d->dry+=clip(d->dryTarget-d->dry,-span,span);
        float dl=d->dry*l,dr=d->dry*r;
        float left=q==0?dl:dl+q*(d->lim*a-dl),right=q==0?dr:dr+q*(d->lim*b-dr);
        ol[i]=left;orr[i]=right;
        inpk=fmaxf(inpk,fmaxf(fabsf(l),fabsf(r)));outpk=fmaxf(outpk,fmaxf(fabsf(left),fabsf(right)));
        least=fminf(least,d->lim);high=fmaxf(high,hit);
        delta+=(left-l)*(left-l)+(right-r)*(right-r);energy+=l*l+r*r;
    }
    *m=(Meter){d->wet,(float)sqrt(delta/(energy+1e-12)),inpk,outpk,least,high,d->transient};
    _mm_setcsr(saved);
}
