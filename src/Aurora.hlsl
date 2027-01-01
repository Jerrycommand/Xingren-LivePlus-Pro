// Xingren Live+ 4 Preview | A miniature concert under smoked crystal.
// Right-handed model space: +Y up, the listening direction is -Z.
// The display and room use the same perspective as the C# hit-test projection.
cbuffer Frame : register(b0) {
    float4 view;                 // size, optical origin in physical pixels
    float4 lens;                 // pixels/unit, scene clock, paper, cinema
    float4 turn;                 // cos / sin yaw and inclination
    float4 music;                // smoothed stereo RMS, kick, envelope
    float4 sends[4];             // negative = disabled
    float4 history[52];          // last 208 stereo peak-to-peak measurements
    float4 beat;                 // motion, current signal, phase, impulse
    float4 extra[3];
}
#define PI 3.14159265
#define T lens.y
#define ZOOM lens.x
#define PAPER lens.z
#define SHOW lens.w
static const float3 mint=float3(.27,1,.81);
static const float3 ice=float3(.61,.84,1);
static const float3 pearl=float3(.94,.98,1);
float sq(float x){return x*x;}
float gauss(float x){return exp2(-x*x);}
float salt(float n){
    uint u=asuint(n);u=(u^(u>>16))*0x7feb352d;u=(u^(u>>15))*0x846ca68b;
    return float(u^(u>>16))*(1./4294967296.);
}
float3 rotate(float3 p){
    float z=p.x*turn.y+p.z*turn.x;
    return float3(p.x*turn.x-p.z*turn.y,p.y*turn.z-z*turn.w,p.y*turn.w+z*turn.z);
}
float3 undo(float3 p){
    float z=p.z*turn.z-p.y*turn.w;
    return float3(p.x*turn.x+z*turn.y,p.y*turn.z+p.z*turn.w,z*turn.x-p.x*turn.y);
}
float4 clipPosition(float3 p){
    float3 q=rotate(p);
    float w=1-.145*q.z;
    float2 xy=(view.zw/view.xy*2-1)*float2(1,-1);
    return float4(q.xy*ZOOM*2/view.xy+w*xy,.49*w-.22*q.z,w);
}
float2 projector(float3 p){
    float3 q=rotate(p);return ZOOM*q.xy/(1-.145*q.z);
}
float2 local(float4 position){return (position.xy-view.zw)*float2(1,-1)/ZOOM;}
float4 ScreenVS(uint id:SV_VertexID):SV_Position{
    return float4(id==1?3:-1,id==2?3:-1,0,1);
}
float axis(float x,float thickness){
    return saturate(.5+thickness*.5-abs(x)/max(.00001,fwidth(x)));
}
float band(float v,float freq,float opacity){
    float edge=abs(frac(v*freq+.5)-.5);
    float pixelWidth=max(.00001,fwidth(v)*freq);
    return saturate(.75-edge/pixelWidth)*saturate(1-1.5*pixelWidth)*opacity;
}
float4 SkyPS(float4 position:SV_Position):SV_Target {
    float2 p=local(position);
    float2 screen=position.xy/view.xy;
    float vign=saturate(1-dot(screen-.5,screen-.5)*1.9);
    float air=exp2(-1.6*p.x*p.x-5.8*sq(p.y-.27));
    float3 sky=lerp(float3(.009,.016,.033),float3(.044,.099,.145),vign);
    sky+=float3(.025,.12,.12)*air;
    float fog=gauss(4*(p.y-.19+.08*sin(p.x*4+T*.15)));
    sky+=fog*float3(.007,.038,.032)*(.46+.54*music.w);
    float3 lightSky=float3(.962,.97,.975)+vign*.03-float3(.14,.074,.055)*air;
    float3 col=lerp(sky,lightSky,PAPER);
    // Intersection with the floor plane. Soft illumination stays attached to the stage.
    float3 eye=undo(float3(0,0,1/.145));
    float3 ray=undo(float3(p,-1/.145));
    float3 q=eye+ray*((-.169-eye.y)/min(-.1,ray.y));
    float r=length(q.xz);
    float s=saturate((1.205-r)*45);
    float2 st=q.xz-float2(0,-.57);
    float spill=exp2(-5*sq(st.x)-6*sq(st.y));
    float lines=axis(r-1.19,1.35)*.42+axis(r-1.173,.9)*.17+
                axis(r-1.06,1)*.17+band(r,5,.092)*s+axis(r-.171,.8)*.29;
    float shade=1-.83*exp2(-57*sq(q.x)-260*sq(q.z-.064))-.52*exp2(-6*sq(q.x)-21*sq(st.y));
    float3 floorColor=lerp(float3(.032,.063,.094)+spill*float3(.04,.135,.14),
                           float3(.76,.818,.85)+spill*.102,PAPER)*shade;
    floorColor+=float3(.1,.23,.29)*gauss((r-1.16)*25);
    floorColor+=float3(.024,.098,.108)*gauss((r-.18)*18);
    col=lerp(col,floorColor,s);
    col+=lines*lerp(ice,-float3(.45,.35,.27),PAPER);
    // A softly lit plinth below the etched perimeter.
    col+=gauss((r-1.205)*29)*float3(.018,.101,.103)*(1-PAPER);
    // The bass pulse is optical and uses the actual transient envelope.
    float pulse=gauss((r-.17-.91*sqrt(beat.z))*62)*beat.w*(1-beat.z);
    col+=pulse*mint*.37;
    if(SHOW<.5){
        float m=smoothstep(0,.067,min(min(screen.x,1-screen.x),min(screen.y,1-screen.y)));
        col=lerp(lerp((13./255.).xxx,float3(1,1,1),PAPER),col,m);
    }
    // Sub-LSB dither prevents shadow banding on large displays.
    col+=(frac(52.982*frac(dot(position.xy,float2(.06711056,.00583715))))-.5)/255;
    return float4(col,1);
}
struct GeoIn {float3 p:POSITION;float3 n:NORMAL;float id:TEXCOORD;};
struct GeoOut {float4 position:SV_Position;float3 p:TEXCOORD0;float3 n:TEXCOORD1;
               nointerpolation float2 md:TEXCOORD2;};
