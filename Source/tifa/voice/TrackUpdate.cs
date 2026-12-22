// SPDX-License-Identifier: GPL-3.0-or-later
// Full install and cumulative native-track upgrade. Does not launch the game.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

internal static class TrackUpdate {
    const string Bank = "TifaEN.voice";
    const string Title = "Tifa English Voice 1.0.2";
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
            dialog.Title = T("选择蒂法启动器、TifaBridge.exe 或已安装的 TifaEN.voice", "Select your Tifa launcher or TifaEN.voice");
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

    internal sealed class Part {
        internal readonly string Name,Hash,Reference;
        readonly int length;
        internal Part(string key,string hash,int size,string reference) {
            Name=key; Hash=hash; length=size; Reference=reference;
        }
        internal byte[] Decode() {
            var data=new byte[length];
            using(var compressed=Resource(Name))
            using(var src=new GZipStream(compressed,CompressionMode.Decompress)) {
                int pos=0;
                while(pos<length) {
                    int count=src.Read(data,pos,length-pos);
                    if(count<=0) throw new EndOfStreamException(Name);
                    pos+=count;
                }
                Need(src.ReadByte()==-1,Name);
            }
            if(Reference!="") {
                var basis=Find(Reference).Decode();
                Need(basis.Length==length,Name);
                for(int i=0;i<length;i++) data[i]^=basis[i];
            }
            using(var f=new MemoryStream(data,false)) Need(Digest(f)==Hash,Name);
            return data;
        }
    }
    internal sealed class Profile {
        internal readonly string Version,OldCore,OldBridge,Core,Bridge,Module,Recovery,Image;
        internal Profile(string version,string c,string b,string host,string link,string mod,string recovery,string image) {
            Version=version; OldCore=c; OldBridge=b; Core=host; Bridge=link;
            Module=mod; Recovery=recovery; Image=image;
        }
        internal bool Current(string c,string b) { return c==Find(Core).Hash && b==Find(Bridge).Hash; }
    }
    static Stream Resource(string key) {
        var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(key);
        if(src==null) throw new InvalidDataException(key);
        return src;
    }
    static Part Find(string key) {
        foreach(var part in Payload.Parts) if(key==part.Name) return part;
        throw new InvalidDataException(key);
    }
    static Profile Identify(string c,string b) {
        foreach(var p in Payload.Profiles)
            if((c==p.OldCore && b==p.OldBridge) || p.Current(c,b)) return p;
        throw new InvalidDataException(T("未识别的蒂法核心或桥接组件，请确认是配套的 2.1.6 至 2.1.9。","Unknown Tifa player or bridge. Use a matching 2.1.6 through 2.1.9 installation."));
    }
    static string Hash(string file) {
        using(var src=File.OpenRead(file)) return Digest(src);
    }
    static void Transfer(Stream src,Stream dst,long remaining,byte[] buffer) {
        while(remaining>0) {
            int n=src.Read(buffer,0,(int)Math.Min(remaining,buffer.Length));
            if(n<=0) throw new EndOfStreamException();
            dst.Write(buffer,0,n);
            remaining-=n;
        }
    }
    // 1.0.0 and 1.0.1 have an identical audio prefix. The trial has a
    // different physical ordering, but shares every new literal byte.
    static void Merge(Stream source,long start,Stream patch,Stream output,bool trial) {
        string error=T("语音补丁无效或不完整。","Invalid or incomplete voice patch.");
        Need(Digest(patch)==Payload.DeltaHash,error);
        patch.Position=0;
        var reader=new BinaryReader(patch,Encoding.ASCII,true);
        Need(Encoding.ASCII.GetString(reader.ReadBytes(8))=="TIFAUP02" && reader.ReadInt64()==Payload.Size,error);
        long limit=reader.ReadInt64(),runs=reader.ReadInt64();
        Need(runs>0 && runs<=1000000 && limit>=64 && limit<=source.Length-start,error);
        if(trial) limit=source.Length-start;
        var buf=new byte[1048576];
        Transfer(patch,output,64,buf);
        byte[] map=reader.ReadBytes(checked((int)runs*8));
        if(trial) {
            using(var list=Resource("trial.map"))
            using(var index=new BinaryReader(list)) map=index.ReadBytes(checked((int)list.Length));
        }
        long written=64;
        Need(map.Length%8==0,error);
        for(int i=0;i<map.Length;i+=8) {
            long pos=BitConverter.ToUInt32(map,i),len=BitConverter.ToUInt32(map,i+4);
            Need(len>0 && written+len<=Payload.Size,error);
            if(pos==0) {
                Transfer(patch,output,len,buf);
            } else {
                Need(pos>=64 && pos+len<=limit,error);
                source.Position=start+pos;
                Transfer(source,output,len,buf);
            }
            written+=len;
        }
        Need(patch.Position==patch.Length && written==Payload.Size,error);
    }
    static void StageBank(string file,string dst,string oldHash,bool full) {
        using(var output=new FileStream(dst,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,1048576)) {
            string root=AppDomain.CurrentDomain.BaseDirectory;
            if(full) {
#if SPLIT_BANK
                // Both independently extracted ZIP parts stream straight to the
                // destination. StageBank checks the combined size and SHA-256.
                var buffer=new byte[1048576];
                foreach(string suffix in new[]{".001",".002"}) {
                    using(var src=File.OpenRead(Path.Combine(root,Bank+suffix))) {
                        long expected=suffix==".001"?Payload.Size/2:Payload.Size-Payload.Size/2;
                        Need(src.Length==expected,T("语音分卷长度不正确。","Incorrect voice part size.")+" "+Bank+suffix);
                        Transfer(src,output,expected,buffer);
                    }
                }
#else
                using(var src=File.OpenRead(Path.Combine(root,Bank))) {
                    Need(src.Length==Payload.Size,T("完整包长度不正确。","Incorrect full bank length."));
                    Transfer(src,output,src.Length,new byte[1048576]);
                }
#endif
            } else {
                using(var src=File.OpenRead(file))
                using(var delta=File.OpenRead(Path.Combine(root,"Tracks.bin")))
                    Merge(src,0,delta,output,oldHash==Payload.TrialHash);
            }
            output.Flush(true);
            Need(output.Length==Payload.Size && Digest(output)==Payload.NewHash,
                T("语音文件校验失败，保留了原文件。","Voice verification failed. Original preserved."));
        }
    }
    const string Backup=".before-EN102";
    sealed class Change {
        internal readonly string FileName,Stage,Previous;
        internal readonly bool Existing,Keep;
        internal Change(string path,bool keep) {
            FileName=path;
            Existing=File.Exists(path);
            Stage=path+"."+Guid.NewGuid().ToString("N")+".new";
            Keep=keep;
            Previous=keep?path+Backup:Stage+".previous";
            Need(!File.Exists(Previous) && !Directory.Exists(Previous),
                T("发现已有恢复文件，请保留并检查。","Recovery file already exists. Please check it first.")+"\n"+Previous);
        }
        internal void Apply() {
            if(Existing) File.Replace(Stage,FileName,Previous);
            else File.Move(Stage,FileName);
        }
        internal void Undo() {
            if(Existing) File.Replace(Previous,FileName,null);
            else File.Move(FileName,Stage);
        }
    }
    static void StageBytes(List<Change> changes,string path,byte[] data) {
        var entry=new Change(path,true);
        changes.Add(entry);
        using(var f=File.Open(entry.Stage,FileMode.CreateNew,FileAccess.Write)) {
            f.Write(data,0,data.Length);
            f.Flush(true);
        }
    }
    static void Plain(string path) {
        if(File.Exists(path) || Directory.Exists(path))
            Need((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,
                T("请直接选择实际安装目录。","Select the physical installation directory.")+"\n"+path);
    }
    static void Commit(List<Change> changes) {
        int done=0;
        try {
            Idle();
            foreach(var item in changes) {
                item.Apply();
                done++;
            }
        } catch(Exception original) {
            var errors=new List<Exception>{original};
            while(done>0) {
                try { changes[--done].Undo(); }
                catch(Exception rollback) { errors.Add(rollback); }
            }
            if(errors.Count>1) throw new AggregateException(T("恢复未完成，请保留恢复文件。","Recovery incomplete. Keep the recovery files."),errors);
            throw;
        }
        foreach(var item in changes) if(item.Existing && !item.Keep) File.Delete(item.Previous);
    }
    static string Update(string bank) {
        Idle();
        string slot=Path.GetDirectoryName(bank);
        string root=Path.GetDirectoryName(slot);
        Need(Is(Path.GetFileName(bank),Bank) && Is(Path.GetFileName(slot),"TifaMod") && root!=null,
            T("请选择已安装的蒂法启动器或 TifaMod 中的语音文件。","Choose the installed Tifa launcher or the bank in TifaMod."));
        string core=Path.Combine(slot,"vodka.exe"),bridge=Path.Combine(root,"TifaBridge.exe");
        string config=Path.Combine(slot,"install.json"),receipt=Path.Combine(slot,"TifaEN.install.json");
        Need(File.Exists(config) && File.Exists(core) && File.Exists(bridge),
            T("请先安装 VODKA 版蒂法。","Install Tifa for VODKA first."));
        Need(!File.Exists(Path.Combine(slot,"TifaEN.off")),
            T("请先把 TifaEN.off 恢复原名 TifaEN.voice。","Rename TifaEN.off back to TifaEN.voice first."));
        foreach(var path in new[]{root,slot,bank,config,core,bridge,receipt}) Plain(path);
        var json=new JavaScriptSerializer();
        var install=json.Deserialize<Dictionary<string,string>>(File.ReadAllText(config));
        string game=install["game"];
        Need(Path.IsPathRooted(game) && Directory.Exists(game),T("游戏目录无效。","Invalid game directory."));
        string originalCore=Hash(core),originalBridge=Hash(bridge);
        Profile profile=Identify(originalCore,originalBridge);
        bool playerReady=profile.Current(originalCore,originalBridge);
        Need(Hash(Path.Combine(game,"mods","tifa_native.dll"))==profile.Module &&
             Hash(Path.Combine(slot,"mods","lucia-restore.dll"))==profile.Recovery &&
             Hash(Path.Combine(game,"game_scarlett_master.tifa.viper"))==profile.Image,
             T("角色文件与播放器不配套，请检查蒂法安装。","Character files do not match the player. Check the Tifa installation."));
        string folder=AppDomain.CurrentDomain.BaseDirectory;
#if SPLIT_BANK
        bool full=File.Exists(Path.Combine(folder,Bank+".001")) && File.Exists(Path.Combine(folder,Bank+".002"));
        Need(full,T("请将 Part 1 和 Part 2 两个 ZIP 完整解压到同一个文件夹。","Extract both Part 1 and Part 2 ZIPs into the same folder."));
#else
        bool full=File.Exists(Path.Combine(folder,Bank));
#endif
        bool delta=File.Exists(Path.Combine(folder,"Tracks.bin"));
        string original=File.Exists(bank)?Hash(bank):null;
        bool bankReady=original==Payload.NewHash;
        if(playerReady && bankReady) return T("已是 1.0.2，无需更新。","Already up to date.");
        Need(original==null || bankReady || original==Payload.BaseHash || original==Payload.StoryHash || original==Payload.TrialHash,
            T("语音文件与已知版本不匹配，已保留原文件。","Unknown voice bank. The original file has been preserved."));
        Need(bankReady || full || (delta && original!=null),
            T("请完整解压。增量补丁需要已安装的 1.0.0、1.0.1 或 ID04，首次使用请下载完整包。",
              "Extract the ZIP completely. The patch needs an installed 1.0.0, 1.0.1 or ID04 bank. Use the full package for a first install."));
        Need(new DriveInfo(Path.GetPathRoot(bank)).AvailableFreeSpace>(bankReady?0:Payload.Size)+150000000L,
            T("请在安装盘预留 4 GB 空间。","Allow 4 GB of free space on the installation drive."));
        var host=Find(profile.Core);
        var adapter=Find(profile.Bridge);
        byte[] newReceipt=null;
        if(!playerReady && File.Exists(receipt)) {
            var record=json.Deserialize<Dictionary<string,object>>(File.ReadAllText(receipt));
            object values;
            if(record.TryGetValue("trial",out values) && json.Serialize(values)==json.Serialize(new[]{originalCore,originalBridge})) {
                record["format"]="TIFAID05";
                record["trial"]=new[]{host.Hash,adapter.Hash};
                newReceipt=Encoding.UTF8.GetBytes(json.Serialize(record));
            } else if(original==Payload.TrialHash) {
                throw new InvalidDataException(T("本地试用版的恢复记录与播放器不符。","The trial recovery record does not match this player."));
            }
        }
        string prompt=T("安装英文语音 1.0.2 和配套播放器？","Install English Voice 1.0.2 and the matching player?")+
            "\r\n\r\nTifa "+profile.Version+" / VODKA "+(host.Name.StartsWith("stable")?"0.8.1":"0.9.x")+"\r\n"+bank;
        if(MessageBox.Show(prompt,Title,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK) return null;
        var changes=new List<Change>();
        try {
            if(!playerReady) {
                StageBytes(changes,core,host.Decode());
                StageBytes(changes,bridge,adapter.Decode());
                if(newReceipt!=null) StageBytes(changes,receipt,newReceipt);
            }
            if(!bankReady) {
                var item=new Change(bank,false);
                changes.Add(item);
                StageBank(bank,item.Stage,original,full);
            }
            Commit(changes);
        } finally {
            foreach(var item in changes) if(File.Exists(item.Stage)) File.Delete(item.Stage);
        }
        return T("英文语音已更新到 1.0.2。请用原启动器进入游戏。","English Voice 1.0.2 installed. Use your usual launcher.");
    }
#if AUDIT
    // Run the shipping merge code into a hash sink. No writable installation,
    // temporary multi-GB bank or live game instance is involved.
    static void Main(string[] args) {
        foreach(var part in Payload.Parts) part.Decode();
        foreach(var p in Payload.Profiles) {
            var old=Identify(p.OldCore,p.OldBridge);
            Need(old.Version==p.Version && old.Core==p.Core && old.Bridge==p.Bridge,p.Version);
            Need(Identify(Find(p.Core).Hash,Find(p.Bridge).Hash).Version==p.Version,p.Version);
        }
        for(int i=0;i<2;i++) {
            bool trial=i==1;
            using(var patch=File.OpenRead("Tracks.bin"))
            using(var source=File.OpenRead(args[i]))
            using(var sha=SHA256.Create())
            using(var output=new CryptoStream(Stream.Null,sha,CryptoStreamMode.Write)) {
                Merge(source,trial?0:long.Parse(args[2]),patch,output,trial);
                output.FlushFinalBlock();
                string h=BitConverter.ToString(sha.Hash).Replace("-","");
                Need(h==Payload.NewHash,h);
                Console.WriteLine((trial?"ID04":"1.0.0 / shared 1.0.1 prefix")+" -> "+h);
            }
        }
    }
#else
    [STAThread] static int Main() {
        try {
            Application.EnableVisualStyles();
            string file=SelectBank();
            if(file==null) return 0;
            bool own;
            using(var gate=new Mutex(true,@"Local\VODKA_Tifa_V31_Files",out own)) {
                Need(own,T("请先退出其他安装程序。","Close other installers first."));
                Cursor.Current=Cursors.WaitCursor;
                string result=Update(file);
                Cursor.Current=Cursors.Default;
                if(result!=null) MessageBox.Show(result,Title);
            }
            return 0;
        } catch(Exception e) {
            MessageBox.Show(e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Error);
            return 1;
        }
    }
#endif
}
