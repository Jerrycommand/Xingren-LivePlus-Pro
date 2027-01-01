using System;
using System.Drawing;
using System.Drawing.Drawing2D;

internal sealed partial class Studio {
    PointF World(double x,double y,double z){
        double sn=Math.Sin(yaw),cs=Math.Cos(yaw),u=x*cs-z*sn,d=x*sn+z*cs;
        double rise=y*Math.Cos(pitch)-d*Math.Sin(pitch);
        double toward=d*Math.Cos(pitch)+y*Math.Sin(pitch);
        float k=Radius/(float)(1-.145*toward);
        return new PointF(345+(float)u*k,PlaneY-(float)rise*k);
    }
    PointF StageLabel(){
        PointF a=MonitorAt(0);
        a.Y=Clamp(a.Y-51,PlaneY-191,PlaneY+112);
        return a;
    }
    PointF key,stage,person;
    float stageW,stageH;
    void MarkBounds(){
        key=StageLabel();stage=World(0,.073,-.68);person=World(0,.023,.064);
        stageW=Radius*(.22f+.23f*(float)Math.Abs(Math.Cos(yaw)))+18;
        stageH=Radius*(.21f+.16f*(float)Math.Abs(Math.Sin(yaw)))+14;
    }
    bool Reserved(float x,float y){
        return Math.Abs(x-key.X)<79&&Math.Abs(y-key.Y)<29||
            Math.Abs(x-stage.X)<stageW&&Math.Abs(y-stage.Y)<stageH||
            Math.Abs(x-person.X)<.10*Radius+30&&Math.Abs(y-person.Y)<(.20f-.07f*AngleProgress)*Radius+16;
    }
    void Direction(){
        var p=key;
        bool over=Over(p.X-53,p.Y-12,106,24),on=mix.Active(0);
        bool sel=tab==2&&selected==0;
        Box(p.X-52,p.Y-12,104,24,12,A(Bg,235),A(sel?Green:White,over?192:90));
        if(on)Pod(p.X-37,p.Y,Level(0),false,(mix.mute&1)==0,sel);
        T(on?"C  主舞台":"舞台正前方",p.X-(on?25:48),p.Y-11,on?74:96,22,11.6f,White,1,true);
        Zone(p.X-53,p.Y-12,106,24,delegate{if(on)Pick(0);else View(false);sweep=0;},-1,"中央  ·  听众面向舞台。点击编辑中央发送，右下角可复位视角。");
    }
    void StageLights(){
        bool live=Signal;
        double u=motion&&live?elapsed.ElapsedMilliseconds*.001:0;
        float amp=live?Clamp((float)(.25*now.meter[5]+now.v[26]+now.v[27]),.02f,1):.08f;
        bool front=Math.Cos(yaw)>-.24;
        if(front){
            float strength=Clamp((float)Math.Cos(yaw)+.15f,.13f,1);
            for(int j=-6;j<=6;j+=3){
                var led=World(.066*j,.202,-.68);
                var floor=World(.047*j+.14*Math.Sin(u*.75+j*.77),-.087,-.288+.11*Math.Cos(j));
                float r=Radius*.052f;
                if(Math.Abs(led.Y-floor.Y)+Math.Abs(led.X-floor.X)<2)continue;
                var col=Color.FromArgb(225,244,255);
                using(var light=new LinearGradientBrush(led,floor,A(col,(int)(strength*(53+54*amp))),A(col,0))){
                    g.FillPolygon(light,new[]{new PointF(led.X-1,led.Y),new PointF(led.X+1,led.Y),
                        new PointF(floor.X+r,floor.Y),new PointF(floor.X-r,floor.Y)});
                }
                Pool(led.X,led.Y,9+amp*4,5+amp*3,A(col,(int)(strength*(123+99*amp))));
            }
            var star=World(0,.08,-.71);
            Pool(star.X,star.Y,19,19,A(Color.White,(int)(strength*(54+91*amp))));
        }
        if(live){
            for(int i=-8;i<=8;i++){
                float t=(i+8)/16f;
                var lo=World(.049*i,-.07,-.476);
                float peak=Level(1)+(i<0?now.v[26]:now.v[27]);
                float flare=(float)Math.Pow(Math.Max(0,Math.Cos(u*3.1-4*t)),4);
                Pool(lo.X,lo.Y,8,3,A(Green,(int)(115*Sat(peak)+70*flare)));
            }
        }
    }
}
