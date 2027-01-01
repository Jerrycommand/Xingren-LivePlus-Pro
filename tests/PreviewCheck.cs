using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using System.Threading;
class PreviewCheck {
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static;
    static Assembly asm=Assembly.LoadFile(Path.GetFullPath("星稔 Live+ 4 Preview.exe"));
    static object Get(object obj,string k){return (obj as Type??obj.GetType()).GetField(k,F).GetValue(obj is Type?null:obj);}
    static void Set(object obj,string k,object v){(obj as Type??obj.GetType()).GetField(k,F).SetValue(obj is Type?null:obj,v);}
    static object Run(object obj,string k,params object[] args){return (obj as Type??obj.GetType()).GetMethod(k,F).Invoke(obj is Type?null:obj,args);}
    static Type Studio=asm.GetType("Studio"),Mix=asm.GetType("Mix"),Skin=asm.GetType("Appearance"),Deploy=asm.GetType("Deploy");
    static void Test(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("PASS "+msg);}
    static Form f;
    static void Draw(string name=""){
        using(var b=new Bitmap(f.Width,f.Height))
        using(var g=Graphics.FromImage(b)){
            Run(f,"OnPaint",new PaintEventArgs(g,f.ClientRectangle));
            if(name!=""){
                foreach(Control c in f.Controls)if(c.Visible&&c.Width>0&&c.Height>0)c.DrawToBitmap(b,c.Bounds);
                b.Save("work/"+name+".png",ImageFormat.Png);
            }
        }
    }
    static void Key(Keys k){
        var m=Message.Create(f.Handle,0x100,(IntPtr)(int)k,IntPtr.Zero);
        Test((bool)Run(f,"ProcessCmdKey",m,k),"Key "+k);
    }
    static void Mouse(string eventName,int x,int y,int d=0,int clicks=1){
        Run(f,"OnMouse"+eventName,new MouseEventArgs(MouseButtons.Left,clicks,x,y,d));
    }
    static void Frame(){
        Run(f,"Tick");Set(f,"tip","");Run(f,"OnMouseLeave",EventArgs.Empty);
    }
    static void Hit(int x,int y){
        Draw();Mouse("Down",x,y);Mouse("Up",x,y);Frame();
    }
    static void SkinMode(bool light){Set(Skin,"Light",light);Run(f,"Palette",light?1f:0f);Frame();}
    static object Property(Type t,string name){return t.GetProperty(name,F).GetValue(null,null);}
    static void Routes(){
        string dll=(string)Property(Deploy,"Dll"),cfg=(string)Property(Deploy,"Config");
        var bytes=System.Text.Encoding.GetEncoding(28591);
        Guid id=Guid.NewGuid(),other=Guid.NewGuid();
        var cases=new Dictionary<string,byte[]>();
        cases["new"]=new byte[0];
        cases["original-demo"]=(byte[])Run(Deploy,"Payload","demo");
        cases["mixed encoding + custom EQ"]=new byte[]{35,32,227,138,98,13,10};
        foreach(int v in new[]{2,3})foreach(bool demo in new[]{false,true})
            cases[v+"-"+demo]=bytes.GetBytes("\r\n"+(string)Run(Deploy,"Legacy",v,id,demo));
        
        foreach(var item in cases){
            var patched=(byte[])Run(Deploy,"Edit",item.Value,id,dll);
            var next=(byte[])Run(Deploy,"Edit",patched,other,dll);
            var back=(byte[])Run(Deploy,"Edit",next,Guid.Empty,dll);
            var t=bytes.GetString(next);
            Test(back.SequenceEqual(item.Value)&&t.Contains(other.ToString("B"))&&t.Contains("XingrenPreview.dll")&&!t.Contains("XingrenLive.dll")&&!t.Contains("FrontRow2.dll"),"switch and restore byte-identical "+item.Key);
        }
        foreach(string k in new[]{"3-False","2-True"}){
            var bad=bytes.GetBytes(bytes.GetString(cases[k]).Replace("post-mix","modified"));
            bool reject=false;try{Run(Deploy,"Edit",bad,id,dll);}catch(TargetInvocationException e){reject=e.InnerException is IOException;}
            Test(reject,"protect edited legacy block "+k);
        }
        var startup=Run(Deploy,"ImportPrevious");
        if(startup!=null)Test((bool)Run(startup,"Valid"),"3.1 input settings validated");
    }
    static void Profiles(){
        string previous=Environment.GetEnvironmentVariable("XR_TEST_LEGACY_EXE");
        var old=File.Exists(previous)?Assembly.LoadFile(previous).GetType("Mix"):null;
        if(old!=null){
            var banks=(string[])Get(old,"Banks");
            foreach(int id in new[]{6,7}){
                bool failed=false;
                try{GC.KeepAlive(banks[id]);}catch(IndexOutOfRangeException){failed=true;}
                Test(failed,"3.1 default name lookup fails for index "+id);
            }
        }
        string dir=Path.Combine("work","preset-check");Directory.CreateDirectory(dir);
        var files=new HashSet<string>();
        if(Get(f,"savedV2")==null){
            var sample=Run(Mix,"Preset",5);Run(sample,"Put",1,1.37f);Set(f,"savedV2",sample);
            Console.WriteLine("Personal test uses a fixture");
        }
        for(int i=0;i<=8;i++){
            if(i<6)Run(f,"ChoosePreset",i);
            else if(i<8)Run(f,"Change",Run(f,"PersonalMix",i==6));
            else{var v=Run(Mix,"Preset",0);Run(v,"Put",3,5.3876f);Set(v,"mute",32800);((float[])Get(v,"gains"))[8]=1.202001f;Run(f,"Change",v);}
            int n=i==8?-1:i;
            string path=Path.Combine(dir,(string)Run(Studio,"PresetFilename",n));object m=Get(f,"mix");
            string raw=(string)Run(m,"Encode");
            Run(m,"Export",path);Run(m,"Export",path);
            var loaded=Run(Mix,"LoadPreset",path);
            Test(files.Add(path)&&(int)Get(f,"bank")==n&&(string)Run(loaded,"Encode")==raw&&raw.Split(' ').Length==39&&(old==null||(string)Run(Run(old,"Decode",raw),"Encode")==raw),"save, overwrite, reload + compatible "+Path.GetFileName(path));
        }
        Test(!Directory.GetFiles(dir,"*.part").Any(),"no orphan temp files");
        string target=files.First();var orig=File.ReadAllBytes(target);var broken=Run(Mix,"Preset",0);((float[])Get(broken,"p"))[1]=float.NaN;
        bool blocked=false;try{Run(broken,"Export",target);}catch(TargetInvocationException e){blocked=e.InnerException is InvalidDataException;}
        Test(blocked&&File.ReadAllBytes(target).SequenceEqual(orig),"invalid preset keeps prior file");
        Run(f,"ChoosePreset",0);Frame();
    }
    static void SpeakerTests(){
        Run(f,"Navigate",-1);Frame();Draw();
        for(int j=0;j<16;j++){
            var p=(PointF)Run(f,"MonitorAt",j);
            int x=(int)Math.Round((float)Run(f,"SpaceX",p.X)),y=(int)Math.Round((float)Run(f,"SpaceY",p.Y));
            Hit(x,y);
            Test((int)Get(f,"tab")==2&&!(bool)Get(f,"immersive")&&(int)Get(f,"selected")==j,"click monitor "+j+" at "+x+","+y);
            Run(f,"Navigate",-1);Frame();Draw();
        }
        Set(f,"motion",true);
        var low=Enumerable.Repeat(2f,16).ToArray();var high=new float[16];
        int independent=0;
        var a=Get(f,"arena");
        if(a!=null){
            var u=(float[])Get(a,"frame");
            for(int j=0;j<55;j++){
                Thread.Sleep(15);Frame();Draw();
                if(j==17)Draw("live-stage");
                for(int k=0;k<16;k++){
                    low[k]=Math.Min(low[k],u[16+k]);high[k]=Math.Max(high[k],u[16+k]);
                    if(k>0&&Math.Abs(u[16]-u[16+k])>.015f)independent++;
                }
            }
            var spans=high.Zip(low,(h,l)=>h-l).ToArray();
            Console.WriteLine("Independent monitor drive spans "+String.Join(" ",spans.Select(v=>v.ToString("F3"))));
            Test(spans.All(s=>s>.008)&&independent>0,"all 16 audio-driven inputs vary");
            var m=Get(f,"mix");
            Set(m,"mute",8);Run(f,"Send");Frame();Draw();
            Test(u[19]==0&&u[18]>0,"FR muted while FL still moves");
            Set(m,"mute",0);Run(f,"Send");
            Set(f,"motion",false);Frame();Draw();
            Test(u.Skip(16).Take(16).All(v=>v==0),"reduced motion holds diaphragms");
            Run(m,"Select",1);Run(f,"Send");Frame();Draw();
            Test(u.Skip(16).Take(16).Count(v=>v>=0)==8,"5.1.2 shows 8 active monitors");
            Run(m,"Select",0);Run(f,"Send");Frame();Draw();
            Test(u.Skip(16).Take(16).All(v=>v<0),"direct stereo has no virtual sends");
            Run(m,"Select",3);Run(f,"Send");
            Run(f,"View",true);Frame();Draw("overhead");Run(f,"View",false);Frame();
        }
        Set(f,"motion",false);Set(f,"selected",0);Set(f,"tab",0);Run(f,"Navigate",-1);Frame();
    }
    static void Controls(){
        Run(f,"Navigate",-1);Frame();Hit(56,401);Test((int)Get(f,"bank")==1,"choose preset");
        Hit(718,36);Hit(665,36);Test((int)Get(f,"slot")==1&&(int)Get(f,"bank")==1,"copy + recall B");
        Hit(52,441);Hit(618,36);Test((int)Get(f,"slot")==0&&(int)Get(f,"bank")==1,"A kept its settings");
        Hit(1147,571);Test(!(bool)Get(f,"match"),"manual output");
        Hit(60,360);Test(!(bool)Get(f,"match"),"switching sound keeps level preference");
        Hit(1147,571);Test((bool)Get(f,"match"),"auto level on");
        var m=Get(f,"mix");var p=(float[])Get(m,"p");
        Key(Keys.B);for(int i=0;i<6;i++)Frame();
        var meter=(float[])Get(Get(f,"now"),"meter");Test(p[0]==0&&meter[1]==0,"B requests and delivers dry");
        Hit(963,37);for(int i=0;i<6;i++)Frame();
        meter=(float[])Get(Get(f,"now"),"meter");Test(p[0]==1&&meter[1]>0,"power click restores audio difference");
        float a=p[1];Draw();Mouse("Wheel",330,656,120);Frame();Test(p[1]>a,"wheel changes drum level");
        Hit(78,155);Test(!(bool)Get(f,"immersive")&&(int)Get(f,"tab")==0,"open mixer");
        Hit(450,678);Test((float)Get(f,"levelTrim")<-1,"global headroom");
        Hit(77,210);Test((int)Get(f,"tab")==1,"open adaptive page");
        Hit(73,253);Test((int)Get(f,"tab")==2,"open channels");
        Hit(1083,260);Test((int)Get(f,"mix").GetType().GetField("solo",F).GetValue(Get(f,"mix"))!=0,"timed solo");
        Key(Keys.Escape);Test((int)Get(Get(f,"mix"),"solo")==0,"exit solo");
        Hit(44,110);Test((bool)Get(f,"immersive"),"return to listen");
    }
    static void SetupWindow(){
        using(Form guide=(Form)Activator.CreateInstance(asm.GetType("QuickGuide"),F,null,new object[]{Get(f,"arena")==null?"兼容绘制":"Direct3D 11   ·   "+Get(Get(f,"arena"),"adapter"),true,false},null)){
            guide.StartPosition=FormStartPosition.Manual;guide.Location=new Point(-14000,-14000);guide.ShowInTaskbar=false;guide.Opacity=0;guide.Show();Application.DoEvents();
            using(var b=new Bitmap(guide.Width,guide.Height)){guide.DrawToBitmap(b,guide.ClientRectangle);b.Save("work/guide.png",ImageFormat.Png);}
            guide.Close();
        }
        using(Form setup=(Form)Activator.CreateInstance(asm.GetType("Setup"),true)){
            setup.StartPosition=FormStartPosition.Manual;setup.Location=new Point(-14000,-14000);setup.ShowInTaskbar=false;setup.Opacity=0;setup.Show();Application.DoEvents();
            using(var b=new Bitmap(setup.Width,setup.Height)){setup.DrawToBitmap(b,setup.ClientRectangle);b.Save("work/setup.png",ImageFormat.Png);}
            setup.Close();
        }
    }
    static void RunCheck(){
        Routes();
        f.ClientSize=new Size(1200,780);Set(f,"motion",false);
        Run(f,"ReloadV2");SkinMode(false);Run(f,"Demo");
        for(int i=0;i<118;i++)Run(f,"Tick");
        Set(f,"sceneTime",5.4);Set(f,"tip","");
        Draw("listen");SpeakerTests();Console.WriteLine("graphics "+Get(f,"graphicsError"));
        foreach(int i in new[]{0,1,2}){Run(f,"Navigate",i);Frame();Draw(new[]{"tune","smart","positions"}[i]);}
        SkinMode(true);Draw("light-positions");Run(f,"Navigate",-1);Frame();Set(f,"motion",true);Frame();Draw("light");Set(f,"motion",false);
        f.ClientSize=new Size(960,624);Frame();Draw("small");
        f.ClientSize=new Size(1200,780);Frame();SetupWindow();Profiles();Controls();Run(f,"Demo");if((Guid)Run(Deploy,"Bound",Property(Deploy,"Config"))==Guid.Empty){Run(f,"Attach");Frame();Draw("start");}
    }
    // Offline deterministic 60 Hz capture of the application's own drawing code.
    // Input drives telemetry only. FFmpeg receives raw BGRA frames, never audio.
    [STAThread]static int Main(string[] args){
        try{
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(f=(Form)Activator.CreateInstance(Studio,F,null,new object[]{true},null)){
                f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-14000,-14000);f.ShowInTaskbar=false;f.Opacity=0;f.Show();Application.DoEvents();
                RunCheck();f.Close();
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
