using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
internal sealed partial class Studio {
    // Preserve the hit zones alongside a static drawing. No audio state is sampled here.
    sealed class Layer:IDisposable {
        internal long tag;
        internal float scale;
        internal List<Hit> controls=new List<Hit>();
        internal Bitmap image;
        public void Dispose(){if(image!=null)image.Dispose();image=null;}
    }
    readonly Layer dockLayer=new Layer(),headLayer=new Layer();
    int revision;
    void Cached(Layer layer,Rectangle rect,Action paint,long tag,bool redraw){
        if(redraw){layer.Dispose();paint();return;}
        if(layer.scale!=zoom){layer.Dispose();layer.scale=zoom;}
        if(layer.image==null||layer.tag!=tag){
            layer.tag=tag;
            int before=items.Count;
            if(layer.image==null)layer.image=new Bitmap((int)Math.Ceiling(rect.Width*zoom),(int)Math.Ceiling(rect.Height*zoom),PixelFormat.Format32bppPArgb);
            Graphics outer=g;
            try{
                using(var cache=Graphics.FromImage(layer.image)){
                    g=cache;g.Clear(Bg);g.ScaleTransform(zoom,zoom);g.TranslateTransform(-rect.X,-rect.Y);
                    g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    paint();
                }
            }finally{g=outer;}
            layer.controls.Clear();
            layer.controls.AddRange(items.GetRange(before,items.Count-before));
        }else items.AddRange(layer.controls);
        var old=g.Save();
        var at=new[]{new PointF(rect.Left,rect.Top)};
        using(var trans=g.Transform)trans.TransformPoints(at);
        g.ResetTransform();g.CompositingMode=CompositingMode.SourceCopy;
        g.DrawImageUnscaled(layer.image,(int)Math.Round(at[0].X),(int)Math.Round(at[0].Y));
        g.Restore(old);
    }
    void TopRow(){
        long id=revision*256L+slot*16+(Preview?8:0)+(Signal?4:0)+(connected?2:0)+(Appearance.Light?1:0);
        Cached(headLayer,new Rectangle(20,4,1095,121),Header,id,py<130&&px>=0);
    }
    void Dashboard(){
        long id=revision*128L+tab*32+selected*2+(Appearance.Light?1:0);
        Cached(dockLayer,new Rectangle(678,130,438,564),Inspector,id,
            tab!=0||drag!=null&&drag.key!=Orbit||Over(678,130,438,564));
    }
    void Knob(float x,int y,bool lit,float heat){
        float r=6.5f+2*heat;
        Round(x,y,r+1.6f,Panel);
        if(lit)Pool(x,y,23,13,A(Green,71));
        using(var b=new LinearGradientBrush(new RectangleF(x-r,y-r,r*2,r*2+1),
            Appearance.Light?Color.FromArgb(105,107,109):Color.White,
            Appearance.Light?Color.FromArgb(12,12,12):Color.FromArgb(167,174,179),90)){
            g.FillEllipse(b,x-r,y-r,2*r,2*r);
        }
        Ring(x,y,r,r,A(White,135),.75f);
        Stroke(x-r*.37f,y-r*.62f,x+r*.35f,y-r*.62f,A(Color.White,171),.8f);
        if(lit)Round(x,y,2.2f,Green);
    }
    readonly float[] sliderHeat=new float[21];
    void AnimateSliders(float speed){
        var focus=drag??Locate();
        for(int k=0;k<21;k++){
            int key=k==20?Channel:k;
            if(To(ref sliderHeat[k],focus!=null&&focus.key==key?1:0,speed,.015f)){
                ++revision;Invalidate();
            }
        }
    }
}
