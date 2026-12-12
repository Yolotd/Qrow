using System;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
namespace Quota {
class Probe {
    sealed class Chunks:TextReader {
        readonly string[] parts;
        int index;
        public Chunks(params string[] parts){this.parts=parts;}
        public override Task<int> ReadAsync(char[] buffer,int start,int count){
            if(index==parts.Length)throw new Exception("Waited for CLI shutdown");
            var part=parts[index++];
            part.CopyTo(0,buffer,start,part.Length);
            return Task.FromResult(part.Length);
        }
    }
    static async Task GoogleChecks(){
        const string head=@"{""status"":""SUCCESS"",""num_turns"":0,""command"":{""name"":""usage"",""data"":{""groups"":[{""buckets"":[{""id"":""gemini-5h"",""window"":""5h"",""remaining_fraction"":0.58}";
        const string tail="]}]}}}";
        var early=await Readers.GoogleOutput(new Chunks(head,"]}","]}", "}}\n"));
        Check(early.Item2&&early.Item1.TrimEnd()==head+tail);
        foreach(var invalid in new[]{head,head.Replace("SUCCESS","ERROR")+tail,head.Replace(":0,",":1,")+tail,head.Replace("usage","login")+tail,head.Replace("0.58","1.2")+tail})
            Check(!(await Readers.GoogleOutput(new StringReader(invalid))).Item2);
        var gate=new GoogleFlight();
        var blocked=new TaskCompletionSource<Provider>();
        var first=gate.Start(()=>blocked.Task,1000);
        var again=gate.Start(()=>throw new Exception("Duplicate request"),1012);
        Check(first==again&&!again.IsCompleted);
        blocked.SetResult(new Provider(1,"","",true));
        await again;
        var next=gate.Start(()=>blocked.Task,1030);
        Check(next!=first);await next;
        var ag=new Provider(1,"","",true){rows={new Bucket{reset=1071}}};
        Check(!GoogleFlight.CanPrepare(1047,1000,1060,1,ag));
        Check(GoogleFlight.CanPrepare(1048,1000,1060,1,ag));
        Check(!GoogleFlight.CanPrepare(1048,1000,1059,1,ag));
        ag.rows[0].reset=1060;
        Check(!GoogleFlight.CanPrepare(1048,1000,1060,1,ag));
        ag.rows[0].reset=1071;
        var prepared=gate.Prepare(1048,()=>Task.FromResult(ag));
        Check(gate.Prepare(1049,()=>throw new Exception("Duplicate preparation"))==null);
        Check(await prepared==ag&&!ag.pending&&ag.PendingCopy().pending&&!ag.pending);
        Check(await gate.Start(()=>throw new Exception("Discarded preparation"),1060)==ag);
        Check(await gate.Start(()=>blocked.Task,1075)!=ag);
        Check(Readers.GoogleRetryDelay(Readers.QueryFailure,3500)==8500);
        Check(Readers.GoogleRetryDelay(Readers.QueryFailure,38000)<0);
        Check(Readers.GoogleRetryDelay("请求过于频繁，请稍后刷新",100)<0);
        Check(Readers.GoogleRetryDelay("请先在官方客户端登录，再刷新",200)<0);
        Console.WriteLine("Google split frame, early result, rejected responses, shared query, schedule and reset PASS");
    }
    static void Check(bool truth){ if(!truth)throw new Exception("Test failed"); }
    static void CodexChecks(){
        var who=new {account=new{type="chatgpt",email="tester@example.invalid",planType="plus"}};
        var sessions=new {activeSessionId="active-session",sessions=new[]{
            new{sessionId="active-session",isActive=true,email=who.account.email},
            new{sessionId="inactive-session",isActive=false,email="second@example.invalid"}}};
        var paid=new {planType="plus",primary=new{usedPercent=24,windowDurationMins=10080}};
        var free=new {planType="free",primary=new{usedPercent=0,windowDurationMins=300}};
        Provider Load(object account,object result){
            var p=new Provider(0,"Codex","",true);
            Readers.OpenAI(p,Readers.Json(new{identity=account,sessions,limits=new{result}}));
            return p;
        }
        var current=Load(who,new{rateLimits=free,rateLimitsByLimitId=new{codex=paid,codex_other=free}});
        Check(current.account=="te•••r@example.invalid"&&current.otherAccounts.SequenceEqual(new[]{"se•••d@example.invalid"}));
        Check(current.plan=="Plus"&&current.Primary().period=="每周"&&current.Primary().left==76&&current.rows.Count==2);
        var display=Readers.Json(current);
        Check(!display.Contains("tester@")&&!display.Contains("second@")&&!display.Contains("active-session"));
        var mismatch=Load(who,new{rateLimits=free});
        Check(mismatch.note!=""&&!mismatch.HasValue()&&mismatch.plan=="Plus");
        var another=Load(new{account=new{type="chatgpt",email="changed@example.invalid",planType="plus"}},new{rateLimits=paid});
        Check(!another.HasValue()&&another.account=="");
        Check(!Load(new{account=(object)null},new{rateLimits=free}).HasValue());
        Check(!Load(who,new{rateLimitsByLimitId=new{codex_other=free}}).HasValue());
        Check(!Load(who,new{rateLimits=new{primary=new{windowDurationMins=300}}}).HasValue());
        Check(!Load(who,new{rateLimits=new{primary=new{usedPercent=(int?)null}}}).HasValue());
        Check(Load(who,new{rateLimits=new{primary=new{usedPercent=0}}}).Primary().left==100);
        Console.WriteLine("Codex masked accounts, profile mismatch, primary bucket and explicit zero PASS");
    }
    static void Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
        if(args.Contains("--codex")){
            var c=new Provider(0,"Codex","",true);
            Readers.ReadCodex(c,new Detection()).GetAwaiter().GetResult();
            Console.WriteLine("masked="+c.account.Contains("•••")+" sessions="+c.sessionCount+" inactive="+c.otherAccounts.Count+" alternate="+(c.alternate!=null)+" plan="+(c.plan!="")+" windows="+c.rows.Count+" "+c.note);
            if(!c.HasValue())Environment.ExitCode=3;
            return;
        }
        if(args.Contains("--google")){
            var clock=Stopwatch.StartNew();
            var d=new Detection();
            Console.WriteLine("detectionMs="+clock.ElapsedMilliseconds+" bundled="+d.Bundled);
            var gate=new GoogleFlight();
            if(args.Contains("--prepare")){
                gate.Prepare(Readers.Now,()=>Readers.GoogleQuota(d));
                Task.Delay(12000).GetAwaiter().GetResult();
            }
            long scheduled=clock.ElapsedMilliseconds;
            var ag=gate.Start(()=>Readers.GoogleQuota(d),Readers.Now).GetAwaiter().GetResult();
            Console.WriteLine("waitAfterDueMs="+(clock.ElapsedMilliseconds-scheduled));
            Console.WriteLine("quotaMs="+clock.ElapsedMilliseconds+" windows="+ag.rows.Count+" "+ag.note);
            if(!ag.HasValue())Environment.ExitCode=3;
            return;
        }
        GoogleChecks().GetAwaiter().GetResult();
        CodexChecks();
        var meter=new Provider(0,"test","",true);
        var sources=new[]{meter};
        Check(RefreshPolicy.Next(1000,5,sources)==1300);
        Check(!RefreshPolicy.Due(1060,1000,1300));
        Check(Readers.RetryDeadline("120",1000)==1120&&Readers.RetryDeadline(null,1000)==1900);
        Check(Readers.RetryDeadline("Thu, 01 Jan 1970 00:20:00 GMT",1000)==1200);
        var old=new Provider(0,"Codex","",true){account="a",updatedAt=1000,rows={new Bucket{left=73,reset=1300}}};
        var timeout=new Provider(0,"Codex","",true,"查询超时，请稍后重试");
        var retained=RefreshPolicy.Merge(old,timeout);
        Check(retained.stale&&retained.updatedAt==1000&&retained.Primary().left==73&&!old.stale);
        timeout.account="b";
        Check(!RefreshPolicy.Merge(old,timeout).HasValue());
        Check(!RefreshPolicy.Merge(old,new Provider(0,"Codex","",true,"请先在 Codex 登录")).HasValue());
        var fresh=new Provider(0,"Codex","",true){rows={new Bucket{left=0}}};
        Check(RefreshPolicy.Merge(old,fresh)==fresh);
        Check(RefreshPolicy.Merge(old,new Provider(0,"Codex","",true){pending=true})==old);
        Check(!RefreshPolicy.Due(1299,1000,1300)&&RefreshPolicy.Due(1300,1000,1300));
        Check(RefreshPolicy.Due(6000,1000,1300)&&RefreshPolicy.Due(999,1000,1300));
        meter.rows.Add(new Bucket{reset=1100,left=100});
        Check(RefreshPolicy.Next(1000,5,sources)==1100&&RefreshPolicy.Next(1000,1,sources)==1060);
        Check(RefreshPolicy.Next(1100,5,sources)==1400);
        meter.rows.Clear();
        Readers.OpenAI(meter,@"{""result"":{""rateLimits"":{""primary"":{""windowDurationMins"":300}}}}");
        Check(meter.rows.Count==0);
        Readers.OpenAI(meter,@"{""result"":{""rateLimits"":{""primary"":{""usedPercent"":100,""windowDurationMins"":300}}}}");
        Check(meter.Primary().left==0);
        Console.WriteLine("Refresh deadlines, clock changes, missed ticks, missing values and depleted quota PASS");
        Check(Readers.Advertises("Usage of agy.exe:\n  usage    Show quotas",1));
        Check(Readers.Advertises("  app-server    Run app server",0));
        Check(!Readers.Advertises("Usage: grok [prompt]\n  du   disk usage",6));
        Check(!Readers.Advertises("Usage of agy.exe:",1));
        Check(Readers.Routes.Length==7&&Readers.Routes.Select(x=>x.Variable).Distinct().Count()==7);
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
            Check(platform.Primary()==platform.rows[0]);
        }
        var api=new Provider(7,"DeepSeek","",true);
        Readers.ParsePlan(api,@"{""balance_infos"":[{""currency"":""CNY"",""total_balance"":""0.00""},{""currency"":""USD"",""total_balance"":""1.0234""},{""currency"":""JPY"",""total_balance"":""2""}]}");
        Check(api.rows.Count==0&&api.balances.Count==2&&api.balances[0].amount=="0.00"&&api.balances[1].amount=="1.0234");
        api.balances.Clear();
        Readers.ParsePlan(api,@"{""balance_infos"":[{""currency"":""CNY"",""total_balance"":""invalid""}]}");
        Check(api.balances.Count==0&&api.note!="");
        var mixed=new Provider(6,"test","",true);
        Readers.GrokUsage(mixed,@"{""creditUsagePercent"":31,""currentPeriod"":{""periodType"":""USAGE_PERIOD_TYPE_WEEKLY""}}");
        Check(mixed.Primary().left==69&&mixed.Primary().period=="每周");
        mixed.rows.Clear();
        Readers.GrokUsage(mixed,@"{""monthly_limit"":{""val"":1000},""used"":{""val"":225}}");
        Check(mixed.Primary().left==77.5);
        mixed.rows.Clear();
        Readers.GrokUsage(mixed,@"{""token_usage"":{""total"":340}}");
        Check(!mixed.rows.Any());
        Readers.OpenAI(mixed,@"{""result"":{""rate_limits"":{""primary"":{""used_percent"":6,""window_duration_mins"":300}}}}");
        Check(mixed.Primary().left==94&&mixed.Primary().period=="5 小时");
        mixed.rows.Clear();
        Readers.ClaudeUsage(mixed,@"{""rate_limits_available"":false,""rate_limits"":{""five_hour"":{""utilization"":0}}}");
        Check(!mixed.rows.Any());
        Readers.ClaudeUsage(mixed,@"{""rate_limits_available"":true,""rate_limits"":{""five_hour"":{""utilization"":27},""seven_day"":{""used_percentage"":0}}}");
        Check(mixed.rows.Count==2&&mixed.Primary().left==73);
        mixed.rows.Clear();
        Readers.Google(mixed,@"{""status"":""SUCCESS"",""numTurns"":0,""command"":{""name"":""usage"",""data"":{""groups"":[{""buckets"":[{""id"":""gemini-5h"",""window"":""5h"",""remainingFraction"":0.8}]}]}}}");
        Check(mixed.Primary().left==80);
        var t=new Provider(1,"test","",true);
        Readers.Google(t,@"{""status"":""SUCCESS"",""num_turns"":0,""command"":{""name"":""usage"",""data"":{""groups"":[{""buckets"":[{""id"":""a"",""window"":""weekly"",""remaining_fraction"":0},{""id"":""b"",""window"":""5h"",""remaining_fraction"":1},{""id"":""c"",""window"":""weekly""},{""id"":""d"",""window"":""weekly"",""remaining_fraction"":7}]}]}}}");
        Check(t.rows.Count==2&&t.rows[0].left==0&&t.rows[1].left==100&&t.rows[1].reset==null);
        t.rows.Clear();
        Readers.Github(t,@"{""quota_snapshots"":{""premium_interactions"":{""entitlement"":0,""percent_remaining"":0}}}");
        Check(t.rows.Count==0);
        Readers.OpenAI(t,@"{""result"":{""rateLimits"":{""planType"":""prolite"",""primary"":{""usedPercent"":10,""windowDurationMins"":10080},""secondary"":null}}}");
        Check(t.rows.Count==1&&t.Primary().left==90&&t.Primary().period=="每周"&&t.plan=="Pro 100");
        t.rows.Clear();
        Readers.OpenAI(t,@"{""result"":{""rateLimits"":{""primary"":{""usedPercent"":10,""windowDurationMins"":10080},""secondary"":{""usedPercent"":0,""windowDurationMins"":300}}}}");
        Check(t.rows.Count==2&&t.rows[0].left==90&&t.rows[1].left==100);
        t.OrderWindows();
        Check(t.Primary().period=="5 小时"&&t.rows[0].period=="5 小时");
        t.rows.Clear();
        Readers.Kimi(t,@"{""usages"":{""limit_7d"":{""used_ratio"":0.9},""limit_5h"":{""used_ratio"":0.18},""limit_month_total"":{""used_ratio"":0.75}}}");
        Check(t.rows.Count==3&&t.Primary().left==82);
        t.rows.Clear();
        Readers.Kimi(t,@"{""usage"":{""limit"":""100"",""remaining"":""36""},""limits"":[{""window"":{""duration"":300,""timeUnit"":""TIME_UNIT_MINUTE""},""detail"":{""limit"":""20"",""used"":""8""}}]}");
        Check(t.rows.Count==2&&t.Primary().left==60);
        t.rows.Clear();
        Readers.Glm(t,@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":3,""number"":5,""percentage"":68},{""type"":""OTHER"",""percentage"":50}]}}");
        Check(t.rows.Count==1&&t.Primary().left==32&&t.Primary().period=="5 小时");
        t.rows.Clear();
        Readers.Glm(t,@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":6,""percentage"":20},{""type"":""TOKENS_LIMIT"",""unit"":3,""percentage"":70}]}}");
        Check(t.rows[0].period=="每周"&&t.Primary().left==30);
        t.rows.Clear();
        Readers.Glm(t,@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":3,""percentage"":70},{""type"":""TOKENS_LIMIT"",""unit"":6,""number"":1,""percentage"":20}]}}");
        Check(t.Primary().period=="5 小时");
        t.rows.Clear();
        Readers.MiniMax(t,@"{""model_remains"":[{""model_name"":""M"",""start_time"":1760000000000,""end_time"":1760018000000,""current_interval_remaining_percent"":75,""current_weekly_remaining_percent"":51},{""current_interval_usage_count"":2,""current_interval_total_count"":50}]}");
        Check(t.rows.Count==2&&t.Primary().period=="5 小时"&&t.Primary().left==75);
        for(int id=0;id<=10;id++){
            var sample=new Provider(id,"test","",true);
            sample.rows.Add(new Bucket{key="weekly",period="每周",group="Group"});
            Check(sample.Primary().period=="每周");
            sample.rows.Add(new Bucket{key="5h",period="5 小时",group="Group"});
            sample.OrderWindows();
            Check(sample.rows[0].period=="5 小时"&&sample.Primary().period=="5 小时");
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
