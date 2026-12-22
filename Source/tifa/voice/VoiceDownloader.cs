// SPDX-License-Identifier: GPL-3.0-or-later
// Voice-only installation for a standard VODKA launcher and an unmodified character.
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

[assembly: AssemblyTitle("Tifa English Voice • Standalone")]
[assembly: AssemblyVersion("1.0.2.0")]
[assembly: AssemblyFileVersion("1.0.2.0")]

internal sealed class VoiceDownloader : Form {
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
        throw new InvalidDataException(T("无法识别此 VODKA 版本。请选择原版 0.8.1、0.9.0-rc.4 或 0.9.0。","Choose a supported VODKA 0.8.1, 0.9.0-rc.4 or 0.9.0 build.")+"\n"+path);
    }
    static readonly Regex Engine=new Regex(@"(""larpExe""\s*:\s*)(""(?:\\.|[^""\\])*"")");
    static string Current(string raw) {
        var json=new JavaScriptSerializer();
        var doc=json.Deserialize<Dictionary<string,object>>(raw);
        object paths,host;
        Need(doc.TryGetValue("paths",out paths) && paths is Dictionary<string,object>,T("启动器路径配置不完整。","Launcher paths are missing."));
        Need(((Dictionary<string,object>)paths).TryGetValue("larpExe",out host) && host is string && Path.IsPathRooted((string)host),
             T("请先在 VODKA 里选好原版 vodka.exe，再退出启动器。","Configure the original vodka.exe in VODKA, then close the launcher."));
        return Path.GetFullPath((string)host);
    }
    sealed class Profile {
        internal string Config,Raw,Dir,Original,Voice,Audio,Key;
        internal bool Active;
        internal Profile(string launcher,bool restore) {
            Need(Eq(Path.GetFileName(launcher),"vodka-launcher.exe"),T("请选择 vodka-launcher.exe。","Select vodka-launcher.exe."));
            string folder=Path.GetDirectoryName(launcher);
            Config=Join(folder,"launcher-config.json");
            if(!File.Exists(Config) && !File.Exists(Join(folder,"vodka-portable.txt")))
                Config=Join(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"app.skuza.vodka\launcher-config.json");
            Plain(Config);
            Need(File.Exists(Config) && new FileInfo(Config).Length<2097152,T("请先运行原版 VODKA，配置游戏并退出。","Configure the standard VODKA launcher first, then close it."));
            Raw=File.ReadAllText(Config,new UTF8Encoding(false,true));
            string current=Current(Raw);
            Dir=Path.GetDirectoryName(current);
            Plain(Dir);
            Original=Join(Dir,"vodka.exe");
            Voice=Join(Dir,Player);
            Audio=Join(Dir,Bank);
            Active=Eq(current,Voice);
            Need((Active||Eq(current,Original)) && !Eq(Path.GetFileName(Dir),"TifaMod"),
                T("此入口已配置其他模组。请选择使用原版 vodka.exe 的 VODKA 启动器。","This launcher uses a modded player. Choose a standard VODKA launcher pointing to vodka.exe."));
            Plain(Voice); Plain(Audio); Plain(Original);
            Need(File.Exists(Original),T("没有找到原版 vodka.exe。","Original vodka.exe not found."));
            if(restore)return;
            string menu=Branch(launcher,true),core=Branch(Original,false);
            Need(menu==core,T("启动器和原版核心的版本不配套。","Launcher and player versions do not match."));
            Key=core;
            Need(!File.Exists(Join(Dir,"TifaEN.off")),T("已存在 TifaEN.off。请先恢复或移走已停用的语音文件。","Move or restore the existing TifaEN.off file first."));
        }
        internal void Activate(bool voice) {
            Idle();
            Need(File.ReadAllText(Config)==Raw,T("下载期间配置发生变化，请重新选择启动器。","The config changed during download. Select the launcher again."));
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
    void Assemble(string[] packages,string dest) {
        using(var f=File.Open(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
            for(int i=0;i<2;i++)using(var zip=ZipFile.OpenRead(packages[i])) {
                var entry=zip.GetEntry(Bank+(i==0?".001":".002"));
                long left=i==0?BankBytes/2:BankBytes-BankBytes/2;
                Need(entry!=null && entry.Length==left,T("缺少语音数据。","Missing voice data."));
                using(var stream=entry.Open()) {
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
    void Install(Profile p) {
        bool addBank=!File.Exists(p.Audio), addPlayer=!File.Exists(p.Voice);
        Progress(T("检查安装目录…","Checking the selected installation…"),0);
        if(!addBank) Need(new FileInfo(p.Audio).Length==BankBytes && Hash(p.Audio)==BankHash,
            T("目录中已有其他版本的语音，已保留原文件。","Another voice bank already exists and was left unchanged.")+"\n"+p.Audio);
        if(!addPlayer)Need(Hash(p.Voice)==VoiceBuild.Hash(p.Key),
            T("已有其他播放器，已保留原文件。","An existing player was left unchanged.")+"\n"+p.Voice);
        string cache=Join(p.Dir,".TifaVoice-102");
        string suffix="."+Guid.NewGuid().ToString("N")+".tmp";
        string tmp=p.Audio+suffix,player=p.Voice+suffix;
        var paths=new string[2];
        try {
            if(addBank) {
                Plain(cache);
                long free=BankBytes+140000000L;
                Directory.CreateDirectory(cache);
                for(int i=0;i<2;i++) {
                    Part part=parts[i];
                    if(File.Exists(Join(AppDomain.CurrentDomain.BaseDirectory,part.Name))) continue;
                    string file=Join(cache,part.Name+".part");
                    Plain(file);
                    free+=Math.Max(0,part.Length-(File.Exists(file)?new FileInfo(file).Length:0));
                }
                Need(new DriveInfo(Path.GetPathRoot(p.Dir)).AvailableFreeSpace>=free,T("安装盘可用空间不足，需要约 ","Free space required on the installation drive is about ")+Math.Ceiling(free/1e9)+" GB");
                for(int i=0;i<2;i++)paths[i]=GetPart(cache,i);
                Assemble(paths,tmp);
            }
            CheckCancel();
            if(addPlayer)ExtractPlayer(p.Key,player);
            CheckCancel();
            Idle();
            bool installedBank=false,installedPlayer=false;
            try {
                if(addBank){File.Move(tmp,p.Audio);installedBank=true;}
                if(addPlayer){File.Move(player,p.Voice);installedPlayer=true;}
                p.Activate(true);
            }catch{
                if(installedPlayer)File.Move(p.Voice,player);
                if(installedBank)File.Move(p.Audio,tmp);
                throw;
            }
        }finally{
            File.Delete(tmp);
            File.Delete(player);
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
        Text=Title;
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        ClientSize=new Size(630,388);
        Font=new Font(Chinese?"Microsoft YaHei UI":"Segoe UI",10);
        ForeColor=Color.FromArgb(30,48,55);
        BackColor=Color.White;
        FormBorderStyle=FormBorderStyle.FixedSingle;
        MaximizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        Place(new Label {Font=new Font(Font.FontFamily,17,FontStyle.Bold)},24,19,586,40,T("蒂法英文语音 · 独立版","Tifa English Voice · Standalone"));
        Place(new Label(),26,65,576,48,T("只替换露西亚的英文语音，保留原角色外观。支持原版 VODKA 0.8.1、0.9.0-rc.4 和 0.9.0。","Change Lucia’s English voice and keep the original character. Supports standard VODKA 0.8.1, 0.9.0-rc.4 and 0.9.0."));
        Place(launcher,26,123,454,32,"");
        Place(browse,486,119,118,34,T("选择启动器","Browse…"));
        Place(new Label{ForeColor=Color.FromArgb(67,94,96)},26,168,580,52,
            T("首次下载约 3.46 GB，请预留 7.1 GB。已下载两个 ZIP 时，将它们放在本程序旁即可离线安装。切回原声会保留语音文件。","First download is 3.46 GB. Allow 7.1 GB free, or put both ZIPs beside this app for offline installation. Restoring original audio keeps the bank."));
        Place(bar,26,227,578,13,"");
        Place(status,26,253,580,53,T("退出游戏和启动器后，选择原版 vodka-launcher.exe。","Close the game and launcher, then select the original vodka-launcher.exe."));
        Place(enable,26,318,227,43,T("下载并启用英文语音","Download and enable"));
        Place(restore,265,318,184,43,T("切回原声","Restore original"));
        Place(pause,461,318,143,43,T("暂停","Pause"));
        Style(browse,false);Style(enable,true);Style(restore,false);Style(pause,false);
        browse.Click+=delegate{
            using(var dialog=new OpenFileDialog()){
                dialog.Filter="VODKA|vodka-launcher.exe";
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                launcher.Text=dialog.FileName;
                status.Text=T("安装时将自动匹配播放器，不改动原版 vodka.exe。","The matching voice player will be installed alongside vodka.exe.");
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
            var p=new Profile(launcher.Text,original);
            if(original && !p.Active){status.Text=T("当前已使用原版播放器。","Already using the original player.");return;}
            string message=original?T("切回原版播放器并保留下载的语音？","Restore the original player and keep the downloaded voice bank?"):
                T("下载并启用独立语音？原版 vodka.exe 将保留。","Download and enable English voice? The original vodka.exe will be kept.");
            if(MessageBox.Show(this,message+"\r\n\r\n"+p.Dir,Title,MessageBoxButtons.OKCancel,MessageBoxIcon.Question)!=DialogResult.OK)return;
            await Task.Run(delegate{
                bool owned;
                using(var gate=new Mutex(true,@"Local\VODKA_Tifa_V31_Files",out owned)) {
                    Need(owned,T("请先关闭其他安装程序。","Close other installers first."));
                    try {
                        if(original)p.Activate(false);
                        else Install(p);
                    }finally{gate.ReleaseMutex();}
                }
            });
            bar.Value=100;
            status.Text=original?T("已切回原声。再次启用可复用本地语音。","Original player restored. You can reuse the saved voice bank."):
                T("已启用。请用原启动器进入游戏，选择英文配音和默认 libopus。","Enabled. Use the original launcher, English dialogue and default libopus.");
        }catch(Exception e) {
            if(stop || e is OperationCanceledException)status.Text=T("已暂停。再次点击下载可续传。","Paused. Select Download to resume.");
            else {
                status.Text=T("操作未完成。请解决提示的问题后重试。","The operation did not finish. Correct the problem and try again.");
                MessageBox.Show(this,e.Message,Title,MessageBoxButtons.OK,MessageBoxIcon.Warning);
            }
        }finally{Busy(false);}
    }
    [STAThread] static void Main() {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new VoiceDownloader());
    }
}
