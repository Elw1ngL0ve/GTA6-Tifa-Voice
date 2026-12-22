// SPDX-License-Identifier: GPL-3.0-or-later
// Data-only upgrade for the V3 English voice bank. Does not launch the game.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal static class StoryUpdate {
    const string Bank = "TifaEN.voice";
    const string Title = "Tifa English Voice 1.0.1";
    static string T(string zh, string en) {
        return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? zh : en;
    }
    static void Need(bool condition, string message) {
        if (!condition) throw new InvalidOperationException(message);
    }
    static bool Is(string a, string b) {
        return String.Equals(a,b,StringComparison.OrdinalIgnoreCase);
    }
    static string SelectBank() {
        using (var dialog = new OpenFileDialog()) {
            dialog.Title = T("选择已安装英文语音包的启动器或 TifaEN.voice", "Select your Tifa launcher or TifaEN.voice");
            dialog.Filter = "Tifa|vodka-launcher.exe;TifaBridge.exe;TifaEN.voice";
            if (dialog.ShowDialog()!=DialogResult.OK) return null;
            string file = dialog.FileName;
            string dir = Path.GetDirectoryName(file);
            if (Is(Path.GetFileName(file),Bank)) return file;
            if (Is(Path.GetFileName(file),"vodka-launcher.exe")) {
                string config = Path.Combine(dir,"launcher-config.json");
                dir = Path.Combine(dir,"StaticKeys075");
                if (File.Exists(config)) {
                    var obj = new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(config));
                    object paths, bridge;
                    if (obj!=null && obj.TryGetValue("paths",out paths) && paths is Dictionary<string,object> &&
                        ((Dictionary<string,object>)paths).TryGetValue("larpExe",out bridge) && bridge is string &&
                        Path.IsPathRooted((string)bridge) && Is(Path.GetFileName((string)bridge),"TifaBridge.exe"))
                        dir = Path.GetDirectoryName(Path.GetFullPath((string)bridge));
                }
            } else {
                Need(Is(Path.GetFileName(file),"TifaBridge.exe"),T("入口不匹配。","Unknown launcher."));
            }
            return Path.Combine(dir,"TifaMod",Bank);
        }
    }
    static void Idle() {
        foreach (string name in new[]{"vodka","vodka-launcher","TifaBridge","game_scarlett_master"})
            Need(Process.GetProcessesByName(name).Length==0,T("请先退出游戏和启动器。","Close the game and launcher first."));
    }
    static string Digest(Stream stream) {
        stream.Position=0;
        using (var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(stream)).Replace("-","");
    }
    static void Transfer(Stream input,Stream output,long bytes) {
        byte[] buf = new byte[1024*1024];
        while (bytes>0) {
            int n=input.Read(buf,0,(int)Math.Min(buf.Length,bytes));
            if (n==0) throw new EndOfStreamException();
            output.Write(buf,0,n);
            bytes-=n;
        }
    }
    static string Update(string file, bool batch) {
        string dir=Path.GetDirectoryName(file);
        string delta=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"StoryFix.bin");
        Need(Is(Path.GetFileName(file),Bank) && File.Exists(file),
             T("找不到已安装的语音包。请先安装 1.0.0，已停用的语音请先恢复原名。","Install 1.0.0 first. If disabled, restore the original bank filename."));
        Need(!File.Exists(Path.Combine(dir,"TifaEN.off")),
             T("此目录有 TifaEN.off，语音替换已停用。请先恢复语音。","TifaEN.off disables playback. Re-enable the voice bank first."));
        Need(((File.GetAttributes(dir)|File.GetAttributes(file))&FileAttributes.ReparsePoint)==0,
             T("请直接选择实际安装目录里的语音文件。","Select the physical voice bank."));
        if (!batch) Idle();
        string temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using (var original=File.OpenRead(file)) {
                string digest=Digest(original);
                if (digest==Payload.NewHash) return T("已是 1.0.1。","Already updated to 1.0.1.");
                Need(digest==Payload.BaseHash,T("需要完整的 1.0.0 英文语音包。","The original 1.0.0 English voice bank is required."));
                Need(File.Exists(delta),T("请把 StoryFix.bin 和安装程序一起解压。","Extract StoryFix.bin alongside the updater."));
                Need(new DriveInfo(Path.GetPathRoot(file)).AvailableFreeSpace>Payload.Size+50000000L,
                     T("请在语音包所在磁盘留出 5 GB 空间。","Free 5 GB on the voice bank drive."));
                if (!batch && MessageBox.Show(T("将以下英文语音包更新到 1.0.1？","Update this voice bank to 1.0.1?")+"\r\n\r\n"+file,
                    Title,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK) return null;
                using (var patch=File.OpenRead(delta))
                using (var dest=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,1048576)) {
                    Need(patch.Length==Payload.Size-Payload.Split+64,T("补丁不完整。","Incomplete update."));
                    Transfer(patch,dest,64);
                    original.Position=64;
                    Transfer(original,dest,Payload.Split-64);
                    Transfer(patch,dest,patch.Length-64);
                    dest.Flush(true);
                    Need(dest.Length==Payload.Size && Digest(dest)==Payload.NewHash,
                         T("合并校验失败。已保留原文件。","Verification failed. Original file preserved."));
                }
            }
            if (!batch) Idle();
            File.Replace(temp,file,null);
        } finally {
            if (File.Exists(temp)) File.Delete(temp);
        }
        return T("剧情语音已更新。下次从原启动器进入游戏时生效。","Story update installed. Start the game from your usual launcher.");
    }
    // Staging has no permission to overwrite an existing file. Exercise the
    // same merger entirely inside an empty directory adjacent to this exe.
    static void Stage(string source, string destination) {
        string dir=Path.GetFullPath(destination);
        Need(Is(Path.GetDirectoryName(dir),AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\')) &&
            Path.GetFileName(dir).StartsWith("update-test-",StringComparison.Ordinal) &&
            (File.GetAttributes(dir)&FileAttributes.ReparsePoint)==0 &&
            Directory.GetFileSystemEntries(dir).Length==0,"An empty staging directory is required.");
        string file=Path.Combine(dir,Bank);
        using (var f=File.Open(file,FileMode.CreateNew,FileAccess.Write)) f.WriteByte(1);
        bool rejected=false;
        try { Update(file,true); } catch(InvalidOperationException) { rejected=true; }
        Need(rejected && new FileInfo(file).Length==1,"Wrong input was accepted.");
        File.Delete(file);
        File.Copy(source,file,false);
        Update(file,true);
        DateTime timestamp=File.GetLastWriteTimeUtc(file);
        Update(file,true);
        Need(File.GetLastWriteTimeUtc(file)==timestamp,"The second update unexpectedly modified the bank.");
    }
    [STAThread] static int Main(string[] args) {
        bool batch=args.Length==3 && args[0]=="--stage";
        if (args.Length!=0 && !batch) return 2;
        try {
            if (batch) { Stage(args[1],args[2]); return 0; }
            Application.EnableVisualStyles();
            string file=SelectBank();
            if (file==null) return 0;
            bool own;
            using (var gate=new Mutex(true,@"Local\VODKA_Tifa_V31_Files",out own)) {
                Need(own,T("请先退出其他安装程序。","Close other installers first."));
                Cursor.Current=Cursors.WaitCursor;
                string result=Update(file,false);
                Cursor.Current=Cursors.Default;
                if (result!=null) MessageBox.Show(result,Title);
            }
            return 0;
        } catch(Exception e) {
            if (batch) Console.Error.WriteLine(e.Message);
            else MessageBox.Show(e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
}
