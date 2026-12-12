using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Drawing;
using System.Threading.Tasks;
using System.Net;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Linq;

namespace Quota {
internal sealed class Setup:Form {
    const string ManifestUrl="https://antigravity-cli-auto-updater-974169037036.us-central1.run.app/manifests/windows_amd64.json";
    readonly string folder=Path.Combine(Detection.Local,"Programs","AIQuotaWin");
    readonly string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"AI 额度.lnk");
    readonly CheckBox google=new CheckBox{Text="添加 Google 官方额度组件 agy（约 284 MB）",AutoSize=true,Left=24,Top=119};
    readonly CheckBox launch=new CheckBox{Text="安装后启动",AutoSize=true,Checked=true,Left=24,Top=156};
    readonly Label status=new Label{Text="仅安装至当前用户，不修改 PATH，不设置开机启动。",Left=24,Top=65,Width=423,Height=48};
    readonly Button start=new Button{Text="安装",Left=313,Top=202,Width=110,Height=36,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(15,101,190),ForeColor=Color.White};
    readonly Button remove=new Button{Text="卸载",Left=22,Top=202,Width=80,Height=36};
    bool active;
    internal Setup(){
        Text="AI 额度 · 安装";Font=new Font("Microsoft YaHei UI",9.5f);AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(450,259);BackColor=Color.FromArgb(244,249,255);
        MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedDialog;
        var title=new Label{Text="AI 额度   Windows 11 测试版",AutoSize=true,Font=new Font(Font.FontFamily,15,FontStyle.Bold),Top=20,Left=21};
        Controls.AddRange(new Control[]{title,status,google,launch,remove,start});
        bool installed=File.Exists(Path.Combine(folder,"AIQuota.exe"));
        remove.Visible=installed;if(installed)start.Text="更新";
        if(new Detection().Agy!=null||File.Exists(Path.Combine(folder,"providers","agy.exe"))){
            google.Text="已找到 Antigravity CLI，无需额外下载";google.Enabled=false;
        }
        start.Click+=async(s,e)=>await Run(false);
        remove.Click+=async(s,e)=>{if(MessageBox.Show("卸载应用和随附组件？保留当前用户的加密授权、显示偏好及第三方登录。可先在「我的 AI」中断开本机授权。","AI 额度",MessageBoxButtons.YesNo)==DialogResult.Yes)await Run(true);};
        FormClosing+=(s,e)=>e.Cancel=active;
    }
    static void ValidateFolder(string path){
        LocalData.Validate(path);
        string full=Path.GetFullPath(path);
        for(DirectoryInfo d=new DirectoryInfo(full);d!=null;d=d.Parent)
            if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("不支持重定向安装目录");
    }
    static void Install(string target,string shortcut){
        ValidateFolder(target);Directory.CreateDirectory(target);
        using(var zip=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"),ZipArchiveMode.Read)){
            foreach(var e in zip.Entries){
                if(e.Name!=e.FullName||e.Name.Contains(":"))throw new InvalidDataException();
                var dest=Path.Combine(target,e.Name);
                if(File.Exists(dest)&&(File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new IOException();
                e.ExtractToFile(dest,true);
            }
        }
        var path=Path.Combine(target,"AIQuota.exe");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic item=shell.CreateShortcut(shortcut);
        item.TargetPath=path;item.WorkingDirectory=target;item.Description="AI 额度";item.Save();
        Marshal.FinalReleaseComObject(item);Marshal.FinalReleaseComObject(shell);
    }
    sealed class DownloadClient:WebClient {
        protected override WebRequest GetWebRequest(Uri address){
            var request=(HttpWebRequest)base.GetWebRequest(address);
            request.AllowAutoRedirect=false;request.UseDefaultCredentials=false;
            request.Timeout=30000;request.ReadWriteTimeout=60000;
            return request;
        }
    }
    static void DownloadComponent(string part,string cached){
        using(var client=new DownloadClient()){
            var manifest=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(client.DownloadString(ManifestUrl));
            string url=manifest["url"] as string,hash=manifest["sha512"] as string;
            if(!System.Text.RegularExpressions.Regex.IsMatch(url??"", @"\Ahttps://storage\.googleapis\.com/antigravity-public/antigravity-cli/[0-9.-]+/windows-x64/cli_windows_x64\.exe\z")||
                !System.Text.RegularExpressions.Regex.IsMatch(hash??"", @"\A[a-fA-F0-9]{128}\z"))throw new InvalidDataException();
            if(cached!=null&&Matches(cached,hash))File.Copy(cached,part);
            else client.DownloadFile(url,part);
            if(!Matches(part,hash))throw new InvalidDataException();
        }
    }
    static bool Matches(string file,string hash){
        using(var f=File.OpenRead(file))using(var sha=SHA512.Create())return string.Equals(BitConverter.ToString(sha.ComputeHash(f)).Replace("-",""),hash,StringComparison.OrdinalIgnoreCase);
    }
    static void Component(string target,string offline,bool isolatedTest=false){
        var dir=Path.Combine(target,"providers");ValidateFolder(dir);Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"agy.exe"),part=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
        if(File.Exists(path))throw new IOException();
        try{
            if(isolatedTest)File.Copy(offline,part);
            else DownloadComponent(part,offline);
            if(!Publisher.Google(part))throw new InvalidDataException();
            File.Move(part,path);
        }finally{if(File.Exists(part))File.Delete(part);}
    }
    static void Uninstall(string target,string shortcut){
        ValidateFolder(target);
        if(File.Exists(shortcut)){
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic item=shell.CreateShortcut(shortcut);
            if(String.Equals(item.TargetPath,Path.Combine(target,"AIQuota.exe"),StringComparison.OrdinalIgnoreCase))File.Delete(shortcut);
            Marshal.FinalReleaseComObject(item);Marshal.FinalReleaseComObject(shell);
        }
        using(var zip=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"),ZipArchiveMode.Read))
            foreach(var entry in zip.Entries)if(entry.FullName==entry.Name)File.Delete(Path.Combine(target,entry.Name));
        var extra=Path.Combine(target,"providers");ValidateFolder(extra);
        var path=Path.Combine(extra,"agy.exe");
        if(File.Exists(path)&&Publisher.Google(path))File.Delete(path);
        foreach(var d in new[]{extra,target})if(Directory.Exists(d)&&!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);
    }
    async Task Run(bool deleting){
        if(active)return;
        if(System.Threading.Mutex.TryOpenExisting(@"Local\AIQuotaWin",out var gate)){
            gate.Dispose();status.Text="请从托盘退出 AI 额度，再重试。";return;
        }
        active=true;start.Enabled=remove.Enabled=google.Enabled=launch.Enabled=false;
        try{
            if(deleting){status.Text="正在卸载…";Uninstall(folder,link);MessageBox.Show("卸载完成。");}
            else{
                if(google.Checked){
                    status.Text="正在获取并校验 Google 官方组件，完成后安装…";
                    var cached=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"providers","agy.exe");
                    if(!File.Exists(cached))cached=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"AIQuota","providers","agy.exe");
                    await Task.Run(()=>Component(folder,File.Exists(cached)?cached:null));
                }
                Install(folder,link);
                if(launch.Checked)Process.Start(Path.Combine(folder,"AIQuota.exe"));else MessageBox.Show("安装完成。可通过开始菜单打开 AI 额度。");
            }
            active=false;Close();
        }catch(Exception e){
            status.Text="操作失败（"+e.GetType().Name+"），请检查网络、权限或取消可选组件后重试。";
            active=false;start.Enabled=remove.Enabled=launch.Enabled=true;google.Checked=false;google.Enabled=!File.Exists(Path.Combine(folder,"providers","agy.exe"));
        }
    }
    [STAThread] static int Main(string[] args){
        LocalData.Sanitize();
        if(args.Contains("--self-test")){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"install-check-"+Guid.NewGuid().ToString("N"));
            string temp=Path.Combine(root,"应用 目录"),lnk=Path.Combine(root,"AI 额度.lnk");
            try{
                Install(temp,lnk);
                if(!File.Exists(lnk)||!File.Exists(Path.Combine(temp,"AIQuota.exe")))return 2;
                Install(temp,lnk);
                string cmp=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"providers","agy.exe");
                if(File.Exists(cmp))Component(temp,cmp,true);
                File.WriteAllText(Path.Combine(temp,"keep.txt"),"fixture");
                Uninstall(temp,lnk);
                if(File.Exists(lnk)||!File.Exists(Path.Combine(temp,"keep.txt"))||Directory.GetFiles(temp,"*",SearchOption.AllDirectories).Length!=1)return 3;
                File.Delete(Path.Combine(temp,"keep.txt"));Directory.Delete(temp);Directory.Delete(root);
                return 0;
            }catch(Exception e){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"install-error.txt"),e.ToString());return 1;}
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Setup());return 0;
    }
}
}
