using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Runtime.InteropServices;

// Small, cached 3D renderer for the moving listener. Local axes are right, up, back.
// Swept surfaces, depth buffer, smooth vertex normals. No GPU or audio-thread calls.
internal sealed class Listener:IDisposable {
    struct V {
        internal double x,y,z;
        internal V(double a,double b,double c){x=a;y=b;z=c;}
        internal V Sub(V p){return new V(x-p.x,y-p.y,z-p.z);}
        internal V Cross(V b){
            var n=new V(y*b.z-z*b.y,z*b.x-x*b.z,x*b.y-y*b.x);
            double len=Math.Sqrt(n.x*n.x+n.y*n.y+n.z*n.z)+1e-18;
            return new V(n.x/len,n.y/len,n.z/len);
        }
        internal V Turn(double c,double s,double cp,double sp){
            double d=x*s+z*c;
            return new V(x*c-z*s,y*cp-d*sp,d*cp+y*sp);
        }
    }
    struct Vertex { internal V pt,n;internal int material; }
    struct Pixel { internal float x,y,z,g; }
    const int D=1024;
    readonly List<Vertex> verts=new List<Vertex>();
    readonly List<int> faces=new List<int>();
    readonly Pixel[] screen;
    readonly Vertex[] vertices;
    readonly int[] indices;
    readonly int[] pixels=new int[D*D];
    readonly float[] depth=new float[D*D];
    readonly Bitmap map=new Bitmap(D,D,PixelFormat.Format32bppPArgb);
    double lastAngle=999,lastTilt;
    const double PI=Math.PI,twice=2*Math.PI;
    void Surface(int U,int Vn,int material,Func<double,double,V> pos){
        int k=verts.Count;
        for(int i=0;i<=U;i++)for(int j=0;j<=Vn;j++){
            double u=(double)i/U,v=(double)j/Vn;
            var a=pos(u+.0001,v).Sub(pos(u-.0001,v));
            var b=pos(u,v+.0001).Sub(pos(u,v-.0001));
            int p=verts.Count;
            verts.Add(new Vertex{pt=pos(u,v),n=a.Cross(b),material=material});
            if(i*j>0){
                int q=p-Vn-1;
                faces.Add(p);faces.Add(q);faces.Add(q-1);faces.Add(p);faces.Add(p-1);faces.Add(q-1);
            }
        }
    }
    static V P(double x,double y,double z){return new V(x,y,z);}
    void Ball(double x,double y,double z,double rx,double ry,double rz,int mat){
        Surface(24,14,mat,delegate(double u,double v){
            double b=PI*(v-.5),a=twice*u,rr=Math.Cos(b);
            return P(x+rx*Math.Sin(a)*rr,y+ry*Math.Sin(b),z+rz*Math.Cos(a)*rr);
        });
    }
    void Face(V a,V b,V c,V d,int mat){
        V n=b.Sub(a).Cross(d.Sub(a));int k=verts.Count;
        verts.Add(new Vertex{pt=a,n=n,material=mat});verts.Add(new Vertex{pt=b,n=n,material=mat});
        verts.Add(new Vertex{pt=c,n=n,material=mat});verts.Add(new Vertex{pt=d,n=n,material=mat});
        faces.Add(k);faces.Add(k+1);faces.Add(k+2);
        faces.Add(k);faces.Add(k+2);faces.Add(k+3);
    }
    void Cube(double x,double y,double z,double w,double h,double d,int m){
        double l=x-w*.5,r=x+w*.5,b=y-h*.5,t=y+h*.5,f=z-d*.5,a=z+d*.5;
        Face(P(l,b,a),P(r,b,a),P(r,t,a),P(l,t,a),m);
        Face(P(r,b,f),P(l,b,f),P(l,t,f),P(r,t,f),m);
        Face(P(r,b,a),P(r,b,f),P(r,t,f),P(r,t,a),m);
        Face(P(l,b,f),P(l,b,a),P(l,t,a),P(l,t,f),m);
        Face(P(l,t,a),P(r,t,a),P(r,t,f),P(l,t,f),m);
        Face(P(l,b,f),P(r,b,f),P(r,b,a),P(l,b,a),m);
    }
    void Pipe(double x,double y,double z,double x2,double y2,double z2,double r1,double r2,int m){
        V axis=P(x2-x,y2-y,z2-z);
        V e=axis.Cross(Math.Abs(axis.z)>.0001?P(1,0,0):P(0,0,1));
        V f=axis.Cross(e);
        Surface(12,2,m,delegate(double u,double v){
            double r=r1+(r2-r1)*v,ca=r*Math.Cos(u*twice),sa=r*Math.Sin(u*twice);
            return P(x+axis.x*v+ca*e.x+sa*f.x,y+axis.y*v+ca*e.y+sa*f.y,z+axis.z*v+ca*e.z+sa*f.z);
        });
    }
    void Star(double y,double z,double size){
        for(int j=0;j<8;j++){
            double a=j*PI/4,b=(j+1)*PI/4,s=size*(j%2==0?1:.33),v=size*(j%2==0?.33:1);
            Face(P(0,y,z+.0003),P(s*Math.Cos(a),y+s*Math.Sin(a),z),P(v*Math.Cos(b),y+v*Math.Sin(b),z),P(0,y,z+.0003),4);
        }
    }
    void Person(){
        // Jacket, slacks and shoes. The spectator's gaze is along negative Z (stage).
        const double z=.064;
        for(int i=-1;i<=1;i+=2){
            double x=i*.033;
            Ball(x,-.155,z-.014,.022,.012,.038,5);
            Ball(x,-.149,z-.011,.021,.013,.034,2);
            Pipe(x,-.144,z,i*.022,-.012,z,.018,.024,1);
            Pipe(x,-.137,z,x,-.147,z,.019,.018,3);
            Ball(i*.051,.075,z,.019,.023,.022,5);
            Pipe(.051*i,.077,z,.072*i,.016,z+.004,.018,.014,5);
            Ball(.072*i,.016,z+.004,.014,.015,.015,5);
            Pipe(.072*i,.016,z+.004,.077*i,-.024,z-.012,.014,.012,5);
            Pipe(.077*i,-.021,z-.012,.078*i,-.031,z-.014,.012,.011,1);
            Ball(.078*i,-.035,z-.014,.011,.015,.01,6);
        }
        Ball(0,.001,z,.045,.03,.03,2);
        Surface(40,15,5,delegate(double u,double v){
            double r=.047+.009*v+.003*Math.Cos(v*twice);
            double wave=(.0013*Math.Cos(5*twice*u)+.0008*Math.Sin(8*twice*u+3*v))*(1-v);
            return P(Math.Sin(u*twice)*(r+wave),-.018+.102*v,z+Math.Cos(u*twice)*(.037+.006*v+wave));
        });
        Pipe(0,.089,z-.043,0,-.015,z-.038,.0016,.0016,11);
        Ball(0,.092,z+.034,.048,.025,.021,5);
        Ball(0,.079,z,.057,.028,.043,5);
        Ball(0,.097,z,.039,.014,.036,3);
        Ball(0,.113,z,.025,.025,.024,6);
        Ball(0,.151,z,.045,.052,.046,6);
        Ball(0,.166,z+.009,.049,.045,.046,2);
        Ball(0,.147,z+.025,.044,.037,.031,2);
        Ball(-.025,.165,z-.023,.022,.019,.023,2);
        Ball(.015,.170,z-.027,.033,.020,.019,2);
        for(int i=-1;i<=1;i+=2)Ball(.044*i,.145,z,.008,.012,.009,6);
        Ball(0,.146,z-.045,.007,.008,.007,6);
        // Slightly raised hood and a narrow reflective seam on the back.
        Ball(0,.079,z+.035,.043,.026,.021,5);
        Pipe(-.02,.032,z+.044,.02,.032,z+.044,.0021,.0021,11);
        for(int i=-1;i<=1;i+=2){
            Ball(i*.017,.151,z-.042,.0035,.004,.0025,2);
            Pipe(i*.056,.057,z+.016,i*.070,.021,z+.019,.0015,.0015,0);
            Ball(i*.049,.153,z,.008,.017,.014,11);
            Ball(i*.054,.153,z,.005,.014,.012,0);
            Ball(i*.057,.153,z,.003,.008,.007,8);
        }
        Surface(38,8,11,delegate(double u,double v){
            double a=(u-.5)*3.38;
            double rr=.052+.0025*Math.Sin(v*twice);
            return P(Math.Sin(a)*rr,.156+1.115*rr*Math.Cos(a),z+.006+.006*Math.Cos(v*twice));
        });
    }
    void MainStage(){
        // Stage apron, treads and projecting catwalk.
        Cube(0,-.124,-.663,.99,.094,.345,1);
        Cube(0,-.073,-.665,1.014,.014,.368,10);
        Cube(0,-.071,-.476,.994,.006,.011,8);
        Cube(0,-.115,-.485,.968,.004,.008,0);
        for(int j=0;j<2;j++){
            double y=-.167+j*.023;
            Cube(0,y,-.655,1.138-j*.065,.023,.44-j*.035,11);
            Cube(0,y+.011,-.655,1.141-j*.065,.0026,.441-j*.035,13);
        }
        Cube(0,-.069,-.390,.224,.008,.201,10);
        Cube(0,-.084,-.285,.224,.004,.004,8);
        for(int i=-4;i<=4;i++){
            Cube(.101*i,-.051,-.516,.027,.023,.028,2);
            Ball(.101*i,-.042,-.504,.009,.009,.008,4);
        }
        Cube(0,-.118,-.39,.226,.092,.204,1);
        for(int side=-1;side<=1;side+=2){
            Cube(side*.111,-.07,-.39,.007,.008,.197,4);
            for(int j=0;j<3;j++){
                Cube(side*.238,-.094-j*.025,-.461+j*.031,.154,.027,.031,0);
                Cube(side*.238,-.084-j*.025,-.445+j*.031,.154,.004,.004,4);
            }
            // Rig, side towers, and suspended line arrays.
            double x=side*.446;
            foreach(double dx in new[]{-.026,.026})Cube(x+dx,.078,-.766,.009,.309,.011,0);
            for(int j=0;j<5;j++)Pipe(x+(j%2==0?-.026:.026),-.063+j*.058,-.765,x+(j%2==0?.026:-.026),-.005+j*.058,-.765,.003,.003,0);
            Cube(x,.224,-.688,.017,.017,.178,0);
            for(int j=0;j<5;j++){
                Cube(x,.184-j*.035,-.598+.003*j,.071,.032,.042,3);
                Cube(x,.17-j*.035,-.574+.003*j,.068,.004,.004,0);
            }
            Cube(side*.355,.069,-.761,.091,.274,.028,1);
            for(int j=0;j<3;j++){
                double p=(.32+.033*j)*side;
                Cube(p,.057,-.738,.029,.272-.017*j,.022,9);
                Cube(p,.057,-.726,.001,.221-.018*j,.002,12);
            }
            for(int j=0;j<3;j++)Cube((.177+.085*j)*side,-.05,-.531,.071,.04,.054,3);
        }
        for(int j=0;j<16;j++){
            double x=-.475+j*.059375;
            Pipe(x,.237,-.732,x+.02969,.27,-.732,.0026,.0026,0);
            Pipe(x+.02969,.27,-.732,x+.059375,.237,-.732,.0026,.0026,0);
        }
        Cube(0,.271,-.736,.974,.006,.021,0);
        Cube(0,.234,-.747,1.006,.016,.059,1);
        Cube(0,.236,-.708,.986,.007,.007,4);
        Cube(0,.078,-.756,.598,.275,.049,0);
        Cube(0,.078,-.727,.591,.267,.018,7);
        for(int j=-1;j<=1;j+=2)Cube(.296*j,.078,-.716,.003,.268,.004,8);
        for(int j=-6;j<=6;j++){
            Cube(.066*j,.209,-.694,.028,.022,.027,2);
            Ball(.066*j,.201,-.679,.009,.008,.008,4);
        }
    }
    internal Listener(){
        MainStage();Person();
        screen=new Pixel[verts.Count];vertices=verts.ToArray();indices=faces.ToArray();verts.Clear();faces.Clear();
    }
    // One speaker mesh in its own frame. The vertex shader places sixteen copies,
    // points each at the listener and moves the diaphragms independently.
    void BuildMonitor(int channel){
        int id=100+8*channel;
        // Elliptical rounded-rectangle cross sections, a rolled metal perimeter,
        // a polymer fascia on both ends, a light belt and an inset waveguide.
        Func<double,double> soft=delegate(double x){return Math.Sign(x)*Math.Pow(Math.Abs(x),.47);};
        Action<double,double,double,double,int> surround=delegate(double z0,double z1,double r0,double r1,int part){
            Surface(28,1,id+part,delegate(double u,double t){
                double r=r0+(r1-r0)*t,a=u*twice;
                return P(.045*r*soft(Math.Cos(a)),.067*r*soft(Math.Sin(a)),z0+(z1-z0)*t);
            });
        };
        surround(-.038,-.034,.92,1,1);
        surround(-.034,.018,1,1,0);
        surround(.018,.021,1.003,1.003,2);
        surround(.021,.031,1,1,0);
        surround(.031,.037,1,.91,1);
        for(int side=-1;side<=1;side+=2){
            double sign=side,z=side>0?.037:-.038;
            surround(z,z,.915,.0001,3);
            Action<double,double,double,double,double,int> cone=delegate(double cy,double r0,double r1,double d0,double d1,int part){
                Surface(24,1,id+part,delegate(double u,double t){
                    double r=r0+(r1-r0)*t;
                    return P(r*Math.Cos(u*twice),cy+r*Math.Sin(u*twice),z+sign*(d0+(d1-d0)*t));
                });
            };
            cone(-.016,.034,.0315,.0003,.003,1);
            cone(-.016,.0315,.027,.003,.0036,2);
            cone(-.016,.027,.023,.0036,.008,0);
            cone(-.016,.023,.011,.008,.001,4);
            cone(-.016,.011,.0001,.001,.007,5);
            cone(.032,.0135,.01,.0003,.003,1);
            cone(.032,.01,.0001,.003,.008,6);
        }
    }
    internal void Mesh(out float[] data,out int[] tris){
        // Software fallback keeps its cached stage and draws its own projected monitors.
        for(int c=0;c<16;c++)BuildMonitor(c);
        data=new float[(vertices.Length+verts.Count)*7];tris=new int[indices.Length+faces.Count];
        Array.Copy(indices,tris,indices.Length);
        for(int j=0;j<faces.Count;j++)tris[indices.Length+j]=vertices.Length+faces[j];
        for(int i=0;i<data.Length/7;i++){
            Vertex v=i<vertices.Length?vertices[i]:verts[i-vertices.Length];int k=i*7;
            data[k]=(float)v.pt.x;data[k+1]=(float)v.pt.y;data[k+2]=(float)v.pt.z;
            data[k+3]=(float)v.n.x;data[k+4]=(float)v.n.y;data[k+5]=(float)v.n.z;
            data[k+6]=v.material;
        }
        verts.Clear();faces.Clear();
    }
    static double Shade(V n,int type,V pos){
        double f=n.z<0?-1:1;
        double x=n.x*f,y=n.y*f,z=Math.Abs(n.z);
        double key=Math.Max(0,.72*y-.56*x+.395*z);
        double sky=2*y*z;
        double softbox=Math.Max(0,1-4.3*Math.Abs(sky-.54));
        double rim=(1-z)*(1-z);
        double strip=Math.Max(0,1-6*Math.Abs(2*x*z-.78));
        if(type==4||type==8||type==12)return 255;
        if(type==7||type==9)return 33;
        if(type==5)return Math.Min(251,164+78*key+40*rim);
        if(type==6)return Math.Min(245,126+77*key+16*rim);
        double light=type==2?15+38*key+24*rim+9*strip:
                     type==3?18+30*rim:
                     type==0?75+105*key+98*softbox+98*strip+74*rim:
                     43+48*key+69*softbox+31*strip+40*rim;
        return Math.Min(254,light*(.91+.09*pos.y));
    }
    void Triangle(Pixel a,Pixel b,Pixel c){
        float ax=b.x-a.x,ay=b.y-a.y,bx=c.x-a.x,by=c.y-a.y;
        float area=ax*by-ay*bx;if(Math.Abs(area)<.0001f)return;
        int x0=Math.Max(0,(int)Math.Min(a.x,Math.Min(b.x,c.x))),x1=Math.Min(D-1,(int)Math.Max(a.x,Math.Max(b.x,c.x))+1);
        int y0=Math.Max(0,(int)Math.Min(a.y,Math.Min(b.y,c.y))),y1=Math.Min(D-1,(int)Math.Max(a.y,Math.Max(b.y,c.y))+1);
        float ia=1/area,u0=by*ia,v0=-ay*ia;
        for(int y=y0;y<=y1;y++){
            float u=((x0-a.x)*by-(y-a.y)*bx)*ia,v=(ax*(y-a.y)-ay*(x0-a.x))*ia;
            for(int x=x0;x<=x1;x++,u+=u0,v+=v0){
                if(u<-.0001||v<-.0001||u+v>1.0001)continue;
                int k=y*D+x;float w=1-u-v,d=w*a.z+u*b.z+v*c.z;
                if(d<=depth[k])continue;
                depth[k]=d;int s=(int)(w*a.g+u*b.g+v*c.g);
                pixels[k]=unchecked((int)0xff000000)+0x10101*s;
            }
        }
    }
    internal Bitmap Draw(double yaw,double pitch){
        if(Math.Abs(lastAngle-yaw)<.003&&Math.Abs(lastTilt-pitch)<.003)return map;
        lastAngle=yaw;lastTilt=pitch;
        double c=Math.Cos(yaw),s=Math.Sin(yaw),cp=Math.Cos(pitch),sp=Math.Sin(pitch);
        Array.Clear(pixels,0,pixels.Length);Array.Clear(depth,0,depth.Length);
        for(int i=0;i<screen.Length;i++){
            var obj=vertices[i];var p=obj.pt.Turn(c,s,cp,sp);var n=obj.n.Turn(c,s,cp,sp);
            double scale=(D/2.56)/(1-.145*p.z);
            screen[i]=new Pixel{x=(float)(D/2+scale*p.x),y=(float)(D/2-scale*p.y),z=(float)p.z+2,g=(float)Shade(n,obj.material,obj.pt)};
        }
        for(int j=0;j<indices.Length;j+=3)Triangle(screen[indices[j]],screen[indices[j+1]],screen[indices[j+2]]);
        var data=map.LockBits(new Rectangle(0,0,D,D),ImageLockMode.WriteOnly,PixelFormat.Format32bppPArgb);
        try{Marshal.Copy(pixels,0,data.Scan0,pixels.Length);}finally{map.UnlockBits(data);}
        return map;
    }
    public void Dispose(){map.Dispose();}
}
