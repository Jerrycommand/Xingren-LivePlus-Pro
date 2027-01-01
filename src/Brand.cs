using System;
using System.Drawing;
using System.Drawing.Drawing2D;
internal static class Brand {
    internal static void Draw(Graphics g,float x,float y,float r,Color ink,Color accent,float seconds){
        var save=g.Save();
        g.SmoothingMode=SmoothingMode.AntiAlias;
        g.TranslateTransform(x,y);g.ScaleTransform(r,r);
        float s=.95f+(float)Math.Sin(seconds*2.55)*.05f;
        using(var b=new SolidBrush(ink))using(var star=new GraphicsPath()){
            star.AddBezier(-1,0,-.32f,-.1f,-.18f,-.18f,0,-1);
            star.AddBezier(0,-1,.15f,-.2f,.29f,-.12f,.95f,0);
            star.AddBezier(.95f,0,.33f,.13f,.2f,.2f,0,1);
            star.AddBezier(0,1,-.16f,.25f,-.3f,.13f,-1,0);
            g.FillPath(b,star);
        }
        using(var p=new Pen(accent,.135f){StartCap=LineCap.Round,EndCap=LineCap.Round}){
            g.TranslateTransform(.72f,-.74f);g.ScaleTransform(s,s);
            g.DrawLine(p,-.20f,0,.20f,0);g.DrawLine(p,0,-.20f,0,.20f);
        }
        g.Restore(save);
    }
    internal static GraphicsPath Round(float x,float y,float w,float h,float r){
        var p=new GraphicsPath();float d=Math.Max(.1f,Math.Min(r*2,Math.Min(w,h)));
        p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);
        p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);
        p.CloseFigure();return p;
    }
}
