using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;

namespace Quota {
internal static class SignInTests {
    static void Check(bool ok,string operation){
        if(!ok)throw new InvalidOperationException(operation);
    }
    public static void Main(){
        Check(Locale.Resolve("zh-CN")=="zh-Hans"&&Locale.Resolve("zh-HK")=="zh-Hant"&&
            Locale.Resolve("zh-TW")=="zh-Hant"&&Locale.Resolve("ja-JP")=="ja"&&
            Locale.Resolve("ko-KR")=="ko"&&Locale.Resolve("es-ES")=="en","language fallback");
        foreach(var code in new[]{"zh-Hant","en","ja","ko"}){
            Check(Locale.Use(code)&&Locale.Code==code&&Locale.T("AI 额度")!="AI 额度","language change");
            Check(!Locale.Use("../")&&Locale.Code==code,"invalid preference ignored");
        }
        Check(Locale.Use("auto")&&Locale.Code==Locale.SystemCode,"restore system language");
        // No login process starts in this test, even if a real CLI is installed.
        Check(!SignIn.Busy&&SignIn.Label(0)=="添加账号","initial action");
        foreach(int id in new[]{0,2}){
            Check(SignIn.Independent(id)&&SignIn.Label(id)=="添加账号","independent login");
            Check(new Uri(SignIn.Guide(id)).Scheme=="https","official fallback");
        }
        foreach(int id in new[]{1,3,6}){
            Check(!SignIn.Independent(id)&&SignIn.Label(id)=="官方登录指引","guide only");
            Check(SignIn.ProfileKey(id)==""&&!SignIn.ExtraHomes(id).Any(),"no default profile fallback");
            Check(new Uri(SignIn.Guide(id)).Scheme=="https","official HTTPS");
        }
        foreach(int id in new[]{-1,4,5,7,8,9,10,999})
            Check(SignIn.Label(id)==""&&SignIn.Guide(id)=="","unavailable route");
        Check(SignIn.Supported("Commands:\n  login       Manage login\n  app-server  Start server"),"capability");
        Check(!SignIn.Supported("  login-status Check login\n  app-server Start")&&
            !SignIn.Supported("  login Manage login\n  something-else"),"misleading capability");
        var grokLogin=SignIn.Command("grok.exe","test",false,6);
        Check(grokLogin.Arguments=="login --oauth"&&!grokLogin.UseShellExecute&&!grokLogin.RedirectStandardOutput&&
            grokLogin.EnvironmentVariables["GROK_API_KEY"]==null&&!SignIn.Independent(6),"explicit Grok login only");
        var command=SignIn.Command("codex.exe","isolated",false);
        Check(command.Arguments=="login"&&!command.UseShellExecute&&command.CreateNoWindow,"fixed command");
        Check(command.WorkingDirectory=="isolated"&&command.EnvironmentVariables["CODEX_HOME"]=="isolated","single isolated home");
        Check(!command.RedirectStandardOutput&&!command.RedirectStandardError&&command.RedirectStandardInput,"login output");
        foreach(string key in new[]{"OPENAI_API_KEY","CODEX_ACCESS_TOKEN","BROWSER","GH_TOKEN","OPENAI_BASE_URL","AIQUOTA_TEST_KEY"})
            Check(command.EnvironmentVariables[key]==null,"inherited credential or override");
        Check(SignIn.Command("codex.exe","isolated",true).Arguments=="--help","help only");
        var claude=SignIn.Command("claude.exe","profile",false,2);
        Check(claude.Arguments=="auth login --claudeai"&&!claude.UseShellExecute&&!claude.CreateNoWindow,"official Claude login");
        Check(claude.WorkingDirectory=="profile"&&claude.EnvironmentVariables["CLAUDE_CONFIG_DIR"]=="profile","Claude home");
        Check(!claude.RedirectStandardInput&&!claude.RedirectStandardOutput&&!claude.RedirectStandardError,"private Claude interaction");
        foreach(string key in new[]{"CODEX_HOME","ANTHROPIC_BASE_URL","ANTHROPIC_API_KEY","ANTHROPIC_AUTH_TOKEN","CLAUDE_CODE_OAUTH_TOKEN","BROWSER","NODE_OPTIONS"})
            Check(claude.EnvironmentVariables[key]==null,"inherited Claude credential or override");
        bool blocked=false;
        try{SignIn.Command("agy.exe","isolated",false,1);}catch(ArgumentException){blocked=true;}
        Check(blocked,"unsupported home cannot launch");
        blocked=false;
        try{SignIn.Command("claude.exe","",false,2);}catch(ArgumentException){blocked=true;}
        Check(blocked,"empty Claude home");
        const string empty="{\"loggedIn\":false,\"configDirectory\":\"C:/private/隔离\"}";
        string active=empty.Replace("false","true");
        Check(SignIn.ClaudeStatus(empty,@"C:\private\隔离",false)&&SignIn.ClaudeStatus(active,@"C:\private\隔离",true),"verified profile");
        Check(!SignIn.ClaudeStatus(empty,@"C:\private\隔离",true)&&!SignIn.ClaudeStatus(active,@"C:\private\隔离",false),"wrong login state");
        foreach(var json in new[]{null,"","{}","{","{\"loggedIn\":false}",empty.Replace("false","\"false\""),empty.Replace("隔离","default"),empty.Replace("隔离","隔离2")})
            Check(!SignIn.ClaudeStatus(json,@"C:\private\隔离",false),"unexpected fallback");
        foreach(int id in new[]{2,6})Check(new Uri(SignIn.UsagePage(id)).Scheme=="https","usage page");
        Check(SignIn.UsagePage(5)==""&&SignIn.UsagePage(-1)=="","reject unsupported page");
        var root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"signin-test-"+Guid.NewGuid().ToString("N"));
        var folders=new List<string>();
        string Create(string name){
            var path=Path.Combine(root,name);
            LocalData.Prepare(path);
            folders.Add(path);
            return path;
        }
        try{
            Check(SignIn.CompletedHomes(root).Length==0,"absent root");
            LocalData.Prepare(root);
            SignIn.RecordCompletion(Create("not-a-profile"),0);
            var failed=Create(Guid.NewGuid().ToString("N"));
            var first=SignIn.Begin();
            Check(SignIn.Busy&&SignIn.Begin()==null,"overlapping sign-in");
            first.Cancel();
            var next=SignIn.Begin();
            first.Finish("已登录",failed);
            Check(first.Result.Result=="已取消登录"&&next!=null&&SignIn.Busy&&!File.Exists(Path.Combine(failed,".ready")),"cancel and ignore late completion");
            next.Cancel();
            var expired=SignIn.Begin(40);
            Check(expired.Result.Wait(3000)&&expired.Result.Result=="登录超时"&&!SignIn.Busy,"sign-in deadline");
            expired.Finish("已登录",failed);
            SignIn.RecordCompletion(failed,1);
            Check(!File.Exists(Path.Combine(failed,".ready")),"cancelled sign-in");
            var malformed=Create(Guid.NewGuid().ToString("N"));
            File.WriteAllText(Path.Combine(malformed,".ready"),"invalid");
            Check(!SignIn.CompletedHomes(root).Any(),"malformed marker");
            var completed=Create(Guid.NewGuid().ToString("N"));
            SignIn.RecordCompletion(completed,0);
            Check(SignIn.CompletedHomes(root).Single()==completed,"only completed homes");
            Check(!SignIn.Detach(root,malformed)&&!SignIn.Detach(root,root),"outside or incomplete profile");
            Check(SignIn.Detach(root,completed)&&!SignIn.Detach(root,completed),"detach once");
            Check(!SignIn.CompletedHomes(root).Any()&&Directory.Exists(completed),"retain official login");
            var salt=LocalData.IdentitySalt(root);
            Check(LocalData.IdentitySalt(root).SequenceEqual(salt),"stable user salt");
            Provider Source(string key,int value)=>new Provider(0,"Codex","",true){
                account="same masked label",accountKey=key,rows={new Bucket{left=value}}};
            var p=Source("one",42);var second=Source("two",0);p.extraAccounts.Add(second);
            var choices=new AccountChoices(root);
            Check(!choices.Select(p,"unknown")&&choices.Select(p,second.entry)&&p.Display()==second,"pin by handle");
            Check(!Readers.Json(p).Contains("accountKey")&&!Readers.Json(p).Contains("profileHome"),"native-only fields");
            p=Source("one",33);p.extraAccounts.Add(Source("three",22));p.extraAccounts.Add(Source("two",78));
            choices=new AccountChoices(root);choices.Apply(p);
            Check(p.Display().Primary().left==78,"reordered after restart");
            var damaged=Path.Combine(root,"display-2.dat");
            File.WriteAllBytes(damaged,new byte[]{1,2,3});
            choices=new AccountChoices(root);
            var other=new Provider(2,"Claude","",true);
            choices.Apply(p);choices.Apply(other);
            Check(choices.LoadFailed&&other.unavailable&&p.Display().Primary().left==78,"one bad preference must not change the other account");
            Check(choices.Select(other,"auto")&&!choices.LoadFailed&&!other.unavailable,"repair single preference");
            p.extraAccounts.RemoveAt(1);choices.Apply(p);
            Check(p.unavailable&&p.Display()==p,"explicit fallback");
            Check(choices.Select(p,"auto")&&!p.pinned,"follow current");
            Check(!Readers.Json(p).Contains("displayKey"),"no tag in UI");
            for(int i=0;i<5;i++)SignIn.RecordCompletion(Create(Guid.NewGuid().ToString("N")),0);
            Check(SignIn.CompletedHomes(root).Length==4,"profile cap");
        }finally{
            foreach(string name in new[]{"display-0.dat","display-2.dat","account-salt.dat"})File.Delete(Path.Combine(root,name));
            foreach(var path in folders){File.Delete(Path.Combine(path,".detached"));File.Delete(Path.Combine(path,".ready"));Directory.Delete(path);}
            if(Directory.Exists(root))Directory.Delete(root);
        }
        Console.WriteLine("Sign-in PASS: Codex + Claude, fixed commands, status guards, profile isolation, no inherited credentials, guides, completion and four-account cap.");
    }
}
}
