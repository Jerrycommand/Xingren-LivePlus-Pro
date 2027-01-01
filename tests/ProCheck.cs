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
class ProCheck {
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static;
    static Assembly asm=Assembly.LoadFile(Path.GetFullPath("星稔 Live+ Pro G4.exe"));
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
    static void PageFixture(){
        string path=Path.GetFullPath("work/mock-"+Guid.NewGuid().ToString("N")+".bus");
        try{
            using(var bus=(IDisposable)Activator.CreateInstance(asm.GetType("Bus"),F,null,new object[]{path,true},null)){
                var p=(System.IO.MemoryMappedFiles.MemoryMappedViewAccessor)Get(bus,"page");
                var expected=Run(Mix,"Preset",2);
                Run(expected,"Put",5,1.125f);
                var send=bus.GetType().GetMethod("Send",F,null,new[]{Mix,typeof(bool),typeof(float),typeof(int),typeof(float)},null);
                send.Invoke(bus,new object[]{expected,false,-3.25f,2,.8f});
                p.Flush();
                object[] args={path,6,true,0f};
                var imported=Run(Deploy,"ReadPrevious",args);
                Test((bool)Run(Studio,"Same",imported,expected)&&!(bool)args[2]&&(float)args[3]==-3.25f&&p.ReadInt32(3768)==2,"read Pro mix and level without changing source page");
                var r=Activator.CreateInstance(asm.GetType("Reading"),true);
                var values=new[]{-1f,-.25f,.5f,.75f,1f};
                p.Write(3776,4);p.WriteArray(4032,values,0,5);
                Test((bool)Run(r,"Read",bus)&&((float[])Get(r,"dynamics")).SequenceEqual(values),"G4 proxy order and full scale");
                p.Write(4032,float.NaN);p.Write(4036,float.PositiveInfinity);p.Write(4040,-1.01f);
                Test((bool)Run(r,"Read",bus)&&((float[])Get(r,"dynamics")).SequenceEqual(new[]{0f,0f,0f,.75f,1f}),"reject invalid proxy values");
                p.Write(3776,3);
                Test((bool)Run(r,"Read",bus)&&((float[])Get(r,"dynamics")).All(v=>v==0),"ignore inactive G4 page bytes");
            }
        }finally{if(File.Exists(path))File.Delete(path);}
    }
    static void Routes(){
        string dll=(string)Property(Deploy,"Dll"),cfg=(string)Property(Deploy,"Config");
        var bytes=System.Text.Encoding.GetEncoding(28591);
        Guid id=Guid.NewGuid(),other=Guid.NewGuid();
        var cases=new Dictionary<string,byte[]>();
        cases["new"]=new byte[0];
        cases["original-demo"]=(byte[])Run(Deploy,"Payload","demo");
        cases["mixed encoding + custom EQ"]=new byte[]{35,32,227,138,98,13,10};
        Test(asm.GetName().Version==new Version(5,1,0,0)&&dll.EndsWith(@"Xingren Live+ G4\XingrenG4.dll"),"G4 assembly and isolated install path");
        foreach(int v in new[]{2,3,4,5,6})foreach(bool demo in new[]{false,true})
            cases[v+"-"+demo]=bytes.GetBytes("\r\n"+(string)Run(Deploy,"Legacy",v,id,demo));
        string pro=bytes.GetString(cases["6-False"]);
        Test(pro.Contains("# Front Row Pro BEGIN ")&&pro.Contains(@"Xingren Live+ Pro\XingrenPro.dll"),"Pro 5.0 route identity");
        cases["Pro over v4"]=bytes.GetBytes("# XingrenPro-restore 5 "+other.ToString("B")+"\r\n"+pro);
        string mock=Path.GetFullPath("work/route-fixture.txt");
        Directory.CreateDirectory("work");File.WriteAllBytes(mock,cases["Pro over v4"]);
        Test((Guid)Run(Deploy,"Previous",mock)==id&&(Guid)Run(Deploy,"Bound",mock)==Guid.Empty,"recognize Pro before G4");
        if(File.Exists(cfg)&&(Guid)Run(Deploy,"Bound",cfg)==Guid.Empty)cases["local config copy"]=File.ReadAllBytes(cfg);
        foreach(var item in cases){
            var patched=(byte[])Run(Deploy,"Edit",item.Value,id,dll);
            var next=(byte[])Run(Deploy,"Edit",patched,other,dll);
            var back=(byte[])Run(Deploy,"Edit",next,Guid.Empty,dll);
            var t=bytes.GetString(next);
            Test(back.SequenceEqual(item.Value)&&t.Contains("# Front Row G4 BEGIN "+other.ToString("B"))&&t.Contains("XingrenG4.dll")&&!t.Contains("XingrenPro.dll")&&!t.Contains("Xingren4.dll")&&!t.Contains("XingrenPreview.dll")&&!t.Contains("XingrenLive.dll")&&!t.Contains("FrontRow2.dll"),"switch and restore byte-identical "+item.Key);
        }
        foreach(string k in new[]{"6-False","5-False","4-False","3-False","2-True"}){
            var bad=bytes.GetBytes(bytes.GetString(cases[k]).Replace("post-mix","modified"));
            bool reject=false;try{Run(Deploy,"Edit",bad,id,dll);}catch(TargetInvocationException e){reject=e.InnerException is IOException;}
            Test(reject,"protect edited legacy block "+k);
        }
        var startup=Deploy.GetMethod("ImportPrevious",F,null,Type.EmptyTypes,null).Invoke(null,null);
        if(startup!=null){
            Test((bool)Run(startup,"Valid"),"legacy input settings validated");
            Run(f,"ReloadV2");Set(f,"mix",startup);Console.WriteLine("Migration preset "+Run(f,"Bank"));
        }
        var presets=(float[][])Get(Studio,"PreviewModes");
        var factory=Run(Mix,"Preset",0);
        Set(factory,"p",(float[])presets[0].Clone());Run(factory,"Put",0,0f);
        object migrated=Run(Studio,"Migrate",factory,null);
        Test((bool)Run(Studio,"Same",migrated,Run(Mix,"Preset",0))&&((float[])Get(migrated,"p"))[0]==0,"upgrade factory, preserve bypass");
        Run(factory,"Put",5,1.1724f);
        Test(Object.ReferenceEquals(factory,Run(Studio,"Migrate",factory,null)),"preserve even small user changes");
    }
    static void Profiles(){
        string previous=Environment.GetEnvironmentVariable("XR_TEST_LEGACY_EXE");
        var old=File.Exists(previous)?Assembly.LoadFile(previous).GetType("Mix"):null;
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
        string xr=Path.Combine(dir,"智能.xrp");
        Run(f,"SelectNetwork",2);Set(f,"expression",1.261f);Run(f,"WritePro",xr);Run(f,"WritePro",xr);
        Run(f,"SelectNetwork",1);Run(f,"ChoosePreset",4);Set(f,"expression",.4f);Run(f,"LoadSound",xr);
        Test((int)Get(f,"network")==2&&(int)Get(f,"bank")==0&&Math.Abs((float)Get(f,"expression")-1.261f)<.00001f,"Pro preset roundtrip");
        File.WriteAllText(xr,"XingrenPro/1 3 NaN\n"+(string)Run(Get(f,"mix"),"Encode"));
        bool fail=false;try{Run(f,"LoadSound",xr);}catch(TargetInvocationException ex){fail=ex.InnerException is InvalidDataException;}
        Test(fail&&(int)Get(f,"network")==2,"reject invalid Pro preset without changing network");
        for(int i=0;i<=4;i++){
            Run(f,"SelectNetwork",i);Run(f,"WritePro",xr);
            Run(f,"SelectNetwork",(i+1)%5);Run(f,"LoadSound",xr);
            Test((int)Get(f,"network")==i&&File.ReadAllText(xr).StartsWith("XingrenPro/1 "+i+" "),"XRP roundtrip network "+i);
        }
        File.WriteAllText(xr,"XingrenPro/1 5 1\n"+(string)Run(Get(f,"mix"),"Encode"));
        fail=false;try{Run(f,"LoadSound",xr);}catch(TargetInvocationException ex){fail=ex.InnerException is InvalidDataException;}
        Test(fail&&(int)Get(f,"network")==4,"reject unknown generation without changing G4");
        Run(f,"SelectNetwork",3);Set(f,"expression",1f);
    }
    static void RunCheck(){
        Routes();PageFixture();
        Set(f,"mix",Run(Mix,"Preset",0));
        f.ClientSize=new Size(1200,780);Set(f,"motion",false);
        Run(f,"ReloadV2");SkinMode(false);Run(f,"Demo");
        var pg=(System.IO.MemoryMappedFiles.MemoryMappedViewAccessor)Get(Get(f,"bus"),"page");
        Test((int)Get(f,"network")==3&&pg.ReadInt32(3768)==3,"fresh G4 instance defaults to generation 3");
        Profiles();
        bool pictures=Environment.GetEnvironmentVariable("XR_CAPTURE")=="1";
        bool partial=Environment.GetEnvironmentVariable("XR_TEST_UI_ONLY")=="1";
        for(int i=0;i<35;i++)Frame();
        Draw(pictures?"home":""); Key(Keys.D4);SkinMode(true);Frame();Draw(pictures?"monitor":"");
        if(!partial)Test(((float[])Get(Get(f,"now"),"spectrum")).Any(v=>v>.000001f),"Pro meters connected");
        Hit(1080,160);Test((bool)Get(f,"holdPlot"),"freeze graph");Hit(1080,160);
        Key(Keys.D3);Frame();Draw();Key(Keys.D1);Frame();Draw();Key(Keys.Space);Frame();Draw();
        Test((bool)Get(f,"immersive"),"home navigation");
        float before=(float)Run(f,"Value",1);
        Mouse("Down",265,630);Mouse("Move",278,609);Mouse("Up",278,609);Frame();
        Test((float)Run(f,"Value",1)>before,"rotary pointer");
        Key(Keys.Control|Keys.Z);Test((float)Run(f,"Value",1)==before,"undo gesture");
        Key(Keys.Control|Keys.Y);Test((float)Run(f,"Value",1)>before,"redo gesture");
        Key(Keys.Control|Keys.M);Frame();Draw();Test((bool)Get(f,"compact"),"compact mode");
        f.ClientSize=new Size(510,246);Draw();Key(Keys.Control|Keys.M);Frame();
        Test(!(bool)Get(f,"compact")&&f.ClientSize.Width==1200,"window restored");
        Key(Keys.Tab);Key(Keys.Enter);Frame();
        Key(Keys.D1);Frame();Draw();
        var zones=(System.Collections.IList)Get(f,"items");
        int index=Enumerable.Range(0,zones.Count).First(j=>(int)Get(zones[j],"key")==1);
        Set(f,"focusItem",index);float start=(float)Run(f,"Value",1);
        Key(Keys.Right);Test(Math.Abs((float)Run(f,"Value",1)-start-.01f)<.001f,"focused arrow step");
        f.ClientSize=new Size(960,624);Frame();Draw();Test((float)Get(f,"zoom")>.799f,"960x624 console layout");
        f.ClientSize=new Size(1200,780);Frame();Draw();
        using(var native=(Form)Run(f,"ControlPanel")){
            var models=native.Controls.OfType<TableLayoutPanel>().First().Controls.OfType<ComboBox>().Single(z=>z.AccessibleName=="神经网络");
            Test(models.Items.Count==5&&models.Items[4].ToString().Contains("实验"),"native model list includes experimental G4");
            var fields=native.Controls.OfType<TableLayoutPanel>().First().Controls.OfType<NumericUpDown>().ToList();
            Test(fields.Count==18&&fields.All(z=>!string.IsNullOrEmpty(z.AccessibleName)),"named native numeric controls");
            fields[0].Value=112;Test(Math.Abs((float)Run(f,"Value",1)-1.12f)<.0001f,"numeric edits routed");
        }
        Key(Keys.F3);Frame();Key(Keys.F3);SkinMode(false);
        Key(Keys.D2);Run(f,"ChoosePreset",0);Frame();Draw();
        Hit(1118,195);Frame();Draw();
        Test((int)Get(f,"network")==4&&pg.ReadInt32(3768)==4,"generation 4 selector and control page");
        Key(Keys.Space);Frame();Draw();Key(Keys.D2);Frame();Draw();
        if(partial){Run(f,"Demo");return;}
        for(int i=0;i<40;i++)Frame();
        Test((int)Get(Get(f,"now"),"selectedNet")==4&&pg.ReadInt32(80)==pg.ReadInt32(4),"embedded gen4 network ack");
        var dyn=(float[])Get(Get(f,"now"),"dynamics");
        Test(dyn.Length==5&&dyn.Any(v=>Math.Abs(v)>.00001f)&&Enumerable.Range(0,5).All(i=>Math.Abs(dyn[i])<=1&&dyn[i]==pg.ReadSingle(4032+4*i)),"five G4 acoustic proxies at 4032");
        Draw();Key(Keys.Space);Frame();Draw();Key(Keys.D2);Frame();Draw();
        Run(f,"ChoosePreset",0);Run(f,"SelectNetwork",3);
        for(int i=0;i<30;i++)Frame();
        Test((int)Get(f,"network")==3&&(int)Get(Get(f,"now"),"selectedNet")==3,"embedded gen3 network ack");
        Test(((float[])Get(Get(f,"now"),"movement")).Any(v=>Math.Abs(v)>.001f),"live motion telemetry");
        Test(((float[])Get(Get(f,"now"),"dynamics")).All(v=>v==0),"no stale G4 readings after switching back");
        Hit(964,195);for(int i=0;i<5;i++)Frame();Test((int)Get(Get(f,"now"),"selectedNet")==2,"gen2 ack");
        Hit(840,194);for(int i=0;i<6;i++)Frame();
        Test((int)Get(f,"network")==0&&(int)Get(Get(f,"now"),"selectedNet")==0,"disable network and receive ack");
        Hit(893,195);for(int i=0;i<6;i++)Frame();
        Test((int)Get(f,"network")==1&&(int)Get(Get(f,"now"),"selectedNet")==1,"gen1 selector and ack");
        Run(f,"Remember",1);
        Hit(1035,195);Frame();Draw();
        Mouse("Wheel",998,282,120);Frame();
        Test(Math.Abs((float)Get(f,"expression")-1.01f)<.0001f,"wheel +1%");
        Mouse("Down",952,282);Mouse("Move",1078,282);Mouse("Up",1078,282);Frame();
        Test((float)Get(f,"expression")>1.45,"emotion drag");
        Run(f,"Slot",1);Test((int)Get(f,"network")==1&&(float)Get(f,"expression")==1,"B has its own net");
        Run(f,"Slot",0);Test((int)Get(f,"network")==3&&(float)Get(f,"expression")>1.45,"A has its own amount");
        Draw();Mouse("Down",960,282,0,2);Frame();Test((float)Get(f,"expression")==1,"emotion double click");
        Test(pg.ReadInt32(3768)==3&&pg.ReadSingle(3772)==1,"saved settings on isolated page");
        Key(Keys.B);for(int i=0;i<4;i++)Frame();
        Test(pg.ReadSingle(8)==0&&pg.ReadInt32(4)==pg.ReadInt32(80),"bypass ack");
        Key(Keys.B);for(int i=0;i<4;i++)Frame();
        Test(pg.ReadSingle(8)==1&&pg.ReadInt32(4)==pg.ReadInt32(80),"effect ack");
        Run(f,"Demo");
    }
    [STAThread]static int Main(string[] args){
        try{
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(f=(Form)Activator.CreateInstance(Studio,F,null,new object[]{true},null)){
                f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-14000,-14000);f.ShowInTaskbar=false;f.Opacity=0;f.CreateControl(); var offscreen=f.Handle;Run(f,"Arrange");
                RunCheck();f.Close();
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