static const float2 seats[]={
    float2(0,0),float2(0,0),float2(-30,0),float2(30,0),
    float2(-60,0),float2(60,0),float2(-90,0),float2(90,0),
    float2(-150,0),float2(150,0),float2(-32,40),float2(32,40),
    float2(-90,70),float2(90,70),float2(-148,40),float2(148,40)};
float3 positionOf(uint j){
    float2 a=seats[j]*(PI/180);
    float3 p=float3(sin(a.x)*cos(a.y),.69*sin(a.y),-cos(a.x)*cos(a.y));
    if(j==0)p=float3(0,.334,-.816);
    if(j==1)p=float3(-.666,-.086,.033);
    float aerial=saturate((turn.w-.68)/.31);
    p*=j==2||j==3?1.15-.16*aerial:j==6||j==7?.955:j==8||j==9?.90+.03*aerial:
       j==10||j==11?1.075:j==12||j==13?.86:j>=14?1-.21*aerial:1;
    return p;
}
GeoOut ModelVS(GeoIn v,uint instance:SV_InstanceID){
    GeoOut o;
    float3 p=v.p,n=v.n;
    if(v.id>=100){
        uint id=(uint)(v.id-100+.5),j=id/8,part=id%8;
        float level=sends[j/4][j%4];
        if(level<0||(instance==0&&j>=10)){
            o=(GeoOut)0;o.position=float4(-2,-2,0,1);return o;
        }
        float3 center=positionOf(j);
        float3 front=normalize(-center),right=normalize(cross(float3(0,1,0),front)),up=cross(front,right);
        float emphasis=abs(extra[0].x-j)<.4?1:0;
        float size=(j>=10?.87:j==1?1.13:1.)*(1+emphasis*.13+.093*sq(saturate(level)));
        float3 q=v.p;
        if(j==1)q.xy*=float2(1.42,.88);
        if(j==0){q.xy=float2(-q.y,q.x);n.xy=float2(-n.y,n.x);}
        if(part==4||part==5)q.z+=sign(q.z)*saturate(level)*.012;
        p=center+size*(right*q.x+up*q.y+front*q.z);
        n=right*n.x+up*n.y+front*n.z;
    }
    o.p=p;o.n=n;o.md=float2(v.id,instance);
    if(instance==0)p.y=-.338-p.y;
    o.position=clipPosition(p);
    return o;
}
float3 displayLED(float2 uv){
    float x=uv.x*3.4,y=uv.y*7.55;
    float curtain=(.47+.53*sin(16*x+sin(T*.43+9*x)*2+T*.45));
    float crest=.38*sin(x*4+T*.58)+.10*sin(x*8-T*.76);
    float flow=0;
    [unroll] for(int j=0;j<6;j++){
        float m=float(j)*.16;
        float ribbon=(y-crest*(.76+m)-.15*sin(4*x-T*.42+3*m)+.35*m);
        flow+=(.068+.1*m)*gauss(ribbon*(8+7*m));
    }
    float3 pixels=lerp(float3(.009,.047,.079),float3(.021,.37,.38),curtain*gauss(1.3*y));
    pixels+=float3(.1,.37,.39)*gauss(2*(y-crest))*(.3+.4*curtain);
    pixels+=flow*lerp(mint,ice,.5+.5*sin(3*x+T*.2))*(1.1+music.w);
    pixels+=ice*gauss(36*(y-.08*sin(8*x-T*.92))) * .17;
    float2 q=abs(uv)/(.077+.005*music.z);
    float star=sqrt(q.x)+sqrt(q.y);
    float edge=max(.012,fwidth(star));
    float badge=1-smoothstep(1-edge,1+edge,star);
    float2 crossPos=abs(uv-float2(.056,.049));
    float crossD=max(max(crossPos.x,crossPos.y)-.013,min(crossPos.x,crossPos.y)-.003);
    badge=max(badge,1-smoothstep(-.001,.002,crossD));
    pixels*=.52+.48*smoothstep(.25,.54,length(uv*float2(4,6)));
    pixels+=pearl*.38*exp2(-dot(q,q)*1.6);
    return lerp(pixels,pearl,badge);
}
float4 ModelPS(GeoOut i):SV_Target{
    float3 p=i.p;
    float3 n=normalize(i.n+1e-8);
    float3 v=normalize(undo(float3(0,0,1/.145))-p);
    if(dot(n,v)<0)n=-n;
    float3 h=normalize(float3(-.61,.88,.15)+v);
    float key=saturate(dot(n,normalize(float3(-.64,.88,.39))));
    float sk=saturate(.5+.5*n.y);
    float rim=pow(1-saturate(dot(n,v)),3);
    float sheen=pow(saturate(dot(h,n)),28);
    float side=saturate(dot(n,normalize(float3(.77,.53,-.39))));
    float lev=music.w;
    float3 finish=ice*(.16+.4*key+.19*sk)+(.1+.2*lev)*mint*side;
    float3 reflected=reflect(-v,n);
    float edge=gauss(8*(reflected.y-.39))+.75*gauss(16*(reflected.x+.32));
    float3 spec=ice*(sheen*.52+rim*.47+edge*.57);
    float3 col=.22*finish+.45*spec;
    int m=int(i.md.x+.5);
    if(m==0)col=finish*.85+spec*.94;
    if(m==1)col=.21*finish+.57*spec;
    if(m==2)col=float3(.028,.04,.068)+finish*.087+spec*.32;
    if(m==3){
        float mesh=band(p.y,160,.065)+band(p.x,166,.042);
        col=.095*finish+.079*spec+mesh;
        if(abs(p.x)>.4)col+=mint*gauss((abs(p.x)-.42)*480)*.74;
    }
    if(m==4)col=lerp(ice,pearl,.65)+music.z*.21;
    if(m==5){
        float seam=gauss(190*(abs(p.x)-.046))*.085*smoothstep(.05,.096,p.y);
        col=float3(.55,.64,.72)*(.54+.59*key+.19*sk)+.22*side*mint+spec*.32+seam;
        col+=.19*gauss((p.y-.008)*110);
    }
    if(m==6)col=float3(.79,.55,.43)*(.47+.63*key+.1*sk)+spec*.13;
    if(m==7)col=displayLED(float2(p.x,p.y-.078));
    if(m==8)col=mint*(.73+.25*lev+.28*music.z);
    if(m==9){
        float2 lightUV=float2((abs(p.x)-.379)*9,p.y-.078);
        col=displayLED(float2(.212+.11*lightUV.x,lightUV.y));
    }
    if(m==10){
        float rib=band(p.x,34,.12)+band(p.z,34,.12);
        col=.34*finish+spec*.34+rib*ice;
        col+=.22*mint*gauss((p.z+.717)*11);
    }
    if(m==11)col=float3(.048,.059,.081)+side*.095*ice+.14*spec;
    if(m==13)col=lerp(mint*(.6+.25*lev),finish*.29+spec*.4,saturate(abs(n.y)));
    if(m==12)col=pearl*(.6+.2*sin(p.x*12+T)+.15*lev);
    if(m>=100){
        uint material=(uint)(m-100),j=material>>3,part=material&7;
        float e=saturate(sends[j/4][j%4]);
        float selected=abs(extra[0].x-j)<.4?1:0;
        float enabled=(extra[0].y>0&&(((uint)extra[0].z & (1u<<j))==0))?1:0;
        float3 lightTone=lerp(j==1?float3(.97,.68,.39):j>=10?float3(.42,.75,1):mint,pearl,selected*.65);
        float3 trim=lightTone*(.29+e*1.36+selected*.32)*enabled+.082*ice;
        col=float3(.042,.063,.087)+finish*.16+spec*.31;
        if(part==1)col=finish*.82+spec*.55+.105*pearl;
        if(part==2)col=trim;
        if(part==3)col=.048*ice+spec*.07+band(p.y,156,.039);
        if(part==4)col=finish*.45+spec*.18+trim*.16;
        if(part==5)col=.42*finish+.63*spec+trim*(.09+.38*e);
        if(part==6)col=trim*.81+spec*.38;
        if(part==0)col+=.17*trim*rim;
    }
    if(i.md.y<.5){
        float fade=saturate(1-(p.y+.169)*2.42);
        float alpha=fade*fade*((m==7||m==8||m==9||m==4)?.53:.42);
        return float4(col*float3(.52,.77,.85),alpha*(1-PAPER*.55));
    }
    return float4(col,1);
}
// Achromatic optical edge. Specular intensity is scalar, and the image is never
// warped or sampled at different locations for different color channels.
float4 ShellPS(float4 position:SV_Position):SV_Target{
    float2 p=local(position);
    float3 eye=undo(float3(0,0,1/.145));
    float3 ray=undo(float3(p,-1/.145));
    float3 k=float3(1,1/.69,1);
    float3 e=eye*k,d=ray*k;
    float along=-dot(e,d)/dot(d,d);
    float3 nearest=e+d*along;
    float delta=1.04*1.04-dot(nearest,nearest);
    float t=along-sqrt(max(0,delta)/dot(d,d));
    float3 at=eye+ray*t;
    float3 norm=normalize(at*k*k);
    float3 n=rotate(norm);
    float fres=1-saturate(dot(norm,-normalize(ray)));
    float radius=(length(nearest)-1.04)*ZOOM;
    float top=saturate(.5+at.y*ZOOM);
    float within=saturate(.5-radius);
    float edge=gauss(radius*.73)*.64;
    float spec=pow(fres,4)*(.24+.25*saturate(n.y))+.019;
    float glare=gauss((n.y+.36*n.x-.67)*37)*saturate(-n.x*2-.22)*.31+
       gauss((n.x-.37*n.y-.71)*14)*saturate(.64+n.y)*.11+
       exp2(-36*sq(n.x+.66)-23*sq(n.y-.54))*.16;
    float arc0=axis(at.y,1.04)*.39;
    float grid=band(atan2(at.x,at.z)/(2*PI),12,.077)+band(asin(clamp(at.y/.719,-1,1))/PI,9,.062);
    float alpha=top*(edge+within*(spec+glare+grid))+within*arc0;
    alpha*=lerp(saturate((view.y-position.y)/14),1,SHOW);
    float3 glass=lerp(float3(1,1,1),float3(.29,.29,.29),PAPER);
    return float4(glass,saturate(alpha)*(1-.25*SHOW));
}

