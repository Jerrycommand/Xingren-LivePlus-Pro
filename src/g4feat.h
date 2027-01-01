#pragma once
#include <stddef.h>
#include "expression.h"
#define GX 84
typedef struct {
    float w[512],cs[256],sn[256],notes[128];
    int rev[512],pc[128],stride,cell;
    float samples[512],prev[128],prior[12],tonal[12];
    int pos,sub,n,beatPos,age,valid;
    float sum,lr,ll,rr,fast[3],slow[3],cellPow,hit,breaks,rhythm[640],stability,bpm;
    float pitch,confidence,held,slide,wiggle,smooth[6][5],prototypes[110][17],repeat;
    float x[GX];
} Music4;
static void resetMusic4(Music4 *m){
    // Preserve only precomputed tables and immutable sampling configuration.
    memset((char*)m+offsetof(Music4,samples),0,sizeof(*m)-offsetof(Music4,samples));
}
static void musicStart(Music4 *m,int fs){
    memset(m,0,sizeof *m);
    m->stride=(int)(fs/12000.f+.5f);m->cell=(fs+50)/100;
    for(int i=0;i<512;i++){
        m->w[i]=.5f-.5f*cos(2*PI*i/511);
        int r=0;for(int u=i,k=0;k<9;k++,u>>=1)r=r*2+(u&1);m->rev[i]=r;
        if(i<256){m->cs[i]=cos(2*PI*i/512);m->sn[i]=-sin(2*PI*i/512);}
        if(i>0&&i<128){m->notes[i]=69+12*log2((double)i*fs/(m->stride*512*440.));m->pc[i]=((int)floorf(m->notes[i]+.5f)+120)%12;}
    }
}
static inline void musicTick(Music4*m,float a,float b){
    m->lr+=a*a-b*b;m->ll+=(a+b)*(a+b);m->rr+=(a-b)*(a-b);
    m->sum+=a;
    if(++m->sub==m->stride){m->samples[m->pos]=m->sum/m->stride;m->pos=(m->pos+1)&511;m->sub=0;m->sum=0;}
    m->cellPow+=a*a+b*b;
    if(++m->n==m->cell){
        float p=m->cellPow/m->cell;
        float t=sat((p-m->fast[0])/(p+m->fast[0]+1.e-6f));
        m->fast[0]+=.29f*(p-m->fast[0]);m->hit=fmaxf(t,m->hit);
        m->breaks+=.036f*((t>.21f?1.f:0.f)-m->breaks);
        m->rhythm[m->beatPos]=t;m->beatPos=(m->beatPos+1)%640;
        m->cellPow=0;m->n=0;
    }
}
static void rhythm4(Music4*m){
    float best=0;int lag=0;
    for(int j=30;j<=100;j++){
        float aa=0,bb=0,ab=0;
        for(int k=0;k<380;k++){
            int h=m->beatPos+639-k;
            float a=m->rhythm[h%640],b=m->rhythm[(h-j)%640];aa+=a*a;bb+=b*b;ab+=a*b;
        }
        float q=ab/sqrtf(aa*bb+1e-7f);
        if(q>best){best=q;lag=j;}
    }
    m->stability=sat((best-.31f)*2.0f);
    if(best>.42f&&lag)m->bpm=6000.f/lag;
}
static void spectrum4(Music4*m,float *o){
    float re[512],im[512]={0},amp[128],ch[12]={0};
    for(int j=0;j<512;j++)re[m->rev[j]]=m->w[j]*m->samples[(m->pos+j)&511];
    for(int z=1;z<512;z+=z){
        for(int base=0;base<512;base+=z+z)for(int j=0;j<z;j++){
            int k=j*(256/z),a=j+base,b=a+z;
            float r=m->cs[k]*re[b]-m->sn[k]*im[b],s=m->sn[k]*re[b]+m->cs[k]*im[b];
            re[b]=re[a]-r;im[b]=im[a]-s;re[a]+=r;im[a]+=s;
        }
    }
    float mass=1e-7f,ctr=0,flat=0,rough=0,flux=0,total=1e-7f;
    for(int k=1;k<128;k++){
        float v=amp[k]=sqrtf(re[k]*re[k]+im[k]*im[k]+1e-12f);
        mass+=v;ctr+=v*k;flat+=logf(v);
        if(k>=5&&k<=70){ch[m->pc[k]]+=v;total+=v;}
        if(k>=4)rough+=fminf(amp[k-3],v);
    }
    for(int j=1;j<128;j++){
        float v=amp[j]/mass;flux+=fmaxf(0,v-m->prev[j]);m->prev[j]=v;
    }
    o[38]=ctr/mass;o[39]=flux;o[40]=expf(flat/127)*127/mass;o[41]=rough/mass;
    float peak=0;int root=5;
    for(int j=5;j<32;j++){
        float v=amp[j]+.55f*amp[2*j]+.35f*amp[3*j]+.24f*amp[4*j];
        if(v>peak){peak=v;root=j;}
    }
    float v=sat((peak/mass-.09f)*4.7f)*sat(1-1.9f*o[40])*sat((o[51]+.25f)*1.5f);
    float pitch=m->notes[root],slope=clip(pitch-m->pitch,-5,5)*v*m->confidence;
    float confidence=v*m->confidence;
    m->held+=.1f*((fabsf(slope)<.9f?confidence:0)-m->held);
    m->wiggle+=.2f*(fabsf(slope-m->slide)-m->wiggle);m->slide=slope;
    o[42]=v;o[43]=slope;o[44]=m->held;o[45]=m->wiggle;
    m->pitch=pitch;m->confidence=v;
    float change=0,entropy=0,tension=0,mode=0;
    for(int k=0;k<12;k++){
        float a=ch[k]/total;
        m->tonal[k]+=.095f*(a-m->tonal[k]);o[72+k]=m->tonal[k];
        change+=fabsf(a-m->prior[k]);m->prior[k]=a;
        entropy-=a*logf(a+1e-8f);
        tension+=a*(ch[(k+1)%12]+ch[(k+6)%12]*.5f)/total;
        mode+=a*(ch[(k+4)%12]-ch[(k+3)%12])/total;
    }
    o[47]=change;o[48]=entropy;o[49]=tension;o[50]=mode;
}
static void musicDescribe(Music4*m,const Sense*s,const Expression*e){
    float *o=m->x;memcpy(o,e->x,30*sizeof(float));
    o[30]=10*log10f(broad(s->fast)+1e-10f);
    o[31]=m->hit;m->hit=0;
    o[32]=sat(1-fabsf(o[21])*.125f)*sat((o[0]+10)*.08f);
    o[33]=clip(o[21]-o[22],-20,20);
    o[34]=m->breaks;
    if(m->age>=100&&!(m->age%10))rhythm4(m);
    o[35]=m->stability;o[36]=(m->bpm-115)*m->stability;
    o[37]=m->breaks*(1-m->stability);
    o[51]=clip(m->lr/sqrtf(m->ll*m->rr+1e-8f),-1,1);m->ll=m->rr=m->lr=0;
    spectrum4(m,o);
    o[46]=o[4]+10*o[40];o[52]=o[5]-o[11];o[53]=o[12]-o[13];
    // Features are all relative to the stream. No song boundaries are assumed.
    int gates[]={30,31,2,34,5};float alpha[]={.18126925f,.04877058f,.0124222f,.00312012f,.00083299f,.00041658f};
    if(s->level>2e-7f){
        for(int j=0;j<6;j++)for(int k=0;k<5;k++){
            float *a=m->smooth[j]+k,v=o[gates[k]];
            if(!m->valid)*a=v;
            else *a+=alpha[j]*clip(v-*a,k==0?-18:-32,k==0?18:32);
        }
        m->valid=1;
    }
    for(int j=0;j<3;j++)for(int k=0;k<5;k++)
        o[54+j*5+k]=m->smooth[j][k]-m->smooth[j+2][k];
    o[69]=m->smooth[3][0]-m->smooth[5][0];
    float current[17];memcpy(current,o+72,12*sizeof(float));
    for(int k=0;k<5;k++)current[12+k]=m->smooth[1][k]*(k==1||k==3?.7f:.028f);
    if(!(m->age%20)){
        float dist=100;
        int t=m->age/20;
        for(int j=8;j<=110&&j<=t;j++){
            float q=0;
            for(int i=0;i<17;i++){
                float a=current[i]-m->prototypes[(t-j)%110][i];q+=a*a;
            }
            dist=fminf(dist,q);
        }
        m->repeat=1/(1+25*dist);
        memcpy(m->prototypes[t%110],current,sizeof current);
    }
    o[70]=m->repeat;o[71]=fabsf(o[54])+fabsf(o[58])+.5f*fabsf(o[56])+o[47];
    m->age++;
}
