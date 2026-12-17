using System;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Quota {
// Read-only agy, Codex and Grok calls may bootstrap MCP tools, Git or cmd.
// Never apply this to interactive CLI sessions, sign-in or other providers.
internal static class QuotaProcess {
    internal static bool Isolated(int id)=>id==0||id==1||id==6;
    [StructLayout(LayoutKind.Sequential)]
    struct BasicLimits {
        public long processTime,jobTime;
        public uint flags;
        public UIntPtr minWorkingSet,maxWorkingSet;
        public uint activeProcesses;
        public UIntPtr affinity;
        public uint priority,scheduling;
    }
    [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
    static extern SafeFileHandle CreateJobObject(IntPtr attributes,string name);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetInformationJobObject(SafeFileHandle job,int kind,ref BasicLimits limits,int size);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool AssignProcessToJobObject(SafeFileHandle job,SafeProcessHandle process);

    internal static Process Start(ProcessStartInfo command,int id){
        if(!Isolated(id))return Process.Start(command);
        const uint activeProcessLimit=0x8;
        const int basicLimitInformation=2;
        command.UseShellExecute=false;
        command.CreateNoWindow=true;
        command.WindowStyle=ProcessWindowStyle.Hidden;
        using(var job=CreateJobObject(IntPtr.Zero,null)){
            var limits=new BasicLimits{flags=activeProcessLimit,activeProcesses=1};
            if(job.IsInvalid||!SetInformationJobObject(job,basicLimitInformation,ref limits,Marshal.SizeOf(typeof(BasicLimits))))
                throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            var child=Process.Start(command);
            // Windows keeps the unnamed job alive until the last process exits.
            try{
                if(AssignProcessToJobObject(job,child.SafeHandle)||child.HasExited)return child;
                throw new IOException("Cannot isolate quota reader");
            }catch{
                using(child)try{child.Kill();}catch{}
                throw;
            }
        }
    }
}
internal sealed class Bucket {
    public string key, group, period;
    public double left;
    public long? reset;
    internal string Percent(bool used){
        double value=used?100-left:left;
        return value>0&&value<1?"<1%":value>99&&value<100?">99%":Math.Round(value,MidpointRounding.AwayFromZero)+"%";
    }
}
internal sealed class RegionStatus {
    public string label,note,plan;
    public bool connected;
}
internal sealed class Balance { public string currency,amount; }
internal sealed class Provider {
    public bool pending;
    public bool starting;
    internal Provider PendingCopy(){
        var copy=(Provider)MemberwiseClone();
        copy.pending=true;return copy;
    }
    public bool stale;
    internal Provider LastSuccessful(string error){
        var copy=(Provider)MemberwiseClone();
        copy.note=error;copy.pending=false;copy.stale=true;
        return copy;
    }
    public long updatedAt;
    public string account="";
    // Only the transient handle crosses into WebView. Never send keys or profile paths.
    internal string accountKey="",displayKey="",profileHome="",cliHome="";
    // Local API slots have a credential fingerprint and, only on some
    // responses, an independently reported account identity.
    internal string planOwner="";
    internal bool slotLabelOnly;
    // A skipped profile is distinct from one that was queried and signed out.
    internal bool skipped,partial,fromAlternate,profilesListed;
    public string entry=Guid.NewGuid().ToString("N");
    public string displayEntry="";
    public bool pinned,unavailable,switchable,hasLocal;
    public bool authenticated=>signedIn==true;
    public bool removable=>profileHome!="";
    public bool selectable=>ChoiceKey!=""&&HasValue()&&!stale;
    internal string ChoiceKey=>id>=7?displayKey:accountKey;
    internal IEnumerable<Provider> Accounts(){
        yield return this;
        if(alternate!=null)yield return alternate;
        foreach(var a in extraAccounts)yield return a;
    }
    internal Provider Display()=>Accounts().FirstOrDefault(a=>a.entry==displayEntry&&a.HasValue())??this;
    internal Provider Snapshot()=> (Provider)MemberwiseClone();
    internal Provider AccountSnapshot(){
        var copy=Snapshot();
        copy.alternate=alternate?.Snapshot();
        copy.extraAccounts=extraAccounts.Select(q=>q.Snapshot()).ToList();
        return copy;
    }
    internal bool? signedIn;
    internal int sessionCount=-1;
    public List<string> otherAccounts=new List<string>();
    public Provider alternate;
    public List<Provider> extraAccounts=new List<Provider>();
    public string credits="";
    public bool HasValue()=>rows.Count>0||balances.Count>0||credits!="";
    public List<Balance> balances=new List<Balance>();
    public int id;
    public bool independent=>SignIn.Independent(id);
    public string name,via,plan="",note="",action="";
    public bool detected;
    public List<Bucket> rows=new List<Bucket>();
    public List<RegionStatus> regions=new List<RegionStatus>();
    public Provider(int i,string n,string method,bool present,string msg="",string link=""){
        id=i;name=n;via=method;detected=present;note=msg;action=link;
    }
    public Bucket Primary() {
        var scope=id==0&&rows.Any(r=>r.group=="Codex")?rows.Where(r=>r.group=="Codex"):rows;
        return scope.FirstOrDefault(r=>r.key=="gemini-5h"&&r.period=="5 小时")
            ??scope.FirstOrDefault(r=>r.period=="5 小时")
            ??scope.FirstOrDefault(r=>r.period=="每周")
            ??scope.FirstOrDefault();
    }
    public void OrderWindows(){
        rows=rows.GroupBy(r=>r.group).SelectMany(g=>g.OrderBy(r=>r.period=="5 小时"?0:r.period=="每周"?1:2)).ToList();
    }
    // A missing default login must not hide an independently connected account.
    // Move the entire record so identity, time, balance and windows stay together.
    internal Provider WithAvailableAccount(){
        if(HasValue())return this;
        var selected=extraAccounts.FirstOrDefault(x=>x.HasValue())??(alternate?.HasValue()==true?alternate:null);
        if(selected==null)return this;
        if(selected==alternate)selected.fromAlternate=true;
        selected.name=name;if(selected.action=="")selected.action=action;
        selected.extraAccounts=extraAccounts.Where(x=>x!=selected).ToList();
        if(alternate!=selected)selected.alternate=alternate;
        extraAccounts=new List<Provider>();alternate=null;
        if(account!=""||removable||otherAccounts.Count>0||accountKey!=""||authenticated)selected.extraAccounts.Insert(0,this);
        return selected;
    }
}
// Each popup owns one in-flight usage request. A new refresh can read the
// other platforms immediately without starting another Google CLI process.
internal sealed class GoogleFlight {
    readonly object gate=new object();
    Task<Provider> running;
    const int lead=12;
    long preparedAt;
    internal static bool CanPrepare(long now,long started,long next,int minutes,Provider ag){
        return ag!=null&&ag.HasValue()&&!ag.pending&&next==started+minutes*60&&
            now>=next-lead&&now<next&&!ag.rows.Any(r=>r.reset!=null&&r.reset<=next);
    }
    internal Task<Provider> Prepare(long now,Func<Task<Provider>> read){
        lock(gate){
            if(preparedAt!=0||running!=null&&!running.IsCompleted)return null;
            preparedAt=now;
            return running=Task.Run(read);
        }
    }
    internal Task<Provider> Start(Func<Task<Provider>> read,long now){
        lock(gate){
            bool prepared=preparedAt!=0&&now>=preparedAt&&now-preparedAt<=lead+3;
            preparedAt=0;
            if(running!=null&&!running.IsCompleted)return running;
            if(prepared&&running?.Status==TaskStatus.RanToCompletion){
                var p=running.Result;
                if(!p.rows.Any(r=>r.reset<=now))return running;
            }
            running=Task.Run(read);
            return running;
        }
    }
}
internal sealed class AccountChoices {
    readonly Dictionary<int,string> choices=new Dictionary<int,string>();
    readonly HashSet<int> failed=new HashSet<int>();
    internal bool LoadFailed=>failed.Count!=0;
    readonly string folder;
    internal AccountChoices(string path=null){
        folder=path;
        if(folder==null)return;
        foreach(int id in new[]{0,2,7,8,9,10}){
            try{
                var key=LocalData.LoadChoice(folder,id);
                if(key!="")choices[id]=key;
            }catch(Exception){failed.Add(id);}
        }
    }
    internal bool Select(Provider root,string entry){
        string key="";
        if(entry!="auto"){
            var target=root.Accounts().FirstOrDefault(a=>a.entry==entry);
            if(target==null||!target.selectable||root.Accounts().Count(a=>a.HasValue()&&a.ChoiceKey==target.ChoiceKey)!=1)return false;
            key=target.ChoiceKey;
        }
        if(folder!=null)LocalData.SaveChoice(folder,root.id,key);
        failed.Remove(root.id);
        if(key=="")choices.Remove(root.id);else choices[root.id]=key;
        Apply(root);return true;
    }
    internal void Apply(Provider root){
        bool loaded=choices.TryGetValue(root.id,out var key);
        root.pinned=loaded||failed.Contains(root.id);
        var match=loaded?root.Accounts().FirstOrDefault(q=>q.ChoiceKey==key&&q.HasValue()):null;
        root.unavailable=root.pinned&&match==null;
        root.displayEntry=(match??root).entry;
    }
}
internal static class RefreshPolicy {
    internal static void MergeAll(Provider[] previous,Provider[] results){
        for(int i=0;i<results.Length;i++){
            var old=previous.FirstOrDefault(q=>q.id==results[i].id);
            var item=old==null?results[i]:Merge(old,results[i]);
            // Promote only after matching snapshots. Progress messages can share
            // completed rows with the final result, but not mutable account lists.
            if(!item.HasValue()&&item.Accounts().Any(a=>a.HasValue())){
                bool waiting=item.pending;
                item=item.AccountSnapshot().WithAvailableAccount();
                item.pending=waiting;
            }
            results[i]=item;
        }
    }
    internal static Provider Merge(Provider previous,Provider current){
        if(current.id!=previous.id)return current;
        if(current.pending&&!current.partial)return previous;
        var old=previous.Accounts().ToArray();
        // A provider-wide rejection can arrive before we have an inventory.
        // An explicitly empty inventory, in contrast, means profiles were removed.
        if(current.independent&&!current.profilesListed&&current.note==Readers.RateLimited&&
           current.extraAccounts.Count==0&&previous.extraAccounts.Count>0){
            current=current.AccountSnapshot();
            foreach(var prior in previous.extraAccounts.Where(a=>a.signedIn!=false&&a.HasValue())){
                if(prior.accountKey==current.accountKey&&prior.profileHome==current.profileHome)continue;
                var paused=prior.LastSuccessful(Readers.RateLimited);
                paused.skipped=true;
                current.extraAccounts.Add(paused);
            }
        }
        Provider Retain(Provider q){
            if(q.HasValue()||q.signedIn==false)return q;
            if(!q.skipped&&q.note!=Readers.QueryFailure&&!q.note.Contains("超时")&&!q.note.Contains("请求过于频繁")&&
                !q.note.Contains("额度服务返回异常"))return q;
            bool unknownDuringTimeout=q.independent&&q.note.Contains("超时")&&q.account==""&&q.accountKey==""&&q.signedIn==null;
            var candidates=old.Where(x=>x.id==q.id&&x.signedIn!=false&&
                (x.fromAlternate||x==previous.alternate)==(q.fromAlternate||q==current.alternate)&&
                String.Equals(x.profileHome,q.profileHome,StringComparison.OrdinalIgnoreCase)&&
                String.Equals(x.cliHome,q.cliHome,StringComparison.OrdinalIgnoreCase)&&
                x.displayKey==q.displayKey&&(x.accountKey==q.accountKey||q.skipped&&q.accountKey==""||unknownDuringTimeout)&&
                (q.planOwner==""||q.planOwner==x.planOwner)&&
                (q.slotLabelOnly||q.account==""||q.account==x.account)&&(q.plan==""||q.plan==x.plan)).ToArray();
            if(candidates.Length!=1)return q;
            var prior=candidates[0];
            if(!prior.HasValue()&&!q.skipped)return q;
            var copy=q.LastSuccessful(q.note);
            copy.pending=q.pending;
            copy.stale=prior.HasValue()&&(!q.pending||prior.stale);
            copy.rows=prior.rows;copy.balances=prior.balances;copy.credits=prior.credits;copy.updatedAt=prior.updatedAt;
            copy.account=prior.account;copy.accountKey=prior.accountKey;copy.plan=prior.plan;
            copy.planOwner=prior.planOwner;copy.slotLabelOnly=prior.slotLabelOnly;
            return copy;
        }
        if(current.alternate==null&&current.extraAccounts.Count==0)return Retain(current);
        var result=Retain(current).Snapshot();
        if(current.alternate!=null)result.alternate=Retain(current.alternate);
        result.extraAccounts=current.extraAccounts.Select(Retain).ToList();
        return result;
    }
    public static long Next(long started,int minutes,Provider[] items){
        long due=started+minutes*60;
        foreach(var p in items.SelectMany(q=>q.Accounts()))foreach(var row in p.rows)
            if(row.reset>started&&row.reset<due)due=row.reset.Value;
        return due;
    }
    public static bool Due(long now,long started,long next){
        return now<started||now>=next;
    }
}
internal static partial class Readers {
    public static long Now=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    public static string Json(object o)=>new JavaScriptSerializer().Serialize(o);
    static object Parse(string json)=>new JavaScriptSerializer().DeserializeObject(json);
    static object Get(object o,string field){object v;return o is IDictionary<string,object> d && d.TryGetValue(field,out v)?v:null;}
    static string Str(object o,string field)=>Get(o,field) as string??"";
    static object[] Items(object o,string field)=>Get(o,field) as object[]??new object[0];
    static double? Num(object o,string field){
        object v=Get(o,field);
        if(!(v is int||v is long||v is decimal||v is double))return null;
        double d=Convert.ToDouble(v,CultureInfo.InvariantCulture);
        return double.IsNaN(d)||double.IsInfinity(d)?(double?)null:d;
    }
    static long? Date(string time) {
        if(DateTimeOffset.TryParse(time,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var value))return value.ToUnixTimeSeconds();
        return null;
    }
    static long? Epoch(object o,string field){
        var value=Num(o,field);return value>0&&value<253402300800?(long?)value:null;
    }
    static long? Moment(object data,string key){
        var numeric=Num(data,key);
        if(numeric>=1000000000000&&numeric<253402300800000)return (long)(numeric.Value/1000);
        return Epoch(data,key)??Date(Str(data,key));
    }
    static void Add(Provider p,string key,string group,string period,double? value,long? reset) {
        if(value==null||value<0||value>100||p.rows.Any(r=>r.key==key)||p.rows.Count>=20)return;
        p.rows.Add(new Bucket{key=key,group=group,period=period,left=value.Value,reset=reset});
    }
    internal const string QueryFailure="查询失败";
    internal const string RateLimited="请求过于频繁，请稍后刷新";
    static readonly ConcurrentDictionary<string,long> blockedUntil=new ConcurrentDictionary<string,long>();
    internal static long RetryDeadline(string value,long now){
        if(int.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out int seconds)&&seconds>0)return now+seconds;
        if(DateTimeOffset.TryParse(value,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var when)&&when.ToUnixTimeSeconds()>now)return when.ToUnixTimeSeconds();
        return now+900;
    }
    static bool Paused(string source)=>blockedUntil.TryGetValue(source,out long until)&&Now<until;
    static void Pause(string source,string header=null){
        var until=RetryDeadline(header,Now);
        blockedUntil.AddOrUpdate(source,until,(_,prior)=>Math.Max(prior,until));
    }
    internal static string Error(string s){
        s=s.ToLowerInvariant();
        if(Regex.IsMatch(s,@"\b429\b")||s.Contains("too many requests")||s.Contains("rate limit exceeded"))return RateLimited;
        if(s.Contains("no active subscription")||s.Contains("not subscribed"))return "未订阅";
        if(s.Contains("token expired")||s.Contains("session expired")||s.Contains("login expired"))return "登录已过期";
        if(Regex.IsMatch(s,@"\b403\b")||s.Contains("forbidden"))return "无查询权限";
        if(Regex.IsMatch(s,@"\b404\b"))return "未获取到额度";
        if(Regex.IsMatch(s,@"\b(?:not (?:logged|signed) in|signed out|(?:login|sign[ -]in|authentication) required|please (?:sign|log) in|unauthenticated)\b")||
            s.Contains("to get started with github cli, please run"))return "未登录";
        if(Regex.IsMatch(s,@"\b(?:401|unauthorized)\b"))return "授权无效";
        if(s.Contains("not found"))return "未获取到额度";
        if(s.Contains("api key"))return "未提供额度";
        if(s.Contains("unknown command")||s.Contains("unrecognized subcommand")||s.Contains("unexpected argument")||s.Contains("unknown option"))return "当前客户端未提供此查询方式";
        return QueryFailure;
    }
    // Only accept explicit subscription labels. Limits, model groups, login
    // success and missing fields do not identify a paid or a free plan.
    static string Subscription(object data,params string[] keys){
        foreach(var key in keys){
            var field=Get(data,key);
            var value=field as string??Str(field,"name");
            if(value=="")value=Str(field,"id");
            switch(value.Trim().ToLowerInvariant()){
                case "free":return "Free";
                case "lite":return "Lite";
                case "basic":return "Basic";
                case "standard":return "Standard";
                case "starter":return "Starter";
                case "plus":return "Plus";
                case "pro":return "Pro";
                case "pro+":case "pro_plus":case "proplus":return "Pro+";
                case "max":return "Max";
                case "ultra":return "Ultra";
                case "team":return "Team";
                case "business":return "Business";
                case "enterprise":return "Enterprise";
                case "supergrok":return "SuperGrok";
                case "supergrok heavy":return "SuperGrok Heavy";
                case "google ai pro":return "Google AI Pro";
                case "google ai ultra":return "Google AI Ultra";
                case "google ai plus":return "Google AI Plus";
            }
        }
        return "";
    }
    public static void Google(Provider p,string json){
        var reply=Parse(json);var command=Get(reply,"command");
        if(Str(reply,"status")!="SUCCESS"||Str(command,"name")!="usage"||(Num(reply,"num_turns")??Num(reply,"numTurns"))!=0){
            p.note=Error(Str(reply,"response"));return;
        }
        var data=Get(command,"data");
        p.plan=GoogleTier(data,"paidTier")??GoogleTier(data,"paid_tier")??
            GoogleTier(data,"tier")??Subscription(data,"subscription_plan","plan");
        foreach(var group in Items(data,"groups")){
            foreach(var b in Items(group,"buckets")){
                var id=Str(b,"id");var w=Str(b,"window");
                if(id.Length==0||id.Length>64||!id.All(c=>char.IsLetterOrDigit(c)||c=='-'||c=='_'))continue;
                string name=id.StartsWith("gemini-")?"Gemini":id.StartsWith("3p-")?"Claude 与 GPT":"其他模型";
                if(w!="weekly"&&w!="5h")continue;
                Add(p,id,name,w=="weekly"?"每周":"5 小时",(Num(b,"remaining_fraction")??Num(b,"remainingFraction"))*100,Moment(b,"reset_time")??Moment(b,"resetTime"));
            }
        }
    }
    public static void GrokUsage(Provider p,string json){
        var root=Parse(json);
        var q=Get(root,"config")??Get(root,"billingConfig")??Get(root,"billing_config")??root;
        var emails=new[]{Str(root,"email"),Str(Get(root,"account"),"email"),Str(q,"email"),Str(Get(q,"account"),"email")}
            .Where(x=>AccountLabel(x)!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(emails.Length>1){ClearProfile(p,ChangedAccount);return;}
        if(emails.Length==1)SetEmail(p,emails[0]);
        var fields=new[]{"subscriptionTier","subscription_tier","planName","plan_name","subscriptionType","subscription_type","plan"};
        p.plan=Subscription(q,fields);
        if(p.plan=="")p.plan=Subscription(root,fields);
        if(p.plan==""){
            foreach(var data in new[]{q,root})foreach(var key in fields){
                switch(Str(data,key).Trim().ToLowerInvariant()){
                    case "hobby":p.plan="Hobby";break;
                    case "start":p.plan="Start";break;
                    case "premium":p.plan="Premium";break;
                    case "super":p.plan="Super";break;
                    case "teams":p.plan="Teams";break;
                }
            }
        }
        var window=Get(q,"currentPeriod")??Get(q,"current_period");
        var end=Moment(window,"end")??Moment(q,"billingPeriodEnd")??Moment(q,"billing_period_end");
        string period=(Str(window,"periodType")+Str(window,"period_type")).ToUpperInvariant();
        var used=Number(q,"creditUsagePercent")??Number(q,"credit_usage_percent");
        if(used!=null){
            string label=period.EndsWith("WEEKLY")?"每周":period.EndsWith("MONTHLY")?"每月":"当前周期";
            Add(p,"grok-credits","Grok",label,100-used,end);
        }else{
            var cap=Number(Get(q,"monthlyLimit")??Get(q,"monthly_limit"),"val");
            var count=Number(Get(q,"used"),"val");
            if(cap>0&&count>=0&&count<=cap)
                Add(p,"grok-month","Grok","每月",100-count*100/cap,end);
        }
        if(p.rows.Count==0)p.note="未提供额度";
    }
    static readonly Dictionary<string,string> Plans=new Dictionary<string,string>{
        {"free","Free"},{"go","Go"},{"plus","Plus"},{"pro","Pro 200"},{"prolite","Pro 100"},{"promax","Pro 500"},{"business","Business"},{"team","Business"},{"edu","Edu"},{"enterprise","Enterprise"}};
    internal static string MaskAccount(string email){
        int split=email.LastIndexOf('@');
        if(split<1||split>=email.Length-1||email.Length>254||email.Any(char.IsControl)||email.IndexOf('@')!=split)return "";
#if QUOTA_DIAGNOSTICS
        return "•••@example.invalid";
#else
        int prefix=split>4?2:1;
        return (split==1?"":email.Substring(0,prefix))+"•••"+(split>3?email.Substring(split-1,1):"")+email.Substring(split);
#endif
    }
    static readonly byte[] identitySecret=Guid.NewGuid().ToByteArray();
    internal static byte[] accountSalt=Guid.NewGuid().ToByteArray();
    static string IdentityKey(string identity){
        if(String.IsNullOrEmpty(identity))return "";
        using(var hmac=new HMACSHA256(accountSalt))
            return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(identity.ToUpperInvariant())));
    }
    static void SetEmail(Provider p,string raw){
        p.account=AccountLabel(raw);
        p.accountKey=p.account==""?"":IdentityKey(raw);
    }
    static string PlanLabel(object group){
        string key=Str(group,"planType");if(key=="")key=Str(group,"plan_type");
        return Plans.TryGetValue(key,out var label)?label:"";
    }
    static string LimitId(object group){
        var id=Str(group,"limitId");
        return id==""?Str(group,"limit_id"):id;
    }
    internal static void CodexAccount(Provider p,object accountResult,object sessionResult){
        var account=Get(accountResult,"account");
        var email=Str(account,"email");
        if(accountResult!=null){
            if(account==null)p.note=accountResult is IDictionary<string,object> response&&response.ContainsKey("account")?"未登录":"未获取到额度";
            else if(Str(account,"type")!="chatgpt")p.note="未提供额度";
            else{
                SetEmail(p,email);
                p.plan=PlanLabel(account);
            }
        }
        string activeId=Str(sessionResult,"activeSessionId");
        bool foundActive=false;
        if(Get(sessionResult,"sessions") is object[] listed)p.sessionCount=listed.Length;
        foreach(var session in Items(sessionResult,"sessions")){
            var address=Str(session,"email");
            var flag=Get(session,"isActive") as bool?;
            string sid=Str(session,"sessionId");
            if(activeId!=""&&sid!=""&&flag.HasValue&&flag.Value!=(sid==activeId)){
                ClearProfile(p,ChangedAccount);return;
            }
            bool active=flag==true||activeId!=""&&sid==activeId;
            if(active){
                // Multiple active sessions are ambiguous even if one or both
                // lack an address. Never bind the first session by list order.
                if(foundActive){ClearProfile(p,ChangedAccount);return;}
                foundActive=true;
                if(email!=""&&address!=""&&!String.Equals(email,address,StringComparison.OrdinalIgnoreCase)){
                    ClearProfile(p,ChangedAccount);return;
                }else if(p.account==""&&p.note=="")SetEmail(p,address);
            }else{
                var label=AccountLabel(address);
                p.otherAccounts.Add(label==""?"账号 "+(p.otherAccounts.Count+2):label);
            }
        }
    }
    public static void OpenAI(Provider p,string json){
        object msg=Parse(json);
        if(Get(msg,"limits")!=null){
            CodexAccount(p,Get(msg,"identity"),Get(msg,"sessions"));
            if(p.note!="")return;
            msg=Get(msg,"limits");
        }
        var result=Get(msg,"result");if(result==null){p.note=Error(Str(Get(msg,"error"),"message"));return;}
        object main=Get(result,"rateLimits")??Get(result,"rate_limits");
        var map=(Get(result,"rateLimitsByLimitId")??Get(result,"rate_limits_by_limit_id")) as IDictionary<string,object>;
        var groups=new List<KeyValuePair<string,object>>();
        if(map!=null&&map.TryGetValue("codex",out var codex)&&codex!=null)
            groups.Add(new KeyValuePair<string,object>("codex",codex));
        if(main!=null)groups.Add(new KeyValuePair<string,object>("codex",main));
        if(map!=null)groups.AddRange(map.Where(pair=>pair.Key!="codex"));
        string owner=p.accountKey;
        foreach(var pair in groups){
            var g=pair.Value;if(g==null)continue;
            string id=LimitId(g);if(id=="")id=pair.Key;
            if(id=="")continue;
            if(id.Equals("codex",StringComparison.OrdinalIgnoreCase))id="codex";
            if(!ReferenceEquals(g,main)&&!String.Equals(id,pair.Key,StringComparison.OrdinalIgnoreCase)){
                if(pair.Key=="codex"){p.note="额度分组不一致";return;}
                continue;
            }
            if(id.Length>48||!id.All(c=>char.IsLetterOrDigit(c)||"-_ .".Contains(c)))continue;
            bool fallback=ReferenceEquals(g,main)&&groups[0].Value!=main;
            if(fallback&&id=="codex"&&p.rows.Any(r=>r.group=="Codex")){
                // The explicitly mapped group outranks a legacy summary. Only
                // a missing window can be supplied by a compatible summary.
                if(PlanLabel(g)!=""&&p.plan!=""&&PlanLabel(g)!=p.plan)continue;
            }
            var addresses=new[]{Str(g,"email"),Str(Get(g,"account"),"email")}.Where(s=>s!="").ToArray();
            if(addresses.Any(s=>AccountLabel(s)==""||owner!=""&&IdentityKey(s)!=owner)||
               addresses.Distinct(StringComparer.OrdinalIgnoreCase).Count()>1){
                if(fallback&&p.HasValue())continue;
                ClearProfile(p,ChangedAccount);return;
            }
            if(addresses.Length!=0)owner=IdentityKey(addresses[0]);
            if(id=="codex"){
                string plan=PlanLabel(g);
                if(p.plan!=""&&plan!=""&&p.plan!=plan){
                    p.rows.Clear();p.note="账号与额度套餐不一致，请刷新";return;
                }
                if(p.plan=="")p.plan=plan;
            }
            foreach(var field in new[]{"primary","secondary"}){
                var w=Get(g,field); double? minutes=Num(w,"windowDurationMins")??Num(w,"window_duration_mins");
#if QUOTA_DIAGNOSTICS
                if(id=="codex"&&w!=null)Host.Log("Codex "+field+" windowDurationMins="+(minutes?.ToString()??"unknown"));
#endif
                string period=minutes==10080?"每周":minutes==null||minutes<=0?"当前周期":minutes%1440==0?minutes/1440+" 天":minutes%60==0?minutes/60+" 小时":minutes+" 分钟";
                // A weekly primary in the map and a five-hour primary in the
                // legacy summary are different windows. Prefer the first
                // valid value for each duration, regardless of its position.
                string window=minutes>0?minutes.Value.ToString("R",CultureInfo.InvariantCulture)+"m":field;
                Add(p,id+"-"+window,id=="codex"?"Codex":id,period,100-(Num(w,"usedPercent")??Num(w,"used_percent")),Epoch(w,"resetsAt")??Epoch(w,"resets_at"));
            }
        }
        if(p.rows.Count>0&&!p.rows.Any(r=>r.group=="Codex")){
            p.rows.Clear();p.note="未提供额度";
        }
    }
    static string CopilotPeriod(object snapshot,object data){
        // A reset date alone gives no evidence of the length of the cycle.
        foreach(var source in new[]{snapshot,data}){
            string period=null;
            foreach(var field in new[]{"quota_period","quota_reset_period","quota_reset_interval","period","period_type"}){
                var raw=Get(source,field);
                if(raw==null)continue;
                string found;
                switch((raw as string??"").Trim().ToLowerInvariant()){
                    case "month":case "monthly":found="每月";break;
                    case "week":case "weekly":found="每周";break;
                    case "5h":case "five_hour":found="5 小时";break;
                    default:return "当前周期";
                }
                if(period!=null&&period!=found)return "当前周期";
                period=found;
            }
            if(period!=null)return period;
        }
        return "当前周期";
    }
    public static void Github(Provider p,string json){
        var data=Parse(json);
        var sku=Str(data,"access_type_sku").Trim().ToLowerInvariant();
        p.plan=sku=="free_limited_copilot"?"Free":Subscription(data,"copilot_plan");
        var login=Str(data,"login");
        if(Regex.IsMatch(login,@"\A[a-zA-Z0-9][a-zA-Z0-9-]{0,38}\z")){
            p.accountKey=IdentityKey(login);
            p.account=MaskGithub(login);
        }
        var snapshots=Get(data,"quota_snapshots");
        var unlimited=new List<string>();
        foreach(string key in new[]{"premium_interactions","chat","completions"}){
            var q=Get(snapshots,key);
            if(q==null)continue;
            var period=key=="chat"?"对话":key=="completions"?"补全":"高级请求";
            if(Get(q,"unlimited") as bool?==true){unlimited.Add(period);continue;}
            var total=Num(q,"entitlement");
            if(!(total>0))continue;
            var left=Num(q,"percent_remaining")??(Num(q,"remaining")??Num(q,"quota_remaining"))*100/total;
            if(Get(q,"has_quota") as bool?==false&&left!=0)continue;
            var reset=Epoch(q,"quota_reset_at")??Date(Str(q,"quota_reset_at"))??Date(Str(data,"quota_reset_date_utc"))??Date(Str(data,"quota_reset_date"));
            Add(p,"copilot-"+key,period,CopilotPeriod(q,data),left,reset);
        }
        if(unlimited.Count>0)p.note=String.Join("、",unlimited)+"不限量";
        else if(!p.HasValue())p.note="未提供额度";
    }
    static string MaskGithub(string login){
#if QUOTA_DIAGNOSTICS
        return "@•••";
#else
        return "@"+(login.Length>1?login.Substring(0,1):"")+"•••"+(login.Length>4?login.Substring(login.Length-1):"");
#endif
    }
    internal static void GithubAccounts(Provider p,string json){
        if(p.accountKey=="")return;
        var entries=Parse(json) as object[];
        if(entries==null||entries.Length>64)return;
        var active=entries.Where(x=>Get(x,"active") as bool?==true).ToArray();
        if(active.Length!=1||Str(active[0],"state")!="success")return;
        if(IdentityKey(Str(active[0],"login"))!=p.accountKey){
            ClearProfile(p,ChangedAccount);return;
        }
        var seen=new HashSet<string>{p.accountKey};
        foreach(var entry in entries){
            string login=Str(entry,"login");
            if(Get(entry,"active") as bool?==false&&Str(entry,"state")=="success"&&
               Regex.IsMatch(login,@"\A[a-zA-Z0-9][a-zA-Z0-9-]{0,38}\z")&&seen.Add(IdentityKey(login)))
                p.otherAccounts.Add(MaskGithub(login));
        }
    }
    // Only account labels may cross the WebView boundary. Reject decorated or
    // multiline output instead of trying to find addresses in arbitrary text.
    static string AccountLabel(string email){
        if(String.IsNullOrEmpty(email)||email.Length>254||
           !Regex.IsMatch(email,@"\A[^\s@<>\p{C}]+@[a-zA-Z0-9-]+(?:\.[a-zA-Z0-9-]+)+\z"))return "";
        return MaskAccount(email);
    }
    static string GoogleEmail(string output){
        if(String.IsNullOrEmpty(output)||output.Length>4096)return "";
        var match=Regex.Match(output.Trim(),@"\ASigned in as ([^\s]+) \(Google OAuth\)\.?\z");
        return match.Success?match.Groups[1].Value:"";
    }
    internal static string GoogleAccount(string output)=>AccountLabel(GoogleEmail(output));
    const string ChangedAccount="登录账号已变化，请刷新";
    static void ClearProfile(Provider p,string note){
        p.rows.Clear();p.balances.Clear();p.credits="";p.otherAccounts.Clear();p.account="";p.accountKey="";p.plan="";p.note=note;
        p.signedIn=note=="未登录"?(bool?)false:null;
    }
    static bool ClaudeProfile(Provider p,object data){
        var account=Get(data,"account");
        var email=Str(data,"email");
        var nested=Str(account,"email");
        if(AccountLabel(email)=="")email=nested;
        if(AccountLabel(email)!=""){
            if((p.accountKey!=""&&p.accountKey!=IdentityKey(email))||
               (AccountLabel(nested)!=""&&!String.Equals(email,nested,StringComparison.OrdinalIgnoreCase))){
                ClearProfile(p,ChangedAccount);return false;
            }
            SetEmail(p,email);
        }
        // A missing subscription field is common for token-based sessions, including
        // paid users. Accept only explicit account-level evidence, never a missing limit.
        var plans=new HashSet<string>();
        if(p.plan!="")plans.Add(p.plan);
        foreach(var part in new[]{data,account}){
            foreach(var field in new[]{"subscription_type","subscriptionType"}){
                var label=Subscription(part,field);
                if(label!="")plans.Add(label);
                switch(Str(part,field).Trim().ToLowerInvariant()){
                    case "none":case "not_subscribed":plans.Add("Free");break;
                }
            }
            if(Get(part,"isSubscribed") as bool?==false||Get(part,"is_subscribed") as bool?==false)
                plans.Add("Free");
        }
        if(plans.Count>1){ClearProfile(p,ChangedAccount);return false;}
        p.plan=plans.FirstOrDefault()??"";
        return true;
    }
    internal static void ClaudeAuth(Provider p,string json,int code){
        var data=Parse(json);
        if(Get(data,"loggedIn") as bool?==false&&(code==0||code==1)){
            ClearProfile(p,"未登录");return;
        }
        if(code!=0||Get(data,"loggedIn") as bool?!=true)return;
        p.signedIn=true;
        ClaudeProfile(p,data);
    }
    public static void ClaudeUsage(Provider p,string json){
        var data=Parse(json);
        if(Get(data,"loggedIn") as bool?==false){ClearProfile(p,"未登录");return;}
        if(!ClaudeProfile(p,data))return;
        // Absence of a plan, or a session cost, tells us nothing about subscription status.
        string unavailable=p.plan=="Free"?"未订阅":"未提供额度";
        if((Get(data,"rate_limits_available")??Get(data,"rateLimitsAvailable")) as bool?==false){p.note=unavailable;return;}
        var limits=Get(data,"rate_limits")??Get(data,"rateLimits");
        foreach(string field in new[]{"five_hour","seven_day","seven_day_opus","seven_day_sonnet"}){
            var camel=Regex.Replace(field,"_([a-z])",m=>m.Groups[1].Value.ToUpperInvariant());
            var window=Get(limits,field)??Get(limits,camel);
            var consumed=Number(window,"utilization")??Number(window,"used_percentage")??Number(window,"usedPercentage");
            var when=Moment(window,"resets_at")??Moment(window,"resetsAt");
            string title=field.EndsWith("opus")?"Opus":field.EndsWith("sonnet")?"Sonnet":"Claude";
            Add(p,"claude-"+field,title,field=="five_hour"?"5 小时":"每周",100-consumed,when);
        }
        p.note=p.HasValue()?"":unavailable;
    }
    internal static void ClaudeStatus(Provider p){
        if(p.id!=2||p.HasValue()||p.signedIn==false||p.note!="未提供额度")return;
        if(p.plan=="Free")p.note="未订阅";
        else if(p.plan==""&&p.signedIn==true)p.note="套餐未知";
    }
    internal static async Task<object> ClaudeMetadata(TextReader input,TextWriter output){
        // Same CLI process and login as get_usage. Neither request contains a user turn.
        await output.WriteLineAsync(Json(new{type="control_request",request_id="qrow-init",request=new{subtype="initialize",skip_behaviors=true}}));
        await output.FlushAsync();
        for(int i=0;i<32;i++){
            string line=await input.ReadLineAsync();
            if(line==null||line.Length>1048576)return null;
            var message=Parse(line);
            var response=Get(message,"response");
            if(Str(message,"type")!="control_response"||Str(response,"request_id")!="qrow-init")continue;
            return Str(response,"subtype")=="success"?Get(Get(response,"response"),"account"):null;
        }
        return null;
    }
    static async Task<string> ClaudeControl(Process child,Provider p){
        // Only the non-generating control channel. No user prompt or conversation is sent.
        await child.StandardInput.WriteLineAsync("{\"type\":\"control_request\",\"request_id\":\"quota-only\",\"request\":{\"subtype\":\"get_usage\",\"skip_behaviors\":true}}");
        await child.StandardInput.FlushAsync();
        for(int i=0;i<64;i++){
            string line=await child.StandardOutput.ReadLineAsync();
            if(line==null||line.Length>1048576)break;
            var msg=Parse(line);
            if(Str(msg,"type")!="control_response")continue;
            var r=Get(msg,"response");
            if(Str(r,"request_id")!="quota-only")continue;
            if(Str(r,"subtype")=="success"&&Get(r,"response")!=null){
                var usage=Get(r,"response");
                var check=new Provider(2,"Claude","",true);
                if(ClaudeProfile(check,usage)&&check.plan==""&&Get(usage,"loggedIn") as bool?!=false){
                    try{
                        var metadata=ClaudeMetadata(child.StandardOutput,child.StandardInput);
                        if(await Task.WhenAny(metadata,Task.Delay(1500))==metadata){
                            var account=await metadata;
                            if(account!=null)ClaudeProfile(p,account);
                        }else _=metadata.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                    }catch{} // Unsupported initialization must not erase a valid usage reply.
                }
                return Json(usage);
            }
            p.note=Error(Str(r,"error"));return null;
        }
        p.note="未提供额度";return null;
    }
    static async Task<string> Rpc(Process child){
        var w=child.StandardInput;
        object identity=null,sessions=null,limits=null;
        bool accountDone=false,listDone=false;
        var grace=new Stopwatch();
        await w.WriteLineAsync("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"quota_win\",\"title\":\"AI Quota\",\"version\":\"1.0.0\"},\"capabilities\":{\"experimentalApi\":true}}}");
        await w.FlushAsync();
        for(int i=0;i<64;i++){
            var next=child.StandardOutput.ReadLineAsync();
            if(limits!=null&&accountDone){
                int wait=Math.Max(0,600-(int)grace.ElapsedMilliseconds);
                if(await Task.WhenAny(next,Task.Delay(wait))!=next)break;
            }
            string line=await next;
            if(line==null||line.Length>1048576)break;
            var msg=Parse(line);if(Get(msg,"method")!=null)continue;
            var id=Num(msg,"id");
            if(id==2){limits=msg;grace.Start();}
            if(id==3){
                accountDone=true;identity=Get(msg,"result");
                if(identity==null&&Num(Get(msg,"error"),"code")!=-32601)throw new IOException("Account unavailable");
            }
            if(id==4){listDone=true;sessions=Get(msg,"result");}
            if(limits!=null&&accountDone&&listDone)break;
            if(id==1){
                if(Get(msg,"error")!=null)return line;
                await w.WriteLineAsync("{\"method\":\"initialized\",\"params\":{}}");
                await w.WriteLineAsync("{\"id\":3,\"method\":\"account/read\",\"params\":{\"refreshToken\":false}}");
                await w.WriteLineAsync("{\"id\":4,\"method\":\"accountSession/list\",\"params\":{\"refreshWorkspaceMetadata\":false}}");
                await w.WriteLineAsync("{\"id\":2,\"method\":\"account/rateLimits/read\"}");
                await w.FlushAsync();
            }
        }
        if(limits==null||!accountDone)throw new EndOfStreamException();
        return Json(new{identity,sessions,limits});
    }
    // Agy flushes a complete usage object before its shutdown work. A pipe
    // read can split anywhere, including at an inner object's closing brace.
    internal static async Task<Tuple<string,bool>> GoogleOutput(TextReader reader){
        var data=new StringBuilder();
        var buffer=new char[4096];
        int probes=0;
        for(;;){
            int count=await reader.ReadAsync(buffer,0,buffer.Length);
            if(count==0)return Tuple.Create(data.ToString(),false);
            if(data.Length+count>=1048576)throw new FormatException();
            data.Append(buffer,0,count);
            int end=count-1;
            while(end>=0&&char.IsWhiteSpace(buffer[end]))end--;
            if(end<0||buffer[end]!='}'||probes>=16)continue;
            probes++;
            var candidate=data.ToString();
            var check=new Provider(1,"","",true);
            try{Google(check,candidate);}
            catch(ArgumentException){continue;}
            catch(InvalidOperationException){continue;}
            if(check.HasValue())return Tuple.Create(candidate,true);
        }
    }
    const string GrokAgent="agent --no-leader stdio";
    static readonly ConcurrentDictionary<string,DateTime> grokAgents=new ConcurrentDictionary<string,DateTime>();
    internal static async Task<string> GrokBilling(TextReader input,TextWriter output,Provider status){
        // Signed CLI only. Ask for billing metadata without opening a session,
        // invoking a model, starting an auth flow or accepting tool requests.
        for(int id=1;id<=2;id++){
            var request=id==1?Json(new{jsonrpc="2.0",id,method="initialize",@params=new{
                protocolVersion=1,clientCapabilities=new{},clientInfo=new{name="Qrow",version=Updates.Display}}})
                :Json(new{jsonrpc="2.0",id,method="_x.ai/billing",@params=new{}});
            await output.WriteLineAsync(request);await output.FlushAsync();
            object data=null;
            for(int i=0;i<32;i++){
                var line=await input.ReadLineAsync();
                if(line==null||line.Length>1048576)break;
                var msg=Parse(line);
                if(Str(msg,"jsonrpc")!="2.0"||Get(msg,"method")!=null||Num(msg,"id")!=id)continue;
                var error=Get(msg,"error");
                if(error!=null){
                    var code=Num(error,"code");
                    status.note=code==-32000&&Str(error,"message").IndexOf("authentication required",StringComparison.OrdinalIgnoreCase)>=0?
                        "需登录 Grok CLI":code==-32601?"客户端不支持用量查询":
                        code==429?RateLimited:Error(Str(error,"message"));
                    return null;
                }
                data=Get(msg,"result");break;
            }
            if(data==null||id==1&&Num(data,"protocolVersion")!=1){
                status.note="未提供额度";return null;
            }
            if(id==2)return Json(data);
        }
        return null;
    }
    static async Task<string> Run(Process child,bool codex,Provider p,bool grokAgent=false){
        var errors=child.StandardError.ReadToEndAsync();
        if(grokAgent)return await GrokBilling(child.StandardOutput,child.StandardInput,p);
        if(codex)return await Rpc(child);
        if(p.id==2)return await ClaudeControl(child,p);
        child.StandardInput.Close();
        string output;
        if(p.id==1){
            var result=await GoogleOutput(child.StandardOutput);
            output=result.Item1;
            if(result.Item2&&(!child.HasExited||child.ExitCode==0))return output;
        }else output=await child.StandardOutput.ReadToEndAsync();
        string err=await errors;
        child.WaitForExit();
        if(child.ExitCode!=0||String.IsNullOrWhiteSpace(output)){
            p.note=p.id==6&&err.Contains("can't show")&&err.Contains("/usage")?"请在 Grok 中运行 /usage":Error(err+output);
            return null;
        }
        return output;
    }
    // A CLI without the subcommand may interpret a bare word as a new prompt.
    // Check advertised commands before sending any request, independent of version.
    static readonly ConcurrentDictionary<string,DateTime> capabilities=new ConcurrentDictionary<string,DateTime>();
    static readonly ConcurrentDictionary<string,DateTime> accountCommands=new ConcurrentDictionary<string,DateTime>();
    static readonly ConcurrentDictionary<string,DateTime> agyAcp=new ConcurrentDictionary<string,DateTime>();
    // Only fresh, verified responses extend the cache. Reading a cached
    // label must never postpone revalidation or revive an expired plan.
    const long TierLifetime=6*60*60;
    sealed class TierState {
        internal string label="";
        internal long observed,retry;
    }
    static readonly Dictionary<string,TierState> agyPlans=new Dictionary<string,TierState>();
    static bool FreshTier(TierState state,long now)=>state.label!=""&&now>=state.observed&&now-state.observed<TierLifetime;
    internal static bool NeedTier(string key,long now){
        if(String.IsNullOrEmpty(key))return false;
        lock(agyPlans){
            if(agyPlans.TryGetValue(key,out var state)){
                if(FreshTier(state,now)||state.retry>now)return false;
                if(state.label==""){
                    state.retry=long.MaxValue; // At most one delayed retry.
                    return true;
                }
            }
            agyPlans[key]=new TierState{retry=now+1800};
            return true;
        }
    }
    internal static string ResolveTier(string key,string reported,string metadata,long now){
        if(String.IsNullOrEmpty(key))return reported;
        lock(agyPlans){
            string label=reported!=""?reported:metadata;
            if(!String.IsNullOrEmpty(label)){
                agyPlans[key]=new TierState{label=label,observed=now};
                return label;
            }
            return agyPlans.TryGetValue(key,out var state)&&FreshTier(state,now)?state.label:"";
        }
    }
    static string GoogleTier(object data,string key){
        var tier=Get(data,key);
        switch(tier as string??Str(tier,"id")){
            case "free-tier":return "Free";
            case "g1-pro-tier":return "Google AI Pro";
            case "g1-ultra-tier":return "Google AI Ultra";
        }
        string label=Subscription(data,key);
        return label==""?null:label;
    }
    internal static string AgyTier(object result)=>GoogleTier(Get(Get(result,"_meta"),"antigravity"),"tier")??"";
    internal static async Task<string> TierExchange(TextReader input,TextWriter output,string folder){
        await output.WriteLineAsync(Json(new{jsonrpc="2.0",id=1,method="initialize",@params=new{
            protocolVersion=1,clientCapabilities=new{},clientInfo=new{name="Qrow",version=Updates.Display}}}));
        await output.FlushAsync();
        int expected=1;
        for(int i=0;i<20;i++){
            string line=await input.ReadLineAsync();
            if(line==null||line.Length>262144)return "";
            var response=Parse(line);
            if(Num(response,"id")!=expected||Get(response,"method")!=null)continue;
            var data=Get(response,"result");
            if(data==null||Get(response,"error")!=null)return "";
            if(expected==2)return AgyTier(data);
            if(Num(data,"protocolVersion")!=1)return "";
            expected=2;
            await output.WriteLineAsync(Json(new{jsonrpc="2.0",id=2,method="session/new",@params=new{cwd=folder,mcpServers=new object[0]}}));
            await output.FlushAsync();
        }
        return "";
    }
    static async Task<string> FetchAgyTier(ProcessStartInfo usage){
        try{
            if(!agyAcp.TryGetValue(usage.FileName,out var modified)||modified!=File.GetLastWriteTimeUtc(usage.FileName))return "";
            var dir=Path.Combine(LocalData.Folder,"TierCheck");
            LocalData.Prepare(dir);
            var psi=new ProcessStartInfo(usage.FileName,"acp --stdio"){
                WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8};
            psi.EnvironmentVariables.Clear();
            foreach(string key in usage.EnvironmentVariables.Keys)psi.EnvironmentVariables[key]=usage.EnvironmentVariables[key];
            using(var child=QuotaProcess.Start(psi,1)){
                child.BeginErrorReadLine();
                var task=TierExchange(child.StandardOutput,child.StandardInput,dir);
                try{
                    if(await Task.WhenAny(task,Task.Delay(12000))==task)return await task;
                    _=task.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                }finally{
                    child.StandardInput.Close();
                    if(!child.WaitForExit(1200))child.Kill();
                }
            }
        }catch{} // Optional metadata must not invalidate the usage result.
        return "";
    }
    internal static bool AdvertisesAccount(int id,string help,bool nested){
        if(id!=1&&id!=2)return false;
        string plain=Regex.Replace(help,@"\x1B\[[0-9;]*m","");
        string verb=id==1?(nested?"--status":"login"):(nested?"status":"auth");
        return Regex.IsMatch(plain,@"(?m)^[ \t]*"+verb+@"(?:[ \t]+|\r?$)");
    }
    // Use only metadata commands. No interactive fallback or retry. Keep the
    // normal quota command available on releases without an account command.
    static async Task<Tuple<int,string,string>> Metadata(ProcessStartInfo psi,string args,int timeout,int id){
        string prior=psi.Arguments;
        psi.Arguments=args;
        try{
            using(var child=QuotaProcess.Start(psi,id)){
                child.StandardInput.Close();
                var both=Task.WhenAll(child.StandardOutput.ReadToEndAsync(),child.StandardError.ReadToEndAsync());
                if(await Task.WhenAny(both,Task.Delay(timeout))!=both||!child.WaitForExit(250)){
                    try{child.Kill();}catch{}return null;
                }
                var output=await both;
                if(output[0].Length+output[1].Length>65536)return null;
                return Tuple.Create(child.ExitCode,output[0],output[1]);
            }
        }finally{psi.Arguments=prior;}
    }
    internal static void GoogleAuth(Provider p,string message,int code){
        if(code==0){
            SetEmail(p,GoogleEmail(message));
            p.signedIn=true;
        }else if(code==1&&Error(message)=="未登录")ClearProfile(p,"未登录");
    }
    // Never attach an account found only after the request to an earlier reading.
    // An identifier in the usage payload itself is authoritative. Otherwise both
    // metadata reads must agree. A missing ID leaves the quota unlabelled.
    internal static void ConfirmIdentity(Provider p,Provider before,Provider after){
        if(before.signedIn==false||after.signedIn==false||p.note=="未登录"){
            ClearProfile(p,"未登录");return;
        }
        if(before.note==ChangedAccount||after.note==ChangedAccount||p.note==ChangedAccount||
           new[]{p.accountKey,before.accountKey,after.accountKey}.Where(s=>s!="").Distinct().Count()>1||
           new[]{p.plan,before.plan,after.plan}.Where(s=>s!="").Distinct().Count()>1){
            ClearProfile(p,ChangedAccount);return;
        }
        if(before.accountKey!=""&&before.accountKey==after.accountKey){
            p.account=before.account;p.accountKey=before.accountKey;
            if(p.plan==""&&before.plan==after.plan)p.plan=before.plan;
            if(p.id!=2&&p.note=="未提供额度"&&p.plan=="Free")p.note="未订阅";
        }else if(p.id==2&&!p.HasValue()&&p.accountKey==""&&before.accountKey==""&&after.accountKey==""&&
            before.signedIn==true&&after.signedIn==true&&before.plan==after.plan&&p.plan==""){
            p.plan=before.plan;
        }
        ClaudeStatus(p);
    }
    static async Task Identify(ProcessStartInfo psi,Provider p){
        try{
            if(!accountCommands.TryGetValue(psi.FileName,out var verified)||
               verified!=File.GetLastWriteTimeUtc(psi.FileName))return;
            var result=await Metadata(psi,p.id==1?"login --status":"auth status",4000,p.id);
            if(result==null)return;
            if(p.id==1){
                GoogleAuth(p,String.IsNullOrWhiteSpace(result.Item2)?result.Item3:result.Item2,result.Item1);
            }else ClaudeAuth(p,result.Item2,result.Item1);
        }catch{} // Optional metadata must not erase a valid usage result.
    }
    internal static bool Advertises(string help,int id){
        if(id==2)return help.Contains("--input-format")&&help.Contains("stream-json")&&help.Contains("--no-session-persistence");
        string verb=id==1||id==6?"usage":id==0?"app-server":"quota";
        string plain=Regex.Replace(help,@"\x1B\[[0-9;]*m","");
        return Regex.IsMatch(plain,@"(?m)^[ \t]*(?:(?:grok|agy|codex|mmx)(?:\.exe)?[ \t]+)?"+verb+@"(?:[ \t]+|\r?$)");
    }
    static async Task<bool> Supports(ProcessStartInfo psi,int id){
        if(id!=0&&id!=1&&id!=2&&id!=6&&id!=10)return true;
        string args=psi.Arguments;
        var entry=psi.FileName;
        bool node=id==10&&args.StartsWith("\"");
        if(node)entry=args.Split('"')[1];
        var modified=File.GetLastWriteTimeUtc(entry);
        if(capabilities.TryGetValue(entry,out var last)&&last==modified)return true;
        var help=await Metadata(psi,node?"\""+entry+"\" --help":"--help",8000,id);
        if(help==null||help.Item1!=0)return false;
        string text=help.Item2+"\n"+help.Item3;
        if(id==6&&Regex.IsMatch(text,@"(?m)^\s+agent\s+")){
            var sub=await Metadata(psi,"agent --help",4000,id);
            if(sub!=null&&sub.Item1==0&&Regex.IsMatch(sub.Item2+"\n"+sub.Item3,@"(?m)^\s+stdio\s+")&&
                (sub.Item2+sub.Item3).Contains("--no-leader"))grokAgents[entry]=modified;
        }
        if(!Advertises(text,id)&&!(id==6&&grokAgents.TryGetValue(entry,out var when)&&when==modified))return false;
        if(id==1&&Regex.IsMatch(text,@"(?m)^\s+acp\s+"))agyAcp[entry]=modified;
        if(AdvertisesAccount(id,text,false)){
            try{
                var sub=await Metadata(psi,id==1?"login --help":"auth --help",4000,id);
                if(sub!=null&&sub.Item1==0&&AdvertisesAccount(id,sub.Item2+"\n"+sub.Item3,true))
                    accountCommands[entry]=modified;
            }catch{}
        }
        capabilities[entry]=modified;return true;
    }
    internal static void FilterEnvironment(ProcessStartInfo psi){
        foreach(string key in psi.EnvironmentVariables.Keys.Cast<string>().ToArray()){
            if(Regex.IsMatch(key,@"(?i)(?:_KEY|_TOKEN|_PASSWORD|_SECRET|_CREDENTIALS|_AUTH_TOKEN)$|^(?:AIQUOTA_|NODE_OPTIONS$|NODE_PATH$|PYTHONPATH$|CODEX_HOME$|CLAUDE_CONFIG_DIR$|GH_CONFIG_DIR$|GROK_HOME$|AGY_HOME$|ANTHROPIC_BASE_URL$|OPENAI_BASE_URL$)"))
                psi.EnvironmentVariables.Remove(key);
        }
    }
    internal static string ConfigFolder(string path){
        if(String.IsNullOrWhiteSpace(path))throw new IOException();
        path=path.Trim().Replace('/','\\');
        if(!LocalData.LocalPath(path))throw new IOException();
        path=Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
        LocalData.Validate(path);
        if(!Directory.Exists(path))throw new IOException();
        using(var me=WindowsIdentity.GetCurrent())
            if(!me.User.Equals(Directory.GetAccessControl(path).GetOwner(typeof(SecurityIdentifier))))throw new IOException();
        return path;
    }
    internal static bool ConfigureProfile(ProcessStartInfo psi,int id){
        string key=id==1?"AGY_HOME":id==2?"CLAUDE_CONFIG_DIR":id==3?"GH_CONFIG_DIR":id==6?"GROK_HOME":null;
        var path=key==null?null:psi.EnvironmentVariables[key];
        FilterEnvironment(psi);
        if(String.IsNullOrEmpty(path))return true;
        try{
            psi.EnvironmentVariables[key]=ConfigFolder(path);
            return true;
        }catch{return false;}
    }
    static void Finish(Process child,int graceMs){
        using(child){
            try{child.StandardInput.Close();}catch{}
            try{if(!child.WaitForExit(graceMs)){child.Kill();child.WaitForExit(500);}}catch{}
        }
    }
    static async Task Read(Provider p,string path,string args,Action<Provider,string> parse,string profile=null,int timeoutMs=25000){
        if(path==null)return;
        string source="cli:"+p.id;
        if(!p.removable){
            string key=p.id==1?"AGY_HOME":p.id==2?"CLAUDE_CONFIG_DIR":p.id==3?"GH_CONFIG_DIR":p.id==6?"GROK_HOME":null;
            p.cliHome=profile??(key==null?null:Environment.GetEnvironmentVariable(key))??"";
        }
        if(Paused(source)){p.note=RateLimited;p.skipped=true;return;}
        try{
            if(!LocalData.LocalPath(path))throw new InvalidDataException();
            using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
            if(!Publisher.Allowed(p.id,path,args)){
                p.note=p.id==10?"MiniMax CLI 尚未获本机信任，见接入说明":"未能确认官方签名，已跳过查询";
                return;
            }
            var psi=new ProcessStartInfo(path,args){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardInput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)};
            psi.EnvironmentVariables["AGY_CLI_DISABLE_AUTO_UPDATE"]="1";
            psi.EnvironmentVariables["GH_PROMPT_DISABLED"]="1";psi.EnvironmentVariables["GH_NO_UPDATE_NOTIFIER"]="1";
            psi.EnvironmentVariables["NO_COLOR"]="1";
            if(p.id==2){
                psi.EnvironmentVariables["DISABLE_TELEMETRY"]="1";
                psi.EnvironmentVariables["DISABLE_AUTOUPDATER"]="1";
                psi.EnvironmentVariables["CLAUDE_CODE_DISABLE_NONESSENTIAL_TRAFFIC"]="1";
            }
            if(p.id==6){
                foreach(string key in psi.EnvironmentVariables.Keys.Cast<string>().Where(k=>k.StartsWith("GROK_",StringComparison.OrdinalIgnoreCase)&&
                    !k.Equals("GROK_HOME",StringComparison.OrdinalIgnoreCase)).ToArray())psi.EnvironmentVariables.Remove(key);
            }
            if(profile==null){
                if(!ConfigureProfile(psi,p.id)){p.note="无法确认账号目录";return;}
            }else{
                var key=SignIn.ProfileKey(p.id);
                if(key=="")throw new InvalidDataException();
                FilterEnvironment(psi);
                psi.EnvironmentVariables[key]=ConfigFolder(profile);
                if(p.id==2)psi.WorkingDirectory=profile;
            }
            if(!await Supports(psi,p.id)){p.note="当前客户端未提供此查询方式";return;}
            bool grokAgent=p.id==6&&grokAgents.TryGetValue(path,out var modified)&&modified==File.GetLastWriteTimeUtc(path);
            if(grokAgent)psi.Arguments=GrokAgent;
            Provider before=null;
            if(p.id==1||p.id==2){
                before=new Provider(p.id,p.name,p.via,p.detected);
                await Identify(psi,before);
                if(before.signedIn==false){ClearProfile(p,"未登录");return;}
                p.signedIn=before.signedIn;
            }
            Task<string> tier=null;
            if(p.id==1&&NeedTier(before.accountKey,Now))
                tier=FetchAgyTier(psi);
            var child=QuotaProcess.Start(psi,p.id);
            bool drain=false;
            // Keep any late error response from changing an already timed-out result.
            var status=new Provider(p.id,p.name,p.via,p.detected);
                try{
                    var pending=Run(child,p.id==0,status,grokAgent);
                    // Google usage can take over 25 seconds even on a successful direct CLI call.
                    if(await Task.WhenAny(pending,Task.Delay(timeoutMs))!=pending){
                        p.note="查询超时，请稍后重试";
                        if(before!=null)p.accountKey=before.accountKey;
                        _=pending.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                        return;
                    }
                    string output=await pending;
                    if(status.note!="")p.note=status.note;
                    if(p.id==2&&status.note!=ChangedAccount){
                        p.account=status.account;p.accountKey=status.accountKey;p.plan=status.plan;
                    }
                    if(output!=null&&output.Length<1048576&&status.note!=ChangedAccount)parse(p,output);
                    drain=p.id==1&&p.HasValue();
                }finally{
                    if(drain)_=Task.Run(()=>Finish(child,4000));
                    else Finish(child,350);
                }
            if(grokAgent&&p.note=="客户端不支持用量查询"){
                var help=await Metadata(psi,"--help",4000,p.id);
                if(help!=null&&help.Item1==0&&Advertises(help.Item2+"\n"+help.Item3,6)){
                    psi.Arguments=args;
                    var fallback=QuotaProcess.Start(psi,p.id);
                    try{
                        var pending=Run(fallback,false,p);
                        if(await Task.WhenAny(pending,Task.Delay(10000))!=pending){
                            p.note="查询超时，请稍后重试";return;
                        }
                        var output=await pending;
                        if(output!=null&&output.Length<1048576){p.note="";parse(p,output);}
                    }finally{Finish(fallback,350);}
                }
            }
            if(before!=null){
                var label=tier==null?"":await tier;
                var after=new Provider(p.id,p.name,p.via,p.detected);
                if((before.accountKey!=""||p.id==2&&before.plan!="")&&p.note!="未登录"&&p.note!=RateLimited)await Identify(psi,after);
                ConfirmIdentity(p,before,after);
                if(p.id==1&&p.accountKey!=""&&p.accountKey==before.accountKey&&p.accountKey==after.accountKey){
                    p.plan=ResolveTier(p.accountKey,p.plan,label,Now);
                }
                if(p.note==RateLimited&&before.accountKey!="")p.accountKey=before.accountKey;
            }
            if(p.id==3&&p.accountKey!=""){
                try{
                    var accounts=await Metadata(psi,"auth status --hostname github.com --no-refresh --json hosts --jq \"[.hosts[\\\"github.com\\\"][]? | {login,active,state}]\"",3000,p.id);
                    if(accounts?.Item1==0)GithubAccounts(p,accounts.Item2);
                }catch{} // Optional local metadata, no token access or account switching.
            }
            if(!p.HasValue()&&p.note=="")p.note="未提供额度";
            }
        }catch(InvalidDataException){p.note="组件校验失败，请重新获取官方组件";}
        catch(Exception){p.note="读取失败，请检查客户端版本及登录状态";}
        finally{if(p.note==RateLimited)Pause(source);}
    }
    internal static async Task ReadAllCodex(Provider p,Detection d,Action<Provider> progress=null){
        await ReadCodex(p,d);
        await ReadExtras(p,d.Codex,"app-server --listen stdio://",OpenAI,progress);
    }
    static Task ReadExtras(Provider p,string tool,string args,Action<Provider,string> parse,Action<Provider> progress){
        if(tool==null||!p.independent)return Task.CompletedTask;
        return ReadProfiles(p,SignIn.ExtraHomes(p.id),extra=>Read(extra,tool,args,parse,ConfigFolder(extra.profileHome)),progress);
    }
    // Enumerate the current set, including during cooldown. Never resurrect
    // detached profiles from the previous round or query one just to label it.
    internal static async Task ReadProfiles(Provider p,string[] homes,Func<Provider,Task> read,Action<Provider> progress=null){
        p.profilesListed=true;
        if(homes.Length==0)return;
        bool limited=p.note==RateLimited||p.alternate?.note==RateLimited;
        p.OrderWindows();p.updatedAt=Now;
        foreach(var home in homes)p.extraAccounts.Add(new Provider(p.id,p.name,p.name,true,"正在查询…"){
            profileHome=home,pending=true,skipped=true});
        for(int i=0;i<homes.Length;i++){
            var placeholder=p.extraAccounts[i];
            if(limited){
                placeholder.note=RateLimited;placeholder.pending=false;
                continue;
            }
            if(progress!=null){
                var preview=p.AccountSnapshot();
                preview.pending=true;preview.partial=true;
                progress(preview);
            }
            var extra=new Provider(p.id,p.name,p.name,true){profileHome=homes[i]};
            try{await read(extra);}
            catch(IOException){extra.note="无法确认账号目录";}
            catch(UnauthorizedAccessException){extra.note="无法确认账号目录";}
            limited=extra.note==RateLimited;
            if(extra.accountKey!=""&&p.Accounts().Any(q=>q.HasValue()&&q.accountKey==extra.accountKey)){
                // Keep a removable record without transferring data to a different profile.
                extra.rows.Clear();extra.balances.Clear();extra.credits="";extra.accountKey="";
                extra.note="重复登录";
            }
            extra.OrderWindows();extra.updatedAt=Now;
            p.extraAccounts[i]=extra;
        }
    }
    internal static async Task ReadCodex(Provider p,Detection d){
        if(d.Codex==null)return;
        const string args="app-server --listen stdio://";
        var home=Environment.GetEnvironmentVariable("CODEX_HOME");
        if(String.IsNullOrWhiteSpace(home))home=Environment.GetEnvironmentVariable("CODEX_HOME",EnvironmentVariableTarget.User);
        var standard=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
        if(String.IsNullOrWhiteSpace(home)){
            await Read(p,d.Codex,args,OpenAI);return;
        }
        try{
            home=ConfigFolder(Environment.ExpandEnvironmentVariables(home.Trim()));
        }catch{p.note="无法确认 CODEX_HOME 目录";return;}
        var current=Read(p,d.Codex,args,OpenAI,home);
        if(!String.Equals(home,standard,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(standard)){
            var other=new Provider(0,"Codex","默认目录",true);
            await Task.WhenAll(current,Read(other,d.Codex,args,OpenAI));
            other.OrderWindows();
            if((other.accountKey==""||other.accountKey!=p.accountKey||!p.HasValue())&&
                (other.account!=""||other.HasValue()||other.otherAccounts.Count>0||other.note==RateLimited||
                other.note==QueryFailure||other.note.Contains("超时")))p.alternate=other;
        }else await current;
    }
    internal static int GoogleRetryDelay(string reason,long elapsed){
        if(reason!=QueryFailure||elapsed>=37000)return -1;
        return (int)Math.Max(1200,12000-elapsed);
    }
    static async Task ReadGoogle(Provider p,Detection d){
        var clock=Stopwatch.StartNew();
        await Read(p,d.Agy,"usage --json",Google,timeoutMs:45000);
        int retry=GoogleRetryDelay(p.note,clock.ElapsedMilliseconds);
        if(retry>=0&&!p.HasValue()){
            await Task.Delay(retry);
            long remaining=45000-clock.ElapsedMilliseconds;
            if(remaining>=6000){
                p.note="";
                await Read(p,d.Agy,"usage --json",Google,timeoutMs:(int)remaining);
            }
            return;
        }
        if(p.rows.Count!=0||d.FallbackAgy==null||!(p.note.StartsWith("未能确认官方签名")||p.note=="当前客户端未提供此查询方式"||p.note.StartsWith("读取失败")||p.note=="未提供额度"))return;
        p.note="";p.via="Antigravity";
        await Read(p,d.FallbackAgy,"usage --json",Google,timeoutMs:45000);
    }
    static Provider GoogleProvider(Detection d)=>new Provider(1,"Antigravity","Antigravity",d.Desktop||d.Ide||d.Agy!=null,d.Agy==null?"未安装额度查询组件":"","https://antigravity.google/docs/getting-started/?tab=cli");
    internal static async Task<Provider> GoogleQuota(Detection d){
        var p=GoogleProvider(d);
        await ReadGoogle(p,d);
        p.OrderWindows();
        p.updatedAt=Now;
        return p;
    }
    internal static async Task ReadClaude(Provider p,Detection d,Action<Provider> progress=null){
        const string control="-p --input-format stream-json --output-format stream-json --verbose --no-session-persistence --strict-mcp-config --tools \"\" --disable-slash-commands --setting-sources \"\"";
        await Read(p,d.ClaudeCli,control,ClaudeUsage);
        await ReadExtras(p,d.ClaudeCli,control,ClaudeUsage,progress);
    }
    static Dictionary<int,Provider> Sources(Detection d){
        // IDs 4 (Cursor) and 5 (Gemini) are retired. IDs are stable across installs, never array positions.
        return new[]{
            new Provider(0,"Codex","Codex",d.Codex!=null,d.Codex==null?"未安装额度查询组件":"","https://openai.com/codex/"),
            GoogleProvider(d),
            new Provider(2,"Claude","Claude",d.Claude||d.ClaudeCli!=null,d.ClaudeCli==null?"未安装额度查询组件":"","https://code.claude.com/docs/en/setup"),
            new Provider(3,"Copilot","GitHub",d.Gh!=null||d.Copilot,d.Gh==null?"未安装额度查询组件":"","https://cli.github.com/"),
            new Provider(6,"Grok","Grok",d.Grok!=null||d.GrokBot||d.Cursor,d.Grok==null?"未安装额度查询组件":"","https://docs.grok.com/build/agents-window/help/getting-started/install"),
            new Provider(7,"DeepSeek","API 余额",false,"未连接","https://platform.deepseek.com/"),
            Plan(8,"Kimi Code",d.KimiDesktop),
            Plan(9,"智谱 ZCode",d.ZCodeDesktop),
            Plan(10,"MiniMax Code",d.MiniDesktop,d.Mmx!=null)}.ToDictionary(p=>p.id);
    }
    internal static async Task<Provider> SingleAccountSource(int id){
        var d=new Detection();
        return (await ReadSource(Sources(d)[id],d)).WithAvailableAccount();
    }
    static async Task<Provider> ReadSource(Provider p,Detection d,Action<Provider> progress=null){
        switch(p.id){
            case 0:await ReadAllCodex(p,d,progress);break;
            case 2:await ReadClaude(p,d,progress);break;
            case 3:await Read(p,d.Gh,"api --hostname github.com /copilot_internal/user",Github);break;
            case 6:await Read(p,d.Grok,"usage --json",GrokUsage);break;
            case 7:await QueryDeepSeek(p);break;
            case 8:case 9:case 10:await QueryPlan(p,d);break;
            default:throw new ArgumentOutOfRangeException();
        }
        p.OrderWindows();if(p.updatedAt==0)p.updatedAt=Now;return p;
    }
    public static async Task<Provider[]> Collect(IProgress<Provider[]> progress=null,GoogleFlight flight=null) {
        var d=new Detection();
        var google=(flight??new GoogleFlight()).Start(()=>GoogleQuota(d),Now);
        var all=Sources(d);
        // Expose only finished providers to the UI. Do not share rows still being mutated.
        var preview=all.Values.Select(p=>new Provider(p.id,p.name,p.via,p.detected,p.note==""?"正在查询…":p.note,p.action){pending=true}).ToDictionary(p=>p.id);
        if(d.Agy!=null){
            preview[1].starting=true;
            progress?.Report(preview.OrderBy(k=>k.Key).Select(k=>k.Value).ToArray());
        }
        void Publish(Provider account){
            lock(preview){
                preview[account.id]=account;
                progress?.Report(preview.OrderBy(k=>k.Key).Select(k=>k.Value).ToArray());
            }
        }
        Action<Provider> publish=progress==null?null:(Action<Provider>)Publish;
        var tasks=all.Values.ToDictionary(p=>p.id,
            p=>p.id==1?google:Task.Run(()=>ReadSource(p,d,publish)));
        while(tasks.Count>0){
            await Task.WhenAny(tasks.Values);
            bool changed=false;
            foreach(var id in tasks.Where(t=>t.Value.IsCompleted).Select(t=>t.Key).ToArray()){
                var p=all[id];
                try{
                    all[id]=p=await tasks[id];
                }catch{p.rows.Clear();p.balances.Clear();p.note="查询失败";}
                lock(preview)preview[id]=p;
                tasks.Remove(id);
                changed|=p.HasValue();
            }
            if(tasks.Count>0&&(changed||(tasks.Count==1&&tasks.ContainsKey(1))))
                lock(preview)progress?.Report(preview.OrderBy(k=>k.Key).Select(k=>k.Value).ToArray());
        }
        return all.OrderBy(k=>k.Key).Select(k=>k.Value).ToArray();
    }
}
}
