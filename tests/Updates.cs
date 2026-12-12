using System;
using System.IO;
using System.Net;
using System.Security.Cryptography;

namespace Quota {
internal static class UpdateTests {
    static void Check(bool valid){if(!valid)throw new Exception("Update check failed");}
    static void Reject(Action action){
        try{action();throw new Exception("Unsafe release accepted");}catch(InvalidDataException){}
    }
    public static void Main(string[] args){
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
