using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

internal sealed partial class Studio {
    Cinema cinema;
    void OpenCinema(){
        if(cinema!=null){cinema.Activate();return;}
        if(mix.solo!=0){Say("请先退出独听，再进入全屏声场。");return;}
        if(dirtyParam)FlushParam();
        Capture=false;drag=hover=null;coast=0;px=py=-100;
        ClearReveal();
        var window=new Cinema(this);
        cinema=window;
        try{
            if(test){window.Location=new Point(-16000,-16000);window.Size=new Size(1280,720);}
            window.Show(this);
            clock.Interval=16;
        }catch{cinema=null;window.Dispose();throw;}
    }
    void CloseCinema(){
        if(cinema!=null)cinema.Close();
    }
    // The cinema never sends a rotation or zoom to the audio engine.
    sealed class Cinema:Form {
        readonly Studio host;
        bool manual,pressed;
        double phase0,prev,orbit=-.18,tilt=.437;
        float scale=1,goal=1;
        Point origin;
        double anchorX,anchorY;
        long pointerAt;
        bool hiddenMouse,software;
        internal Cinema(Studio owner){
            host=owner;
            Text="星稔 Live+ Pro G4   ·   全屏声场";
            AutoScaleMode=AutoScaleMode.None;
            FormBorderStyle=FormBorderStyle.None;
            BackColor=Color.Black;
            ShowInTaskbar=false;
            StartPosition=FormStartPosition.Manual;
            Bounds=Screen.FromControl(owner).Bounds;
            phase0=prev=owner.sceneTime;
            pointerAt=owner.elapsed.ElapsedMilliseconds;
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.Opaque|ControlStyles.UserPaint,true);
            Shown+=delegate{if(!IsDisposed)Step();};
        }
        void ResetTravel(){
            manual=false;goal=1;phase0=host.sceneTime;
            if(!host.motion){orbit=-.18;tilt=.437;scale=1;}
        }
        internal void Step(){
            if(IsDisposed||!Visible||WindowState==FormWindowState.Minimized||ClientSize.Width<2||ClientSize.Height<2)return;
            double dt=Math.Min(.10,Math.Max(0,host.sceneTime-prev));
            prev=host.sceneTime;
            if(!manual&&host.motion){
                double t=host.sceneTime-phase0;
                double target=.68*Math.Sin(.115*t-.27)+.099*Math.Sin(.26*t);
                double height=.455+.107*Math.Sin(.173*t-.17)+.034*Math.Sin(.31*t);
                double ease=1-Math.Exp(-dt*1.9);
                orbit+=(target-orbit)*ease;tilt+=(height-tilt)*ease;
            }
            To(ref scale,goal,host.motion?(float)(1-Math.Exp(-dt*12)):1);
            if(!hiddenMouse&&ContainsFocus&&!pressed&&host.elapsed.ElapsedMilliseconds-pointerAt>1400){
                hiddenMouse=true;Cursor.Current=null;
            }
            if(!software&&host.TryArena()){
                try{
                    host.CinemaFrame(ClientSize,orbit,tilt,scale,Handle);
                    return;
                }catch(Exception ex){host.Fallback(ex);}
            }
            if(!software){software=true;DoubleBuffered=true;}
            Invalidate();
        }
        protected override void OnPaint(PaintEventArgs e){
            if(software)host.CpuCinema(e.Graphics,ClientSize,(float)orbit,(float)tilt,scale);
        }
        protected override void OnMouseDown(MouseEventArgs e){
            if(e.Button==MouseButtons.Right){Close();return;}
            if(e.Button!=MouseButtons.Left)return;
            if(e.Clicks>1){ResetTravel();return;}
            origin=e.Location;anchorX=orbit;anchorY=tilt;pressed=true;Capture=true;
        }
        protected override void OnMouseMove(MouseEventArgs e){
            pointerAt=host.elapsed.ElapsedMilliseconds;
            if(hiddenMouse){Cursor.Current=Cursors.Default;hiddenMouse=false;}
            if(!pressed)return;
            manual=true;
            orbit=Math.IEEERemainder(anchorX+(e.X-origin.X)*4.1/ClientSize.Width,2*Math.PI);
            tilt=Math.Max(.21,Math.Min(1.44,anchorY-(e.Y-origin.Y)*2.18/ClientSize.Height));
        }
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)pressed=false;base.OnMouseCaptureChanged(e);}
        protected override void OnMouseUp(MouseEventArgs e){pressed=false;Capture=false;}
        protected override void OnMouseWheel(MouseEventArgs e){goal=Clamp(goal+.00054f*e.Delta,.72f,1.22f);}
        protected override void WndProc(ref Message m){
            if(m.Msg==0x20&&hiddenMouse){Cursor.Current=null;m.Result=new IntPtr(1);return;}
            base.WndProc(ref m);
        }
        protected override void OnDeactivate(EventArgs e){hiddenMouse=false;Cursor.Current=Cursors.Default;base.OnDeactivate(e);}
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==Keys.Escape||key==Keys.F11||key==Keys.Space||key==Keys.F2||key==Keys.F3||key==Keys.Home){
                if((msg.LParam.ToInt64()&0x40000000)!=0)return true;
                if(key==Keys.Escape||key==Keys.F11)Close();
                else if(key==Keys.Space)manual=!manual;
                else if(key==Keys.Home)ResetTravel();
                else if(key==Keys.F3)host.motion=!host.motion;
                else if(key==Keys.F2){
                    Appearance.Light=!Appearance.Light;
                    host.Palette(Appearance.Light?1:0);host.revision++;
                    if(!host.test)host.Safe(Appearance.Save);
                }
                return true;
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void OnFormClosed(FormClosedEventArgs e){
            if(hiddenMouse)Cursor.Current=Cursors.Default;
            if(host.arena!=null)host.arena.Unbind();
            host.cinema=null;host.Invalidate();
            base.OnFormClosed(e);
        }
    }

    Bitmap CinemaFrame(Size size,double pan,double tilt,float scale,IntPtr window){
        // Fit the tilted platform and the top of the dome, allowing camera drift.
        double s=Math.Sin(tilt),c=Math.Cos(tilt);
        double down=(1.21*s+.169*c)/(1-.145*(1.21*c-.169*s));
        double up=1.075*Math.Sqrt(s*s+.4761*c*c);
        float r=(float)(Math.Min(size.Width/2.86,size.Height*.87/(up+down))*scale);
        float y=(float)(size.Height*.5+(up-down)*r*.5);
        float x=size.Width*.5f;
        if(motion){
            x+=(float)Math.Sin(sceneTime*.083)*r*.032f;
            y+=(float)Math.Sin(sceneTime*.129)*r*.018f;
        }
        FrameValues(x,y,r,pan,tilt,true);
        return arena.DrawTo(size.Width,size.Height,window);
    }
    void CpuCinema(Graphics canvas,Size size,float angle,float inclination,float magnify){
        float origYaw=yaw,origPitch=pitch,origDist=dist,origZoom=zoom,exp=expansion;
        var saved=canvas.Save();var prevG=g;
        try{
            g=canvas;g.Clear(Bg);g.SmoothingMode=SmoothingMode.AntiAlias;
            yaw=angle;pitch=inclination;dist=Math.Min(magnify,1.06f);expansion=0;
            zoom=Math.Min(size.Width/624f,size.Height/330f);
            g.TranslateTransform(size.Width*.5f-345*zoom,size.Height*.5f-349*zoom);
            g.ScaleTransform(zoom,zoom);OpticalScene();StageLights();
            for(int i=0;i<16;i++)if(i!=1&&mix.Active(i)){
                var p=Place(Az[i],El[i]);Pod(p.X,p.Y,ChannelEnergy(i),i>=10,true,false);
            }
        }finally{yaw=origYaw;pitch=origPitch;dist=origDist;zoom=origZoom;expansion=exp;canvas.Restore(saved);g=prevG;}
    }
}
