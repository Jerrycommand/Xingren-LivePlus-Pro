using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;

internal sealed partial class Studio {
    // Refract an off-screen scene in linear screen coordinates. Only the cut
    // ellipsoid is glass. Text/meter overlays are always drawn afterwards.
    Bitmap backPlate,lens,still;
    float lensYaw=99,lensTilt,lensDist;
    bool lensLight;

    static float Sat(float x){return x<0?0:x>1?1:x;}
    static float Square(float x){return x*x;}
    static float Power4(float x){x*=x;return x*x;}
    static float Power8(float x){x*=x;x*=x;return x*x;}
    static int ByteRange(float x){return x<=0?0:x>=255?255:(int)(x+.5f);}
    const int glassX=32,glassY=184,glassW=624,glassH=330;
    void DropLens(){
        if(backPlate!=null)backPlate.Dispose();
        if(lens!=null)lens.Dispose();
        if(still!=null)still.Dispose();
        backPlate=lens=still=null;
    }
    unsafe void Refraction(float scale){
        int w=lens.Width,h=lens.Height;
        var rect=new Rectangle(0,0,w,h);
        var a=backPlate.LockBits(rect,ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
        var b=lens.LockBits(rect,ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        float r=Radius*scale,inv=1/r,ox=(345-glassX)*scale,oy=(PlaneY-glassY)*scale;
        const float D=1/.145f,ell=1/(.69f*.69f),outer=1.04f;
        float s=(float)Math.Sin(pitch),c=(float)Math.Cos(pitch),ey=s*D,ez=c*D;
        float constant=ey*ey*ell+ez*ez-outer*outer;
        float offset=.12f*(float)Math.Sin(yaw);
        bool paper=Appearance.Light;
        try{
            int* source=(int*)a.Scan0,dest=(int*)b.Scan0;
            for(int j=0;j<h;j++){
                float y=(oy-j)*inv,dy=y*c-ey,dz=-y*s-ez;
                float baseAA=dy*dy*ell+dz*dz,bb=-(ey*dy*ell+ez*dz);

                for(int i=0;i<w;i++){
                    int q=j*w+i;
                    float x=(i-ox)*inv,aa=x*x+baseAA,dis=bb*bb-aa*constant;
                    int under=source[q];
                    if(dis<=0){dest[q]=under;continue;}
                    float t=(bb-(float)Math.Sqrt(dis))/aa;
                    float Y=ey+t*dy,Z=ez+t*dz,X=t*x;
                    if(Y<0){dest[q]=under;continue;}
                    float ny=Y*ell;
                    float il=1/(float)Math.Sqrt(X*X+ny*ny+Z*Z);
                    float nx=X*il,nv=(ny*c-Z*s)*il,nz=(ny*s+Z*c)*il;
                    float cos=Sat(nz-.145f*(x*nx+y*nv));
                    float rim=1-cos,edge=Power4(rim),fresnel=.027f+.973f*edge*rim;
                    // Snell's law for an air / glass interface and a finite,
                    // curved second surface. Offset is clipped to the texture.
                    float bend=(float)Math.Sqrt(.555556f+.444444f*cos*cos)-.666667f*cos;
                    float rimBand=Power4(Sat(1-Y*16));
                    float bow=bend*(.029f+.153f*rim*rim)+.035f*rimBand;
                    float sx=ox+(i-ox)-nx*bow*r,sy=j+nv*bow*r;
                    int ix=(int)Clamp(sx+.5f,2,w-3),iy=(int)Clamp(sy+.5f,2,h-3),k=ix+iy*w;
                    int rgb=source[k];
                    float red=(rgb>>16)&255,green=(rgb>>8)&255,blue=rgb&255;
                    float x2=2*nz*nx,y2=2*nz*nv;
                    float longBox=Sat(1-1.3f*Math.Abs(y2-.29f*x2-.81f+.28f*offset))*Sat(.64f-.72f*x2);
                    float strip=Sat(1-42*Math.Abs(nv+.25f*nx-.76f+offset*.3f))*Sat(-nx*2+.22f);
                    float light=Power4(Sat(1-3.6f*Math.Abs(nx-.74f+.37f*nv-offset)))*Sat(1-Math.Abs(nv-.27f)*1.7f);
                    float sky=Sat(.47f+nv*.6f);
                    float glint=Power8(Sat(.24f-.625f*nx+.55f*nv+offset*.28f));
                    float shine=16*sky+39*Power4(longBox)+41*strip+26*light+glint*109;
                    float reflect=fresnel*(87+124*sky)+rim*rim*16+rimBand*54;
                    float caustic=Power4(Sat(1-16*Math.Abs(cos-.205f)))*(.21f+.79f*Sat(nx*nx+.37f*nv));
                    float optics=reflect+shine+caustic*51;
                    float absorb=paper?.93f-.25f*rim-.21f*edge-.035f*sky:.965f;
                    float luminance=paper?optics*.64f:optics;
                    int rr=ByteRange(absorb*red+luminance);
                    int gg=ByteRange(absorb*green+luminance);
                    int bl=ByteRange(absorb*blue+luminance);
                    dest[q]=unchecked((int)0xff000000)|(rr<<16)|(gg<<8)|bl;
                }
            }
        }finally{backPlate.UnlockBits(a);lens.UnlockBits(b);}
    }
    void Plate(){
        float cy=PlaneY;
        if(Math.Abs(yaw-targetYaw)+Math.Abs(pitch-targetPitch)<.001f&&drag==null)Pool(345,cy,Radius*1.32f,Radius*.56f,A(White,Appearance.Light?27:28));
        for(int j=1;j<=4;j++)Arc3(0,0,360,0,j*.25f,A(White,j==4?129:36));
        Arc3(0,0,360,0,1.09f,A(White,49));
        for(int i=0;i<96;i++){
            float d;
            var a=Project(i*3.75,0,1.099,out d);var b=Project(i*3.75,0,i%8==0?1.145:1.116,out d);
            Stroke(a.X,a.Y,b.X,b.Y,A(White,i%8==0?145:64));
        }
        for(int k=0;k<12;k++){
            float d;Project(k*30,0,1,out d);
            Arc3(k*30,0,0,90,1,A(White,(int)(31+d*11)),.83f,30);
        }
        foreach(int h in new[]{20,40,55,70})Arc3(0,h,360,0,1,A(White,h==40?73:41),.9f);
        float n=Radius*2.56f;
        var foot=World(0,-.16,.064);
        Pool(foot.X,foot.Y,31,9,A(Color.Black,Appearance.Light?105:215));
        var floor=World(0,-.165,-.59);
        Pool(floor.X,floor.Y,100,31,A(Color.Black,94));
        g.InterpolationMode=InterpolationMode.Bilinear;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.DrawImage(listener.Draw(yaw,pitch),345-n/2,cy-n/2,n,n);
    }
    void OpticalScene(){
        bool dynamic=drag!=null&&drag.key==Orbit||Math.Abs(yaw-targetYaw)+Math.Abs(pitch-targetPitch)+Math.Abs(dist-targetDist)>.003f;
        bool rebuild=lens==null||Math.Abs(lensYaw-yaw)+Math.Abs(lensTilt-pitch)+Math.Abs(lensDist-dist)>.0005||lensLight!=Appearance.Light;
        float factor=dynamic?1f:(zoom*enlarge>1.55f?2:1.5f);
        if(lens!=null&&lens.Width!=(int)(glassW*factor)){DropLens();rebuild=true;}
        if(rebuild){
            Graphics hold=g;
            if(lens==null){
                backPlate=new Bitmap((int)(glassW*factor),(int)(glassH*factor),PixelFormat.Format32bppPArgb);
                lens=new Bitmap(backPlate.Width,backPlate.Height,PixelFormat.Format32bppPArgb);
            }
            try{
                using(var painter=Graphics.FromImage(backPlate)){
                    g=painter;
                    g.Clear(Bg);g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.ScaleTransform(factor,factor);g.TranslateTransform(-glassX,-glassY);
                    Plate();
                }
            }finally{g=hold;}
            Refraction(factor);
            lensYaw=yaw;lensTilt=pitch;lensDist=dist;lensLight=Appearance.Light;
        }
        // Supersample a settled view just once at its actual on-screen size.
        Bitmap display=lens;
        int realW=(int)Math.Round(glassW*enlarge*zoom),realH=(int)Math.Round(glassH*enlarge*zoom);
        if(!dynamic&&(expansion==0||expansion==1)&&realW>0&&realH>0&&realW*realH<4500000){
            if(still==null||still.Width!=realW||still.Height!=realH||rebuild){
                if(still!=null)still.Dispose();
                still=new Bitmap(realW,realH,PixelFormat.Format32bppPArgb);
                using(var final=Graphics.FromImage(still)){
                    final.CompositingMode=CompositingMode.SourceCopy;
                    final.PixelOffsetMode=PixelOffsetMode.Half;
                    final.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    using(var edges=new ImageAttributes()){
                        edges.SetWrapMode(WrapMode.TileFlipXY);
                        final.DrawImage(lens,new Rectangle(0,0,realW,realH),0,0,lens.Width,lens.Height,GraphicsUnit.Pixel,edges);
                    }
                }
            }
            display=still;
        }
        var oldOp=g.CompositingMode;
        g.CompositingMode=CompositingMode.SourceCopy;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.InterpolationMode=dynamic?InterpolationMode.Bilinear:InterpolationMode.NearestNeighbor;
        g.DrawImage(display,glassX,glassY,glassW,glassH);
        g.PixelOffsetMode=PixelOffsetMode.Default;
        g.CompositingMode=oldOp;
    }

    bool immersive,inSpace;
    float expansion;
    float enlarge{get{return .832f+.142f*expansion;}}
    float SpaceX(float x){return stageMidX+(x-345)*enlarge;}
    float SpaceY(float y){return stageMidY+(y-PlaneY)*enlarge;}
    float shiftX{get{return inSpace?(px-SpaceX(0))/enlarge:px;}}
    float shiftY{get{return inSpace?(py-SpaceY(0))/enlarge:py;}}
    float sweep=1;
    int focusSeat=-1;
    // Chamfered optical edges remain outside the text safe area.
    void Glass(float x,float y,float w,float h,float radius,bool active,bool hot){
        bool light=Appearance.Light;
        var frame=Rect(x,y,w,h,radius);
        using(frame){
            var c1=light?C(0xffffff):C(0x4e5157);
            var c2=light?C(0xe3e6e9):C(0x25272b);
            float alpha=hot?1:active?.85f:.59f;
            using(var b=new LinearGradientBrush(new RectangleF(x,y,w,h+1),A(c1,(int)(245*alpha)),A(c2,(int)(242*alpha)),90)){
                b.Blend=new Blend{Factors=new float[]{.12f,.93f,1,.87f,.45f},Positions=new float[]{0,.45f,.7f,.91f,1}};
                g.FillPath(b,frame);
            }
            using(var edge=new LinearGradientBrush(new RectangleF(x-1,y-1,w+2,h+2),
                A(light?Grey:Color.White,active?150:112),A(White,35),54)){
                edge.Blend=new Blend{Factors=new float[]{0,1,.8f,.9f,.35f},Positions=new float[]{0,.25f,.48f,.85f,1}};
                using(var p=new Pen(edge,.85f))g.DrawPath(p,frame);
            }
            if(hot||active){
                var st=g.Save();g.SetClip(frame,CombineMode.Intersect);
                Pool(x+w*Clamp((shiftX-x)/w,.16f,.84f),y-.8f,w*.46f,5,A(Color.White,hot?125:72));
                Pool(x+w*.8f,y+h,w*.27f,3,A(Color.White,light?52:72));
                Pool(x+w*.16f,y+h,w*.15f,2,A(Color.White,57));
                g.Restore(st);
            }
        }
    }
    // The cap catches a narrow moving highlight, with no RGB offset.
    void CrystalCap(float x,float y,float r,float heat,bool down){
        float rx=r*(1+.12f*heat),ry=r*(1+.06f*heat);
        var color=down?Green:White;
        float shift=Clamp((px-x)/52,-1,1);
        if(heat>.015f)Pool(x,y,rx*2.2f,ry*2.2f,A(Green,(int)(68*heat)));
        Round(x,y+1.25f,r+.85f,A(Color.Black,63));
        using(var path=new GraphicsPath()){
            path.AddEllipse(x-rx,y-ry,2*rx,2*ry);
            using(var fill=new PathGradientBrush(path)){
                fill.CenterPoint=new PointF(x+rx*shift*.56f,y-ry*.56f);
                fill.CenterColor=Blend(color.ToArgb(),Color.White.ToArgb(),down?.63f:Appearance.Light?.38f:1);
                fill.SurroundColors=new[]{A(color,218)};g.FillPath(fill,path);
            }
            using(var p=new Pen(A(color,234),1.1f))g.DrawPath(p,path);
        }
        Stroke(x-rx*.3f+shift*rx*.28f,y-ry*.62f,x+rx*.3f+shift*rx*.28f,y-ry*.62f,A(Color.White,160),.88f);
    }
    void Pod(float x,float y,float level,bool high,bool on,bool selectedNode,bool baseOnly=false){
        float r=5+(on?level*2.5f:0)+(selectedNode?1:0);
        if(level>.01f)Pool(x,y,15,15,A(Green,(int)(140*level)));
        using(var path=new GraphicsPath()){
            path.AddEllipse(x-r,y-r,2*r,2*r);
            using(var fill=new PathGradientBrush(path)){
                fill.CenterPoint=new PointF(x-.31f*r,y-.57f*r);
                fill.InterpolationColors=new ColorBlend{
                    Colors=new[]{C(0xd1d7dd),C(0x34363b),level>.025?C(0x008c75):C(0x7a8189),C(0xffffff)},
                    Positions=new float[]{0,.25f,.77f,1}};
                g.FillPath(fill,path);
            }
        }
        Ring(x,y,r,r,A(White,133),.7f);
        if(high)Ring(x,y,r+2.2f,r+2.2f,A(White,158),.85f);
        if(!baseOnly&&on&&level>.02f){
            using(var p=new Pen(Green,1.5f){StartCap=LineCap.Round,EndCap=LineCap.Round})
                g.DrawArc(p,x-r-3.7f,y-r-3.7f,2*r+7.4f,2*r+7.4f,100,Math.Min(347,level*350+12));
        }
    }
    void Beam(PointF node,float amount,int k){
        if(amount<.01f)return;
        var center=new PointF(345,PlaneY);
        float x=node.X-center.X,y=node.Y-center.Y;
        float len=(float)Math.Sqrt(x*x+y*y);if(len<4)return;
        float nx=-y/len,ny=x/len;
        using(var b=new LinearGradientBrush(node,center,A(Green,(int)(108*amount)),A(Green,0))){
            g.FillPolygon(b,new[]{new PointF(node.X-nx*3,node.Y-ny*3),new PointF(node.X+nx*3,node.Y+ny*3),
                new PointF(center.X+nx*23,center.Y+ny*23),new PointF(center.X-nx*23,center.Y-ny*23)});
        }
        if(motion){
            float q=(float)((elapsed.ElapsedMilliseconds*.0011)%1);
            Round(node.X-q*x,node.Y-q*y,1.6f,A(White,(int)(amount*170*(1-q))));
        }
    }
}

