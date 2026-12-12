using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace Quota {
// Invoked by the native host only after an explicit user confirmation.
// All credential storage and browser authentication belong to the official CLI.
internal static class SignIn {
    internal const int Limit=4;
    internal static string ProfileKey(int id){
        switch(id){
            case 0:return "CODEX_HOME";
            case 2:return "CLAUDE_CONFIG_DIR";
            default:return "";
        }
    }
    internal static bool Independent(int id)=>ProfileKey(id)!="";
    static string Root(int id){
        switch(id){
            case 0:return Path.Combine(LocalData.Folder,"CodexAccounts");
            case 2:return Path.Combine(LocalData.Folder,"ClaudeAccounts");
            default:throw new ArgumentOutOfRangeException(nameof(id));
        }
    }
    static readonly object gate=new object();
    static Attempt active;
    internal static bool Busy {get{lock(gate)return active!=null;}}
    internal static Attempt Begin(int timeoutMs=300000){
        lock(gate){
            if(active!=null)return null;
            return active=new Attempt(timeoutMs);
        }
    }
    // Only the current attempt can launch a login or publish a ready marker.
    // A cancelled CLI finishing later must never release its successor's slot.
    internal sealed class Attempt {
        readonly TaskCompletionSource<string> result=new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly Timer timer;
        Process child;
        internal Attempt(int timeoutMs){
            timer=new Timer(_=>Cancel("登录超时"),null,timeoutMs,Timeout.Infinite);
        }
        internal Task<string> Result=>result.Task;
        internal void Cancel(string reason="已取消登录"){
            lock(gate){
                if(active!=this)return;
                try{if(child!=null&&!child.HasExited)child.Kill();}catch{}
                Finish(reason);
            }
        }
        internal void Finish(string message,string folder=null){
            lock(gate){
                if(active!=this)return;
                if(folder!=null)try{RecordCompletion(folder,0);}catch{message="无法保存登录状态";}
                timer.Dispose();active=null;
                result.TrySetResult(message);
            }
        }
        internal void Run(int id){
            try{
                if(!Result.IsCompleted)Finish(Open(id,this));
            }catch{Cancel("无法启动登录");}
        }
        internal string Login(string binary,string folder,int id){
            var command=Command(binary,folder,false,id);
            lock(gate){
                if(active!=this)return "已取消登录";
                child=Process.Start(command);
            }
            using(child){
                if(command.RedirectStandardInput)child.StandardInput.Close();
                if(!child.WaitForExit(300000)){Cancel("登录超时");return "登录超时";}
                if(child.ExitCode!=0||Result.IsCompleted)return "登录未完成";
                if(id==6)return "已登录";
                CheckDirectory(folder);
                if(!ConfirmProfile(binary,folder,id,true))return "登录未完成";
                Finish("已登录",folder);
                return "已登录";
            }
        }
    }
    internal static bool Detach(Provider p)=>p.independent&&p.removable&&Detach(Root(p.id),p.profileHome);
    internal static bool Detach(string root,string home){
        if(!CompletedHomes(root).Contains(home,StringComparer.OrdinalIgnoreCase))return false;
        var marker=Path.Combine(home,".ready");
        LocalData.Validate(marker);
        var removed=Path.Combine(home,".detached");
        LocalData.Validate(removed);
        File.Move(marker,removed);
        return true;
    }


    internal static string UsagePage(int id){
        switch(id){
            case 2:return "https://claude.ai/settings/usage";
            case 6:return "https://grok.com/dashboard/usage";
            default:return "";
        }
    }
    internal static string Guide(int id){
        switch(id){
            case 0:return "https://learn.chatgpt.com/docs/auth";
            case 1:return "https://antigravity.google/docs/install/";
            case 2:return "https://code.claude.com/docs/en/authentication";
            case 3:return "https://cli.github.com/manual/gh_auth_login";

            case 6:return "https://github.com/xai-org/grok-build/blob/main/crates/codegen/xai-grok-pager/docs/user-guide/02-authentication.md";
            default:return "";
        }
    }
    internal static string Label(int id)=>Independent(id)?"添加账号":Guide(id)!=""?"官方登录指引":"";

    // Check ownership and access again before returning any saved path to the
    // quota reader. An untrusted path must never become the default profile.
    static void CheckDirectory(string path){
        LocalData.Validate(path);
        var acl=Directory.GetAccessControl(path);
        using(var identity=WindowsIdentity.GetCurrent()){
            var user=identity.User;
            if(!acl.AreAccessRulesProtected||!user.Equals(acl.GetOwner(typeof(SecurityIdentifier))))
                throw new UnauthorizedAccessException();
            foreach(FileSystemAccessRule rule in acl.GetAccessRules(true,true,typeof(SecurityIdentifier))){
                var sid=(SecurityIdentifier)rule.IdentityReference;
                if(rule.AccessControlType==AccessControlType.Allow&&!user.Equals(sid)&&!sid.IsWellKnown(WellKnownSidType.LocalSystemSid))
                    throw new UnauthorizedAccessException();
            }
        }
    }
    internal static string[] ExtraHomes(int id=0)=>Independent(id)?CompletedHomes(Root(id)):new string[0];
    internal static string[] CompletedHomes(string root){
        var homes=new List<string>();
        try{
            CheckDirectory(root);
            foreach(var folder in Directory.EnumerateDirectories(root,"*",SearchOption.TopDirectoryOnly)){
                if(!Guid.TryParseExact(Path.GetFileName(folder),"N",out _))continue;
                try{
                    CheckDirectory(folder);
                    string marker=Path.Combine(folder,".ready");
                    LocalData.Validate(marker);
                    if(!File.Exists(marker)||new FileInfo(marker).Length!=0)continue;
                    homes.Add(folder);
                    if(homes.Count==Limit)break;
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }catch(Exception){return new string[0];}
        return homes.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
    }
    internal static bool Supported(string help){
        if(String.IsNullOrEmpty(help)||help.Length>65536)return false;
        string text=Regex.Replace(help,@"\x1B\[[0-9;]*m","");
        return Regex.IsMatch(text,@"(?m)^[ \t]+login(?:[ \t]+|\r?$)")&&Readers.Advertises(text,0);
    }
    static string LoginCommand(int id){
        switch(id){
            case 0:return "login";
            case 2:return "auth login --claudeai";
            case 6:return "login --oauth";
            default:throw new ArgumentOutOfRangeException(nameof(id));
        }
    }
    internal static ProcessStartInfo Command(string binary,string home,bool help,int id=0){
        if((!Independent(id)&&id!=6)||String.IsNullOrWhiteSpace(home))throw new ArgumentException();
        // Claude may ask the user to complete a browser flow in its own terminal.
        // Qrow never receives login output or a pasted authorization code.
        bool terminal=!help&&id==2;
        var info=new ProcessStartInfo(binary,help?"--help":LoginCommand(id)){
            WorkingDirectory=home,UseShellExecute=false,CreateNoWindow=!terminal,
            WindowStyle=terminal?ProcessWindowStyle.Normal:ProcessWindowStyle.Hidden,
            RedirectStandardInput=!terminal,
            RedirectStandardOutput=help,RedirectStandardError=help
        };
        // No inherited API credentials, custom auth endpoints, browser commands,
        // provider overrides, or existing CODEX_HOME. No default-profile fallback.
        info.EnvironmentVariables.Clear();
        foreach(var name in new[]{"SystemRoot","WINDIR","USERPROFILE","LOCALAPPDATA","APPDATA",
            "TEMP","TMP","HOMEDRIVE","HOMEPATH","ProgramFiles","ProgramFiles(x86)","ProgramData",
            "USERNAME","USERDOMAIN","PROCESSOR_ARCHITECTURE","NUMBER_OF_PROCESSORS"}){
            var value=Environment.GetEnvironmentVariable(name);
            if(!String.IsNullOrEmpty(value))info.EnvironmentVariables[name]=value;
        }
        info.EnvironmentVariables["PATH"]=Environment.SystemDirectory;
        if(id==6){
            var custom=Environment.GetEnvironmentVariable("GROK_HOME");
            if(!String.IsNullOrEmpty(custom))info.EnvironmentVariables["GROK_HOME"]=Readers.ConfigFolder(custom);
        }else info.EnvironmentVariables[ProfileKey(id)]=home;
        if(id==2){
            info.EnvironmentVariables["DISABLE_AUTOUPDATER"]="1";
            info.EnvironmentVariables["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"]="1";
            info.EnvironmentVariables["DISABLE_TELEMETRY"]="1";
        }
        info.EnvironmentVariables["NO_COLOR"]="1";
        return info;
    }
    static string Inspect(string binary,string home,int id,string args,int expectedCode=0){
        var command=Command(binary,home,true,id);
        command.Arguments=args;
        command.StandardOutputEncoding=System.Text.Encoding.UTF8;
        command.StandardErrorEncoding=System.Text.Encoding.UTF8;
        using(var check=Process.Start(command)){
            check.StandardInput.Close();
            var output=check.StandardOutput.ReadToEndAsync();
            var errors=check.StandardError.ReadToEndAsync();
            if(!check.WaitForExit(8000)){
                try{check.Kill();}catch{}
                return "";
            }
            if(check.ExitCode!=expectedCode||!Task.WaitAll(new Task[]{output,errors},1000)||
               output.Result.Length+errors.Result.Length>65536)return "";
            return args=="auth status"?output.Result:
                Regex.Replace(output.Result+"\n"+errors.Result,@"\x1B\[[0-9;]*m","");
        }
    }
    internal static bool ClaudeStatus(string json,string home,bool signedIn){
        if(String.IsNullOrWhiteSpace(json)||json.Length>65536)return false;
        try{
            var data=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=12}
                .Deserialize<Dictionary<string,object>>(json);
            return data!=null&&data.TryGetValue("loggedIn",out var state)&&state is bool value&&value==signedIn&&
                data.TryGetValue("configDirectory",out var path)&&path is string directory&&
                !String.IsNullOrWhiteSpace(home)&&String.Equals(directory.Replace('/','\\'),home,StringComparison.OrdinalIgnoreCase);
        }catch{return false;}
    }
    static bool ConfirmProfile(string binary,string home,int id,bool signedIn){
        string args=id==2?"auth status":"login status";
        var response=Inspect(binary,home,id,args,signedIn?0:1);
        if(id==2)return ClaudeStatus(response,home,signedIn);
        return id==0&&Regex.IsMatch(response,signedIn?@"(?im)^Logged in (?:using|with|as) ":@"(?im)^Not logged in\.?\r?$");
    }
    static bool SupportsLogin(string binary,string home,int id){
        var help=Inspect(binary,home,id,"--help");
        if(id==0)return Supported(help)&&Regex.IsMatch(Inspect(binary,home,id,"login --help"),@"(?m)^[ \t]+status[ \t]");
        if(id!=2||!Readers.Advertises(help,id)||!Readers.AdvertisesAccount(id,help,false))return false;
        var auth=Inspect(binary,home,id,"auth --help");
        return Readers.AdvertisesAccount(id,auth,true)&&Regex.IsMatch(auth,@"(?m)^[ \t]+login[ \t]")&&
            Regex.IsMatch(Inspect(binary,home,id,"auth login --help"),@"(?m)^[ \t]+--claudeai(?:[ \t]|\r?$)");
    }
    internal static void RecordCompletion(string folder,int exitCode){
        if(exitCode!=0)return;
        CheckDirectory(folder);
        // An empty success marker also works with the OS credential store.
        // Never inspect or copy the CLI's authentication files.
        using(File.Open(Path.Combine(folder,".ready"),FileMode.CreateNew,FileAccess.Write,FileShare.None)){}
    }
    // Grok's login replaces the CLI login. Offer it only after explicit confirmation.
    static string OpenGrok(Attempt attempt){
        var binary=new Detection().Grok;
        if(binary==null)return "未安装 Grok CLI";
        var home=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        LocalData.Validate(binary);
        using(var locked=new FileStream(binary,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(!Publisher.Allowed(6,binary,LoginCommand(6)))return "未通过官方签名校验";
            if(!Regex.IsMatch(Inspect(binary,home,6,"--help"),@"(?m)^\s+login\s+")||
               !Regex.IsMatch(Inspect(binary,home,6,"login --help"),@"(?m)^\s+--oauth(?:\s|$)"))
                return "当前客户端不支持网页登录";
            return attempt.Login(binary,home,6);
        }
    }
    static string Open(int id,Attempt attempt){
        if(id!=6&&!Independent(id))return Guide(id)==""?"暂不支持添加账号":"请查看官方登录指引";
        try{
            if(id==6)return OpenGrok(attempt);
            var detected=new Detection();
            var binary=id==0?detected.Codex:detected.ClaudeCli;
            if(String.IsNullOrEmpty(binary))return id==0?"未安装 Codex":"未安装 Claude Code";
            LocalData.Validate(binary);
            using(var locked=new FileStream(binary,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(!Publisher.Allowed(id,binary,LoginCommand(id)))return "未通过官方签名校验";
                LocalData.Prepare(LocalData.Folder);
                var root=Root(id);
                LocalData.Prepare(root);
                CheckDirectory(root);
                if(ExtraHomes(id).Length>=Limit)return "已添加 4 个账号";
                var folder=Path.Combine(root,Guid.NewGuid().ToString("N"));
                if(Directory.Exists(folder))return "无法创建独立目录";
                LocalData.Prepare(folder);
                CheckDirectory(folder);
                if(!SupportsLogin(binary,folder,id))return "当前版本不支持添加账号";
                if(!ConfirmProfile(binary,folder,id,false))return "无法确认独立账号目录";
                CheckDirectory(folder);
                return attempt.Login(binary,folder,id);
            }
        }catch(UnauthorizedAccessException){return "无法访问本机账号目录";}
        catch(Exception){attempt.Cancel("无法启动登录");return "无法启动登录";}
    }
}
}
