using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;

namespace Quota {
internal static class UpdateTests {
    static void Check(bool valid,[System.Runtime.CompilerServices.CallerLineNumber]int line=0){
        if(!valid)throw new Exception("Update check failed at "+line);
    }
    static void Reject(Action action){
        try{action();throw new Exception("Unsafe release accepted");}catch(InvalidDataException){}
    }
    static void TestPrune(string installer){
        var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"cache-test-"+Guid.NewGuid().ToString("N"));
        var folder=Path.Combine(root,"Updates");
        var subfolder=Path.Combine(folder,"keep");
        Directory.CreateDirectory(subfolder);
        string Cached(string dir)=>Path.Combine(dir,"Qrow-"+Guid.NewGuid().ToString("N")+".exe");
        string stale=Cached(folder),locked=Cached(folder),fresh=Cached(folder),foreign=Cached(folder),otherApp=Cached(folder);
        string named=Path.Combine(folder,"Qrow-Setup.exe"),nested=Cached(subfolder),outside=Cached(root);
        try{
            foreach(string copy in new[]{stale,locked,fresh,named,nested,outside})File.Copy(installer,copy);
            File.Copy(typeof(UpdateTests).Assembly.Location,otherApp);
            File.WriteAllText(foreign,"not a setup file");
            foreach(string path in new[]{stale,locked,foreign,otherApp,named,nested,outside})
                File.SetLastWriteTimeUtc(path,DateTime.UtcNow.AddMinutes(-5));
            File.SetLastWriteTimeUtc(fresh,DateTime.UtcNow);
            // A scanner can hold a newly copied executable even after our
            // writer closes. Exercise the same safe retry as the next sweep.
            void Sweep(string expectedRemoved){
                for(int i=0;i<20;i++){
                    Updates.PruneDownloads(root);
                    if(!File.Exists(expectedRemoved))return;
                    System.Threading.Thread.Sleep(50);
                }
            }
            using(var hold=File.Open(locked,FileMode.Open,FileAccess.Read,FileShare.None)){
                Sweep(stale);
                Check(!File.Exists(stale)&&File.Exists(locked));
            }
            Sweep(locked);
            Check(!File.Exists(locked));
            foreach(string kept in new[]{fresh,foreign,otherApp,named,nested,outside})Check(File.Exists(kept));
        }finally{
            foreach(string path in new[]{stale,locked,fresh,foreign,otherApp,named,nested,outside})File.Delete(path);
            Directory.Delete(subfolder);Directory.Delete(folder);Directory.Delete(root);
        }
        Console.WriteLine("Update cache PASS: old installer, lock and retry, fresh download, foreign files and nested paths");
    }
    public static void Main(string[] args){
        try{Run(args);}catch(Exception ex){
            Console.Error.WriteLine(ex.GetType().Name+" "+ex.HResult);
            if(ex.GetType()==typeof(Exception))Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine(new System.Diagnostics.StackTrace(ex,false).GetFrame(0)?.GetMethod()?.Name);
            Environment.ExitCode=1;
        }
    }
    static void Run(string[] args){
        var v=new Version(1,0,0,0);
        Check(Updates.ParseTag("v1.0")==v&&Updates.ParseTag("1.0.10")>Updates.ParseTag("1.0.2"));
        Check(Updates.ParseTag("v1.0.1-beta")==null&&Updates.ParseTag("../bad")==null);
        string file="dist/Qrow-Setup.exe";
        string hash;
        using(var sha=SHA256.Create())using(var s=File.OpenRead(file))hash=BitConverter.ToString(sha.ComputeHash(s)).Replace("-","");
        string tag="v"+Updates.Display;
        string json=Readers.Json(new{tag_name=tag,body="Updates",prerelease=false,draft=false,assets=new[]{
            new{name="Qrow-Setup.exe",state="uploaded",digest="sha256:"+hash,size=new FileInfo(file).Length,browser_download_url=Updates.DownloadBase+tag+"/Qrow-Setup.exe"}
        }});
        Check(Updates.Parse(json,Updates.Current)==null);
        var older=new Version(0,9,0,0);
        var info=Updates.Parse(json,older);
        Check(info.Notes=="Updates");
        using(var s=File.OpenRead(file))Updates.Verify(info,s);
        Updates.VerifyInstaller(info,file);
        TestPrune(file);
        Reject(()=>Updates.Parse(json.Replace("false","true"),older));
        Reject(()=>Updates.Parse(json.Replace("github.com","example.invalid"),older));
        Reject(()=>Updates.Parse(json.Replace("sha256:",""),older));
        var bytes=File.ReadAllBytes(file);bytes[0]^=1;
        using(var bad=new MemoryStream(bytes))Reject(()=>Updates.Verify(info,bad));
        Check(!Updates.TrustedRedirect(new Uri("https://release-assets.githubusercontent.com.example.invalid/")));
        Check(!Updates.TrustedRedirect(new Uri("http://release-assets.githubusercontent.com/")));
        Check(Updates.TrustedRedirect(new Uri("https://release-assets.githubusercontent.com/")));
        Console.WriteLine("Update PASS: stable version, release origin, redirect restrictions, hash and installer metadata");
        if(Array.IndexOf(args,"--online")>=0){
            try{var release=Updates.Check().GetAwaiter().GetResult();Console.WriteLine(release==null?"Current":"Valid release");}
            catch(WebException ex)when((ex.Response as HttpWebResponse)?.StatusCode==HttpStatusCode.NotFound){Console.WriteLine("GitHub latest: no stable release (404)");}
            catch(Exception ex){for(Exception e=ex;e!=null;e=e.InnerException)Console.WriteLine(e.GetType().Name+" "+e.Message);Environment.ExitCode=4;}
        }
    }
}
}
