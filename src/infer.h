#include "model.h"
#include "expression.h"
#include "live4.h"
typedef struct {
    Sense signal,output;
    Expression rendered;
    float trimAim[3],trimmed[3];
    Expression phrase;
    int network,observed;
    float participation,desiredNet,flare,desiredFlare,intensity,feeling[3],targetMood[6],mood[6],ease[3];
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
static inline void rawExpression(const float *x,float *v){
    v[0]=(.52f*x[15]+.48f*x[16])/2.3f;
    v[1]=(.60f*x[17]+.40f*(x[2]+4)-.08f*x[18])/1.95f;
    v[2]=(.70f*(x[24]-.85f)+.28f*(x[26]-.66f)+.052f*x[12])/.74f;
}
static void predictV4(const Expression *e,float *dst,float *feeling,float *offset){
    const float *f=e->x;
    float u[EX_IN],a[48],b[32],c[20];
    for(int i=0;i<EX_IN;i++)u[i]=clip((f[i]-live4_mu[i])*live4_inv[i],-3.5f,3.5f);
    // The source provides a residual connection to each member's final layer.
    float raw[3];rawExpression(f,raw);
    float result[EX_OUT]={0};
    for(int h=0;h<3;h++){
        dense(a,u,EX_IN,48,live4_p0+h*EX_IN*48,live4_p1+h*48);
        dense(b,a,48,32,live4_p2+h*48*32,live4_p3+h*32);
        dense(c,b,32,20,live4_p4+h*32*20,live4_p5+h*20);
        for(int j=0;j<EX_OUT;j++){
            float sum=live4_p7[h*EX_OUT+j];
            for(int i=0;i<20;i++)sum+=c[i]*live4_p6[(h*20+i)*EX_OUT+j];
            if(j>=6)sum+=clip(raw[j-6],-2.5f,2.5f);
            result[j]+=tanhf(sum)/3;
        }
    }
    for(int j=0;j<EX_OUT;j++){
        if(j<6)dst[j]=5*result[j];
        else{
            int k=j-6;float base=clip(raw[k],-2.5f,2.5f);
            feeling[k]=tanhf(LIVE_SCALE*atanhf(clip(result[j],-.999999f,.999999f)));
            offset[k]=feeling[k]-tanhf(base);
        }
    }
}
static void startBrain(Brain *b,int fs){
    senseInit(&b->signal,fs);senseInit(&b->output,fs);
    b->alpha=coeff(fs,180);b->network=2;b->intensity=1;
    b->ease[0]=coeff(fs,135);b->ease[1]=coeff(fs,82);b->ease[2]=coeff(fs,45);
    b->adapt=coeff(fs,325);
}
// Confidence here means signal availability and distance from training ranges,
// not a probability estimate. No lookahead is introduced by the analysis hop.
// Keep per-phrase control causal: the measured wet response affects only future samples.
static inline void observeWet(Brain *b,float l,float r,int audition){
    if(!senseTick(&b->output,.5f*(l+r),.5f*(l-r)))return;
    describe(&b->rendered,&b->output);
    if(audition||b->network!=2||b->desiredFlare<=.0001f){
        memset(b->trimAim,0,sizeof b->trimAim);return;
    }
    const float *x=b->rendered.x;
    float actual[3];rawExpression(x,actual);
    for(int j=0;j<3;j++)
        b->trimAim[j]=clip((b->feeling[j]-tanhf(clip(actual[j],-2.5f,2.5f)))*b->desiredFlare,-.52f,.52f);
}
static inline void follow(Brain *b,float mid,float side,float smart,float limit,float hit){
    b->limAvg+=b->adapt*((1-limit)-b->limAvg);
    if(senseTick(&b->signal,mid,side)){
        describe(&b->phrase,&b->signal);
        float *f=b->signal.feature,range=0;
        int v2=b->network==2;
        for(int i=0;i<12;i++){
            float z=v2?(f[i]-live4_mu[i])*live4_inv[i]:(f[i]-net_mu[i])*net_inv[i];
            range+=fmaxf(0,fabsf(z)-2.6f);
        }
        float conf=sat((b->signal.level-2e-7f)*120000)*sat(1.2f-.115f*range);
        b->confidence=b->network?conf:0;
        const int enabled=b->network&&b->from[0]>.0001f&&conf>.001f;
        float delta[3]={0};
        memset(b->feeling,0,sizeof b->feeling);
        if(enabled){
            if(v2)predictV4(&b->phrase,b->est,b->feeling,delta);
            else predict(f,b->est);
            ++b->updates;
        }else memset(b->est,0,sizeof b->est);
        float *v=b->est,k=enabled?b->from[0]*conf:0;
        float amount=k*b->intensity;
        b->desiredNet=v2?sat(k):0;
        b->desiredFlare=v2?amount:0;
        for(int i=0;i<3;i++){
            b->targetMood[i]=clip(b->feeling[i]*amount,-1.45f,1.45f);
            b->targetMood[3+i]=clip(delta[i]*amount,-.55f,.55f);
        }
        if(v2){
            // Soften extremes from bandwidth-limited live feeds. Never turn audience
            // noise or a mono broadcast into a source for newly synthesised sound.
            b->aim[0]=clip(k*(v[0]*.91f-.10f),-2.65f,1.45f);
            b->aim[1]=clip(k*(v[1]*.91f-.29f),-1.88f,1.4f);
            b->aim[2]=clip(k*(v[2]*.74f-.25f),-1.45f,1.45f);
            b->aim[3]=clip(k*(v[3]*.78f+.80f),-1.5f,1.2f);
            b->aim[4]=clip(k*(v[4]*.72f+.86f),-1.55f,1.25f);
            b->aim[5]=clip(k*(v[5]*.53f+.06f),-1.05f,1.05f);
        }else{
            b->aim[0]=clip(k*(v[0]*.95f+.48f),-2.65f,1.4f);
            b->aim[1]=clip(k*(v[1]*.86f-.40f),-1.9f,1.35f);
            b->aim[2]=clip(k*(v[2]*.95f-.34f),-1.85f,1.35f);
            b->aim[3]=clip(k*(v[3]+1.25f),-1.55f,1.8f);
            b->aim[4]=clip(k*(v[4]+1.05f),-2.1f,2.2f);
            b->aim[5]=clip(k*(v[5]*.58f+.33f),-1.25f,1.f);
        }
        b->observed=b->network;
    }
    for(int i=0;i<6;i++){
        b->applied[i]+=b->alpha*(b->aim[i]-b->applied[i]);
        b->mood[i]+=b->ease[i%3]*(b->targetMood[i]-b->mood[i]);
    }
    for(int i=0;i<3;i++)b->trimmed[i]+=b->ease[i]*(b->trimAim[i]-b->trimmed[i]);
    b->participation+=b->ease[1]*(b->desiredNet-b->participation);
    b->flare+=b->ease[1]*(b->desiredFlare-b->flare);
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
