/* Causal analysis shared with the trainer. One observation per 50 ms.
   Channels: sub, body, reference, lead, edge, air, broad mid/side. */
#define FIN 14
#define FOUT 6
typedef struct {
    BQ filters[2][7];
    int count, stride;
    float ks,kl,fast[8],slow[8],feature[FIN],level,crest;
    double acc[8];
    float instant[8];
} Sense;
static void senseInit(Sense *s,int fs){
    const double f[7]={67,225,705,2090,6740,11300,1450},q[7]={.87,.88,.82,.86,1.1,1.35,.45};
    memset(s,0,sizeof *s);s->stride=(int)(fs*.05+.5);
    s->ks=1-expf(-.05f/.22f);s->kl=1-expf(-.05f/1.25f);
    for(int c=0;c<2;c++)for(int i=0;i<7;i++){
        double t=2*PI*f[i]/fs,g=sin(t)/(2*q[i]),b=g/(1+g);
        s->filters[c][i]=(BQ){b,0,-b,-2*cos(t)/(1+g),(1-g)/(1+g),0,0};
    }
}
static void relative(const float *z,float *out){
    const int ix[6]={0,1,3,4,5,7};
    for(int k=0;k<6;k++)out[k]=10*log10f((z[ix[k]]+1e-10f)/(z[k==5?6:2]+1e-10f));
}
static inline int senseTick(Sense *s,float mid,float side){
    for(int i=0;i<7;i++){
        float l=step(&s->filters[0][i],mid),r=step(&s->filters[1][i],side);
        s->acc[i]+=l*l;
        if(i==6)s->acc[7]+=r*r;
        else if(i!=3)s->acc[i]+=r*r;
    }
    if(++s->count<s->stride)return 0;
    s->count=0;
    for(int i=0;i<8;i++){
        float t=(float)(s->acc[i]/s->stride);s->acc[i]=0;s->instant[i]=t;
        s->fast[i]+=s->ks*(t-s->fast[i]);
        s->slow[i]+=s->kl*(t-s->slow[i]);
    }
    relative(s->fast,s->feature);
    relative(s->slow,s->feature+6);
    for(int i=0;i<2;i++){
        int k=i?6:0;
        s->feature[12+i]=10*log10f((s->fast[k]+1e-10f)/(s->slow[k]+1e-10f));
    }
    s->level=s->fast[0]+s->fast[2]+s->fast[6]+s->fast[7];
    return 1;
}
