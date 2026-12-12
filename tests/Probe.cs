using System;
using System.Text;
using System.Linq;
using System.Diagnostics;
namespace Quota {
class Probe {
    static void Check(bool truth){ if(!truth)throw new Exception("Test failed"); }
    static void Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
        Check(Readers.Advertises("Usage of agy.exe:\n  usage    Show quotas",1));
        Check(Readers.Advertises("  app-server    Run app server",0));
        Check(!Readers.Advertises("Usage: grok [prompt]\n  du   disk usage",6));
        Check(!Readers.Advertises("Usage of agy.exe:",1));
        Check(Readers.Routes.Length==6&&Readers.Routes.Select(x=>x.Variable).Distinct().Count()==6);
        Check(Readers.Routes.All(x=>x.Url.StartsWith("https://")&&x.Console.StartsWith("https://")));
        Check(Readers.RegionConflict(" sample ","sample")&&!Readers.RegionConflict(null,null));
        foreach(int id in new[]{8,9,10}){
            var platform=new Provider(id,"test","",true);
            var routes=Readers.Routes.Where(r=>r.Id==id).ToArray();
            Check(routes.Length==2&&new Uri(routes[0].Url).Host!=new Uri(routes[1].Url).Host);
            foreach(var route in routes){
                var error=new Provider(id,"test","",true);
                Readers.ParsePlan(error,id==8?@"{""error"":{}}":id==9?@"{""code"":1001,""success"":false}":@"{""base_resp"":{""status_code"":1004}}");
                Check(error.rows.Count==0&&error.note!="");
                var one=new Provider(id,"test","",true);
                Readers.ParsePlan(one,id==8?@"{""usages"":{""limit_5h"":{""used_ratio"":0.4}}}":id==9?@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":3,""percentage"":40}]}}":@"{""model_remains"":[{""current_interval_remaining_percent"":60,""start_time"":1770000000000,""end_time"":1770018000000}]}");
                Readers.MergeRegion(platform,one,route);
            }
            Check(platform.rows.Count==2&&platform.rows.All(x=>x.left==60&&x.period=="5 小时"));
            Check(platform.rows[0].key!=platform.rows[1].key&&platform.rows[0].group!=platform.rows[1].group);
            Check(platform.Primary(platform.rows[1].key)==platform.rows[1]);
        }
        var mixed=new Provider(6,"test","",true);
        Readers.GrokUsage(mixed,@"{""creditUsagePercent"":31,""currentPeriod"":{""periodType"":""USAGE_PERIOD_TYPE_WEEKLY""}}");
        Check(mixed.Primary(null).left==69&&mixed.Primary(null).period=="每周");
        mixed.rows.Clear();
        Readers.GrokUsage(mixed,@"{""monthly_limit"":{""val"":1000},""used"":{""val"":225}}");
        Check(mixed.Primary(null).left==77.5);
        mixed.rows.Clear();
        Readers.GrokUsage(mixed,@"{""token_usage"":{""total"":340}}");
        Check(!mixed.rows.Any());
        Readers.OpenAI(mixed,@"{""result"":{""rate_limits"":{""primary"":{""used_percent"":6,""window_duration_mins"":300}}}}");
        Check(mixed.Primary(null).left==94&&mixed.Primary(null).period=="5 小时");
        mixed.rows.Clear();
        Readers.ClaudeUsage(mixed,@"{""rate_limits_available"":false,""rate_limits"":{""five_hour"":{""utilization"":0}}}");
        Check(!mixed.rows.Any());
        Readers.ClaudeUsage(mixed,@"{""rate_limits_available"":true,""rate_limits"":{""five_hour"":{""utilization"":27},""seven_day"":{""used_percentage"":0}}}");
        Check(mixed.rows.Count==2&&mixed.Primary(null).left==73);
        mixed.rows.Clear();
        Readers.Google(mixed,@"{""status"":""SUCCESS"",""numTurns"":0,""command"":{""name"":""usage"",""data"":{""groups"":[{""buckets"":[{""id"":""gemini-5h"",""window"":""5h"",""remainingFraction"":0.8}]}]}}}");
        Check(mixed.Primary(null).left==80);
        var t=new Provider(1,"test","",true);
        Readers.Google(t,@"{""status"":""SUCCESS"",""num_turns"":0,""command"":{""name"":""usage"",""data"":{""groups"":[{""buckets"":[{""id"":""a"",""window"":""weekly"",""remaining_fraction"":0},{""id"":""b"",""window"":""5h"",""remaining_fraction"":1},{""id"":""c"",""window"":""weekly""},{""id"":""d"",""window"":""weekly"",""remaining_fraction"":7}]}]}}}");
        Check(t.rows.Count==2&&t.rows[0].left==0&&t.rows[1].left==100&&t.rows[1].reset==null);
        t.rows.Clear();
        Readers.Github(t,@"{""quota_snapshots"":{""premium_interactions"":{""entitlement"":0,""percent_remaining"":0}}}");
        Check(t.rows.Count==0);
        Readers.OpenAI(t,@"{""result"":{""rateLimits"":{""planType"":""prolite"",""primary"":{""usedPercent"":10,""windowDurationMins"":10080},""secondary"":{""usedPercent"":0,""windowDurationMins"":300}}}}");
        Check(t.rows.Count==2&&t.rows[0].left==90&&t.rows[1].left==100&&t.plan=="Pro 100");
        t.OrderWindows();
        Check(t.Primary(null).period=="5 小时"&&t.rows[0].period=="5 小时"&&t.Primary("codex-primary").period=="每周");
        t.rows.Clear();
        Readers.Kimi(t,@"{""usages"":{""limit_7d"":{""used_ratio"":0.9},""limit_5h"":{""used_ratio"":0.18},""limit_month_total"":{""used_ratio"":0.75}}}");
        Check(t.rows.Count==3&&t.Primary(null).left==82);
        t.rows.Clear();
        Readers.Kimi(t,@"{""usage"":{""limit"":""100"",""remaining"":""36""},""limits"":[{""window"":{""duration"":300,""timeUnit"":""TIME_UNIT_MINUTE""},""detail"":{""limit"":""20"",""used"":""8""}}]}");
        Check(t.rows.Count==2&&t.Primary(null).left==60);
        t.rows.Clear();
        Readers.Glm(t,@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":3,""number"":5,""percentage"":68},{""type"":""OTHER"",""percentage"":50}]}}");
        Check(t.rows.Count==1&&t.Primary(null).left==32&&t.Primary(null).period=="5 小时");
        t.rows.Clear();
        Readers.Glm(t,@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":6,""percentage"":20},{""type"":""TOKENS_LIMIT"",""unit"":3,""percentage"":70}]}}");
        Check(t.rows[0].period=="每周"&&t.Primary(null).left==30);
        string weeklyPin=t.rows[0].key;
        t.rows.Clear();
        Readers.Glm(t,@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":3,""percentage"":70},{""type"":""TOKENS_LIMIT"",""unit"":6,""number"":1,""percentage"":20}]}}");
        Check(t.Primary(weeklyPin).period=="每周"&&t.Primary(null).period=="5 小时");
        t.rows.Clear();
        Readers.MiniMax(t,@"{""model_remains"":[{""model_name"":""M"",""start_time"":1760000000000,""end_time"":1760018000000,""current_interval_remaining_percent"":75,""current_weekly_remaining_percent"":51},{""current_interval_usage_count"":2,""current_interval_total_count"":50}]}");
        Check(t.rows.Count==2&&t.Primary(null).period=="5 小时"&&t.Primary(null).left==75);
        for(int id=0;id<=10;id++){
            var sample=new Provider(id,"test","",true);
            sample.rows.Add(new Bucket{key="weekly",period="每周",group="Group"});
            Check(sample.Primary(null).period=="每周");
            sample.rows.Add(new Bucket{key="5h",period="5 小时",group="Group"});
            sample.OrderWindows();
            Check(sample.rows[0].period=="5 小时"&&sample.Primary(null).period=="5 小时"&&sample.Primary("weekly").period=="每周");
        }
        Console.WriteLine("Parser checks passed.");
        if(!args.Contains("--live"))return;
        var timer=Stopwatch.StartNew();
        var result=Readers.Collect().GetAwaiter().GetResult();
        foreach(var item in result)Console.WriteLine(item.name+" windows="+item.rows.Count+" "+item.note);
        Console.WriteLine("ms "+timer.ElapsedMilliseconds);
    }
}
}
