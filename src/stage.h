/* Xingren Live+ Pro. Stereo in -> direct stereo + mirrored binaural sends.
   No DSP allocations, file access, locks or block-sized look-ahead. Wet guard: 15 samples. */
#include <math.h>
#include <stdint.h>
#include <string.h>
#include <xmmintrin.h>
#include "kemar.h"
#define TAPS 576
#define RING 8192
#define PI 3.141592653589793
enum {ON, PUNCH, SUB, BODY, VOICE, SNAP, TAME, MATRIX, ROOM, WIDTH, HEIGHT, REAR, FOCUS, TRIM, AUTO, SOLO, COUNT};
static const float standard[COUNT]={1,0.93,-1.32,0.71,1.23,0.87,0.68,1,0.67,1.04,0.93,1.03,1.31,-3.26,1,0};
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
#include "sense.h"
#ifndef OBSERVE_ONLY
#include "Level.h"
#include "infer.h"
#include "pro_meter.h"
typedef struct {
    BQ dc,kick,chest,presence,edge,highpass,lp,air;
} Bands;
typedef struct {
    ProMeter pm;
    int fs,ptr,n,delay[8],ready;
    float h[8][2][TAPS],ring[2][RING*2];
    float goal[COUNT],v[COUNT],dryTarget,dry,kr,ka,ks,kt,kd,kg,kl;
    float fast,slow,mid,all,glare,early,reservoir,thrust,transient,gate,wet,lim,solo[4];
    BQ detect,down,up;
    Bands b[2];
    Brain brain;
    EqualLevel level;
    Scene scene;
    int historyFrames,histIndex;
    float history[208][4],summary[4],balanceL,balanceR;
    float leftEnergy,rightEnergy,cross,levelFilter,impact,shortRate;
} Dsp;
typedef struct {float mix,delta,inpk,outpk,red,kick,attention;} Meter;
static double sinc(double x){return fabs(x)<1e-7?1:sin(PI*x)/(PI*x);}
static void init(Dsp *d,int fs){
    memset(d,0,sizeof *d);
    if(fs<32000||fs>192000)return;
    d->fs=fs;d->lim=1;d->levelFilter=coeff(fs,120);d->shortRate=coeff(fs,19);
    proMeterInit(&d->pm,fs);startBrain(&d->brain,fs);levelInit(&d->level,fs);
    for(int c=0;c<2;c++){
        Bands *b=&d->b[c];
        b->dc=eq(fs,c?44:16,.707,0,1);
        b->kick=eq(fs,78,.86,6,0);
        b->chest=eq(fs,255,.80,6,0);
        b->presence=eq(fs,1830,.79,6,0);
        b->edge=eq(fs,7400,.72,-5,0);
        b->highpass=eq(fs,335,.707,0,1);
        b->lp=eq(fs,88,.707,0,2);
        b->air=eq(fs,11500,.66,6,0);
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
    float previous[COUNT];
    if(d->ready)memcpy(previous,d->goal,sizeof previous);
    for(int j=0;j<COUNT;j++){
        float v=p[j];d->goal[j]=isfinite(v)?clip(v,lowLimit[j],highLimit[j]):standard[j];
    }
    /* Signed controls interpolate between stable filter outputs. */
    for(int j=BODY;j<=VOICE;j++)d->goal[j]=powf(10,d->goal[j]*.05f)-1;
    d->goal[TRIM]=powf(10,d->goal[TRIM]*.05f);
    // A preset switch invalidates the previous dry/wet energy ratio. Hold the
    // last gain across the 4 ms parameter ramp and relearn it from new audio.
    if(d->ready){
        int count=0;
        for(int j=PUNCH;j<=FOCUS;j++)if(fabsf(previous[j]-d->goal[j])>.002f)count++;
        if(count>=3){
            EqualLevel *v=&d->level;
            v->dry*=.006;v->wet*=.006;v->desired=v->gain;
            v->left=v->hop;v->settle=18*v->hop;
        }
    }
    if(!d->ready){
        memcpy(d->v,d->goal,sizeof d->v);d->wet=d->v[ON];
        d->solo[(int)d->v[SOLO]]=1;d->ready=1;
    }
}
static void process(Dsp *d,float *il,float *ir,float *ol,float *orr,int n,Meter *m){
    unsigned saved=_mm_getcsr();_mm_setcsr(saved|0x8040);
    float *p=d->v,span=1.f/(.012f*d->fs),inpk=0,outpk=0,least=1,high=0;
    double delta=0,energy=0;
    Scene *sc=&d->scene;Brain *br=&d->brain;
    memset(sc->rms,0,sizeof sc->rms);
    for(int i=0;i<n;i++){
        float l=clean(il[i]),r=clean(ir[i]);
        float mid=(l+r)*.5f,side=(l-r)*.5f;
        for(int j=1;j<COUNT;j++)p[j]+=d->kr*(d->goal[j]-p[j]);
        d->wet+=clip(d->goal[ON]-d->wet,-span,span);
        for(int j=0;j<4;j++)d->solo[j]+=d->kr*((j==(int)d->goal[SOLO])-d->solo[j]);
        for(int k=0;k<4;k++)br->from[k]+=d->kr*(br->to[k]-br->from[k]);
        follow(br,mid,side,p[AUTO],d->lim,d->thrust);
        float *z=br->applied,*feel=br->mood;
        float lift=feel[0],lead=feel[1],accent=feel[2];
        float x=step(&d->b[0].dc,mid),y=step(&d->b[1].dc,side);
        float up=step(&d->up,x),down=step(&d->down,x);
        float sub=clip(p[SUB]+z[0]*(1-.24f*d->thrust*p[AUTO]),-6,6);
        x+=sub*(sub>0?up-x:x-down)/6;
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
        tame=clip(tame-z[3]*.177f,-.17f,.93f);
        float drive=p[SNAP]*p[AUTO]*d->transient*(1-.46f*br->guard)*(1+.065f*accent+.07f*lift+.32f*feel[5]);
        float kick=step(&d->b[0].kick,x)-x, bass=step(&d->b[0].lp,x);
        float body=step(&d->b[0].chest,x)-x,vocal=step(&d->b[0].presence,x)-x;
        float bside=step(&d->b[1].chest,y)-y,vside=step(&d->b[1].presence,y)-y;
        /* Direct centre is never sent through a delayed cross-channel path. */
        float attack=p[PUNCH]*hit*(.82f-.15f*depth)*(1-.32f*br->guard)-.12f*depth*p[AUTO];
        // Preserve the leading edge. Reduce boom from sustained 78 Hz energy.
        d->impact+=d->shortRate*(hit-d->impact);
        float outline=sat((hit-d->impact)*2.1f);
        float shape=clip(-.77f*br->flare*(1-outline)-.13f*accent+.35f*feel[5]+1.34f*br->trimmed[2]+.075f*lift,-.91f,.62f);
        attack*=1+shape*p[AUTO];
        float shade=clip(.105f*z[4]-.061f*z[3],-.22f,.25f);
        float air=step(&d->b[0].air,x)-x,airS=step(&d->b[1].air,y)-y;
        // Local correction for attenuated midrange and missing onsets. Smooth when changing model.
        float pro=br->newDrive;
        attack*=1+pro*outline*clip(.085f+.17f*feel[5],0,.38f);
        attack+=br->motion[1]*p[AUTO]*(.065f+.61f*outline)*hit*(1-.46f*br->guard);
        float main=x+kick*attack+body*(.65f*p[BODY]+.15f*drive+(.119f+.035f*pro)*z[1]-.24f*pro*p[BODY])+shade*air
                  +vocal*(p[VOICE]+.24f*drive+(.148f+.07f*pro)*z[2]+.005f*lead+(.13f+.10f*pro)*feel[4]+(.49f+.12f*pro)*br->trimmed[1]-.46f*pro*p[VOICE]-.008f*lift)+tame*edge;
        float lateral=(y*(1-.055f*p[FOCUS])+bside*(1.6f*p[BODY]+.32f*drive+.102f*z[1]-.84f*pro*p[BODY])
                      +vside*((.48f-.28f*pro)*p[VOICE]-.105f*p[FOCUS]+.22f*drive+.072f*z[2])+tame*edgeS+shade*airS)*p[WIDTH]*(1+.11f*z[5])*(1+.053f*lift-.040f*lead);
        d->ptr=(d->ptr-1)&(RING-1);int idx=d->ptr;
        d->ring[0][idx]=d->ring[0][idx+RING]=mhi;
        d->ring[1][idx]=d->ring[1][idx+RING]=shi;
        // Real 16-send matrix, with dry direct path always separate. For unequal
        // L/R weights use the two off-diagonal M/S terms (important for solo).
        for(int k=0;k<16;k++)sc->gain[k]+=d->kr*(sc->target[k]-sc->gain[k]);
        sc->listen+=d->kr*((sc->solo!=0)-sc->listen);
        float direct=(sc->solo||d->goal[SOLO]>.5f)?0:1;
        sc->direct+=d->kr*(direct-sc->direct);
        float nearGain=(1-.36f*p[FOCUS])*clip(1-.63f*drive-.21f*hit,.12f,1);
        float wet=p[MATRIX]*p[ROOM]*clip(1-.28f*drive-.64f*br->from[2]*br->duck*p[AUTO],.18f,1);
        wet*=clip(1+.19f*lift-.16f*lead-.095f*accent,.60f,1.33f);
        wet*=1+.26f*br->motion[2];
        float mm=sc->direct*main,ss=sc->direct*lateral;
        if(p[MATRIX]>.0001f){
            const float mg[]={.077f,.038f,.027f,.019f,.014f,.022f,.016f,.012f};
            const float sg[]={0,.22f,.19f,.155f,.118f,.116f,.107f,.092f};
            for(int k=0;k<8;k++){
                int u=idx+d->delay[k],j=2*k;
                float lGain=sc->gain[j],rGain=k?sc->gain[j+1]:lGain;
                if(lGain+rGain<.00001f)continue;
                float cross=.5f*(lGain-rGain),both=.5f*(lGain+rGain);
                float split=d->solo[0]+(k>=5?d->solo[2]:(k>=3?d->solo[1]:0));
                float layer=k>=5?p[HEIGHT]:(k>=3?p[REAR]:1);
                float volume=layer*split*(wet+(1-wet)*sc->listen);
                float mGain=mg[k]*nearGain*volume,sGain=sg[k]*volume;
                float a=d->ring[0][u]*mGain,b=d->ring[1][u]*sGain;
                sc->rms[j]+=(a+b)*(a+b)*lGain*lGain;
                if(k)sc->rms[j+1]+=(a-b)*(a-b)*rGain*rGain;
                mm+=both*mGain*dot(d->ring[0]+u,d->h[k][0],d->n);
                if(k)ss+=both*sGain*dot(d->ring[1]+u,d->h[k][1],d->n);
                if(fabsf(cross)>.000001f){
                    mm+=cross*sGain*dot(d->ring[1]+u,d->h[k][0],d->n);
                    ss+=cross*mGain*dot(d->ring[0]+u,d->h[k][1],d->n);
                }
            }
            float lfe=(.16f*kick+.032f*bass)*sc->gain[1]*(d->solo[0]+d->solo[3])*(wet+(1-wet)*sc->listen);
            sc->rms[1]+=lfe*lfe;mm+=lfe;
        }
        float balance=br->from[3];
        float gain=normalizeStereo(&d->level,l,r,mm+ss,mm-ss,p[TRIM],sc->listen>.002f||sc->solo||d->goal[SOLO]>.5f,d->kr);
        // Bounded correction of the live vs source phrase envelope after long-term matching.
        gain*=1+clip((.15f-.03f*pro)*feel[3]+(.32f-.12f*pro)*br->trimmed[0],-.105f,.094f);
        gain*=1+br->motion[0]*.075f;
        gain*=1+d->level.mask*br->participation*d->level.fine;
        gain+=(p[TRIM]-gain)*sc->listen;
        float a=(mm+ss)*gain*(1-fmaxf(0,balance)),b=(mm-ss)*gain*(1+fminf(0,balance));
        float peak=fmaxf(fabsf(a),fabsf(b));
        d->level.peakHold+=d->kl*(1-d->level.peakHold);
        if(peak*d->level.peakHold>.81f)d->level.peakHold=.81f/peak;
        d->lim=levelProtect(&d->level,peak,d->level.peakHold);
        float q=d->wet;
        d->dry+=clip(d->dryTarget-d->dry,-span,span);
        float dl=d->dry*l,dr=d->dry*r;
        a*=d->lim;b*=d->lim;
        d->lim*=intersample(&d->level,&a,&b);
        monitorMatch(&d->level,a,b,br->participation,sc->listen>.002f);
        observeWet(br,a,b,sc->listen>.002f);
        float left=q==0?dl:dl+q*(a-dl),right=q==0?dr:dr+q*(b-dr);
        proMeterTick(&d->pm,l,r,left,right);
        ol[i]=left;orr[i]=right;
        d->leftEnergy+=d->levelFilter*(left*left-d->leftEnergy);
        d->rightEnergy+=d->levelFilter*(right*right-d->rightEnergy);
        d->cross+=d->levelFilter*(left*right-d->cross);
        float *v=d->summary;
        v[0]=fminf(v[0],left);v[1]=fmaxf(v[1],left);
        v[2]=fminf(v[2],right);v[3]=fmaxf(v[3],right);
        if(++d->historyFrames>=d->fs/50){
            memcpy(d->history[d->histIndex],v,4*sizeof(float));
            d->histIndex=(d->histIndex+1)%208;d->historyFrames=0;memset(v,0,4*sizeof(float));
        }
        inpk=fmaxf(inpk,fmaxf(fabsf(l),fabsf(r)));outpk=fmaxf(outpk,fmaxf(fabsf(left),fabsf(right)));
        least=fminf(least,d->lim);high=fmaxf(high,hit);
        delta+=(left-l)*(left-l)+(right-r)*(right-r);energy+=l*l+r*r;
    }
    for(int j=0;j<16;j++)sc->meter[j]=sqrtf(sc->rms[j]/n);
    *m=(Meter){d->wet,(float)sqrt(delta/(energy+1e-12)),inpk,outpk,least,high,d->transient};
    _mm_setcsr(saved);
}
#endif // OBSERVE_ONLY
