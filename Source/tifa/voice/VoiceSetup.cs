// SPDX-License-Identifier: GPL-3.0-or-later
// Portable local English dialogue add-on. The game and launcher are never started.
using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using System.Linq;

internal static class VoiceSetup {
    const string Title="Tifa · 英文语音包  |  VODKA 0.8.1 / 0.9.0-rc.4";
    const string Bank="TifaEN.voice";
    static string Hash(Stream f) {
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");
    }
    static string Digest(string file) { using(var f=File.OpenRead(file))return Hash(f); }
    static void Need(bool ok,string msg) {if(!ok)throw new InvalidOperationException(msg);}
    static bool Is(string a,string b) {return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
    static void Plain(string path) {
        Need((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"请使用实际安装路径，不能选择符号链接。");
    }
    static string Choose() {
        using(var f=new OpenFileDialog()){
            f.Title="选择蒂法的 vodka-launcher.exe 或 TifaBridge.exe";
            f.Filter="蒂法启动器|vodka-launcher.exe;TifaBridge.exe|程序|*.exe";
            if(f.ShowDialog()!=DialogResult.OK)return null;
            string dir=Path.GetDirectoryName(f.FileName);
            if(Is(Path.GetFileName(f.FileName),"TifaBridge.exe"))return dir;
            Need(Is(Path.GetFileName(f.FileName),"vodka-launcher.exe"),"请选用蒂法启动器。");
            var direct=Path.Combine(dir,"StaticKeys075","TifaBridge.exe");
            string config=Path.Combine(dir,"launcher-config.json");
            if(File.Exists(config)){
                var settings=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(config));
                object paths,v;
                if(settings.TryGetValue("paths",out paths) && paths is Dictionary<string,object> &&
                   ((Dictionary<string,object>)paths).TryGetValue("larpExe",out v) && v is string &&
                   Path.IsPathRooted((string)v) && Is(Path.GetFileName((string)v),"TifaBridge.exe"))
                    return Path.GetDirectoryName(Path.GetFullPath((string)v));
            }
            Need(File.Exists(direct),"未找到蒂法入口，请重新运行并选择对应的 TifaBridge.exe。");
            return Path.GetDirectoryName(direct);
        }
    }
    static void Resource(string id,string dest,string hash) {
        using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream(id))
        using(var unzip=new GZipStream(s,CompressionMode.Decompress))
        using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write))unzip.CopyTo(output);
        Need(Digest(dest)==hash,"安装组件不完整。");
    }
    static string[] Sources(){
        string src=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,Bank);
        string[] paths=File.Exists(src) ? new[]{src} : new[]{src+".001",src+".002"};
        Need(paths.All(File.Exists),"请先把两个 ZIP 解压到同一个文件夹，确保安装程序与 .001、.002 文件在一起。");
        Need(paths.Sum(p=>new FileInfo(p).Length)==Payload.Bytes,"语音文件大小不符，请完整解压下载的文件。");
        return paths;
    }
    static void CopyVoice(string[] sources,string dest){
        using(var h=SHA256.Create()){
            using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None,1048576,FileOptions.SequentialScan)){
                byte[] buf=new byte[1048576];int n;
                foreach(string src in sources){
                    using(var f=new FileStream(src,FileMode.Open,FileAccess.Read,FileShare.Read,1048576,FileOptions.SequentialScan)){
                        while((n=f.Read(buf,0,buf.Length))!=0){
                            h.TransformBlock(buf,0,n,buf,0);
                            output.Write(buf,0,n);
                        }
                    }
                }
                h.TransformFinalBlock(new byte[0],0,0);
            }
            Need(BitConverter.ToString(h.Hash).Replace("-","")==Payload.Hash,"语音文件不完整，安装已停止。");
        }
    }
    static void Install(string runner) {
        string dir=Path.Combine(runner,"TifaMod"), core=Path.Combine(dir,"vodka.exe");
        string bridge=Path.Combine(runner,"TifaBridge.exe"),target=Path.Combine(dir,Bank);
        Need(File.Exists(bridge)&&File.Exists(core)&&File.Exists(Path.Combine(dir,"install.json")),"请先安装 VODKA 版蒂法。");
        Plain(dir);Plain(runner);Plain(core);Plain(bridge);
        foreach(string process in new[]{"vodka","vodka-launcher","TifaBridge","game_scarlett_master"})
            Need(Process.GetProcessesByName(process).Length==0,"请退出游戏和启动器后再安装。");
        Need(!File.Exists(Path.Combine(dir,"TifaEN.off")),"此入口已停用语音，请先确认原语音文件。");
        Need(!File.Exists(target),"此入口已有英文语音包。现有文件保持不变。");
        string[] source=Sources();
        string coreID=Digest(core);
        bool stable=coreID==Payload.BaseStable;
        bool upgrade=stable || coreID==Payload.BaseCore;
        if(upgrade)Need(Digest(bridge)==Payload.BaseBridge,"蒂法核心与桥接程序版本不匹配，请使用同一套 2.1.6 公开版组件。");
        if(!upgrade){
            Need(new FileInfo(core).Length<100000000 && Encoding.ASCII.GetString(File.ReadAllBytes(core)).Contains("lossless V3"),
                 "未识别到支持此语音包的蒂法核心。请使用 2.1.6 公开版（VODKA 0.8.1 或 0.9.0-rc.4），或带 V3 解码器的新版蒂法。");
        }
        string[] files={core,bridge};
        const string backup=".before-TifaEN";
        if(upgrade)foreach(var file in files)Need(!File.Exists(file+backup),"检测到已有的恢复组件，未覆盖。");
        Need(new DriveInfo(Path.GetPathRoot(dir)).AvailableFreeSpace>Payload.Bytes+50000000L,"安装磁盘可用空间不足，请预留 3.1 GB。");
        string note=upgrade?"将为 VODKA "+(stable?"0.8.1":"0.9.0-rc.4")+" 安装配套解码器并保留原组件。":"此版本已支持 V3，仅复制语音文件。";
        if(MessageBox.Show("安装蒂法 AI 英文语音包？\r\n\r\n"+dir+"\r\n\r\n"+note+"\r\n不会修改存档或角色服装。",Title,
                           MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
        string temp=".voice-"+Guid.NewGuid().ToString("N");
        int done=0;
        try{
            Cursor.Current=Cursors.WaitCursor;
            CopyVoice(source,target+temp);
            if(upgrade){
                Resource(stable?"stable":"host",core+temp,stable?Payload.NewStable:Payload.NewCore);
                Resource("bridge",bridge+temp,Payload.NewBridge);
                foreach(string file in files){File.Replace(file+temp,file,file+backup);done++;}
            }
            File.Move(target+temp,target);
        }catch{
            for(int i=done-1;i>=0;i--)File.Replace(files[i]+backup,files[i],null);
            throw;
        }finally{
            Cursor.Current=Cursors.Default;
            foreach(string file in files)File.Delete(file+temp);
            File.Delete(target+temp);
        }
        MessageBox.Show("语音包已安装。请从原启动器进入游戏，使用英语配音。",Title);
    }
    [STAThread] static int Main(){
        Application.EnableVisualStyles();
        try{
            string dir=Choose();
            if(dir==null)return 0;
            bool own;
            using(var gate=new Mutex(true,@"Local\VODKA_Tifa_V31_Files",out own)){
                Need(own,"请先退出游戏及安装程序。");
                Install(dir);
            }
            return 0;
        }catch(Exception e){
            MessageBox.Show(e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Information);
            return 1;
        }
    }
}
