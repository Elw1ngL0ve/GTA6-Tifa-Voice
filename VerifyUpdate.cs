// SPDX-License-Identifier: GPL-3.0-or-later
// Use with local trusted downloader binaries and an existing signed manifest.
// Does not fetch a file, start a player or invoke the self-update transaction.
using System;
using System.Reflection;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
class VerifyUpdate {
    static int count=0;
    static void Assert(bool x) { if(!x)throw new Exception("Failure #"+count); count++; }
    static void Refuses(Action f) {
        try { f(); }
        catch(TargetInvocationException e) {
            if(e.InnerException is InvalidDataException || e.InnerException is InvalidOperationException) {count++;return;}
            throw;
        }
        throw new Exception("Accepted invalid input #"+count);
    }
    static void CheckRestore(Type downloader, string root) {
        var profile=downloader.GetNestedType("Profile",BindingFlags.NonPublic);
        var ctor=profile.GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,new[]{typeof(string),typeof(bool)},null);
        var folder=Directory.CreateDirectory(Path.Combine(root,"menu")).FullName;
        var launch=Path.Combine(folder,"vodka-launcher.exe");
        var other=Path.Combine(folder,"unrelated.exe");
        var original=Path.Combine(folder,"vodka.exe");
        var voice=Path.Combine(folder,"vodka-voice.exe");
        var config=Path.Combine(folder,"launcher-config.json");
        foreach(string key in new[]{launch,other,original,voice}) File.WriteAllText(key,"mock");
        string raw=new JavaScriptSerializer().Serialize(new{paths=new{larpExe=voice}});
        File.WriteAllText(config,raw);
        Refuses(delegate{ctor.Invoke(new object[]{other,true});});
        Assert(ctor.Invoke(new object[]{launch,true})!=null);
        Assert(File.ReadAllText(config)==raw);
    }
    static int Main(string[] args) {
        if(args.Length!=3)return 2;
        string text=File.ReadAllText(args[2],Encoding.ASCII);
        int split=text.IndexOf('|');
        string tampered=text.Substring(0,split+1)+"9"+text.Substring(split+2);
        var work=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),"tifa-voice-"+Guid.NewGuid().ToString("N")));
        try{
            for(int j=0;j<2;j++){
                var a=Assembly.Load(File.ReadAllBytes(args[j]));
                Assert(a.GetName().Name=="TifaVoiceDownloader");
                var downloader=a.GetType("VoiceDownloader",true);
                const BindingFlags flags=BindingFlags.NonPublic|BindingFlags.Static;
                var signed=downloader.GetMethod("Signed",flags);
                var validate=downloader.GetMethod("ValidateUpdate",flags);
                var release=signed.Invoke(null,new object[]{text});
                validate.Invoke(null,new object[]{args[0],release});
                Refuses(delegate{signed.Invoke(null,new object[]{tampered});});
                Refuses(delegate{validate.Invoke(null,new object[]{args[1],release});});
                Refuses(delegate{signed.Invoke(null,new object[]{text.Split('\n')[0]});});
                if(j==1)CheckRestore(downloader,work.FullName);
                Console.WriteLine("PASS signed feed, digest, mismatch and tamper checks on "+a.GetName().Version);
            }
        }finally{work.Delete(true);}
        Console.WriteLine("PASS "+count+" checks");
        return 0;
    }
}
