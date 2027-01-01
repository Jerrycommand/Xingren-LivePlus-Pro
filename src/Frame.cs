using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Standard non-client hit codes keep the native Windows move/resize loop.
// This window draws the caption in its own client area.
internal class Frame:Form {
    readonly bool sizeable;
    readonly CaptionButtons caption;
    internal float dpi=1;
    internal Frame(bool scalable){
        sizeable=scalable;
        FormBorderStyle=FormBorderStyle.None;
        using(var g=Graphics.FromHwnd(IntPtr.Zero))dpi=g.DpiX/96;
        BackColor=Appearance.Light?Color.White:Color.FromArgb(13,13,13);
        caption=new CaptionButtons(this,scalable);Controls.Add(caption);
        Shown+=delegate{Arrange();};
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    }
    protected override CreateParams CreateParams {
        get{
            var c=base.CreateParams;
            c.Style&=~(0xc00000|0x40000);
            if(sizeable)c.Style|=0x30000;
            return c;
        }
    }
    internal virtual float ScaleForFrame(){return dpi;}
    internal virtual bool HeaderArea(Point p){return p.Y<64*dpi;}
    internal void UpdateCaption(){caption.BackColor=BackColor;caption.Invalidate();}
    internal void Arrange(){
        if(caption==null||WindowState==FormWindowState.Minimized)return;
        var f=ScaleForFrame();
        int w=(int)Math.Round(42*f),h=(int)Math.Round(36*f);
        caption.SetBounds(ClientSize.Width-w*(sizeable?3:1)-(int)(8*f),sizeable?(int)(16*f):(int)(14*f),w*(sizeable?3:1),h);
        caption.BringToFront();caption.Invalidate();
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);Arrange();}
    internal void MaxRestore(){
        if(!sizeable)return;
        if(WindowState==FormWindowState.Maximized){WindowState=FormWindowState.Normal;return;}
        var s=Screen.FromControl(this);var b=s.WorkingArea;
        b.Offset(-s.Bounds.Left,-s.Bounds.Top);MaximizedBounds=b;
        WindowState=FormWindowState.Maximized;
    }
    internal int HitCode(Point p){
        if(sizeable&&WindowState==FormWindowState.Normal){
            int pad=Math.Max(5,(int)(6*ScaleForFrame()));
            bool left=p.X<pad,right=p.X>=ClientSize.Width-pad;
            if(p.Y<pad)return left?13:right?14:12;
            if(p.Y>=ClientSize.Height-pad)return left?16:right?17:15;
            if(left)return 10;if(right)return 11;
        }
        if(caption!=null&&caption.Bounds.Contains(p))return 1;
        return HeaderArea(p)?2:1;
    }
    protected override void WndProc(ref Message m){
        if(m.Msg==0x84&&IsHandleCreated){
            int a=unchecked((int)m.LParam.ToInt64());
            m.Result=new IntPtr(HitCode(PointToClient(new Point((short)a,(short)(a>>16)))));return;
        }
        if(m.Msg==0xa3&&m.WParam.ToInt32()==2){MaxRestore();return;}
        if(m.Msg==0x112&&((m.WParam.ToInt64()&0xfff0)==0xf030)&&sizeable){MaxRestore();return;}
        base.WndProc(ref m);
    }
    sealed class CaptionButtons:Control {
        readonly Frame owner;
        readonly bool all;
        int over=-1;
        internal CaptionButtons(Frame host,bool full){
            owner=host;all=full;DoubleBuffered=true;TabStop=false;
            BackColor=owner.BackColor;AccessibleName=all?"最小化，最大化，关闭":"关闭";
            ResizeRedraw=true;
        }
        int Index(int x){return all?Math.Min(2,Math.Max(0,x*3/Math.Max(1,Width))):2;}
        protected override void OnMouseMove(MouseEventArgs e){int n=Index(e.X);if(over!=n){over=n;Invalidate();}}
        protected override void OnMouseLeave(EventArgs e){over=-1;Invalidate();}
        protected override void OnMouseClick(MouseEventArgs e){
            if(e.Button!=MouseButtons.Left)return;
            switch(Index(e.X)){
                case 0:owner.WindowState=FormWindowState.Minimized;break;
                case 1:owner.MaxRestore();break;
                case 2:owner.Close();break;
            }
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            int w=Width/(all?3:1);
            for(int i=all?0:2;i<3;i++){
                int x=all?i*w:0;
                if(over==i)using(var b=new SolidBrush(Appearance.Light?Color.FromArgb(225,225,225):Color.FromArgb(48,48,48)))g.FillRectangle(b,x,0,w,Height);
                var st=g.Save();g.TranslateTransform(x+w/2f,Height/2f);
                g.ScaleTransform(w/42f,w/42f);
                using(var p=new Pen(Appearance.Light?Color.Black:Color.White,1.25f)){
                    if(i==0)g.DrawLine(p,-6,0,6,0);
                    if(i==1){
                        if(owner.WindowState==FormWindowState.Maximized){
                            g.DrawRectangle(p,-6,-3,9,9);g.DrawLines(p,new[]{new Point(-3,-5),new Point(-3,-6),new Point(6,-6),new Point(6,3),new Point(5,3)});
                        }else g.DrawRectangle(p,-5,-5,10,10);
                    }
                    if(i==2){g.DrawLine(p,-5,-5,5,5);g.DrawLine(p,-5,5,5,-5);}
                }
                g.Restore(st);
            }
        }
    }
}
