using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;

internal sealed class CrystalButton:Button {
    readonly Timer ease=new Timer{Interval=16};
    float over,down,flash=1;
    bool hot,pressed;
    float spot;
    internal CrystalButton(){
        DoubleBuffered=true;ResizeRedraw=true;
        ease.Tick+=delegate{
            over+=(Convert.ToInt32(hot)-over)*.30f;
            down+=(Convert.ToInt32(pressed)-down)*.44f;
            flash=Math.Min(1,flash+.054f);
            if(Math.Abs(over-Convert.ToInt32(hot))<.015f&&Math.Abs(down-Convert.ToInt32(pressed))<.015f&&flash==1)ease.Stop();
            Invalidate();
        };
    }
    protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hot=true;ease.Start();}
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hot=pressed=false;ease.Start();}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);spot=e.X;Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=true;flash=0;ease.Start();}
    protected override void OnMouseUp(MouseEventArgs e){pressed=false;ease.Start();base.OnMouseUp(e);}
    protected override void OnPaint(PaintEventArgs e){
        Graphics g=e.Graphics;
        g.Clear(Window.Ink);g.SmoothingMode=SmoothingMode.AntiAlias;
        float pad=1+Height*.04f*down;
        float w=Width-2*pad,h=Height-2*pad;
        if(w<1||h<1)return;
        bool active=BackColor==Window.Accent,light=Appearance.Light;
        int high=active?(light?46:255):(light?248:51);
        int low=active?(light?14:222):(light?224:26);
        float curve=Math.Min(h*.30f,16);
        using(var path=Brand.Round(pad,pad,w,h,curve)){
            using(var fill=new LinearGradientBrush(new RectangleF(0,0,Width,Height),
              Color.FromArgb(high,high,high),Color.FromArgb(low,low,low),90))g.FillPath(fill,path);
            using(var pen=new Pen(Color.FromArgb((int)(48+over*78),Window.Paper),1))g.DrawPath(pen,path);
            var old=g.Save();g.SetClip(path);
            if(over>.02f){
                using(var ellipse=new GraphicsPath()){
                    ellipse.AddEllipse(spot-Width*.6f,-.82f*Height,Width*1.2f,Height*1.5f);
                    using(var b=new PathGradientBrush(ellipse){CenterColor=Color.FromArgb((int)(66*over),Color.White),SurroundColors=new[]{Color.Transparent}})
                        g.FillPath(b,ellipse);
                }
            }
            if(flash<1)using(var p=new Pen(Color.FromArgb((int)(120*(1-flash)),Window.Cool),2)){
                float r=flash*Width;g.DrawEllipse(p,spot-r,Height*.5f-r,r*2,r*2);
            }
            if(Focused&&ShowFocusCues)using(var p=new Pen(ForeColor,1){DashStyle=DashStyle.Dot})g.DrawPath(p,path);
            g.Restore(old);
        }
        TextRenderer.DrawText(g,Text,Font,new Rectangle(1,(int)down,Width-2,Height),
            Enabled?ForeColor:Window.Sub,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
    }
    protected override void Dispose(bool disposing){if(disposing)ease.Dispose();base.Dispose(disposing);}
}

internal sealed class OutputSelector:ComboBox {
    internal OutputSelector(){DrawMode=DrawMode.OwnerDrawFixed;}
    protected override void OnFontChanged(EventArgs e){base.OnFontChanged(e);ItemHeight=Font.Height+Math.Max(4,Font.Height/3);}
    protected override void OnDrawItem(DrawItemEventArgs e){
        bool selected=(e.State&DrawItemState.Selected)!=0;
        using(var b=new SolidBrush(selected?Window.Dim:Window.PanelInk))e.Graphics.FillRectangle(b,e.Bounds);
        var s=e.Index>=0&&e.Index<Items.Count?Items[e.Index].ToString():Text;
        Rectangle r=e.Bounds;r.Inflate(-8,0);
        TextRenderer.DrawText(e.Graphics,s,Font,r,Window.Paper,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
    }
    protected override void WndProc(ref Message m){
        base.WndProc(ref m);
        if((m.Msg==15||m.Msg==0x318)&&IsHandleCreated&&Width>32){
            using(var g=m.Msg==0x318&&m.WParam!=IntPtr.Zero?Graphics.FromHdc(m.WParam):CreateGraphics()){
                g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Window.Ink);
                using(var bg=Brand.Round(1,1,Width-2,Height-2,Height*.26f)){
                    using(var ink=new SolidBrush(Window.PanelInk))g.FillPath(ink,bg);
                    using(var p=new Pen(Focused?Window.Sub:Window.Dim,1))g.DrawPath(p,bg);
                }
                TextRenderer.DrawText(g,Text,Font,new Rectangle(10,0,Width-46,Height),Window.Paper,
                    TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
                int x=Width-18,y=Height/2;
                using(var p=new Pen(Window.Sub,1.6f))g.DrawLines(p,new[]{new Point(x-5,y-2),new Point(x,y+3),new Point(x+5,y-2)});
            }
        }
    }
}
