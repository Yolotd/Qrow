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
        Provider Query(int id){
            calls=0;
            var p=new Provider(id,"fixture","",false);
            Readers.QueryAccounts(p,folder,Simulate).GetAwaiter().GetResult();
            Assert(!Readers.Json(p).Contains(marker)&&!Readers.Json(p).Contains("accountKey"),"serialized secret");
            return p;
        }
        try{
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
            foreach(int id in new[]{8,9,10}){
                var p=Query(id);
                Assert(calls==10&&p.rows.Count==2&&p.extraAccounts.Count==8&&p.plan=="Pro","primary region totals");
                Assert(p.extraAccounts.All(a=>a.rows.Count==1&&a.plan=="Max"&&a.accountKey!="")&&
                    p.extraAccounts.Select(a=>a.accountKey).Distinct().Count()==8&&
                    p.extraAccounts.Select(a=>a.account).Distinct().Count()==8,"separate accounts");
            }
            var deep=Query(7);
            Assert(calls==5&&deep.rows.Count==0&&deep.balances.Single().amount=="1.1234"&&deep.extraAccounts.Count==4,"DeepSeek slots");
            Assert(deep.extraAccounts.Last().balances.Single().amount=="5.1234","independent balances");
            LocalData.SetPlanKey(folder,Name(6,0),null);
            deep=Query(7);
            Assert(calls==4&&!deep.HasValue()&&deep.extraAccounts[0].balances.Single().amount=="2.1234","disconnect isolation");
            string duplicate=Name(1,4);
            File.WriteAllBytes(Path.Combine(folder,duplicate+".dat"),LocalData.Protect(duplicate,Value(0,3)));
            var blocked=Query(8);
            Assert(calls==8&&blocked.extraAccounts.Count(a=>a.note.Contains("重复授权")&&!a.HasValue())==2,"legacy duplication must not send");
        }finally{
            for(int i=0;i<routes.Length;i++)for(int j=0;j<5;j++)LocalData.SetPlanKey(folder,Name(i,j),null);
        }
        Console.WriteLine("API account isolation PASS: 35 slots, no overwrite, duplicate guard, balances, plans and disconnect");
    }
    static void Main(){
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
