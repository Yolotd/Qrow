using System;
using System.Text;
using System.Linq;
using System.Diagnostics;
namespace Quota {
class Probe {
    static void Check(bool truth){ if(!truth)throw new Exception("Test failed"); }
    static void Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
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
        Console.WriteLine(Readers.Json(result));
        Console.WriteLine("ms "+timer.ElapsedMilliseconds);
    }
}
}
