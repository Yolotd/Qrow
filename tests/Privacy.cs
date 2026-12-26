using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading.Tasks;
namespace Quota {
class PrivacyTests {
    static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
    sealed class Fragments:MemoryStream {
        readonly int max;
        internal Fragments(byte[] bytes,int max):base(bytes){this.max=max;}
        public override Task<int> ReadAsync(byte[] buffer,int offset,int count,System.Threading.CancellationToken token){
            Assert(count<=4096,"oversized read request");
            return base.ReadAsync(buffer,offset,Math.Min(count,max),token);
        }
    }
    static async Task ResponseChecks(){
        const int limit=512*1024;
        string text="{\"model_name\":\"通用\"}";
        using(var stream=new Fragments(Encoding.UTF8.GetBytes("\ufeff"+text),1))
            Assert(await Readers.ReadPlanResponse(stream)==text,"fragmented UTF-8");
        using(var stream=new Fragments(new byte[limit],3071))
            Assert((await Readers.ReadPlanResponse(stream)).Length==limit,"exact response cap");
        using(var stream=new Fragments(Encoding.UTF8.GetBytes(new string('界',limit/3+1)),3071)){
            try{await Readers.ReadPlanResponse(stream);throw new Exception("oversized response accepted");}
            catch(InvalidDataException){Assert(stream.Position==limit+1,"read past rejection byte");}
        }
        Console.WriteLine("Chunked API response bounds PASS");
    }
    static void AccountChecks(string folder,string marker){
        var routes=Readers.Routes;
        string Name(int route,int slot)=>LocalData.PlanVariable(routes[route].Variable,slot);
        string Value(int route,int slot)=>marker+"-"+route+"-"+slot;
        int calls=0;
        Task<Provider> Simulate(Readers.PlanRoute route,string key){
            int i=Array.IndexOf(routes,route);
            int slot=Enumerable.Range(0,5).Single(n=>key==Value(i,n));
            calls++;
            var result=new Provider(route.Id,"","",true);
            if(route.Id==7)Readers.ParsePlan(result,Readers.Json(new{balance_infos=new[]{new{currency="CNY",total_balance=(slot+1)+".1234"}}}));
            else{
                result.plan=slot==0?"Pro":"Max";
                result.rows.Add(new Bucket{key="5h",group="Coding Plan",period="5 小时",left=90-i*5-slot});
            }
            return Task.FromResult(result);
        }
        Provider Query(int id,bool multi=true){
            calls=0;
            var p=new Provider(id,"fixture","",false);
            Readers.QueryAccounts(p,folder,Simulate,multi).GetAwaiter().GetResult();
            Assert(!Readers.Json(p).Contains(marker)&&!Readers.Json(p).Contains("accountKey")&&!Readers.Json(p).Contains("displayKey"),"serialized secret");
            return p;
        }
        try{
            foreach(int id in new[]{7,8,9,10}){
                var blank=Query(id);
                Assert(!blank.HasValue()&&calls==0&&blank.extraAccounts.Count==0,"clean profile must make no requests");
            }
            Assert(LocalData.PlanSlots==5&&Name(0,0)==routes[0].Variable,"legacy slot");
            try{Name(0,5);throw new Exception("overflow slot");}catch(ArgumentException){}
            try{LocalData.ReadPlanKey(folder,"..\\unauthorized");throw new Exception("unexpected filename");}catch(ArgumentException){}
            for(int i=0;i<routes.Length;i++)
                for(int j=0;j<5;j++)LocalData.SetPlanKey(folder,Name(i,j),Value(i,j),true);
            try{LocalData.SetPlanKey(folder,Name(0,0),marker,true);throw new Exception("overwritten primary");}catch(InvalidOperationException){}
            Assert(LocalData.ReadPlanKey(folder,Name(0,0))==Value(0,0),"primary changed");
            try{LocalData.SetPlanKey(folder,Name(1,4),Value(0,3));throw new Exception("cross-region duplicate");}catch(InvalidOperationException){}
            var cipher=File.ReadAllBytes(Path.Combine(folder,Name(0,1)+".dat"));
            try{LocalData.Decode(Name(0,2),cipher);throw new Exception("cross-account swap");}catch(CryptographicException){}
            foreach(int id in new[]{7,8,9,10}){
                var limited=Query(id,false);
                Assert(calls==1&&limited.HasValue()&&!limited.extraAccounts.Any(),"limited primary only");
            }
            foreach(int id in new[]{8,9,10}){
                var p=Query(id);
                var accounts=new[]{p}.Concat(p.extraAccounts).ToArray();
                Assert(calls==10&&p.rows.Count==1&&p.extraAccounts.Count==9&&p.plan=="Pro","primary region isolation");
                Assert(accounts.All(a=>a.rows.Count==1&&a.regions.Count==1&&a.accountKey!=""&&a.displayKey!="")&&
                    accounts.Select(a=>a.accountKey).Distinct().Count()==10&&accounts.Select(a=>a.displayKey).Distinct().Count()==10&&
                    accounts.Select(a=>a.account).Distinct().Count()==10,"separate accounts");
                foreach(var region in routes.Where(r=>r.Id==id)){
                    int regionId=Array.IndexOf(routes,region);
                    var group=accounts.Where(a=>a.via==region.Label).ToArray();
                    Assert(group.Length==5&&group[0].plan=="Pro"&&group.Skip(1).All(a=>a.plan=="Max"),"isolated regional plans");
                    for(int slot=0;slot<5;slot++){
                        LocalData.ReadPlanKey(folder,Name(regionId,slot),out var expectedTag);
                        Assert(group[slot].displayKey==expectedTag&&group[slot].action==region.Console&&
                            group[slot].Primary().left==90-regionId*5-slot,"regional display preference or quota mixed");
                    }
                }
            }
            var deep=Query(7);
            Assert(calls==5&&deep.rows.Count==0&&deep.balances.Single().amount=="1.1234"&&deep.extraAccounts.Count==4,"DeepSeek slots");
            Assert(deep.extraAccounts.Last().balances.Single().amount=="5.1234","independent balances");
            var savedTag=deep.extraAccounts[0].displayKey;
            Assert(savedTag!=""&&Query(7).extraAccounts[0].displayKey==savedTag,"unstable display tag");
            LocalData.SetPlanKey(folder,Name(6,1),Value(6,1));
            Assert(Query(7).extraAccounts[0].displayKey!=savedTag,"replacement kept prior preference tag");
            LocalData.SetPlanKey(folder,Name(6,0),null);
            deep=Query(7);
            Assert(calls==4&&!deep.HasValue()&&deep.extraAccounts[0].balances.Single().amount=="2.1234","disconnect isolation");
            for(int i=4;i<6;i++)for(int j=0;j<5;j++)if(i!=5||j!=1)LocalData.SetPlanKey(folder,Name(i,j),null);
            var solo=Query(10,false);
            Assert(calls==1&&solo.HasValue()&&solo.via==routes[5].Label&&solo.account.Contains(LocalData.PlanLabel(1)),"remaining slot");
            var mm=new Provider(10,"MiniMax","",false);
            calls=0;
            Assert(Readers.QueryAccounts(mm,folder,Simulate,true).GetAwaiter().GetResult()&&calls==1&&
                !mm.HasValue()&&mm.extraAccounts.Single().HasValue(),"extra-only MiniMax must block CLI fallback");
            var badSlot=Name(1,2);
            string badFile=Path.Combine(folder,badSlot+".dat");
            var good=File.ReadAllBytes(badFile);var damaged=(byte[])good.Clone();damaged[damaged.Length-1]^=1;
            File.WriteAllBytes(badFile,damaged);
            LocalData.PlanKeyProblem blockedSlot=null;
            try{LocalData.SetPlanKey(folder,Name(4,0),Value(4,0),true);throw new Exception("skipped damaged authorization");}
            catch(LocalData.PlanKeyProblem ex){blockedSlot=ex;}
            Assert(blockedSlot.Damaged&&blockedSlot.Route==routes[1]&&blockedSlot.Slot==2&&
                !blockedSlot.Message.Contains(marker)&&!File.Exists(Path.Combine(folder,Name(4,0)+".dat"))&&
                File.ReadAllBytes(badFile).SequenceEqual(damaged),"damaged account location and no implicit removal");
            File.WriteAllBytes(badFile,good);
            Assert(!LocalData.DisconnectDamaged(folder,blockedSlot)&&LocalData.ReadPlanKey(folder,badSlot)==Value(1,2),"stale repair cannot remove restored key");
            File.WriteAllBytes(badFile,damaged);
            Assert(LocalData.DisconnectDamaged(folder,blockedSlot)&&!File.Exists(badFile),"explicit targeted disconnect");
            LocalData.SetPlanKey(folder,Name(4,0),Value(4,0),true);
            Assert(LocalData.ReadPlanKey(folder,Name(4,0))==Value(4,0),"save after damaged slot removal");
            LocalData.SetPlanKey(folder,badSlot,Value(1,2),true);
            using(var locked=new FileStream(badFile,FileMode.Open,FileAccess.Read,FileShare.None)){
                try{LocalData.SetPlanKey(folder,Name(4,1),Value(4,1),true);throw new Exception("skipped locked authorization");}
                catch(LocalData.PlanKeyProblem ex){Assert(!ex.Damaged&&!LocalData.DisconnectDamaged(folder,ex),"lock is not corruption");}
            }
            LocalData.SetPlanKey(folder,Name(4,0),null);
            LocalData.SetPlanKey(folder,Name(5,1),null);
            Assert(!Readers.QueryAccounts(new Provider(10,"MiniMax","",false),folder,Simulate,true).GetAwaiter().GetResult(),"no authorization fallback");
            string duplicate=Name(1,4);
            File.WriteAllBytes(Path.Combine(folder,duplicate+".dat"),LocalData.Protect(duplicate,Value(0,3)));
            var blocked=Query(8);
            Assert(calls==8&&blocked.extraAccounts.Count(a=>a.note.Contains("重复授权")&&!a.HasValue())==2,"legacy duplication must not send");
            File.WriteAllBytes(Path.Combine(folder,duplicate+".dat"),LocalData.Protect(duplicate,Value(0,0)));
            var limitedDuplicate=Query(8,false);
            Assert(calls==0&&!limitedDuplicate.HasValue()&&limitedDuplicate.note.Contains("重复授权"),"limited duplicate guard");
        }finally{
            for(int i=0;i<routes.Length;i++)for(int j=0;j<5;j++)LocalData.SetPlanKey(folder,Name(i,j),null);
        }
        Console.WriteLine("API account isolation PASS: 35 slots, no overwrite, duplicate guard, balances, plans and disconnect");
    }
    static void FieldChecks(){
        Provider Sample(int id,object response){
            var p=new Provider(id,"sample","",true);
            Readers.ParsePlan(p,Readers.Json(response));
            return p;
        }
        var count=new{limit=100,remaining=56};
        foreach(var sample in new object[]{new{usage=count},new{usage=count,usages=new{}},new{usage=count,limits=new[]{new{}}}}){
            var unknown=Sample(8,sample);
            Assert(unknown.rows.Count==1&&unknown.Primary().period=="当前周期","Kimi duration without evidence");
        }
        var time=Sample(8,new{usage=count,limits=new[]{
            new{window=new{duration=7,timeUnit="TIME_UNIT_DAY"},detail=count},
            new{window=new{duration=300,timeUnit="TIME_UNIT_MINUTE"},detail=count}}});
        Assert(time.Primary().period=="5 小时"&&time.rows.Any(r=>r.period=="每周"),"explicit Kimi periods");
        foreach(var unit in new[]{3,6}){
            var unknown=Sample(9,new{data=new{limits=new[]{new{type="TOKENS_LIMIT",unit,percentage=10}}}});
            Assert(unknown.Primary().period=="当前周期","GLM absent duration");
        }
        var mixed=Sample(9,new{data=new{limits=new object[]{
            new{type="TOKENS_LIMIT",unit=3,percentage=90},new{type="TOKENS_LIMIT",unit=6,number=1,percentage=22}}}});
        Assert(mixed.Primary().period=="每周"&&mixed.Primary().left==78,"GLM explicit week outranks unknown");
        foreach(int id in new[]{7,8,9,10}){
            var labelled=Sample(id,new{user=new{email="tester@example.invalid"}});
            Assert(labelled.account.Contains("•••")&&!Readers.Json(labelled).Contains("tester@"),"masked API identity");
            var conflict=Sample(id,new{user=new{email="tester@example.invalid"},data=new{account=new{email="other@example.invalid"}}});
            Assert(conflict.account==""&&!conflict.HasValue()&&conflict.note.Contains("变化"),"API identity conflict");
        }
        var deep=Sample(7,new{is_available=false,balance_infos=new[]{
            new{currency="USD",total_balance="-0.000000000000000000001",granted_balance="10.00",topped_up_balance="100.00"},
            new{currency="CNY",total_balance="0",granted_balance="0",topped_up_balance="0"}}});
        Assert(deep.balances.Count==2&&deep.balances[0].amount=="-0.000000000000000000001"&&deep.balances[1].amount=="0.00"&&
            deep.rows.Count==0&&deep.note=="余额不足","DeepSeek exact balances");
        Assert(!Sample(7,new{balance_infos=new[]{new{currency="CNY",granted_balance="5"}}}).HasValue(),"missing total must not be inferred");
        const string reset="2026-09-18T12:07:12Z";
        long at=new DateTimeOffset(2026,9,18,12,7,12,TimeSpan.Zero).ToUnixTimeSeconds();
        var kimi=Sample(8,new{code=0,data=new{kind="ok",quota=new{usages=new{
            limit5h=new{usedRatio=0.13,resetAt=reset},limit7d=new{usedRatio=0,resetAt=reset}}}}});
        Assert(kimi.rows.Count==2&&kimi.Primary().left==87&&kimi.Primary().reset==at&&kimi.rows.Single(r=>r.period=="每周").left==100,"Kimi ratio envelope");
        var legacy=Sample(8,new{user=new{membership=new{level="LEVEL_INTERMEDIATE"}},usage=new{limit="100",used="3",remaining="97",resetTime=reset},
            limits=new[]{new{window=new{duration=300,timeUnit="TIME_UNIT_MINUTE"},detail=new{limit="100",remaining="20",resetTime=reset}}}});
        Assert(legacy.plan=="Allegretto"&&legacy.Primary().left==20&&legacy.rows.Count==2&&legacy.Primary().reset==at,"Kimi legacy count response");
        Assert(!Sample(8,new{usages=new{limit_5h=new{reset_at=reset}}}).HasValue(),"missing Kimi ratio");
        var free=Sample(8,new{data=new{kind="ok",user=new{membership=new{level="LEVEL_FREE"}},quota=new{}}});
        Assert(free.plan=="Free"&&!free.HasValue()&&free.note=="未提供额度","explicit Kimi free tier without usage");
        var freeCount=Sample(8,new{user_level_name="Free",usage=new{limit="100",remaining="20",resetTime=reset}});
        Assert(freeCount.plan=="Free"&&freeCount.Primary().period=="当前周期"&&freeCount.Primary().left==20,"free pool has no verified duration");
        var bareCount=Sample(8,new{usage=new{limit="100",remaining="100",resetTime=reset}});
        Assert(bareCount.plan==""&&bareCount.Primary().period=="当前周期"&&bareCount.Primary().left==100,"Kimi count alone cannot identify tier or duration");
        Assert(Sample(8,new{user_level_name="Adagio"}).plan=="Free","Kimi Adagio");
        foreach(var tier in new[]{"Go","Plus","Pro","Andante","Moderato","Allegretto","Allegro","Vivace"})
            Assert(Sample(8,new{user=new{membership=new{name=tier}}}).plan==tier,"Kimi named membership "+tier);
        var freeRatio=Sample(8,new{user=new{userLevelName="Free"},data=new{kind="ok",quota=new{usages=new{limit5h=new{usedRatio=1}}}}});
        Assert(freeRatio.plan=="Free"&&freeRatio.Primary().period=="5 小时"&&freeRatio.Primary().left==0,"free Kimi with explicit depleted window");
        foreach(var level in new[]{"LEVEL_BASIC","LEVEL_TRIAL","unknown",""}){
            var noTier=Sample(8,new{user=new{membership=new{level}},totalQuota=new{limit="100",remaining="100"}});
            Assert(noTier.plan==""&&!noTier.HasValue(),"ambiguous Kimi membership");
        }
        var zai=Sample(9,new{code=200,success=true,data=new{level="lite",limits=new object[]{
            new{type="CREDIT_LIMIT",unit=3,number=5,usage=2000,currentValue=2005,remaining=0,percentage=100,nextResetTime=at*1000},
            new{type="CREDIT_LIMIT",unit=6,number=1,percentage=20},
            new{type="TIME_LIMIT",unit=5,number=1,usage=4000,currentValue=1800,remaining=2200}}}});
        Assert(zai.plan=="Lite"&&zai.rows.Count==3&&zai.Primary().reset==at&&zai.Primary().left==0&&
            zai.rows.Single(r=>r.period=="每月").left==55&&zai.rows.Single(r=>r.period=="每周").left==80,"Z.ai credit and monthly MCP");
        var mm=Sample(10,new{base_resp=new{status_code=0},model_remains=new object[]{
            new{model_name="video",current_interval_status=3,current_interval_remaining_percent=100,current_weekly_status=3,current_weekly_remaining_percent=100},
            new{model_name="general",start_time=(at-18000)*1000,end_time=at*1000,current_interval_remaining_percent=80,
                current_weekly_remaining_percent=40,weekly_end_time=(at+86400)*1000}}});
        Assert(mm.rows.Count==2&&mm.Primary().left==80&&mm.Primary().reset==at&&mm.rows.Last().reset==at+86400,"MiniMax percent-only intervals");
        Assert(!Sample(10,new{base_resp=new{status_code=1004},model_remains=new[]{new{current_interval_remaining_percent=100}}}).HasValue(),"MiniMax rejected authorization");
        Assert(mm.credits==""&&Sample(10,new{available_amount="12.30"}).credits=="","wallet or percentages misread as credits");
        var zeroCredit=Sample(10,new{op_credit_summary=new{total_remaining_amount="0"}});
        Assert(zeroCredit.HasValue()&&zeroCredit.credits=="0"&&zeroCredit.rows.Count==0&&zeroCredit.note=="","explicit credit-only response");
        string Credits(object o)=>Readers.MiniMaxCreditTotal(Readers.Json(o));
        Assert(Credits(new{op_credit_summary=new{total_remaining_amount="25.125",free_remaining_amount="20.125",purchased_remaining_amount="5"}})=="25.125","credit total precision");
        Assert(Credits(new{op_credit_summary=new{total_remaining_amount="0"}})=="0","explicit zero credits");
        Assert(Credits(new{op_credit_summary=new{purchased_remaining_amount="5",free_remaining_amount="10"},available_amount="20"})=="","inferred credit total");
        Assert(Credits(new{op_credit_summary=new{total_remaining_amount="17%"}})==""&&
            Credits(new{success=false,op_credit_summary=new{total_remaining_amount="17"}})=="","invalid credit total");
        Console.WriteLine("API field checks PASS: DeepSeek exact money, Kimi legacy and ratio, GLM/Z.ai credits and MCP, MiniMax resets");
    }
    static void Main(){
        ResponseChecks().GetAwaiter().GetResult();
        FieldChecks();
        var marker=Guid.NewGuid().ToString("N");
        var folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"private-test-"+marker);
        var file=Path.Combine(folder,"appearance.dat");
        Assert(!LocalData.LocalPath(@"\\server\share\path")&&!LocalData.LocalPath("relative"),"unsafe location");
        Assert(LocalData.Folder.StartsWith(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)+"\\"),"wrong local root");
        foreach(var route in Readers.Routes){
            Environment.SetEnvironmentVariable(route.Variable,marker);
            Assert(LocalData.ReadPlanKey(folder,route.Variable)==null,"inherited key accepted");
        }
        var start=new ProcessStartInfo(){UseShellExecute=false};
        start.EnvironmentVariables["UNRELATED_API_KEY"]=marker;
        start.EnvironmentVariables["GH_TOKEN"]=marker;
        start.EnvironmentVariables["NODE_OPTIONS"]=marker;
        Readers.FilterEnvironment(start);
        Assert(!start.EnvironmentVariables.Values.Cast<string>().Contains(marker),"child environment");
        LocalData.Sanitize();
        Assert(Readers.Routes.All(r=>Environment.GetEnvironmentVariable(r.Variable)==null),"WebView2 environment");
        Assert(!Publisher.Allowed(0,typeof(PrivacyTests).Assembly.Location,"--help"),"unsigned tool");
        Assert(!Publisher.Allowed(1,Path.Combine(Environment.SystemDirectory,"cmd.exe"),"--help"),"wrong publisher");
        try{
            LocalData.Save(folder,"pin:1:"+marker);
            var acl=Directory.GetAccessControl(folder);
            Assert(acl.AreAccessRulesProtected,"DACL inherited");
            var allowed=new[]{WindowsIdentity.GetCurrent().User,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null)};
            Assert(allowed[0].Equals(acl.GetOwner(typeof(SecurityIdentifier))),"unexpected private directory owner");
            var rules=acl.GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<FileSystemAccessRule>().ToArray();
            Assert(rules.Length==2&&allowed.All(sid=>rules.Any(a=>sid.Equals(a.IdentityReference)&&a.AccessControlType==AccessControlType.Allow)),"unexpected folder access");
            Assert(LocalData.Load(folder).Single()=="pin:1:"+marker,"round trip");
            var encrypted=File.ReadAllBytes(file);
            Assert(!Encoding.UTF8.GetString(encrypted).Contains(marker),"plaintext on disk");
            encrypted[encrypted.Length-1]^=1;
            try{LocalData.Decode("appearance",encrypted);throw new Exception("tamper accepted");}catch(CryptographicException){}
            LocalData.Save(folder,"dark:1\nused:0");
            Assert(LocalData.Load(folder).SequenceEqual(new[]{"dark:1","used:0"}),"atomic replacement");
            Assert(Directory.GetFileSystemEntries(folder).Length==1,"extra files");
            var route=Readers.Routes.First();
            var keyFile=Path.Combine(folder,route.Variable+".dat");
            try{
                LocalData.SetPlanKey(folder,route.Variable,marker+"1");
                LocalData.SetPlanKey(folder,route.Variable,marker);
                var bytes=File.ReadAllBytes(keyFile);
                Assert(LocalData.ReadPlanKey(folder,route.Variable)==marker,"key read");
                Assert(!Encoding.UTF8.GetString(bytes).Contains(marker),"raw authorization");
                try{LocalData.Decode(Readers.Routes[1].Variable,bytes);throw new Exception("region swap");}catch(CryptographicException){}
                try{LocalData.SetPlanKey(folder,Readers.Routes[1].Variable,marker);throw new Exception("duplicate key");}catch(InvalidOperationException){}
                LocalData.SetPlanKey(folder,route.Variable,null);
                Assert(!File.Exists(keyFile),"disconnection");
            }finally{File.Delete(keyFile);}
            AccountChecks(folder,marker);
        }finally{
            if(File.Exists(file))File.Delete(file);
            if(Directory.Exists(folder))Directory.Delete(folder);
        }
        Console.WriteLine("Privacy PASS: local root, ACL, DPAPI, tampering, replace, child environment, signature rejection.");
    }
}
}
