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
    // Lettering, capsule and glass bead are invariant to the camera angle.
    // Keep their raster at native panel DPI, and composite only a live meter.
    readonly Bitmap[] seatAtlas=new Bitmap[32];
    float atlasScale;
    bool atlasLight;
    void ClearSeats(){
        for(int i=0;i<seatAtlas.Length;i++){
            if(seatAtlas[i]!=null)seatAtlas[i].Dispose();
            seatAtlas[i]=null;
        }
    }
    void SeatLabel(int k,float x,float y,float level){
        float s=zoom*enlarge;
        if(expansion>0&&expansion<1){
            Box(x-23,y-11,47,22,10,A(Bg,201));
            Pod(x-13,y,level,k>=10,true,false);
            T(Mix.Names[k],x-8,y-13,32,26,12,White,1,true,true);
            return;
        }
        if(atlasLight!=Appearance.Light||atlasScale!=s){ClearSeats();atlasScale=s;atlasLight=Appearance.Light;}
        int id=level>.02f?16+k:k;
        if(seatAtlas[id]==null){
            var image=new Bitmap((int)Math.Ceiling(60*s),(int)Math.Ceiling(34*s),PixelFormat.Format32bppPArgb);
            var outer=g;
            try{
                using(var canvas=Graphics.FromImage(image)){
                    g=canvas;g.ScaleTransform(s,s);g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    Box(7,6,47,22,10,A(Bg,211));
                    Pod(17,17,id>15?.16f:0,k>=10,true,false,true);
                    T(Mix.Names[k],22,4,32,26,12,White,1,true,true);
                }
            }finally{g=outer;}
            seatAtlas[id]=image;
        }
        int x0=(int)Math.Round(dx+zoom*SpaceX(x-30)),y0=(int)Math.Round(dy+zoom*SpaceY(y-17));
        var old=g.Save();
        g.ResetTransform();g.DrawImageUnscaled(seatAtlas[id],x0,y0);
        if(level>.02f){
            using(var pen=new Pen(Green,1.48f*s){StartCap=LineCap.Round,EndCap=LineCap.Round})
                g.DrawArc(pen,x0+7.55f*s,y0+7.55f*s,18.9f*s,18.9f*s,100,Math.Min(351,level*351+11));
        }
        g.Restore(old);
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
