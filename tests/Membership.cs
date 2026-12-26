using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Security.Cryptography;
namespace Quota {
internal static class MembershipTests {
    static void Check(bool ok,string test){if(!ok){Console.Error.WriteLine("FAIL: "+test);throw new Exception(test);}}
    static void LimitedProfiles(string dir,Membership member){
        foreach(int id in new[]{0,2}){
            string root=Path.Combine(dir,"profiles-"+id);
            string home=Path.Combine(root,Guid.NewGuid().ToString("N"));
            LocalData.Prepare(root);LocalData.Prepare(home);File.WriteAllText(Path.Combine(home,".ready"),"");
            int reads=0;
            Provider Read(bool multi){
                var p=new Provider(id,"sample","",true){accountKey="current",rows={new Bucket{left=88}}};
                Readers.ReadProfiles(p,SignIn.CompletedHomes(root),extra=>{
                    reads++;extra.account="hidden";extra.rows.Add(new Bucket{left=21});
                    return System.Threading.Tasks.Task.CompletedTask;
                },allowQuery:multi).GetAwaiter().GetResult();
                return p;
            }
            try{
                var paid=Read(true);
                Check(reads==1&&paid.extraAccounts.Single().HasValue(),"paid profile");
                for(int i=0;i<2;i++){
                    var p=RefreshPolicy.Merge(paid,Read(member.Full));
                    var projected=member.ForPanel(new[]{p},id).Single();
                    Check(reads==1&&!p.extraAccounts.Single().HasValue(),"no hidden query or restored quota");
                    Check(!projected.extraAccounts.Any()&&projected.removalEntries.Single()==p.extraAccounts.Single().entry&&
                        !Readers.Json(projected).Contains("hidden")&&!Readers.Json(projected).Contains(Path.GetFileName(home)),"removal only");
                    LocalData.SaveChoice(dir,id,"missing");
                    var choices=new AccountChoices(dir);
                    choices.Apply(p);
                    Check(p.unavailable&&p.pinned&&!choices.Select(p,p.entry,member.Full),"cannot create a free pin");
                    Check(member.ForPanel(new[]{p},id)[0].removalEntries.Length==1,"unavailable profile recovery");
                    Check(choices.Select(p,"auto",member.Full),"unpin");
                    new AccountChoices(dir).Apply(p);
                    Check(!p.pinned&&!p.unavailable,"persisted recovery");
                    if(i==1)Check(SignIn.Detach(root,p.extraAccounts.Single().profileHome),"detach");
                }
                Check(!Read(true).extraAccounts.Any()&&reads==1,"detached on reopen");
            }finally{
                File.Delete(Path.Combine(dir,"display-"+id+".dat"));
                File.Delete(Path.Combine(home,".ready"));File.Delete(Path.Combine(home,".detached"));
                Directory.Delete(home);Directory.Delete(root);
            }
        }
    }
    static void Main(string[] args){
        if(args.Contains("--package")){
#if QROW_OFFICIAL
            Check(Authority.Official("dist/Qrow/Qrow.exe"),"official build signature");
            string signature=File.ReadAllText("dist/update-proof.txt").Trim().Split(' ')[2];
            string code=Environment.GetEnvironmentVariable("QROW_SYNTHETIC_TEST_CODE");
            if(code!=null)Check(Authority.ValidCode("QH1-111111-222222-333333-444444-555555",code),"issuer");
            using(var sha=SHA256.Create())using(var f=File.OpenRead("dist/Qrow-Setup.exe")){
                var update=new ReleaseInfo{Tag="v"+Updates.Display,Size=f.Length,Digest=BitConverter.ToString(sha.ComputeHash(f)).Replace("-","")};
                Check(Authority.Verify(update.SignedText,signature),"release signing key");
                Check(!Authority.Verify("Qrow/lifetime/1/invalid",signature),"not a license");
            }
#else
            Check(!Authority.Official("dist/Qrow/Qrow.exe")&&!File.Exists("dist/Qrow/Qrow.channel"),"development build");
#endif
        }
        var dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"member-"+Guid.NewGuid().ToString("N"));
        var a=Membership.DeviceCode("00000000-1111-2222-3333-444444444444",null);
        var b=Membership.DeviceCode(null,"22222222-1111-2222-3333-444444444444");
        Check(a.StartsWith("QH1-")&&b.StartsWith("QW1-")&&a!=b&&Membership.DeviceCode(Guid.Empty.ToString(),null)=="","device");
        using(var ec=new ECDsaCng(256)){
            byte[] key=ec.Key.Export(CngKeyBlobFormat.EccPublicBlob);
            string Sign(string text)=>Convert.ToBase64String(ec.SignData(Encoding.ASCII.GetBytes(text),HashAlgorithmName.SHA256)).Replace('+','-').Replace('/','_').TrimEnd('=');
            try{
                const long when=1800000000;
                Membership.RecordInstall(dir,false,"",when);
                Membership.RecordInstall(dir,true,a,when+600);
                var m=new Membership(true,dir,a,key);
                Check(!m.Full&&m.Deadline(when+172799)>0&&m.Deadline(when+172800)==0&&m.Deadline(when-1)==0,"price");
                LimitedProfiles(dir,m);
                var p=new Provider(0,"A","",true){rows={new Bucket{left=0}}};
                var q=new Provider(1,"B","",true){rows={new Bucket{left=100}}};
                p.extraAccounts.Add(new Provider(0,"C","",true));
                var all=new[]{p,q};
                Check(m.Single(all,new HashSet<int>())==0&&m.Select(all,1),"select");
                var view=m.ForPanel(all,1);
                Check(view.Count(x=>x.HasValue())==1&&view[0].switchable&&view[0].Accounts().Count()==1&&p.extraAccounts.Count==1,"privacy");
                Check(new Membership(true,dir,a,key).Selected==1,"selection persistence");
                var code="Q1."+Sign("Qrow/lifetime/1/"+a);
                Check(!m.Activate(code+"X")&&!m.Activate("Q1."+Sign("other"))&&!m.Full,"rejected");
                Check(m.Activate(code)&&m.Full&&new Membership(true,dir,a,key).Paid,"activate");
                Check(!new Membership(true,dir,b,key).Full&&!new Membership(true,dir,a).Full,"wrong machine or key");
                var info=new ReleaseInfo{Size=1024,Digest=new string('B',64),Tag="v99.0"};
                info.Proof=Sign(info.SignedText);
                Check(Updates.Restore(info.Record,key)!=null&&Updates.Restore(info.Record.Replace("1024","1050"),key)==null&&Updates.Restore(info.Record.Replace("99.0","99.1"),key)==null,"update signature");
                Check(!Authority.ValidCode(a,"Q1."+info.Proof,key),"signature scope");
                var gift=Path.Combine(dir,"gift");
                var portable=new Membership(true,gift,a,key);
                Check(!portable.Full&&portable.Installed>0&&LocalData.ReadRecord(gift,"first-install")=="","portable first");
                Membership.RecordInstall(gift,true,a,portable.Installed+2);
                Check(new Membership(true,gift,a,key).Installed==portable.Installed,"offer preserved");
                LocalData.Write(gift,"first-install",when+"|");
                Membership.RecordInstall(gift,false,"",when+10);
                Check(!new Membership(true,gift,a,key).Gift,"unconfirmed legacy");
                Membership.RecordInstall(gift,true,a,when+20);
                Membership.RecordInstall(gift,true,b,when+21);
                Check(new Membership(true,gift,a,key).Installed==when,"repair old portable marker");
                Check(new Membership(true,gift,a,key).Gift&&!new Membership(true,gift,b,key).Full&&!new Membership(false,gift,a,key).Full,"legacy");
                Check(!Membership.Legacy(gift,dir),"no qualifying install");
                string exe=Path.Combine(dir,"Qrow.exe");
                File.WriteAllText(exe,"fixture");
                Check(!Membership.InstalledAt(dir,exe),"manual upgrade without install");
                LocalData.SaveInstallDir(dir,dir);
                Check(Membership.InstalledAt(dir,exe)&&!Membership.InstalledAt(dir,Path.Combine(gift,"Qrow.exe")),"independent portable copy");
                Check(!Authority.Official(exe,key),"community");
                using(var sha=SHA256.Create())File.WriteAllText(Path.Combine(dir,"Qrow.channel"),Sign("Qrow/build/1/"+BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(exe))).Replace("-","")));
                Check(Authority.Official(exe,key),"official");
                File.AppendAllText(exe,"tamper");
                Check(!Authority.Official(exe,key),"tamper");
                Console.WriteLine("Membership PASS: single AI, restore, 48h boundary, signature scope, device isolation, legacy, channel and update proof");
            }finally{
                foreach(var name in new[]{"first-install.dat","membership.dat","free-platform.dat","gift/first-install.dat","gift/portable-start.dat","install-dir.dat","Qrow.exe","Qrow.channel"})File.Delete(Path.Combine(dir,name));
                if(Directory.Exists(Path.Combine(dir,"gift")))Directory.Delete(Path.Combine(dir,"gift"));
                if(Directory.Exists(dir))Directory.Delete(dir);
            }
        }
    }
}
}
