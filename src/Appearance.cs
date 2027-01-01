using System;
using System.IO;
internal static class Appearance {
    static string FileName {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XingrenLive","theme.txt");}}
    internal static bool Light=Read();
    static bool Read(){
        try{return new FileInfo(FileName).Length<64&&File.ReadAllText(FileName).Trim()=="light";}catch(Exception){return false;}
    }
    internal static void Save(){
        Directory.CreateDirectory(Path.GetDirectoryName(FileName));
        File.WriteAllText(FileName,Light?"light":"dark");
    }
}
