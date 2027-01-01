#include "model.h"
typedef struct {
    Sense signal;
    float alpha,confidence,est[FOUT],applied[FOUT],aim[FOUT],limAvg,adapt;
    float from[4],to[4],duck,guard;
    unsigned updates;
} Brain;
static inline void dense(float *out,const float *x,int n,int m,const float *w,const float *bias){
    for(int j=0;j<m;j++){
        float sum=bias[j];
        for(int k=0;k<n;k++)sum+=x[k]*w[k*m+j];
        out[j]=tanhf(sum);
    }
}
static void predict(const float *f,float *dst){
    float x[FIN],a[32],b[20],c[12];
    for(int i=0;i<FIN;i++)x[i]=clip((f[i]-net_mu[i])*net_inv[i],-3,3);
    dense(a,x,14,32,net_p0,net_p1);
    dense(b,a,32,20,net_p2,net_p3);
    dense(c,b,20,12,net_p4,net_p5);
    dense(dst,c,12,6,net_p6,net_p7);
    for(int i=0;i<6;i++)dst[i]=net_center[i]+4*dst[i];
}
static void startBrain(Brain *b,int fs){
    senseInit(&b->signal,fs);
    b->alpha=coeff(fs,180);
    b->adapt=coeff(fs,325);
}
// Confidence here means signal availability and distance from training ranges,
// not a probability estimate. No lookahead is introduced by the analysis hop.
static inline void follow(Brain *b,float mid,float side,float smart,float limit,float hit){
    b->limAvg+=b->adapt*((1-limit)-b->limAvg);
    if(senseTick(&b->signal,mid,side)){
        float *f=b->signal.feature,range=0;
        for(int i=0;i<12;i++)range+=fmaxf(0,fabsf((f[i]-net_mu[i])*net_inv[i])-2.6f);
        float conf=sat((b->signal.level-2e-7f)*120000)*sat(1.2f-.115f*range);
        b->confidence=conf;
        if(b->from[0]>.0001f&&conf>.001f){
            predict(f,b->est);
            ++b->updates;
        }else memset(b->est,0,sizeof b->est);
        float *v=b->est,k=b->from[0]*conf;
        // Floors keep a crowd-heavy reference from burying the lead or collapsing width.
        b->aim[0]=clip(k*(v[0]*.95f+.48f),-2.65f,1.4f);
        b->aim[1]=clip(k*(v[1]*.86f-.40f),-1.9f,1.35f);
        b->aim[2]=clip(k*(v[2]*.95f-.34f),-1.85f,1.35f);
        b->aim[3]=clip(k*(v[3]+1.25f),-1.55f,1.8f);
        b->aim[4]=clip(k*(v[4]+1.05f),-2.1f,2.2f);
        b->aim[5]=clip(k*(v[5]*.58f+.33f),-1.25f,1.f);
    }
    for(int i=0;i<6;i++)b->applied[i]+=b->alpha*(b->aim[i]-b->applied[i]);
    // Long reductions ease the onset drive. Short reductions never pull down the entire mix.
    b->guard=smart*b->from[1]*sat(5*b->limAvg);
    float sideRatio=b->signal.fast[7]/(b->signal.fast[6]+b->signal.fast[7]+1e-7f);
    float amount=sat((sideRatio-.2f)*2.25f)*.44f+.32f*hit;
    b->duck+=(amount-b->duck)*b->adapt*4;
}
typedef struct {
    uint32_t mask,mute,solo,version;
    float controls[4],gains[16];
} Options;
typedef struct {
    float gain[16],target[16],rms[16],meter[16],direct,send,listen;
    uint32_t mask,solo,mute;
    int ready;
} Scene;
static void sceneSet(Scene *s,Brain *b,const Options *o){
    int valid=o->version==3;
    uint32_t mask=valid?(o->mask&65535):65535;
    uint32_t solo=valid?(o->solo&mask):0;
    s->mute=valid?(o->mute&mask):0;s->mask=mask;s->solo=solo;
    const float normal[4]={1,1,1,0};
    for(int i=0;i<4;i++){
        b->to[i]=(valid&&isfinite(o->controls[i]))?clip(o->controls[i],i==3?-1:0,i==3?1:1.5f):normal[i];
        if(!s->ready)b->from[i]=b->to[i];
    }
    for(int i=0;i<16;i++){
        float g=valid&&isfinite(o->gains[i])?clip(o->gains[i],0,1.9952623f):1;
        s->target[i]=((solo?solo:(mask&~s->mute))&(1u<<i))?g:0;
        if(!s->ready)s->gain[i]=s->target[i];
    }
    if(!s->ready){s->direct=!solo;s->listen=!!solo;}
    s->ready=1;
}
