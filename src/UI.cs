using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal class Window : Form
{
    internal static Color Ink=Color.FromArgb(21,24,30), PanelInk=Color.FromArgb(32,36,44),
        Sub=Color.FromArgb(175,186,202), Paper=Color.FromArgb(240,244,247),
        Accent=Color.FromArgb(196,240,128), Cool=Color.FromArgb(136,216,237),
        Dim=Color.FromArgb(54,62,74), Warm=Color.FromArgb(255,181,140);
    internal readonly ToolTip Help=new ToolTip{AutoPopDelay=10000,InitialDelay=400,ReshowDelay=200};
    internal Window(string title,int w,int h)
    {
        SuspendLayout();
        AutoScaleMode=AutoScaleMode.Dpi; AutoScaleDimensions=new SizeF(96,96);
        Font=Face(10,false); FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false; StartPosition=FormStartPosition.CenterScreen;
        BackColor=Ink; ForeColor=Paper; Text=title; ClientSize=new Size(w,h);
        DoubleBuffered=true; KeyPreview=true;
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
        var b=Add(new Button{Text=value,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
          Font=Face(10,true),UseVisualStyleBackColor=false},x,y,w,h);
        b.FlatAppearance.BorderSize=0; Lit(b,active);
        b.Click+=delegate{clicked();}; return b;
    }
    internal static void Lit(Button b,bool active){
        b.BackColor=active?Accent:PanelInk;
        b.ForeColor=active?Ink:Paper;
        b.FlatAppearance.MouseOverBackColor=active?Color.FromArgb(219,251,166):Dim;
    }
    internal ComboBox Box(int x,int y,int w){
        return Add(new ComboBox{BackColor=PanelInk,ForeColor=Paper,Font=Face(10,false),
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
    protected override void Dispose(bool disposing){if(disposing)Help.Dispose();base.Dispose(disposing);}
}
internal sealed class RangeBar:Control
{
    internal int Max=100;
    int cur;
    internal int Value{get{return cur;}set{int v=Math.Max(0,Math.Min(Max,value));if(cur!=v){cur=v;Invalidate();}}}
    internal Action MoveValue,Commit;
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
        if(Dragging){Dragging=false;Capture=false;UpdateFrom(e.X);if(Commit!=null)Commit();}
    }
    protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)Dragging=false;}
    protected override bool IsInputKey(Keys k){
        return k==Keys.Left||k==Keys.Right||k==Keys.Home||k==Keys.End||base.IsInputKey(k);
    }
    protected override void OnKeyDown(KeyEventArgs e){
        int step=Math.Max(1,Max/100);
        switch(e.KeyCode){
          case Keys.Left: Value-=step;break;case Keys.Right:Value+=step;break;
          case Keys.Home: Value=0;break;case Keys.End:Value=Max;break; default:base.OnKeyDown(e);return;
        }
        if(MoveValue!=null)MoveValue();if(Commit!=null)Commit();e.Handled=true;
    }
    protected override void OnGotFocus(EventArgs e){Invalidate();}
    protected override void OnLostFocus(EventArgs e){Invalidate();}
}
