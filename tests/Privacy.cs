using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
namespace Quota {
class PrivacyTests {
    static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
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
        }finally{
            if(File.Exists(file))File.Delete(file);
            if(Directory.Exists(folder))Directory.Delete(folder);
        }
        Console.WriteLine("Privacy PASS: local root, ACL, DPAPI, tampering, replace, child environment, signature rejection.");
    }
}
}
