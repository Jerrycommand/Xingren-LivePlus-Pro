using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
using System.Collections.Generic;

internal sealed partial class Studio {
    static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    static Color A(Color c,int alpha){return Color.FromArgb(alpha,c);}
    Graphics g;
    float zoom,dx,dy;
    float px=-100,py=-100;
    readonly Dictionary<string,Font> fonts=new Dictionary<string,Font>();
    readonly StringFormat[] formats={new StringFormat(),new StringFormat(),new StringFormat()};
    readonly List<Hit> items=new List<Hit>();
    class Hit {internal RectangleF r;internal float rail,len;internal bool knob;internal Action a;internal int key;internal string hint;}
    Hit drag,hover;float start,origin;
    const int Orbit=100,Channel=101,Headroom=102,Emotion=103;
    void Zone(float x,float y,float w,float h,Action click,int key=-1,string hint=""){
        if(inSpace){x=SpaceX(x);y=SpaceY(y);w*=enlarge;h*=enlarge;}
        items.Add(new Hit{r=new RectangleF(x,y,w,h),a=click,key=key,hint=hint});
    }
    Hit Locate(){
        for(int i=items.Count-1;i>=0;i--)if(items[i].r.Contains(px,py))return items[i];
        return null;
    }
    void Track(MouseEventArgs e){
        px=(e.X-dx)/Math.Max(zoom,.001f);py=(e.Y-dy)/Math.Max(zoom,.001f);
        var h=Locate();Cursor=h==null?Cursors.Default:h.key==Orbit?(MonitorHit()>=0?Cursors.Hand:Cursors.SizeAll):h.key>=0?Cursors.SizeWE:Cursors.Hand;
        if(h!=null&&h.key==Orbit&&!motion)Invalidate();
        if((h==null)!=(hover==null)||(h!=null&&hover!=null&&h.r!=hover.r)){hover=h;Invalidate();}
    }
    float Low(int k){return k==Emotion?0:k==Headroom?-12:k==Channel?-24:Mix.Lo[k];}
    float High(int k){return k==Emotion?1.5f:k==Headroom?0:k==Channel?6:Mix.Hi[k];}
    static float Db(double v){return (float)(20*Math.Log10(Math.Max(v,1e-7)));}
    float Value(int k){return k==Emotion?expression:k==Headroom?levelTrim:k==Channel?Math.Max(-24,Db(mix.gains[selected])):mix.Get(k);}
    static string Signed(double v){return v.ToString("+0.0;-0.0;0.0");}
    void Apply(int k,float v){
        editedKey=k;
        v=Math.Max(Low(k),Math.Min(High(k),v));
        if(k==Emotion)expression=v;
        else if(k==Headroom)levelTrim=v;
        else if(k==Channel)mix.gains[selected]=(float)Math.Pow(10,v/20);
        else mix.Put(k,v);
        bank=Bank();Send();
    }
    void Adjust(){
        if(drag==null)return;
        int k=drag.key;
        if(k==Orbit){
            long t1=elapsed.ElapsedMilliseconds;
            long diff=Math.Max(7,t1-lastMove);
            coast=Clamp((px-previousX)*8f/diff,-3,3);
            previousX=px;lastMove=t1;
            targetYaw=yaw=origin+(px-start)*.008f;
            targetPitch=pitch=Clamp(pitchOrigin-(py-startY)*.007f,.19f,1.555f);
            top=pitch>1.23f;Invalidate();return;
        }
        if(drag.knob){
            float s=(ModifierKeys&Keys.Shift)!=0?.2f:1;
            Scrub(k,origin+(px-start+startY-py)*(High(k)-Low(k))*s/225);return;
        }
        float t=(px-drag.rail)/Math.Max(1,drag.len);
        Scrub(k,Low(k)+t*(High(k)-Low(k)));
    }
    protected override void OnMouseDown(MouseEventArgs e){
        focusItem=-1;base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
        Track(e);var q=Locate();if(q==null)return;
        Safe(delegate{
            if(q.key==Orbit&&e.Clicks==1){
                int sp=MonitorHit();
                if(sp>=0){Pick(sp);Trigger(px,py);hover=null;Invalidate();return;}
            }
            if(q.a!=null){Trigger(px,py);q.a();hover=null;Invalidate();return;}
            if(e.Clicks>=2){
                if(q.key==Orbit){View(false);Invalidate();}
                else Apply(q.key,q.key==Emotion?1:q.key>=Channel?0:Mix.Preset(0).Get(q.key));
                return;
            }
            if(!q.knob&&q.key!=Orbit&&(q.len<=0||px<q.rail-7||px>q.rail+q.len+7))return;
            drag=q;start=previousX=px;startY=py;origin=q.knob?Value(q.key):yaw;pitchOrigin=pitch;Capture=true;Adjust();
        });
    }
    int wheelBalance,wheelKey=-2;
    protected override void OnMouseWheel(MouseEventArgs e){
        Track(e);var q=Locate();if(q==null)return;
        if(q.key!=wheelKey){wheelKey=q.key;wheelBalance=0;}
        wheelBalance+=e.Delta;
        int notches=wheelBalance/120;wheelBalance%=120;
        if(notches==0)return;
        if(q.key==Orbit){
            targetDist=Clamp(targetDist+.04f*notches,.78f,1.105f);
            Say("视角缩放    "+Math.Round(targetDist*100)+"%",950);Invalidate();return;
        }
        if(q.key>=0){
            float step=q.key==Channel?.5f:High(q.key)-Low(q.key)>5?.1f:.01f;
            if((ModifierKeys&Keys.Shift)!=0)step*=.2f;
            if((ModifierKeys&Keys.Control)!=0)step*=5;
            Safe(delegate{Apply(q.key,Value(q.key)+notches*step);Trigger(q.r.Right-27,q.r.Y+q.r.Height/2);});
        }
    }
    protected override void OnMouseMove(MouseEventArgs e){Track(e);if(drag!=null)Safe(Adjust);}
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture){drag=null;if(dirtyParam)Safe(FlushParam);}base.OnMouseCaptureChanged(e);}
    protected override void OnMouseUp(MouseEventArgs e){if(elapsed.ElapsedMilliseconds-lastMove>110)coast=0;if(dirtyParam)Safe(FlushParam);Capture=false;drag=null;lastEditGroup=-1;base.OnMouseUp(e);}
    protected override void OnMouseLeave(EventArgs e){hover=null;px=py=-100;Invalidate();}
    static GraphicsPath Rect(float x,float y,float w,float h,float r){
        var p=new GraphicsPath();
        float d=Math.Min(r*2,Math.Min(w,h));
        if(d<=.2f){p.AddRectangle(new RectangleF(x,y,w,h));return p;}
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();return p;
    }
    void Box(float x,float y,float w,float h,float r,Color color,Color border=default(Color)){
        if(w<=0||h<=0)return;
        using(var path=Rect(x,y,w,h,r)){
            using(var b=new SolidBrush(color))g.FillPath(b,path);
            if(!border.IsEmpty)using(var p=new Pen(border,1))g.DrawPath(p,path);
        }
    }
    void Stroke(float x,float y,float X,float Y,Color c,float size=1){
        using(var pen=new Pen(c,size){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(pen,x,y,X,Y);
    }
    void Round(float x,float y,float r,Color c){
        using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,r*2,r*2);
    }
    void Ring(float x,float y,float w,float h,Color c,float size=1){
        using(var p=new Pen(c,size))g.DrawEllipse(p,x-w,y-h,w*2,h*2);
    }
    void T(string text,float x,float y,float w,float h,float size,Color color,int align=0,bool strong=false,bool mono=false){
        string key=size.ToString()+"-"+strong+"-"+mono;
        Font f;
        if(!fonts.TryGetValue(key,out f)){
            f=new Font(mono?"Segoe UI":"Microsoft YaHei UI",size,strong?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
            fonts[key]=f;
        }
        using(var b=new SolidBrush(color))g.DrawString(text,f,b,new RectangleF(x,y,w,h),formats[align]);
    }
    bool Over(float x,float y,float w,float h){return shiftX>=x&&shiftX<x+w&&shiftY>=y&&shiftY<y+h;}
    void Btn(string caption,float x,float y,float w,float h,Action click,bool lit=false,bool primary=false,string hint="",float size=14){
        bool hit=Over(x,y,w,h);
        if(primary)Box(x,y,w,h,10,hit?Blend(White.ToArgb(),Bg.ToArgb(),.12f):White);
        else if(lit||hit)Glass(x,y,w,h,10,lit,hit);
        T(caption,x,y-1,w,h,size,primary?Bg:lit||hit?White:Sub,1,primary||lit);
        Zone(x,y,w,h,click,-1,hint);
    }
    static readonly int[] Az={0,0,-30,30,-60,60,-90,90,-150,150,-32,32,-90,90,-148,148};
    static readonly int[] El={0,0,0,0,0,0,0,0,0,0,40,40,70,70,40,40};
    float Level(int k){return ChannelEnergy(k);}
    void Pick(int k){selected=k;Navigate(2);}
    void Seat(int k,PointF p,PointF label){
        float x=label.X,y=label.Y;
        bool active=mix.Active(k),off=(mix.mute&(1<<k))!=0,solo=(mix.solo&(1<<k))!=0;
        bool focus=tab==2&&selected==k;
        bool hit=Over(x-24,y-15,48,30);
        float lv=Level(k);
        if(!active)return;
        if(Math.Abs(p.Y-y)>6||Math.Abs(p.X-x)>6)Stroke(p.X,p.Y,x,y,A(White,110),.96f);
        if(hit)focusSeat=k;
        if(!hit&&!focus&&!solo&&!off){
            SeatLabel(k,x,y,lv);
            SeatZone(k,x,y);
            return;
        }
        if((hit||focus||solo)&&k!=1)Beam(label,hit?1:.65f,k);
        if(focus||solo||hit)Glass(x-26,y-14,52,28,13,true,hit);
        else Box(x-23,y-11,47,22,10,A(Bg,201));
        Pod(x-13,y,lv,k>=10,!off||solo,hit||focus);
        T(Mix.Names[k],x-8,y-13,32,26,12,off&&!solo?Faint:White,1,true,true);
        if(off&&!solo)Stroke(x-6,y,x+19,y,Faint,1.5f);
        SeatZone(k,x,y);
    }
    void SeatZone(int k,float x,float y){
        Zone(x-24,y-15,48,30,delegate{Pick(k);},-1,Mix.Full[k]+"  ·  "+(k==1?"独立低频发送":Az[k]+"° 方位  /  "+El[k]+"° 仰角")+"  ·  点击调整电平与独听");
    }
    readonly PointF[] places=new PointF[16],labels=new PointF[16];
    int seatLayout=-1;
    float seatYaw,seatPitch,seatZoom;
    // Radii keep neighbouring channels readable while preserving the azimuth.
    float MonitorRadius(int k){
        float aerial=Sat(((float)Math.Sin(pitch)-.68f)/.31f);
        return k==2||k==3?1.15f-.16f*aerial:k==6||k==7?.955f:k==8||k==9?.90f+.03f*aerial:
            k==10||k==11?1.075f:k==12||k==13?.86f:k>=14?1-.21f*aerial:1;
    }
    PointF MonitorAt(int k){
        if(k==0)return World(0,.334,-.816);
        if(k==1)return World(-.666,-.086,.033);
        float z;return Project(Az[k],El[k],MonitorRadius(k),out z);
    }
    void Monitors(bool fallback){
        int nearest=-1;float best=Single.MaxValue;
        for(int i=0;i<16;i++){
            if(!mix.Active(i))continue;
            var p=places[i]=MonitorAt(i);
            float d=Square(shiftX-p.X)+Square(shiftY-p.Y);
            if(d<best&&d<18*18){best=d;nearest=i;}
            if(fallback){
                bool on=mix.p[0]>0&&(mix.solo!=0?(mix.solo&(1<<i))!=0:(mix.mute&(1<<i))==0);
                float v=motion&&on?monitorDrive[i]:0;
                if(v>.01f)Ring(p.X,p.Y,13+11*v,13+11*v,A(Green,(int)(160*v)),1.5f);
                Box(p.X-9,p.Y-13,18,26,5,C(0x222933),A(White,132));
                Round(p.X,p.Y-6,2.5f,on?Green:Grey);
                Pod(p.X,p.Y+4,v,i>=10,on,page==3&&i==selected);
            }
        }
        focusSeat=nearest;
        if(nearest<0)return;
        var a=MonitorAt(nearest);
        // The hit-test is recomputed for every click, including after fast camera motion.
        Beam(a,.7f,nearest);
        Ring(a.X,a.Y,19,19,A(Green,188),1.2f);
        if(page!=3&&!labelsVisible){
            float sy=a.Y>PlaneY+55?a.Y-32:a.Y+32;
            Glass(a.X-42,sy-12,84,24,12,true,true);
            T(Mix.Full[nearest]+"  "+Mix.Names[nearest],a.X-41,sy-12,82,24,12,White,1,true);
        }
    }
    int MonitorHit(){
        if(expansion>0&&expansion<1)return -1;
        float x=(px-stageMidX)/enlarge+345,y=(py-stageMidY)/enlarge+PlaneY;
        int k=-1;float best=18*18;
        for(int j=0;j<16;j++)if(mix.Active(j)){
            var p=MonitorAt(j);float d=Square(x-p.X)+Square(y-p.Y);
            if(d<best){best=d;k=j;}
        }
        return k;
    }
    void Seats(float cy){
        if(seatYaw==yaw&&seatPitch==pitch&&seatZoom==dist&&seatLayout==mix.layout){for(int k=1;k<16;k++)Seat(k,places[k],labels[k]);return;}
        seatYaw=yaw;seatPitch=pitch;seatZoom=dist;seatLayout=mix.layout;
        MarkBounds();
        int[] order={12,13,10,11,2,3,14,15,4,5,6,7,8,9,1};
        for(int a0=0;a0<order.Length;a0++){
            int k=order[a0];
            var pos=places[k];
            labels[k]=places[k]=pos;
            if(!mix.Active(k))continue;
            double best=Double.MaxValue;
            for(int r=0;r<=15;r++){
                if(r*10>best)break;
                for(int t=0;t<(r==0?1:16);t++){
                    double a=t*Math.PI/8;
                    PointF p=new PointF(pos.X+(float)(10*r*Math.Cos(a)),pos.Y+(float)(10*r*Math.Sin(a)));
                    if(p.Y<PlaneY-181||p.Y>PlaneY+118||p.X<62||p.X>628||Reserved(p.X,p.Y))continue;
                    bool blocked=false;
                    for(int b=0;b<16;b++)if(mix.Active(b)){
                        var center=places[b];
                        if(Math.Abs(p.X-center.X)<35&&Math.Abs(p.Y-center.Y)<28){blocked=true;break;}
                    }
                    if(blocked)continue;
                    bool overlap=false;
                    for(int idx=0;idx<a0;idx++){
                        int j=order[idx];
                        if(mix.Active(j)&&Math.Abs(p.X-labels[j].X)<50&&Math.Abs(p.Y-labels[j].Y)<31){overlap=true;break;}
                    }
                    if(!overlap){
                        double d=r*10+Math.Abs(p.X-pos.X)*.08;
                        if(d<best){labels[k]=p;best=d;}
                    }
                }
            }
        }
        for(int k=1;k<16;k++)Seat(k,places[k],labels[k]);
    }
    protected override void OnPaint(PaintEventArgs e){
        if(ClientSize.Width<2||ClientSize.Height<2)return;
        if(cinema!=null)return;
        items.Clear();
        g=e.Graphics;g.Clear(Bg);
        zoom=Math.Min(ClientSize.Width/(float)ViewW,ClientSize.Height/(float)ViewH);
        dx=(ClientSize.Width-ViewW*zoom)*.5f;dy=(ClientSize.Height-ViewH*zoom)*.5f;
        g.TranslateTransform(dx,dy);g.ScaleTransform(zoom,zoom);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        for(int i=0;i<3;i++){
            var f=formats[i];f.Alignment=(StringAlignment)i;f.LineAlignment=StringAlignment.Center;
            f.FormatFlags=StringFormatFlags.NoWrap;f.Trimming=StringTrimming.EllipsisCharacter;
        }
        if(compact)CompactDesk();else Desk();FocusMark();Feedback();
        Reveal();g=null;
        // Painting never resets the telemetry or display clock.
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            CloseCinema();if(arena!=null){arena.Dispose();arena=null;}
            ClearReveal();ClearSeats();headLayer.Dispose();dockLayer.Dispose();DropLens();listener.Dispose();clock.Dispose();foreach(Font f in fonts.Values)f.Dispose();foreach(var f in formats)f.Dispose();
        }
        base.Dispose(disposing);
    }
}
