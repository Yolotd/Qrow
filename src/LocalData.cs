using System;
using System.IO;
using System.Text;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;

namespace Quota {
// No quota snapshots, response bodies or account metadata belong in this store.
internal static class LocalData {
    internal static string Root=>Path.Combine(Detection.Local,"AIQuotaWin");
    internal static string Folder=>Path.Combine(Root,"Private");
    static SecurityIdentifier User {get{using(var identity=WindowsIdentity.GetCurrent())return identity.User;}}
    internal static bool LocalPath(string path){
        try{
            return !string.IsNullOrEmpty(path)&&path.Length>=3&&path[1]==':'&&path[2]=='\\'&&
                new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Fixed;
        }catch{return false;}
    }
    internal static void Validate(string path){
        if(!LocalPath(path))throw new IOException("A local user profile is required");
        for(var d=new DirectoryInfo(path);d!=null;d=d.Parent){
            try{if((File.GetAttributes(d.FullName)&FileAttributes.ReparsePoint)!=0)throw new IOException("Redirected path");}
            catch(DirectoryNotFoundException){}
            catch(FileNotFoundException){}
        }
    }
    internal static void Prepare(string folder){
        Validate(folder);
        var security=new DirectorySecurity();
        security.SetAccessRuleProtection(true,false);
        var user=User;
        // Elevated Windows tokens can default new objects to the Administrators group.
        // Set the owner at creation. Never take ownership of an existing directory.
        security.SetOwner(user);
        foreach(var sid in new[]{user,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null)})
            security.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
        Directory.CreateDirectory(folder,security);
        Validate(folder);
        var existing=Directory.GetAccessControl(folder);
        if(!user.Equals(existing.GetOwner(typeof(SecurityIdentifier))))throw new UnauthorizedAccessException("Private directory owner mismatch");
        if(!existing.AreAccessRulesProtected||existing.GetSecurityDescriptorSddlForm(AccessControlSections.Access)!=security.GetSecurityDescriptorSddlForm(AccessControlSections.Access))
            Directory.SetAccessControl(folder,security);
    }
    internal static byte[] Protect(string name,string value){
        var bytes=Encoding.UTF8.GetBytes(value);
        try{return ProtectedData.Protect(bytes,Encoding.UTF8.GetBytes("AIQuotaWin/v1/"+name),DataProtectionScope.CurrentUser);}
        finally{Array.Clear(bytes,0,bytes.Length);}
    }
    internal static string Decode(string name,byte[] bytes){
        var plain=ProtectedData.Unprotect(bytes,Encoding.UTF8.GetBytes("AIQuotaWin/v1/"+name),DataProtectionScope.CurrentUser);
        try{return Encoding.UTF8.GetString(plain);}
        finally{Array.Clear(plain,0,plain.Length);}
    }
    internal static void Save(string folder,string value){
        Write(folder,"appearance",value);
    }
    internal static void SaveInstallDir(string store,string target){
        if(target!=null){Validate(target);Write(store,"install-dir",target);return;}
        var file=Path.Combine(store,"install-dir.dat");
        Validate(file);File.Delete(file);
    }
    internal static string LoadInstallDir(string store){
        var file=Path.Combine(store,"install-dir.dat");
        Validate(file);
        if(!File.Exists(file)||new FileInfo(file).Length>16384)return null;
        var target=Decode("install-dir",File.ReadAllBytes(file));
        Validate(target);
        return File.Exists(Path.Combine(target,"Qrow.exe"))?target:null;
    }
    internal static byte[] IdentitySalt(string folder){
        const string name="account-salt";
        var file=Path.Combine(folder,name+".dat");
        Validate(file);
        if(!File.Exists(file))Write(folder,name,Guid.NewGuid().ToString("N"),true);
        if(new FileInfo(file).Length>4096)throw new InvalidDataException();
        return Guid.ParseExact(Decode(name,File.ReadAllBytes(file)),"N").ToByteArray();
    }
    internal static void SaveChoice(string folder,int id,string value){
        Write(folder,"display-"+id,value);
    }
    internal static string LoadChoice(string folder,int id){
        string name="display-"+id,file=Path.Combine(folder,name+".dat");
        Validate(file);
        if(!File.Exists(file))return "";
        if(new FileInfo(file).Length>4096)throw new InvalidDataException();
        return Decode(name,File.ReadAllBytes(file));
    }
    internal static string ReadRecord(string folder,string name){
        string path=Path.Combine(folder,name+".dat");
        Validate(path);
        if(!File.Exists(path))return "";
        if(new FileInfo(path).Length>16384)throw new InvalidDataException();
        return Decode(name,File.ReadAllBytes(path));
    }
    internal static void Write(string folder,string name,string value,bool createOnly=false){
        Prepare(folder);
        var file=Path.Combine(folder,name+".dat");
        var temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".tmp");
        Validate(file);
        try{
            using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                var data=Protect(name,value);
                f.Write(data,0,data.Length);f.Flush(true);
            }
            if(!createOnly&&File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    internal static string[] Load(string folder){
        var file=Path.Combine(folder,"appearance.dat");
        Validate(file);
        if(!File.Exists(file))return new string[0];
        if(new FileInfo(file).Length>16384)throw new InvalidDataException();
        return Decode("appearance",File.ReadAllBytes(file)).Split('\n');
    }
    internal const int PlanSlots=5; // The original regional credential plus four optional accounts.
    internal static string PlanVariable(string variable,int slot){
        if(slot<0||slot>=PlanSlots||!Array.Exists(Readers.Routes,r=>r.Variable==variable))throw new ArgumentException();
        return slot==0?variable:variable+"_ACCOUNT_"+(slot+1).ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    internal static string PlanLabel(int slot)=>slot==0?"主账号":"账号 "+(slot+1);
    static System.Collections.Generic.IEnumerable<string> PlanNames(){
        foreach(var r in Readers.Routes)for(int i=0;i<PlanSlots;i++)yield return PlanVariable(r.Variable,i);
    }
    static void CheckName(string name){
        foreach(var known in PlanNames())if(name==known)return;
        throw new ArgumentException();
    }
    internal static bool HasPlanKey(string folder,string variable,int slot){
        var path=Path.Combine(folder,PlanVariable(variable,slot)+".dat");
        Validate(path);return File.Exists(path);
    }
    internal static string ReadPlanKey(string folder,string name)=>ReadPlanKey(folder,name,out _);
    static bool ValidPlanKey(string key)=>key!=null&&key.Length>=8&&key.Length<=4096&&!Array.Exists(key.ToCharArray(),c=>c<33||c>126);
    internal static string ReadPlanKey(string folder,string name,out string tag){
        tag="";
        CheckName(name);
        var file=Path.Combine(folder,name+".dat");
        Validate(file);
        byte[] bytes;
        try{
            using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(input.Length<1||input.Length>16384)throw new InvalidDataException();
                using(var reader=new BinaryReader(input))bytes=reader.ReadBytes((int)input.Length);
            }
        }catch(FileNotFoundException){return null;}
        catch(DirectoryNotFoundException){return null;}
        var key=Decode(name,bytes);
        if(!ValidPlanKey(key))throw new InvalidDataException();
        using(var hash=SHA256.Create())tag=Convert.ToBase64String(hash.ComputeHash(bytes));
        return key;
    }
    static readonly object keyGate=new object();
    internal sealed class PlanKeyProblem:Exception {
        internal readonly Readers.PlanRoute Route;
        internal readonly int Slot;
        internal readonly bool Damaged;
        internal string Label=>Route.Label+" · "+PlanLabel(Slot);
        internal PlanKeyProblem(Readers.PlanRoute route,int slot,bool damaged):base("无法验证本机授权"){
            Route=route;Slot=slot;Damaged=damaged;
        }
    }
    static bool DamagedKey(Exception e)=>e is CryptographicException||e is InvalidDataException;
    internal static bool DisconnectDamaged(string folder,PlanKeyProblem problem){
        if(!problem.Damaged)return false;
        string name=PlanVariable(problem.Route.Variable,problem.Slot);
        lock(keyGate){
            // A restored or externally replaced valid key must never be removed
            // using a confirmation for an earlier unreadable credential.
            try{ReadPlanKey(folder,name);return false;}
            catch(Exception e)when(DamagedKey(e)){SetPlanKey(folder,name,null);return true;}
        }
    }
    internal static void SetPlanKey(string folder,string name,string value,bool adding=false){
        CheckName(name);
        lock(keyGate){
            if(value==null){
                var path=Path.Combine(folder,name+".dat");
                Validate(path);File.Delete(path);return;
            }
            if(!ValidPlanKey(value))throw new ArgumentException();
            if(adding&&File.Exists(Path.Combine(folder,name+".dat")))throw new InvalidOperationException();
            foreach(var route in Readers.Routes)for(int slot=0;slot<PlanSlots;slot++){
                var other=PlanVariable(route.Variable,slot);
                if(other==name)continue;
                string existing;
                try{existing=ReadPlanKey(folder,other);}
                catch(Exception e)when(DamagedKey(e)||e is IOException||e is UnauthorizedAccessException){
                    throw new PlanKeyProblem(route,slot,DamagedKey(e));
                }
                if(Readers.RegionConflict(value,existing))throw new InvalidOperationException();
            }
            Write(folder,name,value,adding);
        }
    }
    // Never propagate the app's authorization to web content, CLI tools or child browsers.
    internal static void Sanitize(){
        foreach(var name in PlanNames())Environment.SetEnvironmentVariable(name,null);
        foreach(var v in new[]{"WEBVIEW2_USER_DATA_FOLDER","WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS",
            "WEBVIEW2_PIPE_FOR_SCRIPT_DEBUGGER","WEBVIEW2_BROWSER_EXECUTABLE_FOLDER","WEBVIEW2_WAIT_FOR_SCRIPT_DEBUGGER"})
            Environment.SetEnvironmentVariable(v,null);
    }
}
}
