/* Shared by the offline extractor and the audio plug-in, once per 50 ms.
   In addition to the original 14 ratios, measure local dynamics relative
   to this song's recent history. No running state is indexed by song. */
#pragma once
#define EX_IN 30
#define EX_OUT 9
typedef struct {
    float x[EX_IN],context[8],onset[3],spread[3];
    int filled;
} Expression;
static float ratioDB(float a,float b){return clip(10*log10f((a+1e-10f)/(b+1e-10f)),-32,32);}
static float broad(const float *v){
    return .22f*v[0]+.36f*v[1]+.42f*v[2]+.38f*v[3]+.19f*v[4]+.56f*(v[6]+v[7]);
}
static void describe(Expression *e,const Sense *s){
    float *x=e->x,*avg=e->context;
    memcpy(x,s->feature,14*sizeof(float));
    if(!e->filled && s->level>2e-7f){memcpy(avg,s->fast,sizeof(e->context));e->filled=1;}
    for(int j=0;j<8;j++)avg[j]+=.0071174f*(s->fast[j]-avg[j]);
    const float *a=s->fast,*b=s->slow,*z=s->instant;
    float shortP=broad(a),medP=broad(b),longP=broad(avg);
    x[14]=ratioDB(shortP,medP);
    x[15]=ratioDB(medP,longP);
    x[16]=ratioDB(shortP,longP);
    int ids[4]={3,0,7,4};
    for(int i=0;i<4;i++)x[17+i]=ratioDB(a[ids[i]],avg[ids[i]])-x[16];
    x[21]=ratioDB(z[0],b[0]);
    x[22]=ratioDB(z[3],b[3]);
    x[23]=ratioDB(broad(z),medP);
    for(int i=0;i<3;i++){
        float u=x[21+i];
        e->onset[i]+=.118f*(fmaxf(0,u)-e->onset[i]);
        e->spread[i]+=.041f*(fminf(fabsf(u),12)-e->spread[i]);
        x[24+i]=e->onset[i];x[27+i]=e->spread[i];
    }
}
