using System;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace Quota {
internal static partial class Readers {
    // Only credentials explicitly assigned to this app, never an editor's login database.
    static string Config(string name) => Environment.GetEnvironmentVariable(name,EnvironmentVariableTarget.User)??Environment.GetEnvironmentVariable(name);
    static Provider Plan(int id,string name,string variable,string url) {
        bool present=!string.IsNullOrWhiteSpace(Config(variable));
        return new Provider(id,name,"Coding Plan",present,present?"":"需在 Windows 用户环境变量中配置 "+variable+"，仅使用对应平台的套餐密钥。",url);
    }
    static async Task QueryPlan(Provider p) {
        if(!p.detected)return;
        try{
            string key=Config(p.id==8?"AIQUOTA_KIMI_KEY":"AIQUOTA_GLM_KEY");
            if(string.IsNullOrWhiteSpace(key)||key.Contains("\n")||key.Contains("\r")){p.note="套餐授权无效";return;}
            string url=p.id==8?"https://api.kimi.com/coding/v1/usages":"https://open.bigmodel.cn/api/monitor/usage/quota/limit";
            var req=(HttpWebRequest)WebRequest.Create(url);
            req.AllowAutoRedirect=false;
            req.Method="GET";req.Accept="application/json";req.Headers["Authorization"]=(p.id==8?"Bearer ":"")+key.Trim();
            using(var timer=new System.Threading.Timer(_=>req.Abort(),null,15000,-1))
            using(var reply=(HttpWebResponse)await req.GetResponseAsync()){
                if(reply.StatusCode!=HttpStatusCode.OK||reply.ContentLength>524288){p.note="用量服务没有返回有效数据";return;}
                using(var reader=new StreamReader(reply.GetResponseStream(),Encoding.UTF8)){
                    var chars=new char[524289];int n=await reader.ReadBlockAsync(chars,0,chars.Length);
                    if(n==chars.Length)throw new InvalidDataException();
                    string json=new string(chars,0,n);
                    if(p.id==8)Kimi(p,json);else Glm(p,json);
                }
            }
            if(p.rows.Count==0)p.note="未返回支持的套餐窗口，请核对套餐与授权";
        }catch(WebException e){
            using(var reply=e.Response as HttpWebResponse){
                p.note=reply==null?"网络连接失败或超时":Error(((int)reply.StatusCode).ToString());
            }
        }catch{p.note="无法识别套餐响应";}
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
    public static void Kimi(Provider p,string json) {
        object data=Parse(json);var main=Get(data,"usage");
        object pools=Get(data,"usages");
        foreach(string key in new[]{"limit_7d","limit_5h","limit_month_total"}){
            var pool=Get(pools,key);var ratio=Number(pool,"used_ratio");
            if(!(ratio>=0&&ratio<=1))continue;
            Add(p,key=="limit_7d"?"kimi-week":"kimi-"+key,"Kimi",key=="limit_7d"?"每周":key=="limit_5h"?"5 小时":"每月",100*(1-ratio),Date(Str(pool,"reset_time")));
        }
        Add(p,"kimi-week","Kimi","每周",LeftOf(main,"limit","used"),Date(Str(main,"resetTime")));
        int i=0;
        foreach(var w in Items(data,"limits")){
            object window=Get(w,"window"),q=Get(w,"detail");
            var dur=Number(window,"duration");
            string unit=Str(window,"timeUnit");
            string label=unit=="TIME_UNIT_MINUTE"&&dur==300||unit=="TIME_UNIT_HOUR"&&dur==5?"5 小时":"滚动";
            Add(p,label=="5 小时"?"kimi-limit_5h":"kimi-"+i++,"Kimi",label,LeftOf(q,"limit","used"),Date(Str(q,"resetTime")));
        }
    }
    public static void Glm(Provider p,string json) {
        var data=Get(Parse(json),"data");
        int i=0;
        foreach(var w in Items(data,"limits")){
            string type=Str(w,"type");
            if(type!="TOKENS_LIMIT"&&type!="CREDIT_LIMIT"&&type!="TIME_LIMIT")continue;
            var percent=Number(w,"percentage");if(!(percent>=0&&percent<=100))continue;
            var remaining=LeftOf(w,"usage","currentValue")??100-percent;
            var unit=Number(w,"unit");var count=Number(w,"number");
            string period=unit==3&&(count==5||count==null)?"5 小时":unit==6&&(count==1||count==null)?"每周":"当前周期";
            Add(p,"glm-"+i++,type=="TIME_LIMIT"?"MCP":"Coding Plan",period,remaining,Millis(w,"nextResetTime"));
        }
    }
    public static void MiniMax(Provider p,string json) {
        int i=0;
        foreach(var m in Items(Parse(json),"model_remains")){
            string model=Str(m,"model_name");
            if(model.Length>22||model.Length==0)model="Token Plan";
            string label=Millis(m,"end_time")-Millis(m,"start_time")==18000?"5 小时":"当前周期";
            // usage_count changed direction across API versions; never infer it from its name.
            if(Number(m,"current_interval_status")!=3)
                Add(p,"mm-"+i,model,label,Number(m,"current_interval_remaining_percent"),Millis(m,"end_time"));
            if(Number(m,"current_weekly_status")!=3)
                Add(p,"mm-week-"+i,model,"每周",Number(m,"current_weekly_remaining_percent"),Millis(m,"weekly_end_time"));
            i++;
        }
    }
}
}