struct Shine{
    float4 position:SV_Position;float2 uv:TEXCOORD0;
    nointerpolation float4 color:COLOR0;
    nointerpolation uint type:TEXCOORD1;
};
static const float2 corners[]={
    float2(-1,-1),float2(1,-1),float2(-1,1),float2(-1,1),float2(1,-1),float2(1,1)};

Shine GleamVS(uint vertex:SV_VertexID){
    uint id=vertex/6;
    float2 uv=corners[vertex%6],pos=0;
    float f=.5+.5*uv.y;
    float4 color=0;
    uint type=0;
    if(id<22){
        bool up=id>=13;
        float a=up?(float(id)-17.)*.25:(float(id)-6.)/6.;
        float3 start=float3((up?.404:.396)*a,up?-.042:.201,up?-.504:-.679);
        float dx=.174*sin(T*.61+a*5)+.086*sin(T*.9+a*2);
        float3 end=start+float3(dx+.24*a,up?.72:-.351,up?.15:.6);
        float2 b=projector(start),e=projector(end);
        float2 n=normalize(e-b+1e-4);
        pos=lerp(b,e,f)+float2(-n.y,n.x)*uv.x*ZOOM*lerp(.006,up?.129:.09,f);
        float k=saturate(turn.x*1.3+.05)*lerp(.84,1,SHOW);
        color=float4(lerp(mint,ice,.5+.5*cos(a*6+T*.35)),
                     k*(.32+music.w*.53+music.z*.18)*(.64+.36*sin(T*.52+a*3))*(up?.77:1));
        type=1;
    }else if(id<44){
        uint j=id-22;
        float a=j<13?(float(j)-6.)*.066:(float(j)-17.)*.101;
        float3 p=float3(a,j<13?.201:-.042,j<13?-.679:-.504);
        pos=projector(p)+uv*ZOOM*.074;
        color=float4(lerp(mint,pearl,j<13?.86:.46),saturate(turn.x*1.2+.26)*(.62+.36*music.w));
    }else if(id<60){
        uint j=id-44;
        float3 p=positionOf(j);
        float level=sends[j/4][j%4],e=saturate(level);
        float sel=abs(extra[0].x-j)<.4?1:0;
        float enabled=extra[0].y>0&&(((uint)extra[0].z & (1u<<j))==0)?1:0;
        float size=(j>=10?.125:j==1?.21:.157)+.092*e;
        pos=projector(p)+uv*ZOOM*size;
        float3 tone=j==1?float3(1,.64,.31):j>=10?float3(.32,.72,1):mint;
        tone=lerp(tone,j==1?float3(.81,.38,.04):j>=10?float3(.078,.42,.69):float3(.01,.52,.43),PAPER);
        color=float4(lerp(tone,pearl,.25*sel),level<0?0:(.16+.85*e)*enabled+.29*sel);
        type=2;
    }else if(id<268){
        uint j=id-60;
        float angle=j*(PI*2/208);
        float3 p=float3(sin(angle),0,-cos(angle));
        float value=history[j/4][j%4];
        float2 b=projector(1.08*p);
        float2 e=projector(p*(1.09+.087*value));
        float2 n=normalize(e-b+1e-5);
        pos=lerp(b,e,f)+float2(-n.y,n.x)*uv.x*max(.88,ZOOM*.00425);
        float back=rotate(p).z;
        // Leave a gap behind the screen when the history passes behind it.
        float visibility=smoothstep(-.93,-.53,back);
        color=float4(lerp(mint,ice,saturate(.22+.52*sin(angle+T*.23))),(.22+value*.74)*visibility);
        type=4;
    }else{
        float j=id-268;
        float a=salt(j+185.)*PI*2+T*(salt(j+9.)-.48)*.089;
        float b=salt(j+13.);
        float c=salt(j+81.);
        float z=salt(j+108.);
        float twinkle=.6+.39*sin(T*(.54+z)+j);
        float size=max(1.1,ZOOM*(.0015+.004*z*z));
        float brightness=0;
        if(j<610){
            float3 p=float3(sin(a),0,-cos(a))*(1.26+b*b*1.04);
            p.y=-.205+sq(b)*.085+.037*c;
            pos=projector(p);
            brightness=(.19+.62*twinkle)*SHOW*(.62+.72*music.w);
        }else if(j<900){
            float h=frac(c+T*(.015+.011*z));
            float3 p=float3(sin(a)*.8*b,.69*h-.15,cos(a)*.81*b);
            pos=projector(p);
            brightness=(.13+.4*twinkle)*sin(h*PI)*(.14+.86*SHOW);
        }else{
            pos=(float2(b-.5,c-.5)*1.26+float2(.04*sin(T*.058+z),.037*cos(T*.061+b)))*view.xy;
            brightness=.8*twinkle*SHOW*smoothstep(.82,1.3,length(pos/ZOOM));
            size*=.83;
        }
        pos+=uv*size;
        color=float4(lerp(mint,pearl,c),brightness);
        type=5;
    }
    Shine o;
    o.position=float4((view.zw/view.xy*2-1)*float2(1,-1)+pos*2/view.xy,.04,1);
    o.uv=uv;o.color=color;o.type=type;return o;
}
float4 GleamPS(Shine i):SV_Target {
    float2 u=i.uv;
    float r=dot(u,u);
    float b=exp2(-r*7);
    if(i.type==0)b=.46*b+exp2(-r*170)+.28*gauss(40*u.y)*gauss(u.x*2);
    if(i.type==1){
        float f=.5+u.y*.5;
        b=gauss(u.x*2.13)*sq(1-f)*(.66+.34*gauss(u.x*7));
    }
    if(i.type==2){
        float d=sqrt(r);
        b=.28*gauss((d-.38)*4)+.41*gauss((d-.54)*53)+.11*gauss((d-.72)*43);
    }
    if(i.type==4)b=1-u.x*u.x;
    if(i.type==5)b=exp2(-r*4.3);
    return float4(i.color.rgb,b*i.color.a*(1-(i.type==2?-.29:.39)*PAPER));
}
