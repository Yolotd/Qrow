using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Linq;
using System.Threading.Tasks;

namespace Quota {
internal static partial class Readers {
    // Only credentials explicitly assigned to this app, never an editor's login database.
    internal sealed class PlanRoute {
        internal readonly int Id;
        internal readonly string Label,Variable,Url,Console;
        internal readonly bool Bearer;
        internal PlanRoute(int id,string label,string variable,string url,string console,bool bearer=true){
            Id=id;Label=label;Variable=variable;Url=url;Console=console;Bearer=bearer;
        }
    }
    // Exact destinations. No cross-region retries, no HTTP redirects, no shared key.
    internal static readonly PlanRoute[] Routes={
        new PlanRoute(8,"Kimi 国内","AIQUOTA_KIMI_KEY","https://api.kimi.com/coding/v1/usages","https://www.kimi.com/code/console"),
        new PlanRoute(8,"Kimi 海外","AIQUOTA_KIMI_GLOBAL_KEY","https://api.kimi.ai/coding/v1/usages","https://www.kimi.ai/code/console"),
        new PlanRoute(9,"智谱 BigModel","AIQUOTA_GLM_KEY","https://open.bigmodel.cn/api/monitor/usage/quota/limit","https://bigmodel.cn/coding-plan/personal/usage",false),
        new PlanRoute(9,"Z.ai 海外","AIQUOTA_ZAI_KEY","https://api.z.ai/api/monitor/usage/quota/limit","https://z.ai/manage-apikey/subscription",false),
        new PlanRoute(10,"MiniMax 国内","AIQUOTA_MINIMAX_CN_KEY","https://api.minimax.cn/v1/token_plan/remains","https://platform.minimax.cn/console/usage"),
        new PlanRoute(10,"MiniMax 海外","AIQUOTA_MINIMAX_GLOBAL_KEY","https://api.minimax.io/v1/token_plan/remains","https://platform.minimax.io/subscribe/token-plan"),
        new PlanRoute(7,"DeepSeek API","AIQUOTA_DEEPSEEK_KEY","https://api.deepseek.com/user/balance","https://platform.deepseek.com/api_keys")
    };
    static Provider Plan(int id,string name,string desktop,bool cli=false){
        bool present=Routes.Any(r=>r.Id==id&&Enumerable.Range(0,LocalData.PlanSlots).Any(slot=>
            File.Exists(Path.Combine(LocalData.Folder,LocalData.PlanVariable(r.Variable,slot)+".dat"))));
        string via=name;
        string reason="未连接";
        return new Provider(id,name,via,present||desktop!=null||cli,present||cli?"":reason,Routes.First(r=>r.Id==id).Console);
    }
    internal static bool RegionConflict(string a,string b){
        return !string.IsNullOrWhiteSpace(a)&&!string.IsNullOrWhiteSpace(b)&&String.Equals(a.Trim(),b.Trim(),StringComparison.Ordinal);
    }
    public static void ParsePlan(Provider p,string json){
        var data=Parse(json);
        if(Get(data,"error")!=null||Get(data,"success") as bool?==false||Number(data,"code")==1001||
           (Number(Get(data,"base_resp"),"status_code")??0)!=0){
            p.note="套餐服务未返回有效授权或额度";return;
        }
        // Only explicitly labelled account fields from this authorized response.
        var body=Get(data,"data");
        var emails=new[]{data,body,Get(body,"quota")}.SelectMany(part=>
            new[]{Str(Get(part,"user"),"email"),Str(Get(part,"account"),"email")})
            .Where(x=>AccountLabel(x)!="").Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if(emails.Length>1){ClearProfile(p,ChangedAccount);return;}
        if(emails.Length==1)SetEmail(p,emails[0]);
        if(p.id==7){
            foreach(var info in Items(data,"balance_infos")){
                string currency=Str(info,"currency");
                if(currency!="CNY"&&currency!="USD"||p.balances.Any(b=>b.currency==currency))continue;
                // /user/balance returns exact decimal strings. Do not add the
                // granted/topped-up components again or round through a double.
                string amount=Str(info,"total_balance");
                if(!System.Text.RegularExpressions.Regex.IsMatch(amount,@"\A-?[0-9]{1,24}(?:\.[0-9]{1,32})?\z"))continue;
                int point=amount.IndexOf('.');
                if(point<0)amount+=".00";
                else if(point==amount.Length-2)amount+="0";
                p.balances.Add(new Balance{currency=currency,amount=amount});
            }
            p.note=p.balances.Count==0?"未返回有效 API 余额":Get(data,"is_available") as bool?==false?"余额不足":"";
            return;
        }
        if(p.id==8)Kimi(p,json);else if(p.id==9)Glm(p,json);else if(p.id==10)MiniMax(p,json);
        if(!p.HasValue())p.note=p.id==8&&p.plan=="Free"?"未提供额度":"未返回可识别的套餐周期";
    }
    internal static void MergeRegion(Provider p,Provider result,PlanRoute route){
        if(p.id!=route.Id||result.id!=p.id)throw new InvalidDataException();
        bool global=route==Routes.Last(r=>r.Id==p.id);
        foreach(var b in result.rows){
            var label=route.Label+(result.plan==""?"":" · "+result.plan)+(b.group=="Coding Plan"||b.group=="Kimi"||b.group=="Token Plan"?"":" · "+b.group);
            Add(p,(global?"global-":"")+b.key,label,b.period,b.left,b.reset);
        }
        p.regions.Add(new RegionStatus{label=route.Label,plan=result.plan,connected=result.rows.Count>0,note=result.note});
        var labels=p.regions.Where(r=>r.connected).Select(r=>r.plan).Distinct().ToArray();
        p.plan=labels.Length==1?labels[0]:"";
    }
    sealed class PlanAccount {
        internal PlanRoute route;
        internal int slot;
        internal string key,problem="",identity,tag="";
    }
    // HMAC identifiers never leave this process. API credentials are case-sensitive.
    static string PlanIdentity(PlanRoute route,string key){
        using(var hmac=new System.Security.Cryptography.HMACSHA256(identitySecret))
            return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(route.Variable+"\n"+key)));
    }
    static Task QueryDeepSeek(Provider p,bool multi)=>QueryAccounts(p,LocalData.Folder,QueryRegion,multi);
    static async Task QueryPlan(Provider p,Detection d,bool multi){
        bool hasAuthorization=await QueryAccounts(p,LocalData.Folder,QueryRegion,multi);
        if(!hasAuthorization&&p.id==10&&d.Mmx!=null){
            p.via="MiniMax";p.note="";
            await Task.Run(()=>Read(p,d.Mmx,d.MmxArgs,MiniMax));
        }
    }
    internal static async Task<bool> QueryAccounts(Provider p,string folder,Func<PlanRoute,string,Task<Provider>> request,bool multi){
        var accounts=new System.Collections.Generic.List<PlanAccount>();
        foreach(var route in Routes.Where(r=>r.Id==p.id)){
            for(int slot=0;slot<LocalData.PlanSlots;slot++){
                var a=new PlanAccount{route=route,slot=slot};
                try{
                    a.key=LocalData.ReadPlanKey(folder,LocalData.PlanVariable(route.Variable,slot),out var tag);
                    a.tag=tag;
                    if(a.key==null)continue;
                    if(a.key.Length<8||a.key.Length>4096||a.key.Any(c=>c<33||c>126))throw new InvalidDataException();
                    a.identity=PlanIdentity(route,a.key);
                }catch{a.problem=route.Label+" · "+LocalData.PlanLabel(slot)+" 授权无法读取，请检查本机授权";}
                accounts.Add(a);
            }
        }
        if(accounts.Count==0)return false;
        p.detected=true;
        // Validate all slots before starting any request, including legacy stores.
        foreach(var a in accounts)
            if(accounts.Any(b=>b!=a&&RegionConflict(a.key,b.key)))a.problem="重复授权，已暂停查询";
        // Check duplicates across regions first. Limited mode sends only the primary request.
        // Other saved authorizations remain removable through PlanDialog.
        var primary=accounts.FirstOrDefault(a=>a.slot==0);
        if(!multi){
            primary=primary??accounts[0];
            accounts.RemoveAll(a=>a!=primary);
        }
        var results=await Task.WhenAll(accounts.Select(async a=>{
            if(a.problem!="")return new Provider(p.id,p.name,a.route.Label,true,a.problem);
            try{return await request(a.route,a.key);}
            catch{return new Provider(p.id,p.name,a.route.Label,true,QueryFailure);}
        }));
        // Slot zero belongs to its own region. A second region's primary is
        // a separate account, never another window of the first subscription.
        for(int i=0;i<accounts.Count;i++){
            var a=accounts[i];var result=results[i];
            var dest=a==primary?p:new Provider(p.id,p.name,a.route.Label,true);
            dest.action=a.route.Console;
            dest.account=a.slot==0&&accounts.Count==1?"":a.route.Label+" · "+LocalData.PlanLabel(a.slot);
            if(result.account!="")dest.account=dest.account==""?result.account:dest.account+" · "+result.account;
            dest.accountKey+=(a.identity??"invalid-"+a.route.Variable);
            dest.displayKey+=a.tag;
            dest.planOwner=result.accountKey;
            // The region and slot label survive a timeout even when the
            // upstream email is missing. Match only verified credentials.
            dest.slotLabelOnly=a.identity!=null&&a.tag!=""&&result.account==""&&result.accountKey=="";
            if(p.id==10)dest.credits=result.credits;
            if(p.id==7){
                dest.balances=result.balances;dest.note=result.note;dest.plan=result.plan;
            }else{
                MergeRegion(dest,result,a.route);
                dest.via=a.route.Label;dest.plan=result.plan;dest.note=result.note;
            }
            if(a!=primary){
                dest.OrderWindows();dest.updatedAt=Now;
                p.extraAccounts.Add(dest);
            }
        }
        // Even a disabled, damaged or extra-only slot is an explicit account
        // choice. Never silently add a different CLI identity to that profile.
        return true;
    }
    const int ResponseLimit=512*1024;
    internal static async Task<string> ReadPlanResponse(Stream stream){
        // Bound the wire bytes even for chunked replies with no Content-Length.
        var chunk=new byte[4096];
        using(var data=new MemoryStream()){
            for(;;){
                int count=await stream.ReadAsync(chunk,0,Math.Min(chunk.Length,ResponseLimit-(int)data.Length+1));
                if(count==0)break;
                if(data.Length+count>ResponseLimit)throw new InvalidDataException();
                data.Write(chunk,0,count);
            }
            int length=(int)data.Length;
            var bytes=data.GetBuffer();
            int offset=length>=3&&bytes[0]==0xef&&bytes[1]==0xbb&&bytes[2]==0xbf?3:0;
            return new UTF8Encoding(false,true).GetString(bytes,offset,length-offset);
        }
    }
    static async Task<Provider> QueryRegion(PlanRoute route,string key) {
        if(String.IsNullOrEmpty(key))return null;
        var p=new Provider(route.Id,"","",true);
        string source=route.Url+"#"+PlanIdentity(route,key);
        if(Paused(source)){p.note=RateLimited;return p;}
        try{
            if(key.Contains("\n")||key.Contains("\r")){p.note="套餐授权无效";return p;}
            var req=(HttpWebRequest)WebRequest.Create(route.Url);
            req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            req.CookieContainer=null;
            req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;
            req.Method="GET";req.Accept="application/json";req.Headers["Authorization"]=(route.Bearer?"Bearer ":"")+key;
            using(var timer=new System.Threading.Timer(_=>req.Abort(),null,15000,-1))
            using(var reply=(HttpWebResponse)await req.GetResponseAsync()){
                if(reply.StatusCode!=HttpStatusCode.OK||reply.ContentLength>ResponseLimit){p.note="额度服务返回异常";return p;}
                using(var stream=reply.GetResponseStream())ParsePlan(p,await ReadPlanResponse(stream));
            }
        }catch(WebException e){
            using(var reply=e.Response as HttpWebResponse){
                if(reply!=null&&(int)reply.StatusCode==429)Pause(source,reply.Headers["Retry-After"]);
                p.note=reply==null?"连接失败或超时":reply.StatusCode==HttpStatusCode.Unauthorized?"请检查对应地区的套餐授权":Error(((int)reply.StatusCode).ToString());
            }
        }catch{p.note="无法识别套餐响应";}
        return p;
    }
    static double? Number(object o,string key){
        double x;
        if(double.TryParse(Str(o,key),NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&!double.IsInfinity(x)&&!double.IsNaN(x))return x;
        return Num(o,key);
    }
    static long? Millis(object value,string key){
        var n=Number(value,key);
        return n>=1000000000000&&n<253402300800000?(long?)(n/1000):null;
    }
    static double? LeftOf(object q,string total,string used){
        var cap=Number(q,total);
        if(!(cap>0))return null;
        var remain=Number(q,"remaining")??cap-Number(q,used);
        return remain>=0&&remain<=cap?100*remain/cap:null;
    }
    static long? KimiReset(object pool)=>Moment(pool,"resetAt")??Moment(pool,"resetTime")??
        Moment(pool,"reset_at")??Moment(pool,"reset_time");
    static string KimiTier(object part){
        var user=Get(part,"user");
        var membership=Get(user,"membership")??Get(part,"membership");
        // Only use a tier actually present in this response. /me is a separate
        // authorization flow and must not be probed with a Code API key.
        var label=Subscription(part,"planName","plan_name","plan","membership","user_level_name","userLevelName");
        if(label=="")label=Subscription(user,"user_level_name","userLevelName");
        if(label=="")label=Subscription(membership,"name","level");
        if(label!="")return label;
        foreach(var name in new[]{Str(part,"user_level_name"),Str(part,"userLevelName"),
            Str(user,"user_level_name"),Str(user,"userLevelName"),Str(membership,"name"),
            Str(part,"planName"),Str(part,"plan_name"),Str(part,"plan")}){
            switch(name.Trim().ToLowerInvariant()){
                case "adagio":case "level_free":return "Free";
                case "go":return "Go";
                case "andante":return "Andante";
                case "moderato":return "Moderato";
                case "allegretto":return "Allegretto";
                case "allegro":return "Allegro";
                case "vivace":return "Vivace";
            }
        }
        // LEVEL_BASIC and LEVEL_TRIAL have not consistently identified a product.
        switch(Str(membership,"level")){
            case "LEVEL_FREE":return "Free";
            case "LEVEL_MODERATO":case "LEVEL_STANDARD":return "Moderato";
            case "LEVEL_INTERMEDIATE":return "Allegretto";
            case "LEVEL_ADVANCED":return "Allegro";
            case "LEVEL_PREMIUM":return "Vivace";
            default:return "";
        }
    }
    public static void Kimi(Provider p,string json) {
        object root=Parse(json),data=root;
        var envelope=Get(data,"data");
        // The coding API has both a legacy count response and a ratio
        // response (MoonshotAI/kimi-code#3908). Keep one row per window.
        if(Get(envelope,"quota")!=null){
            if(Str(envelope,"kind")!=""&&Str(envelope,"kind")!="ok")return;
            data=Get(envelope,"quota");
        }
        var main=Get(data,"usage");
        var tiers=new[]{root,envelope,data}.Select(KimiTier).Where(v=>v!="").Distinct().ToArray();
        p.plan=tiers.Length==1?tiers[0]:"";
        object pools=Get(data,"usages");
        foreach(string key in new[]{"limit_7d","limit_5h","limit_month_total"}){
            string camel=key=="limit_7d"?"limit7d":key=="limit_5h"?"limit5h":"limitMonthTotal";
            var pool=Get(pools,key)??Get(pools,camel);
            var ratio=Number(pool,"used_ratio")??Number(pool,"usedRatio");
            if(!(ratio>=0&&ratio<=1))continue;
            Add(p,key=="limit_7d"?"kimi-week":"kimi-"+key,"Kimi",key=="limit_7d"?"每周":key=="limit_5h"?"5 小时":"每月",100*(1-ratio),KimiReset(pool));
        }
        // Presence of another pool (including an empty object) says nothing
        // about the duration of the legacy top-level count.
        if(!p.rows.Any(r=>r.key=="kimi-week"))
            Add(p,"kimi-current","Kimi","当前周期",LeftOf(main,"limit","used"),KimiReset(main));
        foreach(var w in Items(data,"limits")){
            object window=Get(w,"window"),q=Get(w,"detail");
            var dur=Number(window,"duration");
            string unit=Str(window,"timeUnit");
            string label=unit=="TIME_UNIT_MINUTE"&&dur==300||unit=="TIME_UNIT_HOUR"&&dur==5?"5 小时":
                unit=="TIME_UNIT_DAY"&&dur==7||unit=="TIME_UNIT_WEEK"&&dur==1?"每周":"当前周期";
            Add(p,label=="5 小时"?"kimi-limit_5h":label=="每周"?"kimi-week":"kimi-"+WindowId(unit,dur),"Kimi",label,LeftOf(q,"limit","used"),KimiReset(q));
        }
    }
    // Keep a pin on its original model and period even if the server reorders windows.
    static string WindowId(string name,double? duration=null){
        using(var hash=System.Security.Cryptography.SHA256.Create()){
            var bytes=Encoding.UTF8.GetBytes(name+"|"+duration?.ToString(CultureInfo.InvariantCulture));
            return BitConverter.ToString(hash.ComputeHash(bytes),0,10).Replace("-","");
        }
    }
    public static void Glm(Provider p,string json) {
        var data=Get(Parse(json),"data");
        p.plan=Subscription(data,"level","planName","plan");
        // Preserve five-hour/weekly selection in Primary. Break ties by
        // category, independently of the API's response order.
        foreach(var w in Items(data,"limits").OrderBy(item=>{
            var kind=Str(item,"type");
            return kind=="TOKENS_LIMIT"?0:kind=="CREDIT_LIMIT"?1:2;
        })){
            string type=Str(w,"type");
            if(type!="TOKENS_LIMIT"&&type!="CREDIT_LIMIT"&&type!="TIME_LIMIT")continue;
            var percent=Number(w,"percentage");
            if(percent<0||percent>100)continue;
            var remaining=LeftOf(w,"usage","currentValue")??100-percent;
            var unit=Number(w,"unit");var count=Number(w,"number");
            string period=type=="TIME_LIMIT"&&unit==5&&count==1?"每月":
                unit==3&&count==5?"5 小时":
                unit==6&&count==1||unit==1&&count==7?"每周":"当前周期";
            var group=type=="TOKENS_LIMIT"?"Token":type=="CREDIT_LIMIT"?"积分":"MCP";
            Add(p,"glm-"+WindowId(type+"-"+period+(period=="当前周期"?unit?.ToString(CultureInfo.InvariantCulture):""),period=="当前周期"?count:null),group,period,remaining,Millis(w,"nextResetTime"));
        }
    }
    // Optional field only. Never send a plan key to a separate membership endpoint.
    // Never substitute the API wallet, a token count or the purchased subset.
    internal static string MiniMaxCreditTotal(string membershipJson){
        var data=Parse(membershipJson);
        if(Get(data,"error")!=null||Get(data,"success") as bool?==false||
            (Number(Get(data,"base_resp"),"status_code")??0)!=0)return "";
        string total=Str(Get(data,"op_credit_summary"),"total_remaining_amount");
        return System.Text.RegularExpressions.Regex.IsMatch(total,@"\A[0-9]{1,24}(?:\.[0-9]{1,32})?\z")?total:"";
    }
    public static void MiniMax(Provider p,string json) {
        var data=Parse(json);
        if((Number(Get(data,"base_resp"),"status_code")??0)!=0){p.note="未提供额度";return;}
        p.credits=MiniMaxCreditTotal(json);
        p.plan=Subscription(data,"plan_name","planName","plan");
        foreach(var m in Items(data,"model_remains").OrderBy(m=>Str(m,"model_name")=="general"?0:1)){
            string model=Str(m,"model_name");
            string id=WindowId(model);
            if(model=="general")model="通用";
            else if(model=="video")model="视频";
            else if(model.Length>22||model.Length==0||model.Any(char.IsControl))model="Token Plan";
            string label=Millis(m,"end_time")-Millis(m,"start_time")==18000?"5 小时":"当前周期";
            // usage_count changed direction across API versions; never infer it from its name.
            if(Number(m,"current_interval_status")!=3)
                Add(p,"mm-"+id,model,label,Number(m,"current_interval_remaining_percent"),Millis(m,"end_time"));
            if(Number(m,"current_weekly_status")!=3)
                Add(p,"mm-week-"+id,model,"每周",Number(m,"current_weekly_remaining_percent"),Millis(m,"weekly_end_time"));
        }
    }
}
}
