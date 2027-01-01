#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <stddef.h>
#include "stage.h"
/* Minimal x64 stereo effect ABI. The host owns the user field. */
typedef struct Effect Effect;
typedef intptr_t (*Callback)(Effect*,int,int,intptr_t,void*,float);
typedef void (*Audio)(Effect*,float**,float**,int);
struct Effect {
    int magic;Callback dispatch; Audio old;void (*set)(Effect*,int,float);float (*get)(Effect*,int);
    int programs,parameters,inputs,outputs,flags; intptr_t reserved[2];
    int delay,rq,oq;float ratio;void *object,*user;int id,version;
    Audio replace;void *dbl;char padding[56];
};
_Static_assert(offsetof(Effect,replace)==120,"x64");
typedef struct {
    int magic;LONG gen;float param[COUNT];float match;DWORD until;
    LONG ack,counter;int pid,fs;Meter meter;int isAudio;
    Options scene; // 128..223
    float correction[6],levels[16],confidence,guard,duck,corr,left,right; // 224..335
    unsigned updates;int writeAt;
    float features[14],est[6]; // 344..423
    LONG serial;
    float history[208][4]; // 428
    int manual;float trim,makeup; // 3756,3760,3764
    int model;float intensity;int selected;float movement[3],emotion[3]; // 3768..3803
    float spectrum[56];unsigned failures;float guide[5];
#ifdef G4LAB
    int probing;float forced[9];
#endif
} Bus;
_Static_assert(sizeof(Bus)<=4096 && offsetof(Bus,guide)==4032 && offsetof(Bus,spectrum)==3804 && offsetof(Bus,model)==3768 && offsetof(Bus,movement)==3780 && offsetof(Bus,manual)==3756 && offsetof(Bus,history)==428,"telemetry");
_Static_assert(offsetof(Bus,ack)==80 && offsetof(Bus,isAudio)==124,"protocol");
typedef struct {Effect e;Dsp d;volatile Bus *bus;LONG seen;int hostBypass,pid,isAudio;DWORD until;Options opt;} Unit;
static HMODULE module;
BOOL WINAPI DllMain(HINSTANCE h,DWORD event,LPVOID arg){
    (void)arg;if(event==DLL_PROCESS_ATTACH)module=h;return TRUE;
}
static void attach(Unit *u){
    wchar_t path[MAX_PATH]; DWORD n=GetModuleFileNameW(NULL,path,MAX_PATH);
    if(n&&n<MAX_PATH){wchar_t *name=wcsrchr(path,L'\\');u->isAudio=name&&!_wcsicmp(name+1,L"audiodg.exe");}
    u->pid=GetCurrentProcessId();
    n=GetModuleFileNameW(module,path,MAX_PATH);
    if(n<5||n>=MAX_PATH)return;
    wcscpy(path+n-4,L".bus");
    HANDLE file=CreateFileW(path,GENERIC_READ|GENERIC_WRITE,FILE_SHARE_READ|FILE_SHARE_WRITE|FILE_SHARE_DELETE,
                            NULL,OPEN_EXISTING,FILE_ATTRIBUTE_NORMAL,NULL);
    if(file==INVALID_HANDLE_VALUE)return;
    HANDLE map=GetFileSize(file,NULL)==4096?CreateFileMappingW(file,NULL,PAGE_READWRITE,0,4096,NULL):NULL;
    CloseHandle(file);
    if(map){
        u->bus=MapViewOfFile(map,FILE_MAP_WRITE,0,0,4096);CloseHandle(map);
        if(u->bus){volatile int touch=u->bus->magic;(void)touch;}
    }
}
static void render(Effect *e,float **in,float **out,int n){
    Unit *u=(Unit*)e;volatile Bus *b=u->bus;Dsp *d=&u->d;
    if(n<=0||!out||!in||!out[0]||!out[1]||!in[0]||!in[1])return;
    if(b&&b->magic==0x334f5246&&d->fs){
        LONG g=b->gen;
        if(!(g&1)&&g&&(!d->ready||g!=u->seen)){
            float p[COUNT];MemoryBarrier();
            for(int j=0;j<COUNT;j++)p[j]=b->param[j];
            int manual=b->manual;float offset=b->trim;DWORD until=b->until;
            Options settings=b->scene;int model=b->model;float intensity=b->intensity;
            MemoryBarrier();
            if(g==b->gen){
                if(u->hostBypass)p[ON]=0;
                u->until=until;
                d->dryTarget=1;
                d->level.enabled=manual==1?0:1;
                d->level.offset=powf(10,(isfinite(offset)?clip(offset,-12,0):0)*.05f);
                if(!d->ready){d->level.mask=d->level.enabled;d->level.trim=d->level.offset;}
                if(!d->ready)d->dry=d->dryTarget;
                int desired=model==-1?0:model==1?1:model==2?2:model==4?4:3;
                if(desired!=d->brain.network&&(desired==4||d->brain.network==4)){
                    cancel4(&d->brain.run);idle4(&d->brain);d->brain.slowGain=0;
                    d->brain.run.silent=0;resetMusic4(&d->brain.music);
                }
                d->brain.network=desired;
#ifdef G4LAB
                d->brain.probing=b->probing;for(int j=0;j<9;j++)d->brain.forced[j]=b->forced[j];
#endif
                d->brain.intensity=model!=0&&isfinite(intensity)?clip(intensity,0,1.5f):1;
                u->opt=settings;
                if(!isfinite(p[7])||p[7]<.5f){p[SOLO]=0;u->opt.solo=0;}
                sceneSet(&d->scene,&d->brain,&u->opt);
                target(d,p);u->seen=g;
            }
        }
        if(d->ready){
            if(d->goal[SOLO]>0 || u->opt.solo){
                LONG left=(LONG)(u->until-GetTickCount());
                if(left<=0 || left>10000){
                    d->goal[SOLO]=0;u->opt.solo=0;sceneSet(&d->scene,&d->brain,&u->opt);
                }
            }
            int previous=d->histIndex;
            Meter m;process(d,in[0],in[1],out[0],out[1],n,&m);
            if(u->isAudio||!b->isAudio){
                InterlockedExchange(&b->serial,1);
                for(int j=0;j<6;j++){b->correction[j]=d->brain.applied[j];b->est[j]=d->brain.est[j];}
                for(int j=0;j<14;j++)b->features[j]=d->brain.signal.feature[j];
                for(int j=0;j<16;j++)b->levels[j]=d->scene.meter[j]*m.mix;
                b->confidence=d->brain.confidence;b->guard=d->brain.guard;b->duck=d->brain.duck*d->brain.from[2]*d->v[AUTO];
                b->left=sqrtf(d->leftEnergy);b->right=sqrtf(d->rightEnergy);
                b->corr=clip(d->cross/(b->left*b->right+1.e-12f),-1,1);
                b->selected=d->brain.observed;
                b->failures=d->brain.run.failures;
                for(int j=0;j<5;j++)b->guide[j]=d->brain.network==4?d->brain.guide[j]:0;
                proMeterReport(&d->pm,b->spectrum);
                for(int j=0;j<3;j++){
                    b->movement[j]=d->brain.mood[j];b->emotion[j]=d->brain.feeling[j];
                }
                b->updates=d->brain.updates;b->makeup=d->level.shown;
                for(int j=previous;j!=d->histIndex;j=(j+1)%208)
                    for(int k=0;k<4;k++)b->history[j][k]=d->history[j][k];
                b->writeAt=d->histIndex;
                b->fs=d->fs;b->meter=m;b->pid=u->pid;b->isAudio=u->isAudio;
                b->ack=u->seen;InterlockedIncrement(&b->counter);InterlockedExchange(&b->serial,0);
            }
            return;
        }
    }
    for(int ch=0;ch<2;ch++)if(in[ch]!=out[ch])memmove(out[ch],in[ch],(size_t)n*sizeof(float));
}
static intptr_t dispatch(Effect *e,int op,int idx,intptr_t val,void *ptr,float f){
    Unit *u=(Unit*)e;(void)idx;
    switch(op){
        case 0: if(!u->bus)attach(u);return 1;
        case 1: if(u->bus)UnmapViewOfFile((void*)u->bus);free(u);return 1;
        case 5: if(ptr)strcpy(ptr,"Xingren Live+ Pro");return 1;
        case 10: init(&u->d,(f>=32000&&f<=192000)?(int)(f+.5f):0);u->seen=0;return 1;
        case 11: case 12: case 71: case 72:return 1;
        case 35:return 1;
        case 44:u->hostBypass=val!=0;u->seen=0;return 1;
        case 45: case 48: if(ptr)strcpy(ptr,"Xingren Live+ Pro");return 1;
        case 47:if(ptr)strcpy(ptr,"Xingren Live+ Pro");return 1;
        case 49:return 5100;
        case 58:return 2400;
        default:return 0;
    }
}
static void set(Effect *e,int index,float value){(void)e;(void)index;(void)value;}
static float get(Effect *e,int index){(void)e;(void)index;return 0;}
__declspec(dllexport) Effect *VSTPluginMain(Callback host){
    (void)host;
    Unit *u=calloc(1,sizeof(Unit));if(!u)return NULL;
    u->e=(Effect){.magic=0x56737450,.dispatch=dispatch,.old=render,.set=set,.get=get,.programs=1,.inputs=2,.outputs=2,
        .flags=16,.ratio=1,.id=0x58724c35,.version=5100,.replace=render};
    init(&u->d,45000);return &u->e;
}
