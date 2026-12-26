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
        const string key="fixture-tier-retry";
        Check(Readers.NeedTier(key,1000));
        Check(!Readers.NeedTier(key,1000)&&!Readers.NeedTier(key,2799));
        Check(Readers.NeedTier(key,2800));
        Check(!Readers.NeedTier(key,2801)&&!Readers.NeedTier(key,4600)&&!Readers.NeedTier(key,100000));
        Check(Readers.NeedTier("fixture-second-tier",1001));
        const string cached="fixture-expiring-tier";
        const long at=2000,expires=at+6*3600;
        Check(Readers.ResolveTier(cached,"","Google AI Ultra",at)=="Google AI Ultra");
        Check(!Readers.NeedTier(cached,expires-1)&&Readers.ResolveTier(cached,"","",expires-1)=="Google AI Ultra");
        Check(Readers.ResolveTier("other-identity","","",expires-1)=="");
        Check(Readers.ResolveTier(cached,"","",expires)==""&&Readers.NeedTier(cached,expires));
        Check(!Readers.NeedTier(cached,expires+1799)&&Readers.NeedTier(cached,expires+1800));
        Check(!Readers.NeedTier(cached,expires+3600)&&Readers.ResolveTier(cached,"","",expires+3600)=="");
        Check(Readers.ResolveTier(cached,"Free","Google AI Pro",expires+3600)=="Free");
        Check(Readers.ResolveTier(cached,"","",expires+3601)=="Free"&&!Readers.NeedTier(cached,expires+3601));
        Check(Readers.ResolveTier(cached,"","",at)==""); // A backwards clock cannot extend a tier.
        var tierInput=new StringReader("{\"id\":1,\"result\":{\"protocolVersion\":1}}\n{\"id\":2,\"result\":{\"_meta\":{\"antigravity\":{\"tier\":{\"name\":\"Google AI Pro\"}}}}}");
        var tierRequest=new StringWriter();
        Check(await Readers.TierExchange(tierInput,tierRequest,"test")=="Google AI Pro");
        Check(tierRequest.ToString().Contains("session/new")&&!tierRequest.ToString().Contains("prompt"));
        var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
        Check(Readers.AgyTier(serializer.DeserializeObject(@"{""_meta"":{""antigravity"":{""tier"":{""id"":""free-tier""}}}}"))=="Free");
        Check(Readers.AgyTier(serializer.DeserializeObject(@"{""description"":""Pro"",""tier"":""Free""}"))=="");
        foreach(string invalid in new[]{
            "{\"id\":1,\"result\":{\"protocolVersion\":2}}",
            "{\"id\":1,\"error\":{\"message\":\"unavailable\"}}",
            "{\"id\":2,\"result\":{\"_meta\":{\"antigravity\":{\"tier\":{\"name\":\"Google AI Pro\"}}}}}"}){
            var rejected=new StringWriter();
            Check(await Readers.TierExchange(new StringReader(invalid),rejected,"test")=="");
            Check(!rejected.ToString().Contains("session/new"));
        }
        var primary=new Provider(7,"DeepSeek","",true);
        var secondary=new Provider(7,"DeepSeek","",true){account="账号 2",balances={new Balance{currency="CNY",amount="0.07"}}};
        primary.extraAccounts.Add(secondary);
        Check(primary.WithAvailableAccount()==secondary&&secondary.extraAccounts.Count==0&&secondary.account=="账号 2");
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
    static void Check(bool truth,[System.Runtime.CompilerServices.CallerLineNumber] int line=0){
        if(!truth)throw new Exception("Probe failed at line "+line);
    }
    static async Task ProfileChecks(){
        Provider Profile(string home="",string key="",int? left=null){
            var p=new Provider(0,"Codex","Codex",true){accountKey=key,profileHome=home,updatedAt=111};
            if(left.HasValue)p.rows.Add(new Bucket{left=left.Value});
            else p.note=Readers.QueryFailure;
            return p;
        }
        var first=Profile();
        first.extraAccounts.Add(Profile("isolated-A","",81));
        var old=first.WithAvailableAccount();
        var now=Profile();
        now.extraAccounts.Add(Profile("isolated-B"));
        now.extraAccounts.Add(Profile("isolated-A"));
        var raw=RefreshPolicy.Merge(old,now);
        Check(!raw.HasValue()&&!raw.extraAccounts[0].HasValue());
        Check(raw.extraAccounts[1].stale&&raw.extraAccounts[1].Primary().left==81);
        var displayed=new[]{now};
        RefreshPolicy.MergeAll(new[]{old},displayed);
        Check(displayed[0].removable&&displayed[0].profileHome=="isolated-A"&&displayed[0].Primary().left==81);
        Check(!Readers.Json(displayed).Contains("isolated-")&&!now.HasValue()&&now.extraAccounts.Count==2);
        var alternate=Profile();alternate.alternate=Profile("","",53);
        var promoted=alternate.WithAvailableAccount();
        Check(!RefreshPolicy.Merge(promoted,Profile()).HasValue());
        now=Profile();now.alternate=Profile();
        var merged=RefreshPolicy.Merge(promoted,now);
        Check(!merged.HasValue()&&merged.alternate.Primary().left==53);
        var same=Profile("isolated-A","known",61);
        Check(!RefreshPolicy.Merge(same,Profile("isolated-B","known")).HasValue());
        Check(!RefreshPolicy.Merge(same,Profile("isolated-A","changed")).HasValue());
        var logout=Profile("isolated-A","known");logout.signedIn=false;
        Check(!RefreshPolicy.Merge(same,logout).HasValue());
        Check(!RefreshPolicy.Merge(logout,Profile("isolated-A","known")).HasValue());
        var custom=Profile("","known",37);custom.cliHome="configured";
        Check(!RefreshPolicy.Merge(custom,Profile("","known")).HasValue());

        var previous=Profile("","root",85);
        previous.extraAccounts.Add(same);
        var rejected=Profile("","root");rejected.note=Readers.RateLimited;
        var early=RefreshPolicy.Merge(previous,rejected);
        Check(early.extraAccounts.Single().stale&&early.extraAccounts.Single().Primary().left==61);
        await Readers.ReadProfiles(rejected,new string[0],q=>throw new Exception("Unexpected read"));
        Check(RefreshPolicy.Merge(previous,rejected).extraAccounts.Count==0);
        var expired=Profile("isolated-A");expired.note="查询超时，请稍后重试";
        var last=RefreshPolicy.Merge(same,expired);
        Check(last.stale&&last.accountKey=="known"&&last.Primary().left==61&&!last.selectable);
        Check(RefreshPolicy.Merge(previous,expired).Primary().left==61);
        Check(!RefreshPolicy.Merge(Profile("isolated-B","known",85),expired).HasValue());
        previous.extraAccounts.Add(Profile("removed","removed",99));
        var paused=Profile("","root");paused.note=Readers.RateLimited;
        await Readers.ReadProfiles(paused,new[]{"isolated-A"},q=>throw new Exception("Called a paused provider"),allowQuery:true);
        merged=RefreshPolicy.Merge(previous,paused);
        Check(merged.stale&&merged.Primary().left==85&&merged.extraAccounts.Count==1);
        var kept=merged.extraAccounts.Single();
        Check(kept.stale&&kept.accountKey=="known"&&kept.updatedAt==111&&kept.Primary().left==61&&kept.note==Readers.RateLimited);
        var partial=Profile("","root",79);
        int reads=0;
        var frames=new System.Collections.Generic.List<Provider>();
        await Readers.ReadProfiles(partial,new[]{"slow","limited","isolated-A"},q=>{
            reads++;
            if(reads==1)q.rows.Add(new Bucket{left=24});
            else q.note=Readers.RateLimited;
            return Task.CompletedTask;
        },frames.Add,allowQuery:true);
        Check(reads==2&&frames.Count==2&&frames[0].pending&&!frames[0].extraAccounts[0].HasValue());
        Check(frames[1].extraAccounts[0].Primary().left==24&&frames[1].extraAccounts[1].pending);
        Check(RefreshPolicy.Merge(previous,frames[1]).extraAccounts[2].Primary().left==61);
        Check(!partial.pending&&partial.extraAccounts[2].skipped&&partial.extraAccounts[2].note==Readers.RateLimited);
        var completed=RefreshPolicy.Merge(previous,partial);
        Check(completed.extraAccounts[2].stale&&completed.extraAccounts[2].Primary().left==61);
        Console.WriteLine("Profiles: promotion, source isolation, skipped requests, detach and progressive publication PASS");
    }
    static void StartupChecks(){
        var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"startup-"+Guid.NewGuid().ToString("N"));
        var store=Path.Combine(folder,"prefs");
        var target=Path.Combine(folder,"Qrow 安装");
        var exe=Path.Combine(target,"Qrow.exe");
        var link=Path.Combine(folder,"Qrow.lnk");
        Directory.CreateDirectory(target);
        File.WriteAllText(exe,"fixture");
        try{
            var startup=new LoginStart(target,store,link);
            Check(startup.Initialize()&&!File.Exists(link));
            LocalData.SaveInstallDir(store,target);
            Check(startup.Initialize()&&startup.Enabled);
            Check(startup.Set(false)&&!File.Exists(link));
            startup=new LoginStart(target,store,link);
            Check(startup.Initialize()&&!startup.Enabled);
            Check(startup.Set(true)&&startup.Enabled);
            Check(startup.Uninstall()&&!File.Exists(link));
            Check(startup.Initialize()&&startup.Enabled);
            File.Delete(link);
            Check(startup.Initialize()&&!File.Exists(link));
            Check(ShellLinks.Shortcut(target,link,true));
            Check(!startup.Enabled&&!startup.Set(true)&&startup.Uninstall()&&File.Exists(link));
            Check(ShellLinks.Shortcut(target,link,false));
            Check(ShellLinks.Shortcut(folder,link,true,LoginStart.Argument));
            Check(!startup.Set(true)&&startup.Set(false)&&startup.Uninstall()&&File.Exists(link));
        }finally{
            File.Delete(link);File.Delete(exe);
            File.Delete(Path.Combine(store,"startup.dat"));File.Delete(Path.Combine(store,"install-dir.dat"));
            Directory.Delete(target);Directory.Delete(store);Directory.Delete(folder);
        }
        Console.WriteLine("Startup default, disable, reopen, uninstall and foreign links PASS");
    }
    static void ChoiceChecks(){
        var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"choices-"+Guid.NewGuid().ToString("N"));
        try{
            LocalData.SaveChoice(folder,0,"fixture");
            var damaged=Path.Combine(folder,"display-2.dat");
            File.WriteAllBytes(damaged,new byte[]{1,2,3});
            var choices=new AccountChoices(folder);
            var codex=new Provider(0,"Codex","",true){accountKey="fixture",rows={new Bucket{left=17}}};
            var claude=new Provider(2,"Claude","",true){rows={new Bucket{left=71}}};
            choices.Apply(codex);choices.Apply(claude);
            Check(choices.LoadFailed&&codex.pinned&&!codex.unavailable&&claude.pinned&&claude.unavailable);
            Check(choices.Select(claude,"auto")&&!choices.LoadFailed&&!claude.unavailable&&!claude.pinned);
            Check(!new AccountChoices(folder).LoadFailed);
        }finally{
            foreach(var name in new[]{"display-0.dat","display-2.dat"})File.Delete(Path.Combine(folder,name));
            if(Directory.Exists(folder))Directory.Delete(folder);
        }
        Console.WriteLine("Per-provider damaged preferences and follow-current recovery PASS");
    }
    // Exercise the same parsers as the signed clients without starting a process.
    // All three reset representations below denote the same instant.
    static void ClientWindowChecks(){
        const long reset=1893456000L;
        const string utc="2030-01-01T00:00:00Z",offset="2030-01-01T08:00:00+08:00";
        const string email="tester@example.invalid";
        Provider Read(int id,Action<Provider,string> parse,object data){
            var p=new Provider(id,"fixture","",true);
            parse(p,Readers.Json(data));
            var wire=Readers.Json(p);
            Check(!wire.Contains(email)&&!wire.Contains("fixture-login")&&!wire.Contains("accountKey"));
            return p;
        }
        void Primary(Provider p,string plan,string period,double remaining,long? at){
            var w=p.Primary();
            if(p.plan!=plan||w==null||w.period!=period||w.left!=remaining||w.reset!=at)
                throw new Exception("Client window mismatch for provider "+p.id);
        }
        var codex=Read(0,Readers.OpenAI,new{
            identity=new{account=new{type="chatgpt",email,plan_type="prolite"}},
            limits=new{result=new{rate_limits_by_limit_id=new{codex=new{
                primary=new{window_duration_mins=10080,used_percent=4,resets_at=reset+60},
                secondary=new{window_duration_mins=300,used_percent=100,resets_at=reset}}}}}});
        Check(codex.account=="te•••r@example.invalid"&&codex.rows.Count==2);
        Primary(codex,"Pro 100","5 小时",0,reset);
        Check(codex.rows.Single(r=>r.period=="每周").reset==reset+60);
        // Each account contributes its own next due time, even if not selected.
        codex.alternate=new Provider(0,"Codex","",true){rows={new Bucket{reset=reset-30}}};
        codex.extraAccounts.Add(new Provider(0,"Codex","",true){rows={new Bucket{reset=reset-45}}});
        Check(RefreshPolicy.Next(reset-90,5,new[]{codex})==reset-45);
        Check(RefreshPolicy.Next(reset-45,5,new[]{codex})==reset-30);
        Check(RefreshPolicy.Next(reset-30,5,new[]{codex})==reset);
        var saved=codex.extraAccounts.Single();
        saved.accountKey="fixture-key";
        saved.account="te•••r@example.invalid";
        saved.rows[0].left=42;
        saved.updatedAt=reset-90;
        var retry=new Provider(0,"Codex","",true);
        retry.extraAccounts.Add(new Provider(0,"Codex","",true,Readers.QueryFailure){accountKey="fixture-key",account=saved.account});
        retry.extraAccounts.Add(new Provider(0,"Codex","",true,Readers.QueryFailure){accountKey="other-key",account=saved.account});
        var merged=RefreshPolicy.Merge(codex,retry);
        Check(merged.extraAccounts[0].stale&&merged.extraAccounts[0].Primary().left==42&&merged.extraAccounts[0].updatedAt==saved.updatedAt);
        Check(!merged.extraAccounts[1].HasValue()&&!Readers.Json(merged).Contains("fixture-key"));
        Primary(Read(0,Readers.OpenAI,new{result=new{rateLimits=new{planType="unknown",primary=new{usedPercent=0,resetsAt=-1}}}}),"","当前周期",100,null);

        Provider Google(object[] buckets)=>Read(1,Readers.Google,new{
            status="SUCCESS",num_turns=0,command=new{name="usage",data=new{
                paidTier=new{name="Google AI Ultra"},groups=new[]{new{buckets}}}}});
        var ag=Google(new object[]{
            new{id="3p-5h",window="5h",remainingFraction=0.8,resetTime="invalid"},
            new{id="gemini-weekly",window="weekly",remaining_fraction=0.9,reset_time=utc},
            new{id="gemini-5h",window="5h",remaining_fraction=0.125,reset_time=offset}});
        Primary(ag,"Google AI Ultra","5 小时",12.5,reset);
        Check(ag.rows.Count==3&&ag.Primary().group=="Gemini"&&ag.rows.Single(r=>r.key=="3p-5h").reset==null);
        Check(ag.rows.Single(r=>r.period=="每周").reset==reset);
        Primary(Google(new object[]{new{id="gemini-weekly",window="weekly",remainingFraction=0,resetTime=utc}}),"Google AI Ultra","每周",0,reset);
        foreach(var pair in new[]{("g1-pro-tier","Google AI Pro"),("g1-ultra-tier","Google AI Ultra"),("unrecognized","")}){
            var result=Read(1,Readers.Google,new{status="SUCCESS",num_turns=0,command=new{name="usage",data=new{
                paidTier=new{id=pair.Item1},groups=new[]{new{buckets=new[]{new{id="gemini-5h",window="5h",remaining_fraction=1}}}}}}});
            Primary(result,pair.Item2,"5 小时",100,null);
        }

        var claude=Read(2,Readers.ClaudeUsage,new{account=new{email,subscriptionType="max"},rate_limits=new{
            five_hour=new{utilization=15.5,resets_at=offset},seven_day=new{used_percentage=100,resets_at=reset+60},
            seven_day_sonnet=new{utilization=0,resets_at="invalid"},seven_day_opus=new{resets_at=utc}}});
        Primary(claude,"Max","5 小时",84.5,reset);
        Check(claude.account==codex.account&&claude.rows.Count==3);
        Check(claude.rows.Single(r=>r.key=="claude-seven_day").reset==reset+60);
        Check(claude.rows.Single(r=>r.group=="Sonnet").reset==null);
        var crossed=Read(2,Readers.ClaudeUsage,new{email,account=new{email="another@example.invalid"},rate_limits=new{five_hour=new{utilization=0}}});
        Check(!crossed.HasValue()&&crossed.account==""&&crossed.note.Contains("变化"));
        var camel=Read(2,Readers.ClaudeUsage,new{subscriptionType="pro",rateLimitsAvailable=true,rateLimits=new{
            fiveHour=new{usedPercentage=88,resetsAt=reset},sevenDay=new{utilization=2,resetsAt=offset},
            sevenDayOpus=new{usedPercentage=15},sevenDaySonnet=new{usedPercentage=25}}});
        Primary(camel,"Pro","5 小时",12,reset);
        Check(camel.rows.Count==4&&camel.rows.Single(r=>r.group=="Claude"&&r.period=="每周").reset==reset);
        Check(camel.rows.Single(r=>r.group=="Opus").left==85&&camel.rows.Single(r=>r.group=="Sonnet").left==75);

        var copilot=Read(3,Readers.Github,new{login="fixture-login",copilot_plan="business",quota_reset_date_utc=utc,quota_snapshots=new{
            premium_interactions=new{entitlement=200,quota_remaining=0,has_quota=false,quota_reset_at=reset+60},
            chat=new{entitlement=80,remaining=20},completions=new{unlimited=true}}});
        Primary(copilot,"Business","当前周期",0,reset+60);
        var cycles=Read(3,Readers.Github,new{quota_period="monthly",quota_snapshots=new{
            premium_interactions=new{entitlement=20,remaining=15},
            chat=new{entitlement=10,remaining=2,quota_reset_period="weekly"},
            completions=new{entitlement=50,remaining=5,quota_period="custom"}}});
        Check(cycles.rows.Single(r=>r.group=="高级请求").period=="每月");
        Check(cycles.rows.Single(r=>r.group=="补全").period=="当前周期");
        Primary(cycles,"","每周",20,null);
        var conflicting=Read(3,Readers.Github,new{quota_snapshots=new{
            chat=new{entitlement=10,remaining=4,period="monthly",quota_reset_interval="weekly"}}});
        Primary(conflicting,"","当前周期",40,null);
        Check(copilot.account=="@f•••n"&&copilot.rows.Count==2&&copilot.rows.Single(r=>r.group=="对话").reset==reset);
        Readers.GithubAccounts(copilot,Readers.Json(new[]{
            new{login="fixture-login",active=true,state="success"},new{login="failed",active=false,state="error"},
            new{login="second",active=false,state="success"},new{login="SECOND",active=false,state="success"}}));
        Check(copilot.otherAccounts.SequenceEqual(new[]{"@s•••d"}));
        Readers.GithubAccounts(copilot,Readers.Json(new[]{new{login="changed",active=true,state="success"}}));
        Check(!copilot.HasValue()&&copilot.account==""&&copilot.plan==""&&copilot.otherAccounts.Count==0);

        string Reply(int id,object result)=>Readers.Json(new{jsonrpc="2.0",id,result});
        var init=Reply(1,new{protocolVersion=1})+"\n";
        var billing=new{subscriptionTier="Free",config=new{creditUsagePercent=0,isUnifiedBillingUser=true,
            currentPeriod=new{periodType="WEEKLY",end=utc},prepaidBalance=new{val=0}}};
        var status=new Provider(6,"Grok","",true);
        var sent=new System.IO.StringWriter();
        var reply=Readers.GrokBilling(new System.IO.StringReader(init+Reply(2,billing)),sent,status).GetAwaiter().GetResult();
        Readers.GrokUsage(status,reply);
        Primary(status,"Free","每周",100,reset);
        Check(status.rows.Count==1&&sent.ToString().Contains("_x.ai/billing")&&!sent.ToString().Contains("prompt"));
        var authError=Readers.Json(new{jsonrpc="2.0",id=2,error=new{code=-32000,message="Authentication required"}});
        Check(Readers.GrokBilling(new System.IO.StringReader(init+authError),sent,status).GetAwaiter().GetResult()==null&&status.note=="需登录 Grok CLI");
        var emptyPlan=Read(6,Readers.GrokUsage,new{subscriptionTier="Premium",config=new{isUnifiedBillingUser=true}});
        Check(emptyPlan.plan=="Premium"&&!emptyPlan.HasValue());
        var grok=Read(6,Readers.GrokUsage,new{billing_config=new{plan_name="SuperGrok Heavy",credit_usage_percent=100,
            current_period=new{period_type="USAGE_PERIOD_TYPE_WEEKLY",end=offset}}});
        Primary(grok,"SuperGrok Heavy","每周",0,reset);
        Check(grok.account=="");
        Primary(Read(6,Readers.GrokUsage,new{billingConfig=new{subscriptionType="SuperGrok",monthlyLimit=new{val=80},
            used=new{val=20},billingPeriodEnd=utc}}),"SuperGrok","每月",75,reset);
        Primary(Read(6,Readers.GrokUsage,new{creditUsagePercent=0}),"","当前周期",100,null);
        foreach(long epoch in new[]{reset,reset*1000}){
            var root=Read(6,Readers.GrokUsage,new{email,planName="SuperGrok",billingConfig=new{
                creditUsagePercent=50,currentPeriod=new{periodType="USAGE_PERIOD_TYPE_MONTHLY",end=epoch}}});
            Primary(root,"SuperGrok","每月",50,reset);
            Check(root.account==codex.account);
            var nested=Read(6,Readers.GrokUsage,new{billing_config=new{account=new{email},credit_usage_percent=10,
                current_period=new{period_type="USAGE_PERIOD_TYPE_WEEKLY"},billing_period_end=epoch}});
            Primary(nested,"","每周",90,reset);
            Check(nested.account==codex.account);
        }
        var conflict=Read(6,Readers.GrokUsage,new{account=new{email},billingConfig=new{email="other@example.invalid",creditUsagePercent=5}});
        Check(!conflict.HasValue()&&conflict.account==""&&conflict.plan=="");
        var unrelated=Read(6,Readers.GrokUsage,new{session=new{email,planName="SuperGrok"},billingConfig=new{creditUsagePercent=5}});
        Check(unrelated.account==""&&unrelated.plan==""&&unrelated.Primary().left==95);

        // Missing usage, malformed values and invalid denominators cannot imply a full allowance.
        foreach(var invalid in new object[]{null,false,"unknown",-1,101}){
            Check(!Read(0,Readers.OpenAI,new{result=new{rateLimits=new{primary=new{usedPercent=invalid}}}}).HasValue());
            Check(!Google(new object[]{new{id="gemini-5h",window="5h",remaining_fraction=invalid}}).HasValue());
            Check(!Read(2,Readers.ClaudeUsage,new{rate_limits=new{five_hour=new{utilization=invalid}}}).HasValue());
            Check(!Read(3,Readers.Github,new{quota_snapshots=new{chat=new{entitlement=10,percent_remaining=invalid}}}).HasValue());
            Check(!Read(6,Readers.GrokUsage,new{creditUsagePercent=invalid}).HasValue());
        }
        Check(!Read(3,Readers.Github,new{quota_snapshots=new{chat=new{entitlement=10,remaining=10,has_quota=false}}}).HasValue());
        Check(!Read(6,Readers.GrokUsage,new{monthlyLimit=new{val=0},used=new{val=0}}).HasValue());
        Check(!Read(6,Readers.GrokUsage,new{monthlyLimit=new{val=80}}).HasValue());
        Console.WriteLine("Five client parsers: masked accounts, plans, window priority, reset timestamps and invalid values PASS");
    }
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
        var valid=new{planType="plus",primary=new{usedPercent=32,windowDurationMins=300}};
        foreach(object empty in new object[]{new{},new{primary=new{}},new{primary=new{usedPercent=101}}})
            Check(Load(who,new{rateLimitsByLimitId=new{codex=empty},rateLimits=valid}).Primary().left==68);
        foreach(object conflict in new object[]{new{planType="free"},new{limitId="other"},new{email="other@example.invalid"}})
            Check(!Load(who,new{rateLimitsByLimitId=new{codex=conflict},rateLimits=valid}).HasValue());
        var five=new{windowDurationMins=300,usedPercent=67};
        var week=new{windowDurationMins=10080,usedPercent=22};
        var legacy=new{primary=five,secondary=week};
        var onlyLegacy=Load(who,new{rateLimits=legacy});
        foreach(var summary in new[]{legacy,new{primary=week,secondary=five}}){
            var combined=Load(who,new{rateLimitsByLimitId=new{codex=new{primary=week}},rateLimits=summary});
            Check(combined.rows.Count==2&&combined.Primary().left==33&&combined.Primary().period=="5 小时");
            Check(combined.rows.Single(r=>r.period=="每周").left==78);
            Check(combined.Primary().key==onlyLegacy.Primary().key&&combined.rows.Select(w=>w.key).Distinct().Count()==2);
        }
        var preferred=Load(who,new{rateLimitsByLimitId=new{codex=new{secondary=week}},
            rateLimits=new{primary=new{windowDurationMins=10080,usedPercent=0},secondary=five}});
        Check(preferred.rows.Count==2&&preferred.rows.Single(r=>r.period=="每周").left==78&&preferred.Primary().left==33);
        var tiny=Load(who,new{rateLimits=new{primary=new{usedPercent=99.999},secondary=new{usedPercent=0.001}}});
        Check(Math.Abs(tiny.rows[0].left-0.001)<1e-10&&Math.Abs(tiny.rows[1].left-99.999)<1e-10);
        Check(tiny.rows[0].Percent(false)=="<1%"&&tiny.rows[0].Percent(true)==">99%");
        Check(tiny.rows[1].Percent(false)==">99%"&&tiny.rows[1].Percent(true)=="<1%");
        foreach(var item in new[]{(0d,"0%","100%"),(1d,"1%","99%"),(20.5,"21%","80%"),(99d,"99%","1%"),(100d,"100%","0%")}){
            var value=new Bucket{left=item.Item1};
            Check(value.Percent(false)==item.Item2&&value.Percent(true)==item.Item3);
        }
        var inconsistent=new Provider(0,"Codex","",true);
        Readers.OpenAI(inconsistent,Readers.Json(new{identity=who,limits=new{result=new{rateLimits=paid}},
            sessions=new{activeSessionId="one",sessions=new[]{
                new{sessionId="one",isActive=false,email=who.account.email},
                new{sessionId="two",isActive=true,email=who.account.email}}}}));
        Check(!inconsistent.HasValue()&&inconsistent.account==""&&inconsistent.plan=="");
        foreach(bool reverse in new[]{false,true}){
            var active=new[]{new{email="userA@example.invalid",isActive=true},new{email="userB@example.invalid",isActive=true}};
            if(reverse)Array.Reverse(active);
            var two=new Provider(0,"Codex","",true);
            Readers.OpenAI(two,Readers.Json(new{sessions=new{sessions=active},limits=new{result=new{rateLimits=new{primary=new{usedPercent=40}}}}}));
            Check(!two.HasValue()&&two.account==""&&two.accountKey==""&&two.otherAccounts.Count==0&&two.note.Contains("变化"));
        }
        Check(Load(new{},new{rateLimits=paid}).note=="未获取到额度");
        Check(Load(new{account=(object)null},new{rateLimits=paid}).note=="未登录");
        var inactive=new Provider(0,"Codex","",true);
        Readers.OpenAI(inactive,Readers.Json(new{identity=who,limits=new{result=new{rateLimits=paid}},
            sessions=new{sessions=new[]{new{sessionId="other",isActive=false,email="fixture@invalid profile"}}}}));
        Check(inactive.HasValue()&&!Readers.Json(inactive).Contains("invalid profile"));
        Console.WriteLine("Codex masked accounts, profile mismatch, primary bucket and explicit zero PASS");
    }
    static async Task PlanTimeoutChecks(){
        var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"plan-timeout-"+Guid.NewGuid().ToString("N"));
        foreach(int id in new[]{7,8,9,10}){
            var route=Readers.Routes.First(r=>r.Id==id);
            var first=route.Variable;
            var second=LocalData.PlanVariable(first,1);
            async Task<Provider> Read(bool failed){
                var provider=new Provider(id,"fixture","",true);
                await Readers.QueryAccounts(provider,folder,(r,k)=>{
                    var response=new Provider(id,"fixture","",true);
                    if(failed)response.note="连接失败或超时";
                    else{
                        bool main=k=="fake-primary";
                        var email=main?"fixture-a@example.invalid":"fixture-b@example.invalid";
                        Readers.ParsePlan(response,Readers.Json(new{
                            user=new{email},
                            balance_infos=new[]{new{currency="USD",total_balance=main?"6.50":"3.00"}},
                            usages=new{limit_5h=new{used_ratio=main?0.35:0.70}},
                            data=new{limits=new[]{new{type="TOKENS_LIMIT",unit=3,number=5,percentage=main?35:70}}},
                            model_remains=new[]{new{model_name="general",current_interval_remaining_percent=main?65:30}}
                        }));
                    }
                    return Task.FromResult(response);
                },multi:true);
                provider.updatedAt=failed?200:100;
                return provider;
            }
            try{
                LocalData.SetPlanKey(folder,first,"fake-primary",true);
                for(int count=1;count<=2;count++){
                    if(count==2)LocalData.SetPlanKey(folder,second,"fake-secondary",true);
                    var previous=await Read(false);
                    var timedOut=await Read(true);
                    var merged=RefreshPolicy.Merge(previous,timedOut);
                    Check(merged.Accounts().Count()==count&&merged.Accounts().All(p=>p.stale&&p.HasValue()));
                    Check(merged.updatedAt==100&&merged.account==previous.account&&merged.note.Contains("超时"));
                    if(id==7)Check(merged.balances.Single().amount=="6.50");
                    else Check(Math.Abs(merged.Primary().left-65)<1e-10);
                    if(count==2){
                        var extra=merged.extraAccounts.Single();
                        Check(extra.account==previous.extraAccounts.Single().account&&extra.account!=merged.account);
                        if(id==7)Check(extra.balances.Single().amount=="3.00");
                        else Check(Math.Abs(extra.Primary().left-30)<1e-10);
                    }
                    var json=Readers.Json(merged);
                    Check(!json.Contains("fake-primary")&&!json.Contains("fixture-a@")&&!json.Contains("planOwner")&&!json.Contains("slotLabelOnly"));
                    timedOut.note="授权无效";
                    Check(!RefreshPolicy.Merge(previous,timedOut).HasValue());
                    if(count==2){
                        LocalData.SetPlanKey(folder,first,"fake-other");
                        var replaced=RefreshPolicy.Merge(previous,await Read(true));
                        Check(!replaced.HasValue()&&replaced.extraAccounts.Single().stale);
                    }
                }
            }finally{
                LocalData.SetPlanKey(folder,first,null);
                LocalData.SetPlanKey(folder,second,null);
                if(Directory.Exists(folder))Directory.Delete(folder);
            }
        }
        Console.WriteLine("Plan account timeout retention, credential changes and isolation PASS");
    }
    static void GlmCategoryChecks(){
        var token=new{type="TOKENS_LIMIT",unit=3,number=5,percentage=12};
        var credit=new{type="CREDIT_LIMIT",unit=3,number=5,percentage=65};
        var mcp=new{type="TIME_LIMIT",unit=3,number=5,percentage=56};
        foreach(var limits in new[]{new[]{token,credit},new[]{credit,token},new[]{mcp,credit,token}}){
            var sample=new Provider(9,"ZCode","",true);
            Readers.ParsePlan(sample,Readers.Json(new{data=new{limits}}));
            Check(sample.rows.Count==limits.Length&&sample.rows.Select(r=>r.group).Distinct().Count()==limits.Length);
            Check(sample.Primary().group=="Token"&&sample.Primary().left==88&&sample.rows.Single(r=>r.group=="积分").left==35);
            foreach(var route in Readers.Routes.Where(r=>r.Id==9)){
                var region=new Provider(9,"ZCode","",true);
                Readers.MergeRegion(region,sample,route);
                region.OrderWindows();
                Check(region.Primary().group.EndsWith(" · Token")&&region.Primary().left==88);
                Check(region.rows.Single(r=>r.group.EndsWith(" · 积分")).left==35);
            }
        }
        var mixed=new Provider(9,"ZCode","",true);
        Readers.Glm(mixed,Readers.Json(new{data=new{limits=new[]{new{type="TOKENS_LIMIT",unit=6,number=1,percentage=12},credit}}}));
        Check(mixed.Primary().group=="积分"&&mixed.Primary().period=="5 小时");
        Console.WriteLine("GLM category labels and deterministic ordering PASS");
    }
    static void AccountChecks(){
        IdentityChecks();
        Check(Readers.AdvertisesAccount(1,"  login          Sign in",false));
        Check(Readers.AdvertisesAccount(1,"  --status  Check status",true));
        Check(!Readers.AdvertisesAccount(1,"  --status-update   Update\n  usage Show --status",true));
        Check(Readers.AdvertisesAccount(2,"  auth  Manage authentication",false));
        Check(Readers.AdvertisesAccount(2,"  status [options] Show auth status",true));
        Check(!Readers.AdvertisesAccount(2,"  login  Sign in\n  logout  Sign out",true));
        Check(Readers.GoogleAccount("Signed in as tester@example.invalid (Google OAuth).\r\n")=="te•••r@example.invalid");
        Check(Readers.GoogleAccount("Signed in as tester@example.invalid (Google OAuth)")=="te•••r@example.invalid");
        Check(Readers.GoogleAccount("Warning\nSigned in as tester@example.invalid (Google OAuth)")=="");
        Check(Readers.GoogleAccount("Signed in as user (Google OAuth)")=="");
        var claude=new Provider(2,"Claude","Claude",true);
        Readers.ClaudeAuth(claude,@"{""loggedIn"":true,""authMethod"":""oauth_token""}",0);
        Readers.ClaudeUsage(claude,@"{""rate_limits_available"":false,""subscription_type"":null,""session"":{""total_cost_usd"":1.4}}");
        Check(claude.signedIn==true&&claude.note=="未提供额度"&&!claude.HasValue()&&claude.plan=="");
        Readers.ClaudeStatus(claude);
        Check(claude.note=="套餐未知"&&claude.plan==""&&!claude.HasValue());
        foreach(var explicitFree in new[]{@"{""subscription_type"":""none""}",@"{""account"":{""subscriptionType"":""free""}}",
            @"{""is_subscribed"":false}",@"{""subscriptionType"":""not_subscribed""}"}){
            var unregistered=new Provider(2,"Claude","",true);
            Readers.ClaudeUsage(unregistered,explicitFree);
            Check(unregistered.note=="未订阅"&&!unregistered.HasValue());
        }
        foreach(var name in new[]{"Pro","Max","Ultra","Team","Enterprise"}){
            var named=new Provider(2,"Claude","",true);
            Readers.ClaudeUsage(named,Readers.Json(new{subscriptionType=name,rate_limits_available=false}));
            Readers.ClaudeStatus(named);
            Check(named.plan==name&&named.note=="未提供额度"&&!named.HasValue());
        }
        var conflicting=new Provider(2,"Claude","",true);
        Readers.ClaudeUsage(conflicting,Readers.Json(new{subscriptionType="pro",account=new{subscription_type="free"}}));
        Check(conflicting.plan==""&&conflicting.note.Contains("变化"));
        var unknown=new Provider(2,"Claude","",true){signedIn=true};
        Readers.ClaudeUsage(unknown,Readers.Json(new{isSubscribed="false",subscriptionType="unrecognized",rateLimitsAvailable=false}));
        Readers.ClaudeStatus(unknown);
        Check(unknown.note=="套餐未知");
        var source=new Provider(2,"Claude","",true){signedIn=true,plan="Free"};
        var result=new Provider(2,"Claude","",true,"未提供额度"){signedIn=true};
        Readers.ConfirmIdentity(result,source,source);
        Check(result.note=="未订阅");
        var response=Readers.Json(new{type="control_response",response=new{request_id="qrow-init",subtype="success",
            response=new{account=new{subscriptionType="ultra"},commands=new[]{"ignore"}}}});
        var writer=new System.IO.StringWriter();
        var account=Readers.ClaudeMetadata(new System.IO.StringReader(response),writer).GetAwaiter().GetResult();
        Check(Readers.Json(account)==@"{""subscriptionType"":""ultra""}"&&!writer.ToString().Contains("prompt"));
        Check(Readers.ClaudeMetadata(new System.IO.StringReader(response.Replace("qrow-init","other")),writer).GetAwaiter().GetResult()==null);
        var free=new Provider(2,"Claude","Claude",true);
        Readers.ClaudeAuth(free,@"{""loggedIn"":true,""email"":""tester@example.invalid"",""subscriptionType"":""free""}",0);
        Readers.ClaudeUsage(free,@"{""rate_limits_available"":false}");
        Check(free.note=="未订阅"&&free.account=="te•••r@example.invalid"&&!free.HasValue());
        var absent=new Provider(2,"Claude","Claude",true);
        Readers.ClaudeAuth(absent,@"{""loggedIn"":false,""email"":""tester@example.invalid""}",1);
        Check(absent.note=="未登录"&&absent.account==""&&absent.signedIn==false);
        var paid=new Provider(2,"Claude","Claude",true);
        Readers.ClaudeUsage(paid,@"{""subscription_type"":""max"",""rate_limits"":{""five_hour"":{""utilization"":12}}}");
        Check(paid.plan=="Max"&&paid.Primary().left==88&&paid.note=="");
        Console.WriteLine("Account command capability, masked labels, account history and explicit subscription state PASS");
    }
    static void IdentityChecks(){
        Check(Readers.Error("HTTP 403: use gh auth login")=="无查询权限");
        Check(Readers.Error("HTTP 404: login status unavailable")=="未获取到额度");
        Check(Readers.Error("login status timed out")==Readers.QueryFailure);
        Check(Readers.Error("not signed in")=="未登录"&&Readers.Error("HTTP 401")=="授权无效");
        Check(Readers.Error("not subscribed")=="未订阅"&&Readers.Error("request 14291 failed")!=Readers.RateLimited);
        Provider Status(string name){
            var p=new Provider(1,"Antigravity","",true);
            Readers.GoogleAuth(p,"Signed in as "+name+"@example.invalid (Google OAuth).",0);
            return p;
        }
        var first=Status("tester");var other=Status("tegger");
        Check(first.account==other.account&&first.accountKey!=""&&first.accountKey!=other.accountKey);
        Check(!Readers.Json(first).Contains(first.accountKey)&&!Readers.Json(first).Contains("tester@"));
        Provider Reading()=>new Provider(1,"Antigravity","",true){rows={new Bucket{left=45}}};
        var unchanged=Reading();Readers.ConfirmIdentity(unchanged,first,Status("TESTER"));
        Check(unchanged.HasValue()&&unchanged.account==first.account);
        var switched=Reading();Readers.ConfirmIdentity(switched,first,other);
        Check(!switched.HasValue()&&switched.account==""&&switched.note.Contains("变化"));
        other.note=Readers.QueryFailure;
        Check(!RefreshPolicy.Merge(unchanged,other).HasValue());
        var unknown=new Provider(1,"Antigravity","",true);
        var incomplete=Reading();Readers.ConfirmIdentity(incomplete,unknown,first);
        Check(incomplete.account==""&&incomplete.HasValue());
        Readers.GoogleAuth(unknown,"Not logged in",1);
        Readers.ConfirmIdentity(incomplete,first,unknown);
        Check(!incomplete.HasValue()&&incomplete.note=="未登录");
        var claude=new Provider(2,"Claude","",true);
        Readers.ClaudeAuth(claude,@"{""loggedIn"":true,""email"":""tester@example.invalid"",""subscriptionType"":""pro""}",0);
        Readers.ClaudeUsage(claude,@"{""email"":""tegger@example.invalid"",""rate_limits"":{""five_hour"":{""utilization"":0}}}");
        Check(claude.account==""&&claude.plan==""&&!claude.HasValue()&&claude.note.Contains("变化"));
        var github=new Provider(3,"Copilot","",true);
        Readers.Github(github,@"{""quota_snapshots"":{""chat"":{""unlimited"":true},""premium_interactions"":{""entitlement"":0}}}");
        Check(github.note=="对话不限量"&&!github.HasValue());
        foreach(var item in new[]{(1,"AGY_HOME"),(2,"CLAUDE_CONFIG_DIR"),(3,"GH_CONFIG_DIR"),(6,"GROK_HOME")}){
            var psi=new ProcessStartInfo{UseShellExecute=false};
            psi.EnvironmentVariables[item.Item2]=@"\\server\share\profile";
            Check(!Readers.ConfigureProfile(psi,item.Item1)&&psi.EnvironmentVariables[item.Item2]==null);
            psi.EnvironmentVariables[item.Item2]="relative";
            Check(!Readers.ConfigureProfile(psi,item.Item1));
            psi.EnvironmentVariables["GH_TOKEN"]="fixture";
            Check(Readers.ConfigureProfile(psi,item.Item1)&&psi.EnvironmentVariables["GH_TOKEN"]==null);
        }
        Console.WriteLine("Login state, masked collisions, account switches, custom profile isolation and scoped quotas PASS");
    }
    static ProcessStartInfo Self(string args){
        return new ProcessStartInfo(typeof(Probe).Assembly.Location,args){
            UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
        };
    }
    static void BackgroundQueryCheck(int id,bool isolated){
        var command=Self(isolated?"--test-reader-isolated":"--test-reader");
        command.RedirectStandardError=true;
        command.StandardErrorEncoding=Encoding.UTF8;
        command.StandardOutputEncoding=Encoding.UTF8;
        command.EnvironmentVariables["QROW_TEST_READER"]="隔离";
        command.WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory;
        using(var reader=QuotaProcess.Start(command,id)){
            // The child attempts its own launch before the first stdin handshake.
            var ready=reader.StandardError.ReadLineAsync();
            Check(ready.Wait(10000)&&ready.Result=="隔离");
            var encoding=reader.StandardInput.Encoding;
            var context=$"Reader id={id} isolated={isolated} stdinCP={encoding.CodePage} preambleBytes={encoding.GetPreamble().Length}";
            reader.StandardInput.WriteLine("usage");
            reader.StandardInput.Close();
            if(!reader.WaitForExit(10000)){
                if(!reader.HasExited)reader.Kill();
                throw new TimeoutException(context+" timed out after 10000ms");
            }
            if(reader.ExitCode!=0)
                throw new Exception(context+$" exit={reader.ExitCode}"+(reader.ExitCode==64?" (stdin mismatch)":""));
            Check(reader.StandardOutput.ReadToEnd().Trim()==(isolated?"quota only":"quota and plugin"));
        }
    }
    static void Main(string[] args){
        Console.OutputEncoding=Encoding.UTF8;
        if(args.SequenceEqual(new[]{"--test-plugin"})){Console.WriteLine("plugin");return;}
        if(args.SequenceEqual(new[]{"--test-reader"})||args.SequenceEqual(new[]{"--test-reader-isolated"})){
            string childResult;
            try{
                using(var plugin=Process.Start(Self("--test-plugin"))){
                    Check(plugin.WaitForExit(4000));
                    Check(plugin.StandardOutput.ReadToEnd().Trim()=="plugin");
                    childResult="quota and plugin";
                }
            }catch(System.ComponentModel.Win32Exception){childResult="quota only";}
            Check(Environment.CurrentDirectory.TrimEnd('\\')==AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
            Console.Error.WriteLine(Environment.GetEnvironmentVariable("QROW_TEST_READER"));
            // Framework Process.Start can prefix UTF-8 stdin with a BOM. A no-window
            // child can have a different console code page. Keep isolated stdin BOM-free.
            var utf8=new UTF8Encoding(args[0]=="--test-reader",true);
            using(var input=new StreamReader(Console.OpenStandardInput(),utf8,detectEncodingFromByteOrderMarks:false)){
                if(input.ReadLine()!="usage"){Environment.ExitCode=64;return;}
            }
            Console.WriteLine(childResult);
            return;
        }
        if(args.Contains("--grok")){
            var g=Readers.SingleAccountSource(6).GetAwaiter().GetResult();
            Console.WriteLine("Grok detected="+g.detected+" planPresent="+(g.plan!="")+" windows="+g.rows.Count+" status="+g.note);
            return;
        }
        if(args.Contains("--claude")){
            var c=Readers.SingleAccountSource(2).GetAwaiter().GetResult();
            Console.WriteLine("Claude authenticated="+c.authenticated+" masked="+(c.account!="")+
                " planPresent="+(c.plan!="")+" windows="+c.rows.Count+" status="+c.note);
            return;
        }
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
            Console.WriteLine("quotaMs="+clock.ElapsedMilliseconds+" windows="+ag.rows.Count+
                " accountPresent="+(ag.accountKey!="")+" tierPresent="+(ag.plan!="")+" "+ag.note);
            if(!ag.HasValue())Environment.ExitCode=3;
            return;
        }
        if(args.SequenceEqual(new[]{"--test-blocked-reader"})){
            System.Threading.Thread.Sleep(15000);return;
        }
        using(var blocked=QuotaProcess.Start(Self("--test-blocked-reader"),0)){
            Check(!blocked.WaitForExit(50));
            blocked.Kill();
            Check(blocked.WaitForExit(4000)&&blocked.HasExited&&blocked.ExitCode!=0);
        }
        BackgroundQueryCheck(3,false);
        foreach(var id in new[]{0,1,6})BackgroundQueryCheck(id,true);
        Console.WriteLine("Read-only CLI child process isolation PASS");
        GoogleChecks().GetAwaiter().GetResult();
        CodexChecks();
        AccountChecks();
        ProfileChecks().GetAwaiter().GetResult();
        PlanTimeoutChecks().GetAwaiter().GetResult();
        GlmCategoryChecks();
        StartupChecks();
        ChoiceChecks();
        ClientWindowChecks();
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
                Readers.ParsePlan(one,id==8?@"{""usages"":{""limit_5h"":{""used_ratio"":0.4}}}":id==9?@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":3,""number"":5,""percentage"":40}]}}":@"{""model_remains"":[{""current_interval_remaining_percent"":60,""start_time"":1770000000000,""end_time"":1770018000000}]}");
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
        var github=new Provider(3,"Copilot","GitHub",true);
        Readers.Github(github,@"{""login"":""example-user"",""quota_snapshots"":{""premium_interactions"":{""entitlement"":0,""percent_remaining"":100},""chat"":{""entitlement"":40,""remaining"":10},""completions"":{""entitlement"":20,""percent_remaining"":0,""has_quota"":false}}}");
        Check(github.rows.Count==2&&github.Primary().group=="对话"&&github.Primary().left==25&&github.rows[1].left==0);
        Check(github.account=="@e•••r"&&!Readers.Json(github).Contains("example-user"));
        Readers.GithubAccounts(github,Readers.Json(new[]{new{login="example-user",active=true,state="success"},new{login="another-name",active=false,state="success"}}));
        Check(github.otherAccounts.Count==1&&!Readers.Json(github).Contains("another-name"));
        var tier=new Provider(3,"Copilot","GitHub",true);
        Readers.Github(tier,@"{""copilot_plan"":""individual"",""access_type_sku"":""free_limited_copilot""}");
        Check(tier.plan=="Free"&&!tier.HasValue());
        Readers.Github(tier,@"{""copilot_plan"":""individual""}");
        Check(tier.plan=="");
        Readers.Github(tier,@"{""copilot_plan"":""pro_plus""}");
        Check(tier.plan=="Pro+");
        Readers.Github(tier,@"{""copilot_plan"":""free""}");
        Check(tier.plan=="Free");
        var regional=new Provider(9,"ZCode","",true);
        foreach(var route in Readers.Routes.Where(r=>r.Id==9)){
            var region=new Provider(9,"ZCode","",true);
            Readers.ParsePlan(region,Readers.Json(new{data=new{level=regional.regions.Count==0?"free":"pro",limits=new[]{new{type="TOKENS_LIMIT",unit=3,number=5,percentage=50}}}}));
            Readers.MergeRegion(regional,region,route);
        }
        Check(regional.plan==""&&regional.rows[0].group.Contains("Free")&&regional.rows[1].group.Contains("Pro"));
        Console.WriteLine("Copilot free SKU, independent windows, masked login, depleted allowance and region-specific plans PASS");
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
        Readers.Glm(t,@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":6,""number"":1,""percentage"":20},{""type"":""TOKENS_LIMIT"",""unit"":3,""number"":5,""percentage"":70}]}}");
        Check(t.rows[0].period=="每周"&&t.Primary().left==30);
        t.rows.Clear();
        Readers.Glm(t,@"{""data"":{""limits"":[{""type"":""TOKENS_LIMIT"",""unit"":3,""number"":5,""percentage"":70},{""type"":""TOKENS_LIMIT"",""unit"":6,""number"":1,""percentage"":20}]}}");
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
