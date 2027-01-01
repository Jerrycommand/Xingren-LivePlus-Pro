using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
internal static class IconWriter {
    static void Main(){
        int[] sizes={16,24,32,48,64,128,256};
        using(var file=new BinaryWriter(File.Create("work/Xingren.ico"))){
            file.Write((ushort)0);file.Write((ushort)1);file.Write((ushort)sizes.Length);
            int begin=6+16*sizes.Length;
            using(var bytes=new MemoryStream()){
                foreach(int n in sizes){
                    int start=(int)bytes.Length;
                    using(var bitmap=new Bitmap(n,n)){
                        using(var g=Graphics.FromImage(bitmap)){
                            g.SmoothingMode=SmoothingMode.AntiAlias;
                            using(var bg=Brand.Round(0,0,n,n,.24f*n))g.FillPath(Brushes.Black,bg);
                            Brand.Draw(g,n*.48f,n*.52f,n*.38f,Color.White,Color.FromArgb(62,225,186),0);
                        }
                        using(var m=new MemoryStream()){bitmap.Save(m,ImageFormat.Png);m.Position=0;m.CopyTo(bytes);}
                    }
                    file.Write((byte)n);file.Write((byte)n);file.Write((ushort)0);file.Write((ushort)1);file.Write((ushort)32);
                    file.Write((int)bytes.Length-start);file.Write(begin+start);
                }
                file.Write(bytes.ToArray());
            }
        }
    }
}
