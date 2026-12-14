using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Reflection;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Quota {
internal sealed class ReleaseInfo {
    internal string Tag, Notes, Digest,Proof;
    internal long Size;
    internal string Url=>Updates.DownloadBase+Tag+"/Qrow-Setup.exe";
    internal string SignedText=>"Qrow/update/1/"+Tag+"/"+Size.ToString(CultureInfo.InvariantCulture)+"/"+Digest.ToUpperInvariant();
    internal string Record=>Tag+"|"+Size.ToString(CultureInfo.InvariantCulture)+"|"+Digest+"|"+Proof;
}
internal static class Updates {
    const string Latest="https://api.github.com/repos/Yolotd/Qrow/releases/latest";
    internal const string DownloadBase="https://github.com/Yolotd/Qrow/releases/download/";
    internal static readonly Version Current=typeof(Updates).Assembly.GetName().Version;
    internal static string Display=>Current.ToString(Current.Revision>0?4:Current.Build>0?3:2);
    const int MaxInstaller=64*1024*1024;
    const int MaxResponse=512*1024;
    internal static Version ParseTag(string tag){
        if(tag==null||!Regex.IsMatch(tag,@"\A[vV]?(?:0|[1-9][0-9]{0,4})(?:\.(?:0|[1-9][0-9]{0,4})){1,3}\z"))return null;
        var n=tag.TrimStart('v','V').Split('.').Select(x=>int.Parse(x,CultureInfo.InvariantCulture)).ToList();
        if(n.Any(x=>x>65534))return null;
        while(n.Count<4)n.Add(0);
        return new Version(n[0],n[1],n[2],n[3]);
    }
    // Deserialize only the fields used here. Release prose is rendered as plain text.
    public sealed class Asset {
        public string name{get;set;} public string state{get;set;}
        public string digest{get;set;} public string browser_download_url{get;set;}
        public long size{get;set;}
    }
    public sealed class Release {
        public string tag_name{get;set;} public string body{get;set;}
        public bool? draft{get;set;} public bool? prerelease{get;set;}
        public Asset[] assets{get;set;}
    }
    internal static ReleaseInfo Parse(string json,Version current){
        var release=new JavaScriptSerializer{MaxJsonLength=MaxResponse,RecursionLimit=18}.Deserialize<Release>(json);
        if(release==null||release.draft!=false||release.prerelease!=false)throw new InvalidDataException();
        var version=ParseTag(release.tag_name);
        if(version==null)throw new InvalidDataException();
        if(version<=current)return null;
        var result=new ReleaseInfo{Tag=release.tag_name};
        var a=release.assets?.SingleOrDefault(x=>x!=null&&x.name=="Qrow-Setup.exe");
        if(a==null||a.state!="uploaded"||a.size<1||a.size>MaxInstaller||a.browser_download_url!=result.Url||
            !Regex.IsMatch(a.digest??"",@"\Asha256:[a-fA-F0-9]{64}\z"))throw new InvalidDataException();
        result.Size=a.size;result.Digest=a.digest.Substring(7);
        var proof=Regex.Match(release.body??"",@"<!-- Qrow-Update ([A-Za-z0-9_-]{86}) -->");
        if(proof.Success){
            result.Proof=proof.Groups[1].Value;
            release.body=release.body.Replace(proof.Value,"");
        }
        string notes=Regex.Replace(release.body??"",@"[\x00-\x08\x0B-\x1F\u202A-\u202E\u2066-\u2069]","").Trim();
        result.Notes=notes.Length>3000?notes.Substring(0,3000)+"…":notes;
        return result;
    }
    internal static ReleaseInfo Restore(string record,byte[] key=null){
        var a=(record??"").Split('|');
        if(a.Length!=4||ParseTag(a[0])==null||ParseTag(a[0])<=Current||
           !long.TryParse(a[1],NumberStyles.None,CultureInfo.InvariantCulture,out var size)||size<1||size>MaxInstaller||
           !Regex.IsMatch(a[2],@"\A[0-9a-fA-F]{64}\z"))return null;
        var info=new ReleaseInfo{Tag=a[0],Size=size,Digest=a[2],Proof=a[3],Notes=""};
        return Authority.Verify(info.SignedText,info.Proof,key)?info:null;
    }
    internal static bool TrustedRedirect(Uri url){
        return url!=null&&url.IsAbsoluteUri&&url.Scheme==Uri.UriSchemeHttps&&url.IsDefaultPort&&url.UserInfo==""&&
            (url.Host=="release-assets.githubusercontent.com"||url.Host=="objects.githubusercontent.com");
    }
    static async Task<byte[]> Fetch(string url,int expected,CancellationToken token){
        var target=new Uri(url);
        for(int step=0;step<3;step++){
            var req=(HttpWebRequest)WebRequest.Create(target);
            req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;req.CookieContainer=null;
            req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            req.UserAgent="Qrow-Update";req.Accept=expected==0?"application/vnd.github+json":"application/octet-stream";
            using(token.Register(req.Abort))
            using(var response=(HttpWebResponse)await req.GetResponseAsync().ConfigureAwait(false)){
                if(expected!=0&&((int)response.StatusCode==302||(int)response.StatusCode==307)){
                    if(!Uri.TryCreate(response.Headers["Location"],UriKind.Absolute,out target)||!TrustedRedirect(target))
                        throw new InvalidDataException();
                    continue;
                }
                int limit=expected==0?MaxResponse:expected;
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>limit)throw new InvalidDataException();
                using(var input=response.GetResponseStream())
                using(var buffer=new MemoryStream()){
                    byte[] block=new byte[65536];
                    int n;
                    while((n=await input.ReadAsync(block,0,block.Length,token).ConfigureAwait(false))!=0){
                        if(buffer.Length+n>limit)throw new InvalidDataException();
                        buffer.Write(block,0,n);
                    }
                    return buffer.ToArray();
                }
            }
        }
        throw new InvalidDataException();
    }
    internal static async Task<ReleaseInfo> Check(){
        using(var cts=new CancellationTokenSource(TimeSpan.FromSeconds(15))){
            var bytes=await Fetch(Latest,0,cts.Token).ConfigureAwait(false);
            var result=Parse(new UTF8Encoding(false,true).GetString(bytes),Current);
            if(result!=null&&Restore(result.Record)==null)throw new InvalidDataException();
            return result;
        }
    }
    internal static void Verify(ReleaseInfo info,Stream file){
        if(file.Length!=info.Size)throw new InvalidDataException();
        using(var sha=SHA256.Create()){
            string actual=BitConverter.ToString(sha.ComputeHash(file)).Replace("-","");
            if(!String.Equals(info.Digest,actual,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
        }
    }
    // A handed-off installer cannot delete its own image on Windows. Only
    // prune downloads from our private cache, never user-selected packages.
    internal static void PruneDownloads(string store){
        string folder=Path.Combine(store,"Updates");
        try{
            LocalData.Validate(folder);
            if(!Directory.Exists(folder))return;
            var cutoff=DateTime.UtcNow.AddSeconds(-15);
            foreach(string file in Directory.EnumerateFiles(folder,"Qrow-*.exe",SearchOption.TopDirectoryOnly)){
                try{
                    if(!Regex.IsMatch(Path.GetFileName(file),@"\AQrow-[0-9a-f]{32}\.exe\z"))continue;
                    LocalData.Validate(file);
                    var entry=new FileInfo(file);
                    if(entry.LastWriteTimeUtc>cutoff||entry.Length<1||entry.Length>MaxInstaller)continue;
                    var meta=FileVersionInfo.GetVersionInfo(file);
                    if(meta.ProductName!="Qrow"||meta.OriginalFilename!="Qrow-Setup.exe"||
                       AssemblyName.GetAssemblyName(file).Name!="Qrow-Setup")continue;
                    LocalData.Validate(file);
                    File.Delete(file);
                }catch(IOException){} // Still running, in use, or already gone.
                catch(UnauthorizedAccessException){}
                catch(BadImageFormatException){}
            }
        }catch(Exception){ /* Cache maintenance must not block startup or an update. */ }
    }
    internal static async Task<string> Download(ReleaseInfo info,CancellationToken token){
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token)){
            timeout.CancelAfter(TimeSpan.FromMinutes(3));
            var payload=await Fetch(info.Url,checked((int)info.Size),timeout.Token).ConfigureAwait(false);
            using(var data=new MemoryStream(payload))Verify(info,data);
            timeout.Token.ThrowIfCancellationRequested();
            var folder=Path.Combine(LocalData.Folder,"Updates");
            LocalData.Prepare(folder);
            string file=Path.Combine(folder,"Qrow-"+Guid.NewGuid().ToString("N")+".exe");
            var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None);
            try{
                using(output)output.Write(payload,0,payload.Length);
                timeout.Token.ThrowIfCancellationRequested();
                return file;
            }catch{
                try{File.Delete(file);}catch{}
                throw;
            }
        }
    }
    internal static void VerifyInstaller(ReleaseInfo info,string path){
        var file=FileVersionInfo.GetVersionInfo(path);
        if(file.ProductName!="Qrow"||ParseTag(file.FileVersion)!=ParseTag(info.Tag))throw new InvalidDataException();
    }
}
}
