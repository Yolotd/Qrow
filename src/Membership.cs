using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Management;
namespace Quota {
internal static class Authority {
    internal static bool Verify(string message,string signature,byte[] key=null){
        if(signature==null||!Regex.IsMatch(signature,@"\A[A-Za-z0-9_-]{86}\z"))return false;
        try{
            if(key==null){
                var resource=message.StartsWith("Qrow/lifetime/1/",StringComparison.Ordinal)?"issuer.pub":"release.pub";
                using(var stream=typeof(Authority).Assembly.GetManifestResourceStream(resource)){
                    if(stream==null)return false;
                    using(var reader=new StreamReader(stream))key=Convert.FromBase64String(reader.ReadToEnd().Trim());
                }
            }
            var raw=Convert.FromBase64String(signature.Replace('-','+').Replace('_','/')+"==");
            if(Convert.ToBase64String(raw).TrimEnd('=').Replace('+','-').Replace('/','_')!=signature)return false;
            using(var pub=CngKey.Import(key,CngKeyBlobFormat.EccPublicBlob))
            using(var ec=new ECDsaCng(pub)){
                return ec.VerifyData(Encoding.ASCII.GetBytes(message),raw,HashAlgorithmName.SHA256);
            }
        }catch(Exception){return false;}
    }
    internal static bool Official(string exe,byte[] key=null){
        try{
            var proof=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(exe)),"Qrow.channel");
            LocalData.Validate(proof);
            if(!File.Exists(proof)||new FileInfo(proof).Length!=86)return false;
            using(var f=File.OpenRead(exe))using(var sha=SHA256.Create()){
                var hash=BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
                return Verify("Qrow/build/1/"+hash,File.ReadAllText(proof),key);
            }
        }catch{return false;}
    }
    internal static bool ValidCode(string id,string code,byte[] key=null){
        return !String.IsNullOrEmpty(id)&&code!=null&&code.Length==89&&code.StartsWith("Q1.",StringComparison.Ordinal)
            &&Verify("Qrow/lifetime/1/"+id,code.Substring(3),key);
    }
}
internal sealed class Membership {
    internal const long OfferSeconds=48*3600;
    internal readonly bool Official;
    internal readonly string Machine;
    internal bool Paid{get;private set;}
    internal bool Gift{get;private set;}
    internal bool Full=>Paid||Gift;
    internal long Installed{get;private set;}
    internal int Selected=-1;
    readonly string folder;
    readonly byte[] key;
    internal string Message="";
    internal static string DeviceCode(string hardware,string windows){
        Guid guid;
        bool Valid(string value)=>Guid.TryParse(value,out var v)&&v!=Guid.Empty&&v.ToString("N")!=new string('f',32);
        bool board=Valid(hardware);
        if(!board&&!Valid(windows))return "";
        guid=Guid.Parse(board?hardware:windows);
        var prefix=board?"QH1":"QW1";
        using(var sha=SHA256.Create()){
            var digest=sha.ComputeHash(Encoding.ASCII.GetBytes("Qrow/device/"+prefix+"/"+guid.ToString("N")));
            var hex=BitConverter.ToString(digest).Replace("-","");
            return prefix+String.Concat(Enumerable.Range(0,5).Select(i=>"-"+hex.Substring(i*6,6)));
        }
    }
    internal static string ReadMachine(){
        string h=null,w=null;
        try{
            using(var query=new ManagementObjectSearcher("SELECT UUID FROM Win32_ComputerSystemProduct")){
                query.Options.Timeout=TimeSpan.FromSeconds(3);
                using(var result=query.Get())foreach(ManagementObject row in result)using(row){h=row["UUID"] as string;break;}
            }
        }catch{}
        try{w=Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography","MachineGuid",null) as string;}catch{}
        return DeviceCode(h,w);
    }
    internal static bool Legacy(string store,string target){
        try{
            if(!String.Equals(LocalData.LoadInstallDir(store),target,StringComparison.OrdinalIgnoreCase))return false;
            var exe=Path.Combine(target,"Qrow.exe");
            LocalData.Validate(exe);
            var ver=FileVersionInfo.GetVersionInfo(exe);
            return ver.ProductName=="Qrow"&&ver.FileVersion=="1.0.0.0"&&ver.ProductVersion=="1.0"&&
                AssemblyName.GetAssemblyName(exe).Name=="Qrow";
        }catch{return false;}
    }
    internal static bool InstalledAt(string store,string exe){
        try{
            string target=LocalData.LoadInstallDir(store);
            return target!=null&&String.Equals(Path.Combine(target,"Qrow.exe"),Path.GetFullPath(exe),StringComparison.OrdinalIgnoreCase);
        }catch{return false;}
    }
    internal readonly bool InPlace;
    static long FirstRun(string store,long now){
        var stamp=LocalData.ReadRecord(store,"portable-start");
        return long.TryParse(stamp,NumberStyles.None,CultureInfo.InvariantCulture,out long start)&&start>0&&start<=now?start:now;
    }
    // Only Setup can establish legacy eligibility, before replacing the registered 1.0 executable.
    internal static void RecordInstall(string store,bool legacy,string machine,long now){
        var record=LocalData.ReadRecord(store,"first-install");
        long start=FirstRun(store,now);
        if(record!=""){
            // Earlier portable builds wrote "<time>|". Never reassign a gift or a confirmed new install.
            if(!legacy||!record.EndsWith("|",StringComparison.Ordinal)||
               !long.TryParse(record.Substring(0,record.Length-1),NumberStyles.None,CultureInfo.InvariantCulture,out start)||
               start<=0||start>now)return;
        }
        if(legacy&&String.IsNullOrEmpty(machine))throw new InvalidDataException();
        LocalData.Write(store,"first-install",start.ToString(CultureInfo.InvariantCulture)+"|"+(legacy?machine:"new"),record=="");
    }
    internal Membership(bool official,string path,string machine,byte[] publicKey=null){
        Official=official;folder=path;Machine=machine??"";key=publicKey;
        if(path==null)return;
        InPlace=official&&InstalledAt(path,System.Windows.Forms.Application.ExecutablePath);
        try{
            string rec=LocalData.ReadRecord(path,"first-install");
            if(rec==""&&official){
                if(LocalData.ReadRecord(folder,"portable-start")=="")
                    LocalData.Write(folder,"portable-start",Readers.Now.ToString(CultureInfo.InvariantCulture),true);
                Installed=FirstRun(folder,Readers.Now);
            }
            var fields=rec.Split('|');
            if(fields.Length==2&&long.TryParse(fields[0],out var installed)&&installed>0){
                Installed=installed;
                Gift=official&&Machine!=""&&fields[1]!="new"&&fields[1]==Machine;
            }
        }catch{Message="无法读取安装记录";}
        if(official){
            try{
                string code=LocalData.ReadRecord(folder,"membership");
                Paid=Authority.ValidCode(Machine,code,key);
                if(code!=""&&!Paid&&!Gift)Message="激活码与本机不匹配";
            }catch{Message="无法读取授权";}
        }
        try{if(int.TryParse(LocalData.ReadRecord(path,"free-platform"),out var id))Selected=id;}catch{}
    }
    internal bool Activate(string code){
        if(Full)return true;
        if(!Official||!Authority.ValidCode(Machine,code,key)){Message="激活码无效或不属于本机";return false;}
        try{
            LocalData.Write(folder,"membership",code);
            Paid=Authority.ValidCode(Machine,LocalData.ReadRecord(folder,"membership"),key);
            Message=Paid?"":"授权保存失败";
        }catch{Message="授权保存失败";}
        return Paid;
    }
    internal long Deadline(long now)=>Installed>0&&Installed<=now&&now-Installed<OfferSeconds?Installed+OfferSeconds:0;
    internal object View(long now)=>new{official=Official,full=Full,gift=Gift,device=Official&&!Full?Machine:"",
        deadline=Deadline(now),message=Message};
    internal int Single(Provider[] all,HashSet<int> hidden){
        if(Full)return -1;
        if(all.Any(p=>p.id==Selected&&(p.HasValue()||p.pending||p.unavailable)))return Selected;
        var candidate=all.FirstOrDefault(p=>!hidden.Contains(p.id)&&p.HasValue())??all.FirstOrDefault(p=>p.HasValue());
        return candidate?.id??-1;
    }
    internal bool Select(Provider[] all,int id){
        if(Full||!all.Any(p=>p.id==id&&p.HasValue()))return false;
        try{LocalData.Write(folder,"free-platform",id.ToString(CultureInfo.InvariantCulture));Selected=id;return true;}
        catch{Message="本次偏好未保存";return false;}
    }
    internal Provider[] ForPanel(Provider[] all,int single){
        if(Full)return all;
        return all.Select(p=>{
            var copy=p.Display().Snapshot();
            if(p.id!=single&&p.HasValue())copy=new Provider(p.id,p.name,p.via,p.detected){switchable=true};
            else if(p.unavailable)copy=new Provider(p.id,p.name,p.via,p.detected){unavailable=true,pinned=true};
            if(p.independent)copy.removalEntries=p.Accounts().Where(a=>a.removable).Select(a=>a.entry).ToArray();
            copy.extraAccounts=new List<Provider>();copy.alternate=null;
            copy.otherAccounts=new List<string>();copy.displayEntry="";
            copy.regions=new List<RegionStatus>();
            if(folder!=null&&p.id>=7)try{
                copy.hasLocal=Readers.Routes.Where(r=>r.Id==p.id).Any(r=>Enumerable.Range(0,LocalData.PlanSlots).Any(i=>LocalData.HasPlanKey(folder,r.Variable,i)));
            }catch{}
            return copy;
        }).ToArray();
    }
}
}
