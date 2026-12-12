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

namespace Quota {
internal sealed class Bucket {
    public string key, group, period;
    public double left;
    public long? reset;
}
internal sealed class RegionStatus {
    public string label,note;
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
    internal int sessionCount=-1;
    public List<string> otherAccounts=new List<string>();
    public Provider alternate;
    public bool HasValue()=>rows.Count>0||balances.Count>0;
    public List<Balance> balances=new List<Balance>();
    public int id;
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
internal static class RefreshPolicy {
    internal static Provider Merge(Provider previous,Provider current){
        if(current.pending)return previous;
        if(current.HasValue()||!previous.HasValue()||current.id!=previous.id)return current;
        bool temporary=current.note==Readers.QueryFailure||current.note.Contains("超时")||
            current.note.Contains("请求过于频繁")||current.note.Contains("额度服务返回异常");
        if(!temporary||current.account!=""&&current.account!=previous.account||
            current.plan!=""&&current.plan!=previous.plan)return current;
        // Never mutate a provider still held by a running query or another
        // progress message. Keep its original successful timestamp.
        return previous.LastSuccessful(current.note);
    }
    public static long Next(long started,int minutes,Provider[] items){
        long due=started+minutes*60;
        foreach(var p in items)foreach(var row in p.rows)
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
    static void Add(Provider p,string key,string group,string period,double? value,long? reset) {
        if(value==null||value<0||value>100||p.rows.Any(r=>r.key==key)||p.rows.Count>=20)return;
        p.rows.Add(new Bucket{key=key,group=group,period=period,left=Math.Round(value.Value,2),reset=reset});
    }
    internal const string QueryFailure="查询失败，请检查网络和客户端登录状态";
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
    static string Error(string s){
        s=s.ToLowerInvariant();
        if(s.Contains("429")||s.Contains("too many")||s.Contains("rate limit exceeded"))return RateLimited;
        if(s.Contains("unauth")||s.Contains("login")||s.Contains("sign in")||s.Contains("not logged")||s.Contains("401"))return "请先在官方客户端登录，再刷新";
        if(s.Contains("403")||s.Contains("forbidden"))return "当前账号无权查询，请检查授权";
        if(s.Contains("404")||s.Contains("not found"))return "未找到可用的订阅额度";
        if(s.Contains("api key"))return "此登录方式未提供订阅额度";
        if(s.Contains("unknown command")||s.Contains("unrecognized subcommand")||s.Contains("unexpected argument")||s.Contains("unknown option"))return "当前客户端未提供此查询方式";
        return QueryFailure;
    }
    public static void Google(Provider p,string json){
        var reply=Parse(json);var command=Get(reply,"command");
        if(Str(reply,"status")!="SUCCESS"||Str(command,"name")!="usage"||(Num(reply,"num_turns")??Num(reply,"numTurns"))!=0){
            p.note=Error(Str(reply,"response"));return;
        }
        foreach(var group in Items(Get(command,"data"),"groups")){
            foreach(var b in Items(group,"buckets")){
                var id=Str(b,"id");var w=Str(b,"window");
                if(id.Length==0||id.Length>64||!id.All(c=>char.IsLetterOrDigit(c)||c=='-'||c=='_'))continue;
                string name=id.StartsWith("gemini-")?"Gemini":id.StartsWith("3p-")?"Claude 与 GPT":"其他模型";
                if(w!="weekly"&&w!="5h")continue;
                Add(p,id,name,w=="weekly"?"每周":"5 小时",(Num(b,"remaining_fraction")??Num(b,"remainingFraction"))*100,Date(Str(b,"reset_time"))??Date(Str(b,"resetTime")));
            }
        }
    }
    public static void GrokUsage(Provider p,string json){
        var root=Parse(json);
        var q=Get(root,"billingConfig")??Get(root,"billing_config")??root;
        var window=Get(q,"currentPeriod")??Get(q,"current_period");
        string period=Str(window,"periodType")+Str(window,"period_type");
        var used=Number(q,"creditUsagePercent")??Number(q,"credit_usage_percent");
        if(used!=null){
            string label=period.EndsWith("WEEKLY")?"每周":period.EndsWith("MONTHLY")?"每月":"当前周期";
            Add(p,"grok-credits","Grok Build",label,100-used,Date(Str(window,"end")));
        }else{
            var cap=Number(Get(q,"monthlyLimit")??Get(q,"monthly_limit"),"val");
            var count=Number(Get(q,"used"),"val");
            if(cap>0&&count>=0&&count<=cap)
                Add(p,"grok-month","Grok Build","每月",100-count*100/cap,Date(Str(q,"billingPeriodEnd"))??Date(Str(q,"billing_period_end")));
        }
        if(p.rows.Count==0)p.note="未返回可核实的套餐额度";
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
            if(account==null)p.note="请先在 Codex 登录";
            else if(Str(account,"type")!="chatgpt")p.note="当前登录方式不提供 ChatGPT 额度";
            else{
                p.account=MaskAccount(email);
                p.plan=PlanLabel(account);
            }
        }
        string activeId=Str(sessionResult,"activeSessionId");
        if(Get(sessionResult,"sessions") is object[] listed)p.sessionCount=listed.Length;
        foreach(var session in Items(sessionResult,"sessions")){
            var address=Str(session,"email");
            bool active=Get(session,"isActive") as bool?==true||activeId!=""&&Str(session,"sessionId")==activeId;
            if(active){
                if(email!=""&&address!=""&&!String.Equals(email,address,StringComparison.OrdinalIgnoreCase)){
                    p.note="登录账号已变化，请刷新";p.plan="";p.account="";
                }else if(p.account==""&&p.note=="")p.account=MaskAccount(address);
            }else{
                var label=MaskAccount(address);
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
        var seen=new HashSet<string>();
        foreach(var pair in groups){
            var g=pair.Value;if(g==null)continue;
            string id=LimitId(g);if(id=="")id=pair.Key;
            if(id=="")continue;
            if(id.Equals("codex",StringComparison.OrdinalIgnoreCase))id="codex";
            if(id.Length>48||!id.All(c=>char.IsLetterOrDigit(c)||"-_ .".Contains(c)))continue;
            if(!seen.Add(id))continue;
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
                Add(p,id+"-"+field,id=="codex"?"Codex":id,period,100-(Num(w,"usedPercent")??Num(w,"used_percent")),Epoch(w,"resetsAt")??Epoch(w,"resets_at"));
            }
        }
        if(p.rows.Count>0&&!p.rows.Any(r=>r.group=="Codex")){
            p.rows.Clear();p.note="未返回 Codex 主额度";
        }
    }
    public static void Github(Provider p,string json){
        var data=Parse(json);
        var q=Get(Get(data,"quota_snapshots"),"premium_interactions");
        if(q==null){p.note="账号未返回高级请求额度";return;}
        if(Get(q,"unlimited") as bool?==true){p.note="高级请求不限量";return;}
        var total=Num(q,"entitlement");
        if(!(total>0)){p.note="已连接 GitHub，未返回有效额度上限";return;}
        Add(p,"copilot","高级请求","每月",Num(q,"percent_remaining")??Num(q,"remaining")*100/total,Epoch(q,"quota_reset_at")??Date(Str(data,"quota_reset_date")));
    }
    public static void ClaudeUsage(Provider p,string json){
        var data=Parse(json);
        if(Get(data,"rate_limits_available") as bool?==false){p.note="已连接 Claude Code，当前登录未提供额度";return;}
        var limits=Get(data,"rate_limits")??Get(data,"rateLimits");
        foreach(string field in new[]{"five_hour","seven_day","seven_day_opus","seven_day_sonnet"}){
            var window=Get(limits,field);
            var consumed=Number(window,"utilization")??Number(window,"used_percentage");
            var when=Date(Str(window,"resets_at"))??Epoch(window,"resets_at");
            string title=field.EndsWith("opus")?"Opus":field.EndsWith("sonnet")?"Sonnet":"Claude";
            Add(p,"claude-"+field,title,field=="five_hour"?"5 小时":"每周",100-consumed,when);
        }
        if(p.rows.Count==0)p.note="当前 Claude Code 未返回可识别的额度";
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
            if(Str(r,"subtype")=="success"&&Get(r,"response")!=null)return Json(Get(r,"response"));
            p.note=Error(Str(r,"error"));return null;
        }
        p.note="当前 Claude Code 未提供只读查询接口";return null;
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
    static async Task<string> Run(Process child,bool codex,Provider p){
        var errors=child.StandardError.ReadToEndAsync();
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
            p.note=p.id==6&&err.Contains("can't show")?"当前 Grok CLI 无法查询套餐额度":Error(err+output);
            return null;
        }
        return output;
    }
    // A CLI without the subcommand may interpret a bare word as a new prompt.
    // Check advertised commands before sending any request, independent of version.
    static readonly ConcurrentDictionary<string,DateTime> capabilities=new ConcurrentDictionary<string,DateTime>();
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
        psi.Arguments=node?"\""+entry+"\" --help":"--help";
        try{
            using(var child=Process.Start(psi)){
                child.StandardInput.Close();
                var output=child.StandardOutput.ReadToEndAsync();var error=child.StandardError.ReadToEndAsync();
                var both=Task.WhenAll(output,error);
                if(await Task.WhenAny(both,Task.Delay(8000))!=both||!child.WaitForExit(1000)){
                    try{child.Kill();}catch{}return false;
                }
                if(child.ExitCode!=0||!Advertises(string.Join("\n",await both),id))return false;
                capabilities[entry]=modified;return true;
            }
        }finally{psi.Arguments=args;}
    }
    internal static void FilterEnvironment(ProcessStartInfo psi){
        foreach(string key in psi.EnvironmentVariables.Keys.Cast<string>().ToArray()){
            if(Regex.IsMatch(key,@"(?i)(?:_KEY|_TOKEN|_PASSWORD|_SECRET|_CREDENTIALS|_AUTH_TOKEN)$|^(?:AIQUOTA_|NODE_OPTIONS$|NODE_PATH$|PYTHONPATH$|CODEX_HOME$|CLAUDE_CONFIG_DIR$|GH_CONFIG_DIR$|GROK_HOME$|AGY_HOME$|ANTHROPIC_BASE_URL$|OPENAI_BASE_URL$)"))
                psi.EnvironmentVariables.Remove(key);
        }
    }
    static void Finish(Process child,int graceMs){
        using(child){
            try{child.StandardInput.Close();}catch{}
            try{if(!child.WaitForExit(graceMs)){child.Kill();child.WaitForExit(500);}}catch{}
        }
    }
    static async Task Read(Provider p,string path,string args,Action<Provider,string> parse,string codexHome=null,int timeoutMs=25000){
        if(path==null)return;
        string source="cli:"+p.id;
        if(Paused(source)){p.note=RateLimited;return;}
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
            FilterEnvironment(psi);
            if(p.id==0&&codexHome!=null)psi.EnvironmentVariables["CODEX_HOME"]=codexHome;
            if(!await Supports(psi,p.id)){p.note="当前客户端未提供此查询方式";return;}
            var child=Process.Start(psi);
            bool drain=false;
            // Keep any late error response from changing an already timed-out result.
            var status=new Provider(p.id,p.name,p.via,p.detected);
                try{
                    var pending=Run(child,p.id==0,status);
                    // Google usage can take over 25 seconds even on a successful direct CLI call.
                    if(await Task.WhenAny(pending,Task.Delay(timeoutMs))!=pending){
                        p.note="查询超时，请稍后重试";
                        _=pending.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                        return;
                    }
                    string output=await pending;
                    if(status.note!="")p.note=status.note;
                    if(output!=null&&output.Length<1048576)parse(p,output);
                    drain=p.id==1&&p.HasValue();
                }finally{
                    if(drain)_=Task.Run(()=>Finish(child,4000));
                    else Finish(child,350);
                }
            if(p.rows.Count==0&&p.note=="")p.note="未返回可显示的额度窗口";
            }
        }catch(InvalidDataException){p.note="组件校验失败，请重新获取官方组件";}
        catch(Exception){p.note="读取失败，请检查客户端版本及登录状态";}
        finally{if(p.note==RateLimited)Pause(source);}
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
            home=Environment.ExpandEnvironmentVariables(home.Trim()).Replace('/','\\');
            if(!LocalData.LocalPath(home))throw new IOException();
            home=Path.GetFullPath(home).TrimEnd(Path.DirectorySeparatorChar);
            LocalData.Validate(home);
            if(!Directory.Exists(home))throw new IOException();
            using(var me=System.Security.Principal.WindowsIdentity.GetCurrent())
                if(!me.User.Equals(Directory.GetAccessControl(home).GetOwner(typeof(System.Security.Principal.SecurityIdentifier))))throw new IOException();
        }catch{p.note="无法确认 CODEX_HOME 目录";return;}
        var current=Read(p,d.Codex,args,OpenAI,home);
        if(!String.Equals(home,standard,StringComparison.OrdinalIgnoreCase)&&Directory.Exists(standard)){
            var other=new Provider(0,"Codex","默认目录",true);
            await Task.WhenAll(current,Read(other,d.Codex,args,OpenAI));
            other.OrderWindows();
            if(other.account!=""||other.HasValue()||other.otherAccounts.Count>0)p.alternate=other;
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
        if(p.rows.Count!=0||d.FallbackAgy==null||!(p.note.StartsWith("未能确认官方签名")||p.note=="当前客户端未提供此查询方式"||p.note.StartsWith("读取失败")||p.note=="未返回可显示的额度窗口"))return;
        p.note="";p.via="官方 CLI · 备用组件";
        await Read(p,d.FallbackAgy,"usage --json",Google,timeoutMs:45000);
    }
    static Provider GoogleProvider(Detection d)=>new Provider(1,"Antigravity",(d.Desktop?"桌面版 · ":"")+(d.Ide?"IDE · ":"")+(d.Bundled?"随附 CLI":d.Agy!=null?"官方 CLI":"缺少 CLI"),d.Desktop||d.Ide||d.Agy!=null,d.Agy==null?"安装提供 usage 查询的官方 CLI 后刷新":"","https://antigravity.google/docs/getting-started/?tab=cli");
    internal static async Task<Provider> GoogleQuota(Detection d){
        var p=GoogleProvider(d);
        await ReadGoogle(p,d);
        p.OrderWindows();
        p.updatedAt=Now;
        return p;
    }
    public static async Task<Provider[]> Collect(IProgress<Provider[]> progress=null,GoogleFlight flight=null) {
        var d=new Detection();
        var google=(flight??new GoogleFlight()).Start(()=>GoogleQuota(d),Now);
        var all=new[]{
            new Provider(0,"Codex","Codex App Server",d.Codex!=null,d.Codex==null?"未找到可用的 Codex 命令行程序":"","https://openai.com/codex/"),
            GoogleProvider(d),
            new Provider(2,"Claude",d.ClaudeCli!=null?"Claude Code":"Claude 桌面版",d.Claude||d.ClaudeCli!=null,d.ClaudeCli==null?"需要 Claude Code 的只读查询接口，桌面登录不等于 CLI 已授权":"","https://code.claude.com/docs/en/setup"),
            new Provider(3,"Copilot","GitHub CLI",d.Gh!=null||d.Copilot,d.Gh==null?"需要 GitHub CLI 并登录 GitHub":"","https://cli.github.com/"),
            new Provider(4,"Cursor","Cursor 编辑器",d.Cursor,"尚未接入订阅授权","https://cursor.com/download"),
            new Provider(5,"Gemini","Gemini CLI",d.Gemini,"独立工具，个人额度请查看 Antigravity","https://geminicli.com/docs/get-started/installation/"),
            new Provider(6,"Grok Build",d.Grok!=null?"Grok Build CLI":"Grok Bot",d.Grok!=null||d.GrokBot,d.Grok==null?"未找到 Grok Build CLI":"","https://docs.grok.com/build/agents-window/help/getting-started/install"),
            new Provider(7,"DeepSeek","API 余额",false,"请在本机授权后查询余额","https://platform.deepseek.com/"),
            Plan(8,"Kimi Code",d.KimiDesktop),
            Plan(9,"智谱 ZCode",d.ZCodeDesktop),
            Plan(10,"MiniMax Code",d.MiniDesktop,d.Mmx!=null)};
        // Expose only finished providers to the UI. Do not share rows still being mutated.
        var preview=all.Select(p=>new Provider(p.id,p.name,p.via,p.detected,p.note==""?"正在查询…":p.note,p.action){pending=true}).ToArray();
        var tasks=new Dictionary<int,Task>{
            [7]=Task.Run(()=>QueryDeepSeek(all[7])),
            [8]=Task.Run(()=>QueryPlan(all[8],d)),[9]=Task.Run(()=>QueryPlan(all[9],d)),[10]=Task.Run(()=>QueryPlan(all[10],d)),
            [2]=Task.Run(()=>Read(all[2],d.ClaudeCli,"-p --input-format stream-json --output-format stream-json --verbose --no-session-persistence --strict-mcp-config --tools \"\" --disable-slash-commands --setting-sources \"\"",ClaudeUsage)),
            [0]=Task.Run(()=>ReadCodex(all[0],d)),
            [1]=google,
            [3]=Task.Run(()=>Read(all[3],d.Gh,"api --hostname github.com /copilot_internal/user",Github)),
            [6]=Task.Run(()=>Read(all[6],d.Grok,"usage --json",GrokUsage))
        };
        foreach(var p in all)if(!tasks.ContainsKey(p.id))preview[p.id]=p;
        if(d.Agy!=null){
            preview[1].starting=true;
            progress?.Report(preview.ToArray());
        }
        while(tasks.Count>0){
            await Task.WhenAny(tasks.Values);
            bool changed=false;
            foreach(var id in tasks.Where(t=>t.Value.IsCompleted).Select(t=>t.Key).ToArray()){
                var p=all[id];
                try{
                    if(id==1)all[id]=p=await google;
                    else {await tasks[id];p.OrderWindows();p.updatedAt=Now;}
                }catch{p.rows.Clear();p.balances.Clear();p.note="查询失败，请检查授权";}
                preview[id]=p;tasks.Remove(id);
                changed|=p.HasValue();
            }
            if(tasks.Count>0&&(changed||(tasks.Count==1&&tasks.ContainsKey(1))))progress?.Report(preview.ToArray());
        }
        return all;
    }
}
}
