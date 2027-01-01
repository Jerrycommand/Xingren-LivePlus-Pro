using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;

internal sealed partial class Studio {
    readonly Listener listener=new Listener();
    readonly Stopwatch elapsed=Stopwatch.StartNew();
    const float homeYaw=0f,homePitch=.425f;
    float pitch=homePitch,targetPitch=homePitch,targetYaw=homeYaw,dist=1,targetDist=1;
    float pitchOrigin,startY,coast,previousX;
    float pageX,hitX,hitY,ripple=1,impact,prevHit,phase=1,tabTravel;
    float[] positions=new float[21],energy=new float[16],energyGoal=new float[16];
    long prevMs,lastMove;
    bool motion=true;
    Color Bg,Panel,Block,Edge,White,Sub,Faint,Green,Grey;
    static int Gray(int a){return a*0x10101;}
    static Color Blend(int a,int b,float t){
        return Color.FromArgb((int)(((a>>16)&255)*(1-t)+((b>>16)&255)*t),(int)(((a>>8)&255)*(1-t)+((b>>8)&255)*t),(int)((a&255)*(1-t)+(b&255)*t));
    }
    void Palette(float t){
        Bg=Blend(0x0f1317,0xf2f5f6,t);Panel=Blend(0x191f25,0xffffff,t);
        Block=Blend(0x29333c,0xe1ebec,t);Edge=Blend(0x343e45,0xd3dedf,t);
        White=Blend(0xf1f5f7,0x14242c,t);Sub=Blend(0xb8c6ce,0x415560,t);
        Faint=Blend(0x98aab6,0x546671,t);Green=Blend(0x65e7c3,0x006b58,t);
        Grey=Blend(Gray(93),Gray(166),t);
        BackColor=Bg;ForeColor=White;UpdateCaption();
    }
    void StartMotion(){
        Palette(Appearance.Light?1:0);
        yaw=targetYaw;
        bool animate=true;try{animate=SystemInformation.IsMenuAnimationEnabled;}catch(Exception){}
        motion=Appearance.Motion(animate)&&!SystemInformation.HighContrast;
        for(int k=0;k<20;k++)positions[k]=Value(k);
    }
    Bitmap oldLook;
    long themeBegin;
    void ClearReveal(){
        if(oldLook!=null)oldLook.Dispose();
        oldLook=null;
    }
    void Reveal(){
        if(oldLook==null)return;
        float t=Clamp((elapsed.ElapsedMilliseconds-themeBegin)/440f,0,1);
        if(!motion||t>=1||ClientSize!=oldLook.Size){ClearReveal();return;}
        float progress=1-(1-t)*(1-t)*(1-t);
        var st=g.Save();g.ResetTransform();
        float cx=dx+38*zoom,cy=dy+735*zoom;
        float radius=16+progress*(float)Math.Sqrt(Math.Pow(Math.Max(cx,ClientSize.Width-cx),2)+Math.Pow(ClientSize.Height-cy,2));
        using(var p=new GraphicsPath()){
            p.AddEllipse(cx-radius,cy-radius,2*radius,2*radius);
            g.SetClip(p,CombineMode.Exclude);
            g.DrawImageUnscaled(oldLook,0,0);
        }
        g.Restore(st);
    }
    void ReduceMotion(bool reduced){
        motion=!reduced;coast=0;if(!motion)ClearReveal();
        if(!test)Safe(delegate{Appearance.SaveMotion(motion);});
        Invalidate();
    }
    void Theme(){
        ClearReveal();
        if(motion&&ClientSize.Width>0&&ClientSize.Height>0&&ClientSize.Width*ClientSize.Height<12000000){
            var b=new Bitmap(ClientSize.Width,ClientSize.Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using(var before=Graphics.FromImage(b))OnPaint(new PaintEventArgs(before,ClientRectangle));
            oldLook=b;themeBegin=elapsed.ElapsedMilliseconds;
        }
        Appearance.Light=!Appearance.Light;
        if(!test)Safe(Appearance.Save);
        // Keep each glyph in the original or the new palette throughout the wipe.
        ++revision;Palette(Appearance.Light?1:0);
        Trigger(38,735);
    }
    void View(bool above){
        targetPitch=above?1.535f:homePitch;top=above;
        if(!above)targetYaw=(float)(Math.Round(yaw/(2*Math.PI))*2*Math.PI);
        targetDist=1;coast=0;
    }
    void Trigger(float x,float y){
        hitX=x;hitY=y;ripple=0;Invalidate();
    }
    static float Clamp(float x,float lo,float hi){return Math.Max(lo,Math.Min(hi,x));}
    static bool To(ref float x,float to,float speed,float eps=.001f){
        if(x==to)return false;
        x+=(to-x)*speed;if(Math.Abs(to-x)<eps)x=to;
        return true;
    }
    float navSpeed,patchSpeed,slotSpeed,matchSpeed;
    bool Glide(ref float pos,ref float speed,float goal,float dt){
        if(pos==goal&&speed==0)return false;
        if(!motion){pos=goal;speed=0;return true;}
        // Analytic damped spring. Preserve velocity when the user reverses direction.
        float dist=pos-goal,decay=(float)Math.Exp(-24*dt);
        float c=(float)Math.Cos(19*dt),s=(float)Math.Sin(19*dt);
        pos=goal+decay*(dist*c+(speed+24*dist)*s/19);
        speed=decay*(speed*c-(24*speed+937*dist)*s/19);
        if(Math.Abs(pos-goal)<.001f&&Math.Abs(speed)<.03f){pos=goal;speed=0;}
        return true;
    }
    void Animate(){
        long time=elapsed.ElapsedMilliseconds;
        float dt=Clamp((time-prevMs)*.001f,.001f,.06f);prevMs=time;
        if(WindowState==FormWindowState.Minimized)return;
        UpdateDisplay(time,dt);
        if(motion)sceneTime+=dt;
        float fast=motion?(float)(1-Math.Exp(-dt*22)):1;
        float slow=motion?(float)(1-Math.Exp(-dt*13)):1;
        bool moving=oldLook!=null;
        AnimateSliders(fast);
        if(drag==null&&Math.Abs(coast)>.025f&&motion){
            targetYaw+=coast*dt;coast*=(float)Math.Exp(-dt*7.8);
        }
        moving|=To(ref yaw,targetYaw,fast);
        moving|=To(ref pitch,targetPitch,slow);
        moving|=To(ref dist,targetDist,slow);
        moving|=To(ref expansion,immersive?1:0,slow,.003f);
        moving|=Glide(ref focusNav,ref navSpeed,immersive?0:tab+1,dt);
        moving|=Glide(ref blendMatch,ref matchSpeed,match?1:0,dt);
        moving|=Glide(ref blendSlot,ref slotSpeed,slot,dt);
        if(bank>=0)moving|=Glide(ref focusPatch,ref patchSpeed,bank,dt);
        if(moving)revision++;
        if(sweep<1){sweep=motion?Math.Min(1,sweep+dt*1.42f):1;moving=true;}
        if(focusSeat>=0&&motion)Invalidate();
        moving|=To(ref pageX,tab,fast);
        moving|=To(ref tabTravel,tab,slow);
        bool controlsMoving=false;
        for(int i=0;i<21;i++){
            float target=Value(i==20?Channel:i);
            controlsMoving|=To(ref positions[i],target,i==7||drag!=null?1:fast,.0004f);
        }
        if(controlsMoving||pageX!=tab||tabTravel!=tab)revision++;
        moving|=controlsMoving;
        float peak=mix.p[0]>0?displayKick:0;
        if(peak>.55&&prevHit<.46&&phase>.46f&&motion){phase=0;impact=peak;}
        prevHit=peak;
        if(phase<1){phase=Math.Min(1,phase+dt*1.9f);Invalidate();}
        if(ripple<1){ripple=motion?Math.Min(1,ripple+dt*3.1f):1;moving=true;}
        bool active=moving||drag!=null||time-lastPeak<720||cinema!=null;
        int next=compact||page==4?(active?25:80):motion?(active?16:33):(moving||drag!=null?16:Running||Preview?50:100);
        if(arena==null&&graphicsError!=""&&cinema!=null)next=Math.Max(next,43);
        if(clock.Interval!=next)clock.Interval=next;
        if(moving&&cinema==null)Invalidate();
    }
    void Feedback(){
        if(ripple>=1||!motion)return;
        float t=1-(1-ripple)*(1-ripple);
        Ring(hitX,hitY,6+26*t,6+26*t,A(White,(int)(98*(1-ripple))),1.4f);
    }
    float AngleProgress{get{return Clamp((pitch-homePitch)/1.11f,0,1);}}
    float PlaneY{get{return 378-31*AngleProgress;}}
    float Radius{get{return dist*(223-91*Clamp(((float)Math.Sin(pitch)-.415f)/.585f,0,1));}}
    PointF Project(double az,double el,double scale,out float depth){
        double u=az*Math.PI/180+yaw,b=el*Math.PI/180;
        double x=Math.Sin(u)*Math.Cos(b)*scale,z=-Math.Cos(u)*Math.Cos(b)*scale,h=.69*Math.Sin(b)*scale;
        depth=(float)(z*Math.Cos(pitch)+h*Math.Sin(pitch));
        float size=Radius/(1-.145f*depth);
        return new PointF(345+(float)x*size,PlaneY+(float)(z*Math.Sin(pitch)-h*Math.Cos(pitch))*size);
    }
    PointF Place(double az,double el){float d;return Project(az,el,1,out d);}
    void Arc3(double az,double el,float span,float rise,float scale,Color color,float size=1,int count=64){
        var path=new PointF[count+1];float d;
        for(int j=0;j<=count;j++){
            double t=(double)j/count;
            path[j]=Project(az+t*span,el+t*rise,scale,out d);
        }
        using(var p=new Pen(color,size))g.DrawLines(p,path);
    }
    void Pool(float x,float y,float rx,float ry,Color core){
        using(var p=new GraphicsPath()){
            p.AddEllipse(x-rx,y-ry,rx*2,ry*2);
            using(var b=new PathGradientBrush(p){CenterColor=core,SurroundColors=new[]{A(core,0)}})g.FillPath(b,p);
        }
    }
}
