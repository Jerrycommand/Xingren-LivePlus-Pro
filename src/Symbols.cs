using System;
using System.Drawing;
using System.Drawing.Drawing2D;
internal sealed partial class Studio {
    // A 24-unit grid keeps the line weights and cap shapes consistent at all DPIs.
    void Symbol(string name,float x,float y,float size,Color c){
        var state=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(size/24,size/24);g.TranslateTransform(-12,-12);
        using(var p=new Pen(c,1.72f){LineJoin=LineJoin.Round,StartCap=LineCap.Round,EndCap=LineCap.Round}){
             Action<float,float,float,float> line=(a,b,u,v)=>g.DrawLine(p,a,b,u,v);
            Action<float,float,float,float> box=(a,b,w,h)=>{using(var q=Rect(a,b,w,h,2.5f))g.DrawPath(p,q);};
            switch(name){
                case "monitor":
                    for(int j=0;j<5;j++){int tx=4+j*4,ty=new int[]{11,5,8,3,13}[j];line(tx,ty,tx,20);}
                    break;
                case "mini":box(2,4,20,16);box(11,11,8,6);break;
                case "undo":line(3,10,8,5);line(3,10,8,15);line(3,10,15,10);g.DrawArc(p,10,10,10,10,270,180);break;
                case "redo":line(21,10,16,5);line(21,10,16,15);line(21,10,9,10);g.DrawArc(p,4,10,10,10,90,180);break;
                case "phones":
                    g.DrawArc(p,3,3,18,18,180,180);
                    box(3,11,5,9);box(16,11,5,9);break;
                case "mix":
                    for(int j=0;j<3;j++){
                        int yy=5+j*7,xx=j==1?16:7+j;
                        line(2,yy,xx-3,yy);line(xx+3,yy,22,yy);g.DrawEllipse(p,xx-2.6f,yy-2.6f,5.2f,5.2f);
                    }break;
                case "auto":
                    using(var q=new GraphicsPath()){
                        q.AddBezier(10,4,10.8f,10,12,12,19,13);q.AddBezier(19,13,12,14,11,15,10,22);
                        q.AddBezier(10,22,9,15,8,14,1,13);q.AddBezier(1,13,8,12,9,10,10,4);g.DrawPath(p,q);
                    }
                    line(19,1,19,7);line(16,4,22,4);break;
                case "space":
                    g.DrawEllipse(p,2.2f,9.3f,19.6f,10.8f);g.DrawArc(p,4,3,16,18,182,177);
                    Round(12,13,2.3f,c);Round(20,18,1.85f,c);break;
                case "file":
                    using(var q=new GraphicsPath()){
                        q.AddLines(new[]{new Point(3,19),new Point(3,5),new Point(9,5),new Point(11,8),new Point(21,8),new Point(21,19)});
                        q.CloseFigure();g.DrawPath(p,q);
                    }
                    line(3,11,21,11);break;
                case "save":
                    line(12,3,12,15);line(7,10,12,15);line(12,15,17,10);
                    line(3,15,3,20);line(3,20,21,20);line(21,20,21,15);break;
                case "copy":
                    box(8,8,13,13);g.DrawLines(p,new[]{new Point(5,16),new Point(3,16),new Point(3,3),new Point(16,3),new Point(16,5)});break;
                case "sun":
                    g.DrawEllipse(p,7.5f,7.5f,9,9);
                    for(int k=0;k<8;k++){float a=(float)Math.Cos(k*Math.PI/4),b=(float)Math.Sin(k*Math.PI/4);line(12+7.6f*a,12+7.6f*b,12+10*a,12+10*b);}break;
                case "moon":
                    using(var q=new GraphicsPath()){
                        q.AddBezier(11,3,0,4,0,21,12,21);q.AddBezier(12,21,17,21,20,18,21,14);
                        q.AddBezier(21,14,13,17,8,10,11,3);g.DrawPath(p,q);
                    }break;
                case "help":
                    g.DrawEllipse(p,2.6f,2.6f,18.8f,18.8f);
                    g.DrawBezier(p,9,9,10,3.5f,19,8,13,12);line(13,12,12,13.5f);Round(12,17,1,c);break;
                case "power":
                    g.DrawArc(p,3,3,18,18,-54,288);line(12,2,12,11);break;
                case "wide":
                    for(int j=0;j<4;j++){
                        line(3,9,3,4);line(3,4,8,4);g.TranslateTransform(12,12);g.RotateTransform(90);g.TranslateTransform(-12,-12);
                    }break;
                case "home":
                    g.DrawArc(p,4,4,16,16,212,285);line(4,3,4,9);line(4,9,10,9);break;
                case "top":
                    g.DrawEllipse(p,3,7,18,11);line(12,2,12,8);line(9,5,12,8);line(12,8,15,5);Round(12,13,1.6f,c);break;
                case "tag":
                    box(2,6,20,12);line(6,12,8,12);line(11,12,18,12);break;
                case "check":line(4,12,9,17);line(9,17,20,6);break;
                case "down":line(6,9,12,15);line(12,15,18,9);break;
                case "arrow":line(6,12,19,12);line(13,6,19,12);line(13,18,19,12);break;
                case "wave":
                    for(int k=0;k<5;k++){float a=new[]{3f,6f,10f,5f,2.5f}[k];line(4+k*4,12-a,4+k*4,12+a);}break;
            }
        }
        g.Restore(state);
    }
    void Glyph(string icon,float x,float y,string hint,Action click,bool on=false){
        bool hit=Over(x-18,y-18,36,36);
        if(hit||on)Glass(x-17,y-17,34,34,17,on,hit);
        Symbol(icon,x,y,19,hit||on?White:Sub);
        Zone(x-18,y-18,36,36,click,-1,hint);
    }
    void Toggle(float x,float y,float progress,Action click,string label){
        Glass(x-1,y-1,42,25,12.5f,false,Over(x-7,y-7,54,37));
        Box(x,y,40,23,12,Blend(Grey.ToArgb(),(Appearance.Light?C(0x008668):C(0x14aa84)).ToArgb(),Sat(progress)));
        var knob=x+11.5f+17*progress;
        float squish=Math.Min(3,Math.Abs(matchSpeed)*.33f);
        Box(knob-9.5f-squish*.5f,y+2.8f,19+squish,19,9.5f,A(Color.Black,43));
        Box(knob-9-squish*.5f,y+2.5f,18+squish,18,9,Color.White,A(Color.White,131));
        Zone(x-7,y-7,54,37,click,-1,label);
    }
}
