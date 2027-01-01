#pragma once
#include <math.h>
#include <string.h>
#include <xmmintrin.h>

/* 28 nominal 1/3-octave centres, unit peak at fc. TPT bandpass at native
   sample rate. SIMD lanes share one coefficient set: inL,inR,outL,outR.
   Only metering state is touched. There is no look-ahead or block delay.
   Power is an 80 ms exponentially weighted mean, not a peak or an FFT bin.
   No signal processing outside this file depends on these values. */
enum { PRO_BANDS=28 };
typedef struct {
    __m128 a,b,c,ic1,ic2,power;
} ProMeterBand;
typedef struct {
    ProMeterBand band[PRO_BANDS];
    __m128 averaging;
    int count;
} ProMeter;
static inline void proMeterInit(ProMeter *m, float fs) {
    static const float centres[PRO_BANDS]={
        31.5f,40,50,63,80,100,125,160,200,250,315,400,500,630,
        800,1000,1250,1600,2000,2500,3150,4000,5000,6300,8000,10000,12500,16000
    };
    memset(m,0,sizeof(*m));
    if (!(fs>0)) return;
    m->averaging=_mm_set1_ps((float)(1.0-exp(-1.0/(fs*.080))));
    for (int i=0; i<PRO_BANDS && centres[i]<.499f*fs; ++i) {
        double g=tan(3.141592653589793*centres[i]/fs);
        double a=1.0/(1.0+g*(.2315633301690337+g));
        m->band[i].a=_mm_set1_ps((float)a);
        m->band[i].b=_mm_set1_ps((float)(a*g));
        m->band[i].c=_mm_set1_ps((float)(2*g));
        ++m->count;
    }
}
static inline void proMeterTick(ProMeter *m,float il,float ir,float ol,float or_) {
    const __m128 x=_mm_setr_ps(il,ir,ol,or_);
    for (int i=0; i<m->count; ++i) {
        ProMeterBand *q=m->band+i;
        __m128 mid=_mm_add_ps(_mm_mul_ps(q->a,q->ic1),_mm_mul_ps(q->b,_mm_sub_ps(x,q->ic2)));
        q->ic1=_mm_sub_ps(_mm_add_ps(mid,mid),q->ic1);
        q->ic2=_mm_add_ps(q->ic2,_mm_mul_ps(q->c,mid));
        q->power=_mm_add_ps(q->power,_mm_mul_ps(m->averaging,_mm_sub_ps(_mm_mul_ps(mid,mid),q->power)));
    }
}
/* Publish linear power, both channels weighted equally even for out-of-phase audio.
   The receiving UI can reserve log10 and drawing work for the visible frame. */
static inline void proMeterReport(const ProMeter *m,volatile float *dst) {
    const float gain=.5f*.23156333f*.23156333f;
    for (int i=0; i<PRO_BANDS; ++i) {
        float p[4];
        _mm_storeu_ps(p,m->band[i].power);
        dst[i]=(p[0]+p[1])*gain;
        dst[i+PRO_BANDS]=(p[2]+p[3])*gain;
    }
}
