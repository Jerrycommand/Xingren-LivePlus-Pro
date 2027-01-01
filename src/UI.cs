using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal class Window : Frame
{
    internal static Color Ink=Color.FromArgb(13,13,13), PanelInk=Color.FromArgb(33,33,33),
        Sub=Color.FromArgb(180,180,180), Paper=Color.FromArgb(255,255,255),
        Accent=Color.FromArgb(255,255,255), Cool=Color.FromArgb(190,190,190),
        Dim=Color.FromArgb(48,48,48), Warm=Color.FromArgb(226,226,226);
    internal readonly ToolTip Help=new ToolTip{AutoPopDelay=10000,InitialDelay=400,ReshowDelay=200};
    internal Window(string title,int w,int h):base(false)
    {
        SuspendLayout();SetPalette();
        AutoScaleMode=AutoScaleMode.Dpi; AutoScaleDimensions=new SizeF(96,96);
        Font=Face(10,false); FormBorderStyle=FormBorderStyle.None;
        MaximizeBox=false; StartPosition=FormStartPosition.CenterScreen;
        BackColor=Ink; ForeColor=Paper; Text=title; ClientSize=new Size(w,h);
        DoubleBuffered=true; KeyPreview=true;
    }
    readonly Timer entrance=new Timer{Interval=16};
    float intro;
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        entrance.Tick+=delegate{
            intro=Math.Min(1,intro+.045f);Invalidate(new Rectangle(0,0,Width,(int)(74*dpi)));
            if(intro>=1)entrance.Stop();
        };
        entrance.Start();
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        var g=e.Graphics;var st=g.Save();g.ScaleTransform(dpi,dpi);
        float r=1-(1-intro)*(1-intro);
        Brand.Draw(g,42,36,13+2*r,Paper,Color.FromArgb(16,163,127),r*1.3f);
        if(intro<1)using(var p=new Pen(Color.FromArgb((int)(145*(1-r)),Paper),1.4f))g.DrawLine(p,29,67,29+(ClientSize.Width/dpi-58)*r,67);
        g.Restore(st);
    }
    internal static void SetPalette(){
        var light=Appearance.Light;
        Ink=light?Color.White:Color.FromArgb(13,13,13);
        PanelInk=light?Color.FromArgb(233,233,233):Color.FromArgb(33,33,33);
        Paper=Accent=light?Color.FromArgb(13,13,13):Color.White;
        Sub=Cool=light?Color.FromArgb(78,78,78):Color.FromArgb(180,180,180);
        Dim=light?Color.FromArgb(212,212,212):Color.FromArgb(48,48,48);
        Warm=light?Color.FromArgb(35,35,35):Color.FromArgb(226,226,226);
    }
    internal static Font Face(float pt,bool bold){return new Font("Microsoft YaHei UI",pt,bold?FontStyle.Bold:FontStyle.Regular);}
    internal T Add<T>(T c,int x,int y,int w,int h) where T:Control{
        c.SetBounds(x,y,w,h);Controls.Add(c);return c;
    }
    internal Label L(string value,int x,int y,int w,int h,float size,Color color,bool bold=false){
        return Add(new Label{Text=value,ForeColor=color,Font=Face(size,bold),AutoEllipsis=true,
            TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false},x,y,w,h);
    }
    internal Button B(string value,int x,int y,int w,int h,Action clicked,bool active=false){
        var b=Add(new CrystalButton{Text=value,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
          Font=Face(10,true),UseVisualStyleBackColor=false},x,y,w,h);
        b.FlatAppearance.BorderSize=0; Lit(b,active);
        b.Click+=delegate{clicked();}; return b;
    }
    internal static void Lit(Button b,bool active){
        b.BackColor=active?Accent:PanelInk;
        b.ForeColor=active?Ink:Paper;
        b.FlatAppearance.MouseOverBackColor=active?(Appearance.Light?Color.FromArgb(43,43,43):Color.FromArgb(230,230,230)):Dim;
    }
    internal ComboBox Box(int x,int y,int w){
        return Add(new OutputSelector{BackColor=PanelInk,ForeColor=Paper,Font=Face(10,false),
          DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,IntegralHeight=true,MaxDropDownItems=14},x,y,w,30);
    }
    internal RangeBar Slider(string name,int x,int y,int w,int max,int value,Action onMove){
        var bar=Add(new RangeBar{AccessibleName=name,Max=max,Value=value},x,y,w,28);
        bar.MoveValue=onMove;return bar;
    }
    internal void Line(int y,int w){Add(new Panel{BackColor=Dim},28,y,w,1);}
    internal static string Clock(double sec){
        int x=(int)Math.Max(0,sec);return string.Format("{0:00}:{1:00}",x/60,x%60);
    }
    internal void EndLayout(){ResumeLayout(true);}
    internal void Fit(){
        var area=Screen.FromControl(this).WorkingArea;
        if(Height>area.Height||Width>area.Width){
            Size original=ClientSize;
            AutoScroll=true;AutoScrollMinSize=original;
            Size=new Size(Math.Min(Width+22,area.Width),Math.Min(Height,area.Height));
            CenterToScreen();
        }
    }
    protected override void Dispose(bool disposing){if(disposing){entrance.Dispose();Help.Dispose();}base.Dispose(disposing);}
}
internal sealed class RangeBar:Control
{
    internal int Max=100;
    int cur;
    internal int Value{get{return cur;}set{int v=Math.Max(0,Math.Min(Max,value));if(cur!=v){cur=v;Invalidate();}}}
    internal Action MoveValue;
    internal bool Dragging;
    internal RangeBar(){
        DoubleBuffered=true; TabStop=true;Cursor=Cursors.Hand; AccessibleRole=AccessibleRole.Slider;
        SetStyle(ControlStyles.Selectable,true);
    }
    int Pad{get{return Height/4;}}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        int p=Pad,y=Height/2,m=p+(int)((Width-2*p)*(double)Value/Max);
        using(var line=new Pen(Window.Dim,Math.Max(2,Height/8)))g.DrawLine(line,p,y,Width-p,y);
        Color col=Enabled?Window.Accent:Window.Sub;
        using(var lit=new Pen(col,Math.Max(2,Height/8)))g.DrawLine(lit,p,y,m,y);
        using(var dot=new SolidBrush(col))g.FillEllipse(dot,m-p+1,y-p+1,p*2-2,p*2-2);
        if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,ClientRectangle,Window.Sub,Window.Ink);
    }
    void UpdateFrom(int x){
        Value=(int)Math.Round((x-Pad)*(double)Max/Math.Max(1,Width-Pad*2));
        if(MoveValue!=null)MoveValue();
    }
    protected override void OnMouseDown(MouseEventArgs e){
        if(e.Button==MouseButtons.Left){Focus();Dragging=true;Capture=true;UpdateFrom(e.X);}
    }
    protected override void OnMouseMove(MouseEventArgs e){if(Dragging)UpdateFrom(e.X);}
    protected override void OnMouseUp(MouseEventArgs e){
        if(Dragging){Dragging=false;Capture=false;UpdateFrom(e.X);}
    }
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)Dragging=false;}
    protected override void OnMouseWheel(MouseEventArgs e){
        Value+=Math.Sign(e.Delta)*Math.Max(1,Max/100);if(MoveValue!=null)MoveValue();
    }
    protected override bool IsInputKey(Keys k){
        return k==Keys.Left||k==Keys.Right||k==Keys.Home||k==Keys.End||base.IsInputKey(k);
    }
    protected override void OnKeyDown(KeyEventArgs e){
        int step=Math.Max(1,Max/100);
        switch(e.KeyCode){
          case Keys.Left: Value-=step;break;case Keys.Right:Value+=step;break;
          case Keys.Home: Value=0;break;case Keys.End:Value=Max;break; default:base.OnKeyDown(e);return;
        }
        if(MoveValue!=null)MoveValue();e.Handled=true;
    }
    protected override void OnGotFocus(EventArgs e){Invalidate();}
    protected override void OnLostFocus(EventArgs e){Invalidate();}
}
