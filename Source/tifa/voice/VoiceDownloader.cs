// SPDX-License-Identifier: GPL-3.0-or-later
// VODKA voice manager. Character installations own their player and launcher settings.
using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Globalization;
using System.Security.Cryptography;
using System.Diagnostics;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Drawing;
using System.Windows.Forms;

[assembly: AssemblyTitle("Tifa English Voice • VODKA")]
[assembly: AssemblyVersion("1.0.3.0")]
[assembly: AssemblyFileVersion("1.0.3.0")]

internal sealed class VoiceDownloader : Form {
    const string UpdateKey="<RSAKeyValue><Modulus>uDAfUMwKtv2so/QwjGS1xN4gsDsJkGLbtHd93Ywy3nPQfN/pxNW6yOg7ZO+gGIzviGbufwUkcyewRishC+10HknfSbl/UiCE2cDMxzcczNcmO+vEoFBcyovVFEtZRysrQzkJUi9AUa4h+8zskvsR8DLBXRrlZStOuQ7OsX39CNpJIaoEgOvshdUJWaWRHxSkP6OnyNF22stPXIvZy++0BbYktAuFpEteCGBY0MSQXfCSCZ/FLb0uVfoVRvmQIDcUCjH26SSDQJKkv0ylUFG6joxqX/0CswMDqUjK+UbeaddBM6q77dEdiom+9IMwA+NhT0V4SoLFk7BZSupRsojOzeXkTLeWuw3F+IKdA1UO69kii05AljX/l3bMeO738L6rt/KJfyAy51ax6wDMJtr5QvUNCaIkrS7/pvqOd5muLFir5iexsPPIF5KQmGrJ8vG30WL5tuCM2sDtETr+Wa+zYgYzwW2x8MVdw4Iowz4TNwxWOAmAZgoUUcHBOwra7m4B</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
    const string Title="Tifa English Voice 1.0.2";
    const string Source="https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/v1.0.2/";
    const string Bank="TifaEN.voice", Player="vodka-voice.exe";
    const long BankBytes=3435236467L;
    const string BankHash="3F8316CD81CD89231CEB7CCF672B4C627A40D5A9F2FAEA7DA42FCF71EFF32093";
    static readonly bool Chinese=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh";
    static string T(string zh,string en) {return Chinese?zh:en;}
    static void Need(bool pass,string message) {if(!pass) throw new InvalidOperationException(message);}
    static bool Eq(string x,string y) {return String.Equals(x,y,StringComparison.OrdinalIgnoreCase);}
    static string Join(string dir,string name){return Path.Combine(dir,name);}
    // Use the same local, fully qualified paths as the VODKA installer.
    // IsPathRooted alone would also accept paths relative to the current drive.
    static string LocalPath(string path) {
        string s=(path??"").Replace('/','\\');
        Need(s.Length>=3 && Char.IsLetter(s[0]) && s[1]==':' && s[2]=='\\' && s.LastIndexOf(':')==1,
            T("请检查启动器和安装记录中的本机完整路径。","Check the full local paths in the launcher and installation record."));
        s=Path.GetFullPath(s);
        return s.Length>3?s.TrimEnd('\\'):s;
    }
    static string Field(Dictionary<string,object> data,string name) {
        object value;
        return data!=null && data.TryGetValue(name,out value)?value as string:null;
    }
    static void Physical(string path) {
        Plain(path);
        for(var dir=Directory.GetParent(path);dir!=null;dir=dir.Parent)Plain(dir.FullName);
    }
    static void Plain(string p) {
        if(File.Exists(p)||Directory.Exists(p)) Need((File.GetAttributes(p)&FileAttributes.ReparsePoint)==0,
            T("请选择实际文件，不能使用重定向链接。","Use the physical file instead of a redirected link.")+"\n"+p);
    }
    static void Idle() {
        foreach(string name in new[]{"vodka","vodka-voice","vodka-launcher","TifaBridge","game_scarlett_master"})
            Need(Process.GetProcessesByName(name).Length==0,T("请先退出游戏和 VODKA 启动器。","Close the game and VODKA launcher first."));
    }
    static string Hash(string path) {
        using(var f=File.OpenRead(path))
        using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");
    }
    static string Branch(string path,bool launcher) {
        Plain(path);
        Need(File.Exists(path) && new FileInfo(path).Length<100000000,T("找不到支持的 VODKA 文件。","Missing or unsupported VODKA file.")+"\n"+path);
        switch((launcher?"M":"C")+Hash(path)) {
            case "M8494B6703596CBD0FC3E9E8FF5F7E90700C17421B4F497BA488239847042328A":
            case "C286FD48DE30C2EE1638CFD88CF37002E3E44A0B69317090CFB2F46845283426D":
            case "M5B6C144FAD206EB7D7AD7BE08BFF07B97EDE90A575627A0DBAC125FA06F0EF38":
            case "CB9DF5FB8354F0C940C2549E86C330996F026F0B571927F3E58C8B7A2148AA346":
            case "M2CFB72CBF2817D3D155545FA08D68C6260AF4DDADEDE7CB8D5EF556936D6AD8A":
            case "C815B6AB5012F08F1CB6D917CE56204DA7303AA794B2C5EF74B22354AB74ECB87":
            case "MB95CD117B0E155A1DB07F4CD8FD022D2E2036293F27108DBAF29E66F50DB80B9":
            case "CE7DD09019AFDC59DF6D67E0D66B50A59EAFD58FBC6FCEA86A5C688220C09171D":
            case "C6D60BA22D93D8BF7EC52E7F82FF700FECA0C57E9A9B0499E32EE30D63DD485A0":
                return "v090";
            case "CF48D913F99A127C7F398F8F8F375A77FC6ED1D9192754C05B188052CDEFDA0A5":
            case "ME19AB28E4C6035AEDC94E34177E5B3942F42FD02E014E3C7ADD87A5321C63D20":
                return "v081";
        }
        throw new InvalidDataException(T("无法识别此 VODKA 版本。请选择原版 0.8.1、0.9.0-rc.4、0.9.0、0.9.1 或 0.9.2。","Choose a supported VODKA 0.8.1, 0.9.0-rc.4, 0.9.0, 0.9.1 or 0.9.2 build.")+"\n"+path);
    }
    static readonly Regex Engine=new Regex(@"(""larpExe""\s*:\s*)(""(?:\\.|[^""\\])*"")");
    static Dictionary<string,object> Paths(string raw) {
        var json=new JavaScriptSerializer();
        var doc=json.Deserialize<Dictionary<string,object>>(raw);
        object paths=null;
        Need(doc!=null && doc.TryGetValue("paths",out paths) && paths is Dictionary<string,object>,T("启动器路径配置不完整。","Launcher paths are missing."));
        return (Dictionary<string,object>)paths;
    }
    static string Current(string raw) {
        string host=Field(Paths(raw),"larpExe");
        Need(!String.IsNullOrEmpty(host),
             T("请先在 VODKA 里选好原版 vodka.exe，再退出启动器。","Configure the original vodka.exe in VODKA, then close the launcher."));
        return LocalPath(host);
    }
    sealed class Profile {
        internal string Config,Raw,Dir,Original,Voice,Audio,Key;
        internal bool Active,Mod,Disabled;
        internal string Off,Bridge;
        readonly string Selected;
        readonly bool Restore;
        static string ReadConfig(string path) {
            Physical(path);
            Need(File.Exists(path) && new FileInfo(path).Length<2097152,T("请先运行 VODKA，配置游戏并退出。","Configure VODKA first, then close it."));
            return File.ReadAllText(path,new UTF8Encoding(false,true));
        }
        static Dictionary<string,object> Record(string dir) {
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(ReadConfig(Join(dir,"install.json")));
            Need(data!=null,T("蒂法安装记录不完整。","Missing Tifa installation record."));
            return data;
        }
        static string ConfigFor(string folder) {
            string local=Join(folder,"launcher-config.json");
            if(File.Exists(local)||File.Exists(Join(folder,"vodka-portable.txt")))return local;
            string legacy=@"F:\UserData\larp-launcher\launcher-config.json";
            return File.Exists(legacy)?legacy:Join(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"app.skuza.vodka\launcher-config.json");
        }
        // Inspect the x64 player without executing it. The packed format magic
        // can be folded into instructions, so also accept the ID05 reader label.
        // This is a format probe, not authentication of a character build.
        static bool HasReader(string exe) {
            const int chunk=32768;
            byte[] buf=new byte[chunk+32];
            using(var f=File.OpenRead(exe))
            using(var r=new BinaryReader(f)) {
                if(f.Length<64 || f.Length>134217728 || r.ReadUInt16()!=0x5a4d)return false;
                f.Position=60;
                int pe=r.ReadInt32();
                if(pe<64 || pe>f.Length-26)return false;
                f.Position=pe;
                if(r.ReadUInt32()!=0x4550 || r.ReadUInt16()!=0x8664)return false;
                int sections=r.ReadUInt16();
                f.Position=pe+20;
                int header=r.ReadUInt16(),flags=r.ReadUInt16();
                if(sections<1 || sections>96 || header<112 || pe+24+header+40*sections>f.Length ||
                    (flags&0x2002)!=2 || r.ReadUInt16()!=0x20b)return false;
                f.Position=pe+24+header;
                long end=0;
                for(int i=0;i<sections;i++) {
                    f.Position+=16;
                    long size=r.ReadUInt32(),offset=r.ReadUInt32();
                    if(size!=0)end=Math.Max(end,offset+size);
                    f.Position+=16;
                }
                if(end==0 || end>f.Length)return false;
                // Ignore any overlay, appended archives and signature data.
                f.Position=0;
                bool bank=false,id05=false;
                int n,carry=0;
                while(f.Position<end && (n=f.Read(buf,carry,(int)Math.Min(chunk,end-f.Position)))>0) {
                    string block=Encoding.ASCII.GetString(buf,0,n+carry);
                    bank=bank || block.Contains(Bank);
                    id05=id05 || block.Contains("TIFAID05") || block.Contains("native AWC ID V5");
                    if(bank && id05)return true;
                    int used=n+carry;
                    carry=Math.Min(32,used);
                    Buffer.BlockCopy(buf,used-carry,buf,0,carry);
                }
                return false;
            }
        }
        internal void CheckMod() {
            Physical(Selected);Physical(Dir);Plain(Bridge);Plain(Original);Plain(Audio);Plain(Off);
            var info=Record(Dir);
            string menu=LocalPath(Field(info,"menu")),game=LocalPath(Field(info,"game"));
            string plugin=Join(game,@"mods\tifa_native.dll");
            string raw=ReadConfig(Config);
            string mismatch=T("蒂法安装记录与当前配置不一致。请选择这套游戏正在使用的启动器。","The installation and current configuration disagree. Choose the launcher for this game.");
            Need(File.Exists(Selected) && Directory.Exists(menu) && raw==Raw && Eq(LocalPath(Field(info,"config")),Config) &&
                Eq(ConfigFor(menu),Config) && Eq(Current(raw),Bridge) && Eq(LocalPath(Field(Paths(raw),"gameDir")),game) &&
                Eq(Path.GetDirectoryName(LocalPath(Field(info,"original"))),Path.GetDirectoryName(Bridge)),mismatch);
            // Roaming configs are shared by multiple launcher folders. Match the
            // recorded owner as well as the configured bridge and game directory.
            bool direct=Eq(Selected,Bridge);
            Need(direct || Eq(Path.GetDirectoryName(Selected),menu),mismatch);
            if(info.ContainsKey("launcher")) {
                string saved=LocalPath(Field(info,"launcher"));
                Need(Eq(Path.GetDirectoryName(saved),menu) && (direct || Eq(saved,Selected)),mismatch);
            } else Need(direct || Eq(Path.GetFileName(Selected),"vodka-launcher.exe"),mismatch);
            Physical(plugin);
            Need(File.Exists(Bridge) && File.Exists(Original) && File.Exists(plugin),
                T("缺少蒂法桥接器、核心或角色插件。请检查角色 Mod 安装。","The Tifa bridge, player or plugin is missing. Check the character installation."));
            Need(!Directory.Exists(Audio) && !Directory.Exists(Off),T("语音文件名被文件夹占用。","A folder is using a voice bank filename."));
            Need(!File.Exists(Audio)||!File.Exists(Off),T("语音目录同时有 TifaEN.voice 和 TifaEN.off，已保留两个文件。","Both TifaEN.voice and TifaEN.off exist. Both were kept."));
            Need(Restore || HasReader(Original),
                T("未检测到 ID05 语音读取功能。请使用支持 ID05 的 VODKA 角色核心。","No ID05 voice reader detected. Use a VODKA character player with ID05 support."));
        }
        internal Profile(string launcher,bool restore) {
            Selected=launcher=LocalPath(launcher);
            Restore=restore;
            Physical(launcher);
            Need(File.Exists(launcher) && Eq(Path.GetExtension(launcher),".exe"),
                T("请选择已有的启动器程序。","Choose an existing launcher executable."));
            string folder=Path.GetDirectoryName(launcher);
            bool direct=Eq(Path.GetFileName(launcher),"TifaBridge.exe");
            if(direct) {
                var info=Record(Join(folder,"TifaMod"));
                Config=ConfigFor(LocalPath(Field(info,"menu")));
                Need(Eq(Config,LocalPath(Field(info,"config"))),
                    T("当前启动器配置与蒂法入口的记录不一致。","The active launcher configuration does not match this bridge."));
            } else Config=ConfigFor(folder);
            Raw=ReadConfig(Config);
            string current=Current(Raw);
            Need(!direct || Eq(current,launcher),T("该蒂法入口未启用。","This Tifa bridge is not active."));
            if(Eq(Path.GetFileName(current),"TifaBridge.exe")) {
                Mod=true; Bridge=current;
                Dir=Join(Path.GetDirectoryName(current),"TifaMod");
                Original=Join(Dir,"vodka.exe");
                Audio=Join(Dir,Bank);
                Off=Join(Dir,"TifaEN.off");
                CheckMod();
                Active=File.Exists(Audio);
                Disabled=File.Exists(Off);
                return;
            }
            Dir=Path.GetDirectoryName(current);
            Physical(Dir);
            Original=Join(Dir,"vodka.exe");
            Voice=Join(Dir,Player);
            Audio=Join(Dir,Bank);
            Active=Eq(current,Voice);
            Need((Active||Eq(current,Original)) && !Eq(Path.GetFileName(Dir),"TifaMod"),
                T("此入口已配置其他模组。请选择使用原版 vodka.exe 的 VODKA 启动器。","This launcher uses a modded player. Choose a standard VODKA launcher pointing to vodka.exe."));
            Plain(Voice); Plain(Audio); Plain(Original);
            Need(File.Exists(Original),T("没有找到原版 vodka.exe。","Original vodka.exe not found."));
            if(restore) {
                // A renamed launcher needs a known launcher identity. Allow a
                // newer standard launcher to return to its original player.
                if(!Eq(Path.GetFileName(launcher),"vodka-launcher.exe"))Branch(launcher,true);
                return;
            }
            string menu=Branch(launcher,true),core=Branch(Original,false);
            Need(menu==core,T("启动器和原版核心的版本不配套。","Launcher and player versions do not match."));
            Key=core;
            Need(!File.Exists(Join(Dir,"TifaEN.off")),T("已存在 TifaEN.off。请先恢复或移走已停用的语音文件。","Move or restore the existing TifaEN.off file first."));
        }
        // Header only. Installation still checks the entire bank before reuse.
        internal string BankFormat() {
            string path=Mod && !Active?Off:Audio;
            if(!File.Exists(path))return "none";
            using(var stream=File.OpenRead(path)) {
                byte[] header=new byte[8];
                string magic=Encoding.ASCII.GetString(header,0,stream.Read(header,0,8));
                return magic=="TIFAID05"?"ID05":magic=="TIFAID04"?"ID04":"unknown";
            }
        }
        internal void CheckConfig() {
            Need(ReadConfig(Config)==Raw,T("下载期间配置发生变化，请重新选择启动器。","The config changed during download. Select the launcher again."));
        }
        internal void Activate(bool voice) {
            Idle();
            if(Mod) {
                CheckMod();
                Need(!voice || !Restore,T("请重新选择启用操作。","Select the enable action again."));
                Need(File.Exists(Audio) || File.Exists(Off),T("找不到语音文件。","The voice bank is missing."));
                if(voice && File.Exists(Off))File.Move(Off,Audio);
                if(!voice && File.Exists(Audio))File.Move(Audio,Off);
                return;
            }
            CheckConfig();
            Physical(Dir);Plain(Original);Plain(Voice);Plain(Audio);
            if(voice)Need(File.Exists(Audio) && File.Exists(Voice) && Hash(Voice)==VoiceBuild.Hash(Key),
                T("播放器或语音文件已更改。","The player or voice bank changed."));
            if(voice==Active)return;
            string chosen=voice?Voice:Original;
            var m=Engine.Matches(Raw);
            Need(m.Count==1 && File.Exists(chosen),T("无法切换播放器。","Cannot switch players."));
            var value=m[0].Groups[2];
            string next=Raw.Remove(value.Index,value.Length).Insert(value.Index,new JavaScriptSerializer().Serialize(chosen));
            Need(Eq(Current(next),chosen),T("无法更新核心路径。","Could not update the player path."));
            string tmp=Config+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var f=File.Open(tmp,FileMode.CreateNew,FileAccess.Write)) {
                    byte[] bytes=Encoding.UTF8.GetBytes(next);
                    f.Write(bytes,0,bytes.Length);
                    f.Flush(true);
                }
                CheckConfig();
                File.Replace(tmp,Config,null);
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
    }
    sealed class Part {
        internal readonly string Name,Digest;
        internal readonly long Length;
        internal Part(string name,long length,string sha){Name=name;Length=length;Digest=sha;}
    }
    static readonly Part[] parts={
        new Part("GTA6-Tifa-Voice-1.0.2-Part1.zip",1743577543L,"22575452B744D3B78795828C1E6DF24FA561A9DC1C332E40D9427AAE21D268B8"),
        new Part("GTA6-Tifa-Voice-1.0.2-Part2.zip",1717618364L,"7397ED38E8DEAAC9B61A1618788CFD21E30CCDB4A4E79057A4D8CE3608E3A54A")
    };
    readonly byte[] buffer=new byte[1024*1024];
    volatile bool stop;
    volatile HttpWebRequest pending;
    void CheckCancel(){if(stop)throw new OperationCanceledException();}
    void Progress(string text,int percent) {
        BeginInvoke(new Action(delegate{status.Text=text;bar.Value=Math.Max(0,Math.Min(100,percent));}));
    }
    void Fetch(Part part,string path,int index) {
        long start=File.Exists(path)?new FileInfo(path).Length:0;
        if(start==part.Length)return;
        Need(start<part.Length,T("下载缓存异常。","Unexpected cache file size.")+"\n"+path);
        var req=(HttpWebRequest)WebRequest.Create(Source+part.Name);
        req.UserAgent="Tifa-English-Voice/1.0.2";
        req.Timeout=45000;
        req.ReadWriteTimeout=90000;
        req.KeepAlive=false;
        if(start>0)req.AddRange(start);
        pending=req;
        try {
            CheckCancel();
            using(var res=(HttpWebResponse)req.GetResponse()) {
                Need(res.ResponseUri.Scheme=="https","HTTPS required.");
                if(res.StatusCode==HttpStatusCode.OK)start=0;
                else Need(res.StatusCode==HttpStatusCode.PartialContent &&
                     (res.Headers["Content-Range"]??"").StartsWith("bytes "+start+"-",StringComparison.Ordinal),
                     T("服务器未返回所需的分段。","Unexpected server response for resumed download."));
                Need(res.ContentLength<0 || res.ContentLength==part.Length-start,T("下载长度异常。","Unexpected download size."));
                using(var src=res.GetResponseStream())
                using(var dst=File.Open(path,FileMode.OpenOrCreate,FileAccess.Write,FileShare.None)) {
                    dst.SetLength(start);
                    dst.Position=start;
                    var timer=Stopwatch.StartNew();
                    long pos=start,last=-1000;
                    while(pos<part.Length) {
                        CheckCancel();
                        int got=src.Read(buffer,0,(int)Math.Min(part.Length-pos,buffer.Length));
                        if(got==0)throw new EndOfStreamException();
                        dst.Write(buffer,0,got);
                        pos+=got;
                        if(timer.ElapsedMilliseconds-last>=280 || pos==part.Length) {
                            last=timer.ElapsedMilliseconds;
                            double speed=(pos-start)/1000.0/Math.Max(1,last);
                            Progress(String.Format(T("下载 {0}/2    {1:N0} / {2:N0} MB    {3:F1} MB/s","Download {0}/2    {1:N0} / {2:N0} MB    {3:F1} MB/s"),
                                index+1,pos/1e6,part.Length/1e6,speed),index*40+(int)(40*pos/part.Length));
                        }
                    }
                    dst.Flush(true);
                }
            }
        }finally{pending=null;}
    }
    string GetPart(string cache,int i) {
        Part part=parts[i];
        string local=Join(AppDomain.CurrentDomain.BaseDirectory,part.Name);
        string file=Join(cache,part.Name+".part");
        if(File.Exists(local)) {
            Progress(T("正在校验本地分卷 ","Checking local ZIP ")+(i+1)+"/2",i*40);
            Need(new FileInfo(local).Length==part.Length && Hash(local)==part.Digest,
                T("本地 ZIP 与 1.0.2 不符，请移走此文件以自动下载。","Move this incorrect local ZIP aside to allow automatic download.")+"\n"+local);
            return local;
        }
        Plain(file);
        for(int attempt=0;;attempt++) {
            CheckCancel();
            try{
                Fetch(part,file,i);
                Progress(T("校验语音分卷 ","Checking download ")+(i+1)+"/2",i*40+39);
                if(Hash(file)!=part.Digest) {
                    File.Delete(file);
                    throw new InvalidDataException(T("下载文件校验失败，请重试。","Downloaded file is damaged. Please retry."));
                }
                return file;
            }catch(Exception e) {
                CheckCancel();
                if(attempt>=3 || !(e is WebException || e is IOException))throw;
                Progress(T("连接中断，正在重连…","Reconnecting…"),i*40);
                for(int tick=0;tick<20*(attempt+1);tick++){CheckCancel();Thread.Sleep(100);}
            }
        }
    }
    static string Split(int i) {return Join(AppDomain.CurrentDomain.BaseDirectory,Bank+(i==0?".001":".002"));}
    void Assemble(string[] packages,string dest) {
        using(var f=File.Open(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
            for(int i=0;i<2;i++)using(var zip=Eq(packages[i],Split(i))?null:ZipFile.OpenRead(packages[i])) {
                var entry=zip==null?null:zip.GetEntry(Bank+(i==0?".001":".002"));
                long left=i==0?BankBytes/2:BankBytes-BankBytes/2;
                Need(zip==null?new FileInfo(packages[i]).Length==left:entry!=null && entry.Length==left,
                    T("语音分卷不完整，请移走损坏的分卷再试。","Incomplete voice data. Move the damaged file aside and retry."));
                using(var stream=zip==null?File.OpenRead(packages[i]):entry.Open()) {
                    int prior=-1;
                    while(left>0) {
                        CheckCancel();
                        int n=stream.Read(buffer,0,(int)Math.Min(buffer.Length,left));
                        if(n<=0)throw new EndOfStreamException();
                        f.Write(buffer,0,n);
                        left-=n;
                        int p=80+(int)(f.Position*15/BankBytes);
                        if(prior!=p){Progress(T("合并语音数据…","Merging voice data…"),p);prior=p;}
                    }
                }
            }
            f.Flush(true);
        }
        Progress(T("校验合并后的语音…","Checking the combined voice bank…"),96);
        Need(Hash(dest)==BankHash,T("语音校验失败。","Voice bank verification failed."));
    }
    static void ExtractPlayer(string key,string path) {
        using(var raw=Assembly.GetExecutingAssembly().GetManifestResourceStream(key))
        using(var gzip=new GZipStream(raw,CompressionMode.Decompress))
        using(var output=File.Open(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
            gzip.CopyTo(output);
            output.Flush(true);
        }
        Need(Hash(path)==VoiceBuild.Hash(key),T("播放器校验失败。","Player verification failed."));
    }
    static bool PreviousBank(string digest) {
        return digest=="EEDD867B2DB76C90AD21236A2ECF063859000471242B33962347E54C68F668D1" ||
            digest=="0D5197D7139CBB6640FEC1B33194CC296AA1D9ADA8D3F1ED87EF844ECB8A7700" ||
            digest=="F1B8567A12755E57A41C272E3543E0718B1C83010406A6136F81EB6276758A91";
    }
    void Install(Profile p) {
        p.CheckConfig();
        Physical(p.Dir);Plain(p.Audio);
        if(p.Mod) {
            Plain(p.Off);
            Need(File.Exists(p.Audio)==p.Active && File.Exists(p.Off)==p.Disabled,
                T("语音文件已变化，请重新选择。","The voice files changed. Select the launcher again."));
        } else Plain(p.Voice);
        bool disabled=p.Disabled;
        string existing=disabled?p.Off:p.Audio;
        bool addBank=!File.Exists(existing), addPlayer=!p.Mod && !File.Exists(p.Voice);
        Progress(T("检查安装目录…","Checking the selected installation…"),0);
        DateTime lastWrite=addBank?DateTime.MinValue:File.GetLastWriteTimeUtc(existing);
        string oldHash=addBank?null:Hash(existing);
        bool upgrade=p.Mod && PreviousBank(oldHash);
        if(!addBank && !upgrade)Need(oldHash==BankHash,
            T("已有未知语音文件，已保留原文件。","Unknown bank, original file preserved.")+"\n"+existing);
        addBank|=upgrade;
        string prior=!p.Mod && !addPlayer?Hash(p.Voice):null;
        bool refresh=prior!=null && prior!=VoiceBuild.Hash(p.Key) &&
            (prior=="28D0E8B344F95FA33F0F3DE8057A2EE9FB8F883DD7CBCF6516A5752AA434502A" ||
             prior=="DC317379B9A584EF018C737F262B4A56F32CC2D2D972993095EB9BBDB3D05987" ||
             prior=="E836B3BD433C22797145890FBC7BEA0CA7F62632E7A29F6AB6906BC39E004A32" ||
             prior==VoiceBuild.Hash("v081") || prior==VoiceBuild.Hash("v090"));
        if(prior!=null && !refresh)Need(prior==VoiceBuild.Hash(p.Key),
            T("已有其他播放器，已保留原文件。","An existing player was left unchanged.")+"\n"+p.Voice);
        string cache=Join(p.Dir,".TifaVoice-102");
        string suffix="."+Guid.NewGuid().ToString("N")+".tmp";
        string tmp=p.Audio+suffix,player=p.Mod?null:p.Voice+suffix;
        var paths=new string[2];
        try {
            if(addBank) {
                Plain(cache);
                long free=BankBytes+140000000L;
                Directory.CreateDirectory(cache);
                for(int i=0;i<2;i++) {
                    Part part=parts[i];
                    if(File.Exists(Split(i)) || File.Exists(Join(AppDomain.CurrentDomain.BaseDirectory,part.Name))) continue;
                    string file=Join(cache,part.Name+".part");
                    Plain(file);
                    free+=Math.Max(0,part.Length-(File.Exists(file)?new FileInfo(file).Length:0));
                }
                Need(new DriveInfo(Path.GetPathRoot(p.Dir)).AvailableFreeSpace>=free,T("安装盘可用空间不足，需要约 ","Free space required on the installation drive is about ")+Math.Ceiling(free/1e9)+" GB");
                for(int i=0;i<2;i++)paths[i]=File.Exists(Split(i))?Split(i):GetPart(cache,i);
                Assemble(paths,tmp);
            }
            CheckCancel();
            if(addPlayer||refresh)ExtractPlayer(p.Key,player);
            CheckCancel();
            Idle();
            string backup=tmp+".old";
            bool installedBank=false,installedPlayer=false,replacedBank=false;
            try {
                if(p.Mod)p.CheckMod();
                else {
                    p.CheckConfig();
                    Physical(p.Dir);Plain(p.Audio);Plain(p.Voice);
                }
                Need((!p.Mod || (File.Exists(p.Off)==disabled && File.Exists(p.Audio)==p.Active)) &&
                    File.Exists(existing)==(oldHash!=null) && (oldHash==null || File.GetLastWriteTimeUtc(existing)==lastWrite) &&
                    (!upgrade || Hash(existing)==oldHash),
                    T("安装文件已变化，请重新选择。","Installation changed. Select the launcher again."));
                CheckCancel();
                // Keep the previous bank until the last config and reader
                // checks succeed, including re-enabling a disabled old bank.
                if(upgrade){File.Replace(tmp,existing,backup);replacedBank=true;}
                else if(addBank){File.Move(tmp,p.Audio);installedBank=true;}
                if(addPlayer){File.Move(player,p.Voice);installedPlayer=true;}
                if(refresh){
                    Plain(p.Voice);
                    Need(Hash(p.Voice)==prior && File.ReadAllText(p.Config)==p.Raw,
                        T("安装期间播放器或配置已更改。","Player or configuration changed."));
                    File.Replace(player,p.Voice,player+".old");
                    try{p.Activate(true);}
                    catch{File.Replace(player+".old",p.Voice,null);throw;}
                    try{File.Delete(player+".old");}catch(IOException){}catch(UnauthorizedAccessException){}
                }else p.Activate(true);
            }catch{
                if(installedPlayer && File.Exists(p.Voice) && Hash(p.Voice)==VoiceBuild.Hash(p.Key))File.Move(p.Voice,player);
                if(installedBank && File.Exists(p.Audio) && Hash(p.Audio)==BankHash)File.Move(p.Audio,tmp);
                if(replacedBank && File.Exists(existing) && Hash(existing)==BankHash)File.Replace(backup,existing,null);
                throw;
            }
            if(replacedBank)try{File.Delete(backup);}catch(IOException){}catch(UnauthorizedAccessException){}
        }finally{
            File.Delete(tmp);
            if(player!=null)File.Delete(player);
        }
        if(addBank) {
            try {
                foreach(string path in paths)if(Eq(Path.GetDirectoryName(path),cache) && path.EndsWith(".part",StringComparison.Ordinal))File.Delete(path);
                if(Directory.GetFileSystemEntries(cache).Length==0) Directory.Delete(cache,false);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
    readonly TextBox launcher=new TextBox {ReadOnly=true};
    readonly Label status=new Label {AutoEllipsis=true};
    readonly Button browse=new Button(), enable=new Button(), restore=new Button(), pause=new Button();
    readonly ProgressBar bar=new ProgressBar();
    // A release can update just this program. Audio archives and the
    // character install are never accessed by the startup check.
    const string Feed="https://raw.githubusercontent.com/Elw1ngL0ve/GTA6-Tifa-Voice/main/TifaVoiceDownloader.update";
    const string Downloads="https://github.com/Elw1ngL0ve/GTA6-Tifa-Voice/releases/download/";
    static readonly Version Self=Assembly.GetExecutingAssembly().GetName().Version;
    readonly Label updates=new Label {AutoEllipsis=true,ForeColor=Color.FromArgb(60,93,95)};
    sealed class Release {
        public Version Version;
        public long Size;
        public string Digest, Tag;
    }
    static Release Signed(string manifest) {
        var lines=manifest.TrimEnd('\r','\n').Replace("\r\n","\n").Split('\n');
        if(lines.Length!=2 || lines[0].Length>160 || lines[1].Length!=512)throw new InvalidDataException();
        using(var verifier=new RSACryptoServiceProvider(new CspParameters(24))) {
            verifier.PersistKeyInCsp=false;
            verifier.FromXmlString(UpdateKey);
            if(!verifier.VerifyData(Encoding.ASCII.GetBytes(lines[0]),"SHA256",Convert.FromBase64String(lines[1])))
                throw new InvalidDataException();
        }
        var f=lines[0].Split('|');
        if(f.Length!=5 || f[0]!="TifaVoiceDownloader/1" || !Regex.IsMatch(f[2],@"\Av[0-9]+\.[0-9]+\.[0-9]+\z") ||
            !Regex.IsMatch(f[4],@"\A[0-9A-F]{64}\z"))throw new InvalidDataException();
        var release=new Release {Version=new Version(f[1]),Tag=f[2],Size=long.Parse(f[3],CultureInfo.InvariantCulture),Digest=f[4]};
        if(release.Version.Revision<0 || release.Size<1024 || release.Size>128L*1024*1024)throw new InvalidDataException();
        return release;
    }
    static void Fetch(string url,Stream dest,long limit) {
        var req=(HttpWebRequest)WebRequest.Create(url);
        req.UserAgent="TifaVoiceDownloader/"+Self;
        req.Timeout=req.ReadWriteTimeout=limit<8192?5500:30000;
        req.MaximumAutomaticRedirections=5;
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using(var res=(HttpWebResponse)req.GetResponse()) {
            if(res.StatusCode!=HttpStatusCode.OK || res.ResponseUri.Scheme!=Uri.UriSchemeHttps ||
                res.ContentLength>limit)throw new InvalidDataException();
            using(var input=res.GetResponseStream()) {
                var buf=new byte[65536];
                int n;
                while((n=input.Read(buf,0,buf.Length))>0) {
                    if(n>limit-dest.Position)throw new InvalidDataException();
                    dest.Write(buf,0,n);
                }
            }
        }
    }
    static Release Latest() {
        using(var data=new MemoryStream()){
            Fetch(Feed,data,4096);
            return Signed(Encoding.ASCII.GetString(data.ToArray()));
        }
    }
    static void ValidateUpdate(string path, Release release){
        Plain(path);
        if(new FileInfo(path).Length!=release.Size || Hash(path)!=release.Digest)
            throw new InvalidDataException();
        var id=AssemblyName.GetAssemblyName(path);
        if(id.Name!=Assembly.GetExecutingAssembly().GetName().Name || id.Version!=release.Version)
            throw new InvalidDataException();
    }
    static void RemovePrevious(string app) {
        // Only our own old image with its full digest in the name.
        try {
            string dir=Path.GetDirectoryName(app), prefix=Path.GetFileName(app)+".tifa-previous-";
            foreach(var file in Directory.GetFiles(dir,prefix+"*.tmp")){
                var name=Path.GetFileName(file);
                if(!name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase) || name.Length!=prefix.Length+68)continue;
                Plain(file);
                if(new FileInfo(file).Length>128L*1024*1024 || Hash(file)!=name.Substring(prefix.Length,64))continue;
                var id=AssemblyName.GetAssemblyName(file);
                if(id.Name==Assembly.GetExecutingAssembly().GetName().Name && id.Version<Self)File.Delete(file);
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(BadImageFormatException){}
    }
    static void InstallUpdate(Release release) {
        string app=Application.ExecutablePath, stage=app+"."+Guid.NewGuid().ToString("N")+".tmp";
        Plain(app);Plain(stage);
        string current=Hash(app);
        if(AssemblyName.GetAssemblyName(app).Version!=Self)return;
        string backup=app+".tifa-previous-"+current+".tmp";
        Plain(backup);
        if(File.Exists(backup))throw new IOException();
        using(var data=new MemoryStream((int)release.Size)) {
            Fetch(Downloads+release.Tag+"/TifaVoiceDownloader.exe",data,release.Size);
            if(data.Length!=release.Size)throw new InvalidDataException();
            bool owned=false;
            var thread=Thread.CurrentThread;
            bool background=thread.IsBackground;
            try {
                // Keep just the short file transaction alive if the form closes.
                thread.IsBackground=false;
                using(var dest=new FileStream(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    owned=true;
                    data.WriteTo(dest);
                    dest.Flush(true);
                }
                ValidateUpdate(stage,release);
                if(Hash(app)!=current)throw new IOException();
                // Windows may allow renaming but not replacing a running image.
                // Keep the original next to it until the new file is in place.
                try { File.Replace(stage,app,backup); }
                catch(Exception e) {
                    if(!(e is IOException || e is UnauthorizedAccessException))throw;
                    if(File.Exists(backup) || !File.Exists(app) || !File.Exists(stage))throw;
                    File.Move(app,backup);
                    try {File.Move(stage,app);}
                    catch {if(!File.Exists(app))File.Move(backup,app);throw;}
                }
                try {File.Delete(backup);}catch(IOException){}catch(UnauthorizedAccessException){}
            } finally {
                thread.IsBackground=background;
                if(owned && File.Exists(stage))File.Delete(stage);
            }
        }
    }
    async void CheckOnline() {
        updates.Text=T("正在检查下载器更新…","Checking for downloader updates…");
        try {
            var release=await Task.Run(delegate{RemovePrevious(Application.ExecutablePath);return Latest();});
            if(IsDisposed || Disposing)return;
            if(release.Version<=Self){
                updates.Text=T("没有更新的签名版本。当前下载器 ","No newer signed update. Current downloader ")+Self;
                return;
            }
            updates.Text=T("正在更新下载器，语音文件保持不变…","Updating the downloader. Audio files stay in place.");
            await Task.Run(delegate{InstallUpdate(release);});
            if(!IsDisposed)updates.Text=T("下载器已更新，下次打开生效  ","Downloader updated for next launch  ")+release.Version;
        } catch(Exception) {
            if(!IsDisposed)updates.Text=T("本次未能在线更新，仍可使用当前下载器。","Update unavailable. You can keep using this version.");
        }
    }
    bool busy;
    void Place(Control c,int x,int y,int w,int h,string label) {
        c.SetBounds(x,y,w,h);
        c.Text=label;
        Controls.Add(c);
    }
    void Style(Button b,bool primary) {
        b.FlatStyle=FlatStyle.Flat;
        b.FlatAppearance.BorderColor=primary?Color.FromArgb(25,94,86):Color.FromArgb(196,208,210);
        b.BackColor=primary?Color.FromArgb(25,94,86):Color.White;
        b.ForeColor=primary?Color.White:ForeColor;
        b.Cursor=Cursors.Hand;
    }
    VoiceDownloader() {
        Text=Title+T(" · 下载器 "," · Downloader ")+Self;
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(630,419);
        Font=new Font(Chinese?"Microsoft YaHei UI":"Segoe UI",10);
        ForeColor=Color.FromArgb(30,48,55);
        BackColor=Color.White;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        Place(new Label {Font=new Font(Font.FontFamily,17,FontStyle.Bold)},24,19,586,40,T("蒂法英文语音 · 角色 Mod 与独立安装","Tifa English Voice · Mod or Standalone"));
        Place(new Label(),26,65,576,48,T("选择平时使用的 VODKA 启动器。下载器会自动检查语音格式兼容性，无需核对蒂法版本。原版 VODKA 也能单独换语音。","Choose your VODKA launcher. Voice support is detected automatically for any Tifa version. Standard VODKA supports voice-only mode."));
        Place(launcher,26,123,454,32,"");
        Place(browse,486,119,118,34,T("选择启动器","Browse…"));
        Place(new Label{ForeColor=Color.FromArgb(67,94,96)},26,168,580,52,
            T("首次下载约 3.46 GB，请预留 7.1 GB。已下载两个 ZIP 时，将它们放在本程序旁即可离线安装。切回原声会保留语音文件。","First download is 3.46 GB. Allow 7.1 GB free, or put both ZIPs beside this app for offline installation. Restoring original audio keeps the bank."));
        Place(bar,26,227,578,13,"");
        Place(status,26,253,580,53,T("退出游戏和启动器后，选择 vodka-launcher.exe 或 TifaBridge.exe。","Close the game and launcher. Choose vodka-launcher.exe or TifaBridge.exe."));
        Place(enable,26,318,227,43,T("下载并启用英文语音","Download and enable"));
        Place(restore,265,318,184,43,T("切回原声","Restore original"));
        Place(pause,461,318,143,43,T("暂停","Pause"));
        Place(updates,26,372,578,35,"");
        Shown+=delegate{CheckOnline();};
        Style(browse,false);Style(enable,true);Style(restore,false);Style(pause,false);
        browse.Click+=delegate{
            using(var dialog=new OpenFileDialog()){
                dialog.Filter="VODKA / Tifa|vodka-launcher.exe;TifaBridge.exe|EXE|*.exe";
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                launcher.Text=dialog.FileName;
                status.Text=T("点击下方按钮，确认窗口会显示将要使用的语音目录。","Choose an action below. Confirm the voice folder in the next window.");
                bar.Value=0;
                Busy(false);
            }
        };
        enable.Click+=delegate{Run(false);};
        restore.Click+=delegate{Run(true);};
        pause.Click+=delegate{Cancel();};
        FormClosing+=delegate(object sender,FormClosingEventArgs e){if(busy){e.Cancel=true;Cancel();}};
        Busy(false);
    }
    void Cancel(){
        stop=true;
        pause.Enabled=false;
        status.Text=T("正在停止，已下载的数据会保留。","Stopping. Downloads will be kept.");
        var req=pending;
        if(req!=null)req.Abort();
    }
    void Busy(bool active){
        busy=active;
        browse.Enabled=!active;
        enable.Enabled=restore.Enabled=!active && launcher.Text.Length>0;
        pause.Enabled=active;
    }
    async void Run(bool original) {
        if(busy)return;
        stop=false;
        Busy(true);
        bar.Value=0;
        try {
            Idle();
            string selected=launcher.Text;
            status.Text=T("检查启动器和语音支持情况…","Checking the launcher and voice support…");
            var p=await Task.Run(delegate{return new Profile(selected,original);});
            CheckCancel();
            if(original && !p.Active){status.Text=T("当前已使用原声。","Original audio is already active.");return;}
            string message=p.Mod?(original?
                T("切回原声并保留蒂法语音？角色 Mod 保持启用。","Restore the original voice and keep Tifa Mod enabled?"):
                T("已识别蒂法角色 Mod。启用英文语音？已有 1.0.2 会直接复用，缺少时将下载完整包。","Tifa Mod detected. Enable English voice? The existing 1.0.2 bank will be reused or downloaded if missing.")):
                original?T("切回原版播放器并保留下载的语音？","Restore the original player and keep the downloaded voice bank?"):
                T("下载并启用独立语音？原版 vodka.exe 将保留。","Download and enable English voice? The original vodka.exe will be kept.");
            if(p.Mod) {
                string format=p.BankFormat();
                string state=format=="none"?T("尚未安装","Not installed"):format=="unknown"?T("其他格式","Other format"):format;
                if(format!="none")state+=p.Active?T("（已启用）"," (enabled)"):T("（已停用）"," (disabled)");
                string support=original?"":T("支持 ID05 语音  ·  ","ID05 supported  ·  ");
                message=support+T("当前语音 ","Current voice ")+state+"\r\n\r\n"+message;
            }
            if(MessageBox.Show(this,message+"\r\n\r\n"+p.Dir,Title,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK){
                status.Text=T("已取消。","Canceled.");
                return;
            }
            await Task.Run(delegate{
                bool owned;
                using(var gate=new Mutex(true,@"Local\VODKA_Tifa_V31_Files",out owned)) {
                    Need(owned,T("请先关闭其他安装程序。","Close other installers first."));
                    try {
                        if(original){
                            if(p.Mod) {
                                string digest=Hash(p.Audio);
                                Need(digest==BankHash || PreviousBank(digest),T("无法确认语音版本，保留原文件。","Unknown bank, existing file preserved."));
                            }
                            CheckCancel();
                            p.Activate(false);
                        }
                        else Install(p);
                    }finally{gate.ReleaseMutex();}
                }
            });
            bar.Value=100;
            status.Text=original?T("已切回原声。再次启用可复用本地语音。","Original audio restored. You can reuse the saved voice bank."):
                T("已启用。请用原启动器进入游戏，选择英文配音和默认 libopus。","Enabled. Use the original launcher, English dialogue and default libopus.");
        }catch(Exception e) {
            if(stop || e is OperationCanceledException)status.Text=T("已暂停。再次点击下载可续传。","Paused. Select Download to resume.");
            else {
                status.Text=T("操作未完成。请解决提示的问题后重试。","The operation did not finish. Correct the problem and try again.");
                MessageBox.Show(this,e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }finally{Busy(false);}
    }
    static int ProbeResult(int code,object value) {
        byte[] line=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(value)+"\n");
        using(var output=Console.OpenStandardOutput())output.Write(line,0,line.Length);
        return code;
    }
    [STAThread] static int Main(string[] args) {
        // Read-only diagnostics. Never open the form, check for updates, start
        // a player, touch the cache or change a configuration in this mode.
        if(args.Length!=0) {
            if(args.Length!=2 || !Eq(args[0],"--probe"))
                return ProbeResult(2,new {ok=false,error="Usage: TifaVoiceDownloader.exe --probe <launcher.exe>"});
            try {
                var p=new Profile(args[1],false);
                return ProbeResult(0,new {ok=true,mode=p.Mod?"mod":"standalone",reader="ID05",bank=p.BankFormat(),active=p.Active});
            }catch(Exception e) {
                return ProbeResult(1,new {ok=false,error=e.Message});
            }
        }
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new VoiceDownloader());
        return 0;
    }
}
