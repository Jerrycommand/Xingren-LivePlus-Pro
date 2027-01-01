#pragma once
#include "g4weights.h"
// Cooperative inference. The sound path consumes the last committed control vector.
// At most eight rows of one layer per sample. No worker, queue, wait or catch-up loop.
typedef struct {
    float x[84],z[14],h[2][GH],raw[8];
#if GT
    float prev[3][33][GH];
#endif
    int phase,row,index,filled,used,silent;
    unsigned failures;
} Run4;
static void cancel4(Run4 *s){s->phase=s->row=s->filled=s->index=s->used=0;}
static void start4(Run4 *s,const float *x){
    for(int i=0;i<84;i++)s->x[i]=clip((x[i]-g_mean[i])*g_inv[i],-3.5f,3.5f);
    float *r=s->raw;
    r[0]=(.52f*x[15]+.48f*x[16])/2.3f;
    r[1]=(.60f*x[17]+.40f*(x[2]+4)-.08f*x[18])/1.95f;
    r[2]=(.70f*(x[24]-.85f)+.28f*(x[26]-.66f)+.052f*x[12])/.74f;
    r[3]=.22f*x[54]+.16f*x[59]+.07f*x[64]+.03f*x[69];
    r[4]=.19f*x[14]+.13f*x[21]+.14f*x[54]+.28f*tanhf(r[3]);
    r[5]=8*(x[34]-.12f)+.8f*(x[39]-.35f);r[6]=2.7f*(x[32]-.35f);r[7]=.23f*x[52]+.17f*x[58];
    for(int j=0;j<8;j++)r[j]=clip(r[j],-2.5f,2.5f);
    s->phase=1;s->row=s->used=0;
}
static inline float g4dot(const float *x,const float *w,int n){
    __m128 a=_mm_setzero_ps();int i=0;
    for(;i+3<n;i+=4)a=_mm_add_ps(a,_mm_mul_ps(_mm_loadu_ps(x+i),_mm_loadu_ps(w+i)));
    float v[4];_mm_storeu_ps(v,a);float q=(v[0]+v[2])+(v[1]+v[3]);
    for(;i<n;i++)q+=x[i]*w[i];return q;
}
// Return 1 only when a complete finite vector is ready. Deadlines are in samples,
// independent of wall clock, host block partitioning or scheduler preemption.
static int slice4(Run4 *s){
    if(++s->used>80)return -1;
    int k=s->phase-1,rows=k==4?14:GH;
    const float *ws[]={g_W0,g_W1,g_W2,g_W3,g_W4},*bs[]={g_B0,g_B1,g_B2,g_B3,g_B4};
    const float *x=k?s->h[(k-1)&1]:s->x;float *y=k==4?s->z:s->h[k&1];
    int n=k?GH:84,end=s->row+8;if(end>rows)end=rows;
    for(int j=s->row;j<end;j++){
        float v=bs[k][j];
#if GT
        if(k>0&&k<4){
            int d=1<<(2*(k-1));
            const float *w=ws[k]+j*GH*3;
            if(s->filled>=2*d)v+=g4dot(s->prev[k-1][(s->index+33-2*d)%33],w,GH);
            if(s->filled>=d)v+=g4dot(s->prev[k-1][(s->index+33-d)%33],w+GH,GH);
            v+=g4dot(x,w+2*GH,GH);
        }else
#endif
        v+=g4dot(x,ws[k]+j*n,n);
        if(k==4&&j>=6)v+=s->raw[j-6];
        if(!isfinite(v))return -1;
        y[j]=k>0&&k<4?x[j]+.55f*tanhf(v):tanhf(v);
    }
    s->row=end;
    if(end<rows)return 0;
#if GT
    if(k>0&&k<4)memcpy(s->prev[k-1][s->index],x,sizeof(float)*GH);
#endif
    s->row=0;
    if(k<4){s->phase++;return 0;}
    s->index=(s->index+1)%33;if(s->filled<33)s->filled++;
    s->phase=0;return 1;
}
