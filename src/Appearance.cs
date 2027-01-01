using System;
using System.IO;
internal static class Appearance {
    static string FileName {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"XingrenLive","Pro","theme.txt");}}
    static string MotionFile {get{return Path.Combine(Path.GetDirectoryName(FileName),"motion.txt");}}
    internal static bool Light=Read();
    internal static bool Motion(bool fallback){
        try{if(!File.Exists(MotionFile)||new FileInfo(MotionFile).Length>10)return fallback;return File.ReadAllText(MotionFile)!="reduce";}
        catch(Exception){return fallback;}
    }
    internal static void SaveMotion(bool animate){
        Directory.CreateDirectory(Path.GetDirectoryName(MotionFile));
        File.WriteAllText(MotionFile,animate?"on":"reduce");
    }
    static bool Read(){
        try{return new FileInfo(FileName).Length<64&&File.ReadAllText(FileName).Trim()=="light";}catch(Exception){return false;}
    }
    internal static void Save(){
        Directory.CreateDirectory(Path.GetDirectoryName(FileName));
        File.WriteAllText(FileName,Light?"light":"dark");
    }
}
