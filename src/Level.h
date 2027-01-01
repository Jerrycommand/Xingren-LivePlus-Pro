/* Short-memory K-weighted servo. Never delay the samples to collect a window.
   Follows the energy *ratio* of parallel paths. Gain is shared by L and R.
   This is not an integrated BS.1770 meter. Verify files independently. */
typedef struct {
    BQ pre[6],hp[6];
    double inPower,played,latest;
    float targetFine,fine,tracking,integrate;
    double dry,wet;
    float rate,speed,desired,gain,mask,enabled,offset,trim,shown,peakHold;
    int hop,left,pos,keep,settle;
    float retarget;
    float memory[2][32],filt[3][12],guard,release;
} EqualLevel;
static void levelInit(EqualLevel *v,int fs){
    double k=tan(PI*1681.974450955533/fs),q=.7071752369554196;
    double vh=pow(10.,3.999843853973347/20.),vb=pow(vh,.4996667741545416);
    double a=1+k/q+k*k;
    BQ pre={(vh+vb*k/q+k*k)/a,2*(k*k-vh)/a,(vh-vb*k/q+k*k)/a,
             2*(k*k-1)/a,(1-k/q+k*k)/a,0,0};
    k=tan(PI*38.13547087602444/fs);q=.5003270373238773;a=1+k/q+k*k;
    BQ hp={1,-2,1,2*(k*k-1)/a,(1-k/q+k*k)/a,0,0};
    v->tracking=coeff(fs,650);v->integrate=coeff(fs,500);
    for(int i=0;i<6;i++){v->pre[i]=pre;v->hp[i]=hp;}
    v->speed=coeff(fs,85);v->retarget=coeff(fs,18);v->rate=coeff(fs,370);
    v->gain=v->desired=.85f;v->mask=v->enabled=v->offset=v->trim=v->peakHold=1;
    v->hop=v->left=fs/100;
    v->guard=1;v->release=coeff(fs,2.4);
    for(int k=0;k<3;k++){
        double sum=0;
        for(int i=0;i<12;i++){
            double x=6-i-.25*(k+1);
            double f=sin(PI*x)/(PI*x)*(.42+.5*cos(PI*x/6)+.08*cos(PI*x/3));
            v->filt[k][i]=f;sum+=f;
        }
        for(int j=0;j<12;j++)v->filt[k][j]/=sum;
    }
}
static inline double weighted(EqualLevel *v,int i,float x){
    double y=step(&v->hp[i],step(&v->pre[i],x));return y*y;
}
static inline float normalizeStereo(EqualLevel *v,float l,float r,float a,float b,float manual,int audition,float ramp){
    double ref=weighted(v,0,l)+weighted(v,1,r);
    v->latest=ref;
    double mix=weighted(v,2,a)+weighted(v,3,b);
    if(!audition){
        v->dry+=v->rate*(ref-v->dry);
        v->wet+=v->rate*(mix-v->wet);
    }
    if(--v->left<=0){
        v->left=v->hop;
        if(v->dry>2e-6 && v->wet>1e-7 && !audition)
            v->desired=clip(sqrt(v->dry/v->wet),.42,1.45);
    }
    float speed=v->speed;
    if(v->settle>0){--v->settle;speed=v->retarget;}
    v->gain+=speed*(v->desired-v->gain);
    v->mask+=ramp*(v->enabled-v->mask);
    v->trim+=ramp*(v->offset-v->trim);
    v->shown=manual+v->mask*(v->gain*v->trim-manual);
    return v->shown;
}
// Slow, bounded K-weighted post-limiter compensation for Gen 2. The dry path
// is never touched. No adjustment during solo, manual gain, or virtual silence.
static inline void monitorMatch(EqualLevel *v,float a,float b,float strength,int solo){
    double energy=weighted(v,4,a)+weighted(v,5,b);
    int eligible=!solo && v->enabled>.5f && strength>.02f;
    if(eligible){
        double target=v->latest*v->trim*v->trim;
        v->inPower+=v->tracking*(target-v->inPower);
        v->played+=v->tracking*(energy-v->played);
    }
    if(v->left==v->hop){
        if(!eligible||v->inPower<1e-5||v->played<1e-6)v->targetFine=0;
        else{
            float diff=sqrt(v->inPower/v->played)-1;
            v->targetFine=clip(.93f*v->fine+.46f*clip(diff,-.15f,.15f),-.043f,.108f);
        }
    }
    v->fine+=v->integrate*(v->targetFine-v->fine);
}
static inline float levelProtect(EqualLevel *v,float peak,float legacy){
    // Smooth slope at the knee. Only the larger channel sets the gain.
    float limited=1;
    if(peak>.78f){
        float u=peak-.78f;
        float z=u/.148f;z*=z;
        limited=(.78f+u/sqrtf(sqrtf(1+z*z)))/peak;
    }
    return legacy+(limited-legacy)*v->mask;
}
// Oversample the already levelled wet path. The 15-sample wet delay allows
// detecting between-sample peaks before they leave the plug-in. Dry stays direct.
static inline float intersample(EqualLevel *v,float *a,float *b){
    int j=v->pos=(v->pos-1)&15;
    v->memory[0][j]=v->memory[0][j+16]=*a;
    v->memory[1][j]=v->memory[1][j+16]=*b;
    float pk=0;
    for(int ch=0;ch<2;ch++){
        const float *s=v->memory[ch]+j;
        pk=fmaxf(pk,fabsf(s[6]));
        for(int i=0;i<3;i++){
            const float *f=v->filt[i];float val=0;
            for(int x=0;x<12;x++)val+=s[x]*f[x];
            pk=fmaxf(pk,fabsf(val));
        }
    }
    if(v->keep>0)v->keep--;
    else v->guard+=v->release*(1-v->guard);
    if(pk*v->guard>.921f){v->guard=.921f/pk;v->keep=16;}
    *a=v->memory[0][j+15]*v->guard;
    *b=v->memory[1][j+15]*v->guard;
    return v->guard;
}
