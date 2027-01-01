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
class V4Check {
    const BindingFlags F=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static;
    static Assembly asm=Assembly.LoadFile(Path.GetFullPath("星稔 Live+ 4.exe"));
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
        foreach(int v in new[]{2,3,4})foreach(bool demo in new[]{false,true})
            cases[v+"-"+demo]=bytes.GetBytes("\r\n"+(string)Run(Deploy,"Legacy",v,id,demo));
        
        foreach(var item in cases){
            var patched=(byte[])Run(Deploy,"Edit",item.Value,id,dll);
            var next=(byte[])Run(Deploy,"Edit",patched,other,dll);
            var back=(byte[])Run(Deploy,"Edit",next,Guid.Empty,dll);
            var t=bytes.GetString(next);
            Test(back.SequenceEqual(item.Value)&&t.Contains(other.ToString("B"))&&t.Contains("Xingren4.dll")&&!t.Contains("XingrenPreview.dll")&&!t.Contains("XingrenLive.dll")&&!t.Contains("FrontRow2.dll"),"switch and restore byte-identical "+item.Key);
        }
        foreach(string k in new[]{"4-False","3-False","2-True"}){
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
    }
    static void RunCheck(){
        Routes();
        f.ClientSize=new Size(1200,780);Set(f,"motion",false);
        Run(f,"ReloadV2");SkinMode(false);Run(f,"Demo");
        Profiles();Run(f,"Navigate",1);
        for(int i=0;i<30;i++)Frame();
        Test((int)Get(f,"network")==2&&(int)Get(Get(f,"now"),"selectedNet")==2,"embedded gen2 network ack");
        Test(((float[])Get(Get(f,"now"),"movement")).Any(v=>Math.Abs(v)>.001f),"live motion telemetry");
        if(Environment.GetEnvironmentVariable("XR_CAPTURE")=="1")Draw("network");
        Hit(840,194);for(int i=0;i<6;i++)Frame();
        Test((int)Get(f,"network")==0&&(int)Get(Get(f,"now"),"selectedNet")==0,"disable network and receive ack");
        Hit(947,195);for(int i=0;i<6;i++)Frame();
        Test((int)Get(f,"network")==1&&(int)Get(Get(f,"now"),"selectedNet")==1,"gen1 selector and ack");
        Run(f,"Remember",1);
        Hit(1104,195);Frame();Draw();
        Mouse("Wheel",998,282,120);Frame();
        Test(Math.Abs((float)Get(f,"expression")-1.01f)<.0001f,"wheel +1%");
        Mouse("Down",952,282);Mouse("Move",1078,282);Mouse("Up",1078,282);Frame();
        Test((float)Get(f,"expression")>1.45,"emotion drag");
        Run(f,"Slot",1);Test((int)Get(f,"network")==1&&(float)Get(f,"expression")==1,"B has its own net");
        Run(f,"Slot",0);Test((int)Get(f,"network")==2&&(float)Get(f,"expression")>1.45,"A has its own amount");
        Draw();Mouse("Down",960,282,0,2);Frame();Test((float)Get(f,"expression")==1,"emotion double click");
        var pg=(System.IO.MemoryMappedFiles.MemoryMappedViewAccessor)Get(Get(f,"bus"),"page");
        Test(pg.ReadInt32(3768)==2&&pg.ReadSingle(3772)==1,"saved settings on isolated page");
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
                f.StartPosition=FormStartPosition.Manual;f.Location=new Point(-14000,-14000);f.ShowInTaskbar=false;f.Opacity=0;f.Show();Application.DoEvents();
                RunCheck();f.Close();
            }
            return 0;
        }catch(Exception e){Console.WriteLine(e);return 1;}
    }
}
