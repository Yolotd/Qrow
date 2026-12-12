using System;
using System.Text;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Threading.Tasks;
using System.Security.Cryptography;

namespace Quota {
internal sealed class Bucket {
    public string key, group, period;
    public double left;
    public long? reset;
}
internal sealed class Provider {
    public int id;
    public string name,via,plan="",note="",action="";
    public bool detected;
    public List<Bucket> rows=new List<Bucket>();
    public Provider(int i,string n,string method,bool present,string msg="",string link=""){
        id=i;name=n;via=method;detected=present;note=msg;action=link;
    }
    public Bucket Primary(string selected) {
        return rows.FirstOrDefault(r=>r.key==selected)
            ??rows.FirstOrDefault(r=>r.key=="gemini-5h")
            ??rows.FirstOrDefault(r=>r.period=="5 小时")
            ??rows.FirstOrDefault();
    }
    public void OrderWindows(){
        rows=rows.GroupBy(r=>r.group).SelectMany(g=>g.OrderBy(r=>r.period=="5 小时"?0:1)).ToList();
    }
}
internal static partial class Readers {
    public const string AgyHash="63EEFC00E67F8CCDE8A0D24ABCB1AF4A6EBB275F81391FFD2D6393F67048E5368B4BCFA3FCF8EEB73AB219A8CA4AC03FC56EAE12AC1154F2507805CC9A0BD4AB";
    static string checkedFile;
    static DateTime checkedTime;
    static void CheckGoogle(string path){
        var time=File.GetLastWriteTimeUtc(path);
        if(path==checkedFile&&time==checkedTime)return;
        using(var f=File.OpenRead(path))using(var hash=SHA512.Create())
            if(BitConverter.ToString(hash.ComputeHash(f)).Replace("-","")!=AgyHash)throw new InvalidDataException();
        checkedFile=path;checkedTime=time;
    }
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
    static string Error(string s){
        s=s.ToLowerInvariant();
        if(s.Contains("429")||s.Contains("too many"))return "请求过于频繁，请稍后刷新";
        if(s.Contains("unauth")||s.Contains("login")||s.Contains("sign in")||s.Contains("not logged")||s.Contains("401"))return "请先在官方客户端登录，再刷新";
        if(s.Contains("403")||s.Contains("forbidden"))return "当前账号无权查询，请检查授权";
        if(s.Contains("404")||s.Contains("not found"))return "未找到可用的订阅额度";
        if(s.Contains("api key"))return "此登录方式未提供订阅额度";
        if(s.Contains("unknown command"))return "请更新官方命令行工具";
        return "查询失败，请检查网络和客户端登录状态";
    }
    public static void Google(Provider p,string json){
        var reply=Parse(json);var command=Get(reply,"command");
        if(Str(reply,"status")!="SUCCESS"||Str(command,"name")!="usage"||Num(reply,"num_turns")!=0){
            p.note=Error(Str(reply,"response"));return;
        }
        foreach(var group in Items(Get(command,"data"),"groups")){
            foreach(var b in Items(group,"buckets")){
                var id=Str(b,"id");var w=Str(b,"window");
                if(id.Length==0||id.Length>64||!id.All(c=>char.IsLetterOrDigit(c)||c=='-'||c=='_'))continue;
                string name=id.StartsWith("gemini-")?"Gemini":id.StartsWith("3p-")?"Claude 与 GPT":"其他模型";
                if(w!="weekly"&&w!="5h")continue;
                Add(p,id,name,w=="weekly"?"每周":"5 小时",Num(b,"remaining_fraction")*100,Date(Str(b,"reset_time")));
            }
        }
    }
    static readonly Dictionary<string,string> Plans=new Dictionary<string,string>{
        {"free","Free"},{"go","Go"},{"plus","Plus"},{"pro","Pro 200"},{"prolite","Pro 100"},{"promax","Pro 500"},{"business","Business"},{"team","Business"},{"edu","Edu"},{"enterprise","Enterprise"}};
    public static void OpenAI(Provider p,string json){
        object msg=Parse(json);
        var result=Get(msg,"result");if(result==null){p.note=Error(Str(Get(msg,"error"),"message"));return;}
        object main=Get(result,"rateLimits");
        var map=Get(result,"rateLimitsByLimitId") as IDictionary<string,object>;
        var groups=new List<object>();
        if(main!=null)groups.Add(main);
        if(map!=null)groups.AddRange(map.OrderBy(pair=>pair.Key=="codex"?0:1).Select(pair=>pair.Value));
        foreach(var g in groups){
            string plan=Str(g,"planType");
            if(p.plan==""&&Plans.TryGetValue(plan,out var label))p.plan=label;
            string id=Str(g,"limitId");if(id=="")id="codex";
            if(id.Length>48||!id.All(c=>char.IsLetterOrDigit(c)||"-_ .".Contains(c)))continue;
            foreach(var field in new[]{"primary","secondary"}){
                var w=Get(g,field); double? minutes=Num(w,"windowDurationMins");
                string period=minutes==10080?"每周":minutes==null||minutes<=0?"当前周期":minutes%1440==0?minutes/1440+" 天":minutes%60==0?minutes/60+" 小时":minutes+" 分钟";
                Add(p,id+"-"+field,id=="codex"?"Codex":id,period,100-Num(w,"usedPercent"),Epoch(w,"resetsAt"));
            }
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
    static async Task<string> Rpc(Process child){
        var w=child.StandardInput;
        await w.WriteLineAsync("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"quota_win\",\"title\":\"AI Quota\",\"version\":\"0.1.0\"},\"capabilities\":{\"experimentalApi\":true}}}");
        await w.FlushAsync();
        for(int i=0;i<64;i++){
            string line=await child.StandardOutput.ReadLineAsync();
            if(line==null||line.Length>1048576)break;
            var msg=Parse(line);if(Get(msg,"method")!=null)continue;
            var id=Num(msg,"id");
            if(id==2||Get(msg,"error")!=null)return line;
            if(id==1){
                await w.WriteLineAsync("{\"method\":\"initialized\",\"params\":{}}");
                await w.WriteLineAsync("{\"id\":2,\"method\":\"account/rateLimits/read\"}");
                await w.FlushAsync();
            }
        }
        throw new EndOfStreamException();
    }
    static async Task<string> Run(Process child,bool codex,Provider p){
        var errors=child.StandardError.ReadToEndAsync();
        if(codex)return await Rpc(child);
        child.StandardInput.Close();
        string output=await child.StandardOutput.ReadToEndAsync();
        string err=await errors;
        child.WaitForExit();
        if(child.ExitCode!=0||String.IsNullOrWhiteSpace(output)){
            p.note=p.id==6&&err.Contains("can't show")?"当前 Grok CLI 无法查询套餐额度":Error(err+output);
            return null;
        }
        return output;
    }
    static async Task Read(Provider p,string path,string args,Action<Provider,string> parse,bool check=false){
        if(path==null)return;
        try{
            if(check)CheckGoogle(path);
            var psi=new ProcessStartInfo(path,args){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardInput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)};
            psi.EnvironmentVariables["AGY_CLI_DISABLE_AUTO_UPDATE"]="1";
            psi.EnvironmentVariables["GH_PROMPT_DISABLED"]="1";psi.EnvironmentVariables["GH_NO_UPDATE_NOTIFIER"]="1";
            psi.EnvironmentVariables["NO_COLOR"]="1";
            foreach(string key in new[]{"AIQUOTA_KIMI_KEY","AIQUOTA_GLM_KEY"})psi.EnvironmentVariables.Remove(key);
            using(var child=Process.Start(psi)){
                try{
                    var pending=Run(child,p.id==0,p);
                    if(await Task.WhenAny(pending,Task.Delay(25000))!=pending){p.note="查询超时，请稍后重试";return;}
                    string output=await pending;
                    if(output!=null&&output.Length<1048576)parse(p,output);
                }finally{
                    try{child.StandardInput.Close();}catch{}
                    try{if(!child.WaitForExit(350))child.Kill();}catch{}
                }
            }
            if(p.rows.Count==0&&p.note=="")p.note="未返回可显示的额度窗口";
        }catch(InvalidDataException){p.note="组件校验失败，请重新获取官方组件";}
        catch(Exception){p.note="读取失败，请检查客户端版本及登录状态";}
    }
    public static async Task<Provider[]> Collect() {
        var d=new Detection();
        var all=new[]{
            new Provider(0,"Codex","Codex App Server",d.Codex!=null,d.Codex==null?"未找到可用的 Codex 命令行程序":"","https://openai.com/codex/"),
            new Provider(1,"Antigravity",(d.Desktop?"桌面版 · ":"")+(d.Ide?"IDE · ":"")+(d.Bundled?"随附 CLI":d.Agy!=null?"官方 CLI":"缺少 CLI"),d.Desktop||d.Ide||d.Agy!=null,d.Agy==null?"安装官方 CLI 1.5.22 或更高版本后刷新":"","https://antigravity.google/docs/getting-started/?tab=cli"),
            new Provider(2,"Claude",d.ClaudeCode?"Claude Code":"Claude 桌面版",d.Claude||d.ClaudeCode,d.ClaudeCode?"尚未接入 Claude Code 状态栏":"桌面版未提供已接入的额度数据源","https://claude.com/download"),
            new Provider(3,"Copilot","GitHub CLI",d.Gh!=null||d.Copilot,d.Gh==null?"需要 GitHub CLI 并登录 GitHub":"","https://cli.github.com/"),
            new Provider(4,"Cursor","Cursor 编辑器",d.Cursor,"尚未接入订阅授权","https://cursor.com/download"),
            new Provider(5,"Gemini","Gemini CLI",d.Gemini,"独立工具，个人额度请查看 Antigravity","https://geminicli.com/docs/get-started/installation/"),
            new Provider(6,"Grok",d.Grok!=null?"Grok CLI":"Grok Bot",d.Grok!=null||d.GrokBot,d.Grok==null?"未找到 Grok CLI":"","https://grok.com/"),
            new Provider(7,"DeepSeek","开发者平台",false,"API 余额尚未接入","https://platform.deepseek.com/"),
            Plan(8,"Kimi Code","AIQUOTA_KIMI_KEY","https://www.kimi.com/code/"),
            Plan(9,"智谱 GLM","AIQUOTA_GLM_KEY","https://bigmodel.cn/coding-plan/personal/usage"),
            new Provider(10,"MiniMax","Token Plan",d.Mmx!=null,d.Mmx==null?"请安装官方 mmx 并登录后重新检测":"","https://github.com/MiniMax-AI/cli")};
        await Task.WhenAll(
            QueryPlan(all[8]),QueryPlan(all[9]),
            Task.Run(()=>Read(all[10],d.Mmx,d.MmxArgs,MiniMax)),
            Task.Run(()=>Read(all[0],d.Codex,"app-server --listen stdio://",OpenAI)),
            Task.Run(()=>Read(all[1],d.Agy,"usage --json",Google,d.Bundled)),
            Task.Run(()=>Read(all[3],d.Gh,"api --hostname github.com /copilot_internal/user",Github)),
            Task.Run(()=>Read(all[6],d.Grok,"usage --json",(p,j)=>p.note="当前 Grok 返回格式尚未适配")));
        foreach(var p in all)p.OrderWindows();
        return all;
    }
}
}
