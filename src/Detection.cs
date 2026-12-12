using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Quota {
internal sealed class Detection {
    public static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    static readonly string Programs = Path.Combine(Local, "Programs");
    static readonly string ProgramFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
    static readonly string Roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
    static readonly string[] InstallKeys = { @"Software\Microsoft\Windows\CurrentVersion\Uninstall", @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" };
    readonly List<Tuple<string,string>> registered = new List<Tuple<string,string>>();
    public readonly string Codex, Agy, Gh, Grok, Mmx, MmxArgs, FallbackAgy, ClaudeCli;
    public readonly bool Claude, Desktop, Ide, Copilot, Cursor, Gemini, GrokBot;
    public readonly string KimiDesktop, ZCodeDesktop, MiniDesktop;
    public readonly bool Bundled;
    public static string Pick(params string[] paths) {
        return paths.FirstOrDefault(p=>LocalData.LocalPath(p)&&File.Exists(p));
    }
    static string Search(string file) {
        foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')) {
            try {
                var p=dir.Trim().Trim('"');
                if(p.Length<3||p[1]!=':'||p[2]!='\\')continue;
                var f=Pick(Path.Combine(p,file)); if(f!=null)return f;
            }catch(ArgumentException){}
        }
        return null;
    }
    [DllImport("kernel32",CharSet=CharSet.Unicode)]
    static extern int GetPackagesByPackageFamily(string family,ref uint count,IntPtr names,ref uint chars,IntPtr buffer);
    [DllImport("kernel32",CharSet=CharSet.Unicode)]
    static extern int GetPackagePathByFullName(string name,ref uint length,StringBuilder path);
    static string Package(string family) {
        uint count=0,chars=0;
        if(GetPackagesByPackageFamily(family,ref count,IntPtr.Zero,ref chars,IntPtr.Zero)!=122||count==0||count>512||chars>100000)return null;
        var names=Marshal.AllocHGlobal((int)count*IntPtr.Size);
        var buf=Marshal.AllocHGlobal((int)chars*2);
        try {
            if(GetPackagesByPackageFamily(family,ref count,names,ref chars,buf)!=0)return null;
            for(int i=0;i<count;i++){
                string full=Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,i*IntPtr.Size));
                uint n=1024; var path=new StringBuilder((int)n);
                if(GetPackagePathByFullName(full,ref n,path)==0)return path.ToString();
            }
            return null;
        }finally{ Marshal.FreeHGlobal(buf);Marshal.FreeHGlobal(names); }
    }
    void Index() {
        foreach(var hive in new[]{Registry.CurrentUser,Registry.LocalMachine})
        foreach(string key in InstallKeys) {
            try{using(var root=hive.OpenSubKey(key)){
                if(root==null)continue;
                foreach(string sub in root.GetSubKeyNames()){
                    try{using(var k=root.OpenSubKey(sub)){
                        string name=k?.GetValue("DisplayName") as string;
                        if(String.IsNullOrEmpty(name)||!new[]{"Antigravity","Cursor","Claude","Grok Bot","Grok Build","Codex","GitHub CLI","GitHub Copilot","Gemini CLI","ZCode","Kimi Code","MiniMax Code"}.Any(p=>name.StartsWith(p,StringComparison.OrdinalIgnoreCase)))continue;
                        foreach(string value in new[]{"InstallLocation","DisplayIcon"}) {
                            string p=k.GetValue(value) as string;
                            if(String.IsNullOrWhiteSpace(p))continue;
                            p=p.Split(',')[0].Trim().Trim('"');
                            if(p.Length<3||p[1]!=':'||p[2]!='\\')continue;
                            if(value=="DisplayIcon")p=Path.GetDirectoryName(p);
                            if(String.IsNullOrEmpty(p))continue;
                            registered.Add(Tuple.Create(name,p));
                        }
                    }}catch(Exception){}
                }
            }}catch(Exception){}
        }
    }
    string App(string name,string file) {
        foreach(var r in registered.Where(r=>r.Item1.StartsWith(name,StringComparison.OrdinalIgnoreCase))) {
            string path=Pick(Path.Combine(r.Item2,file)); if(path!=null)return path;
        }
        return Pick(Path.Combine(Programs,name,file),Path.Combine(ProgramFiles,name,file));
    }
    static string NpmCodex() {
        string modules=Path.Combine(Roaming,"npm","node_modules","@openai","codex");
        string suffix=@"vendor\x86_64-pc-windows-msvc\codex\codex.exe";
        return Pick(Path.Combine(modules,suffix),Path.Combine(modules,@"node_modules\@openai\codex-win32-x64",suffix));
    }
    // WinGet portable packages can be present even when creation of the Links alias failed.
    // Discovery is not a trust decision. Read() separately locks and verifies the executable.
    internal static string ClaudePackage(string root){
        try{
            LocalData.Validate(root);
            foreach(string dir in Directory.EnumerateDirectories(root,"Anthropic.ClaudeCode_*",SearchOption.TopDirectoryOnly)){
                string file=Path.Combine(dir,"claude.exe");
                try{
                    LocalData.Validate(file);
                    if(File.Exists(file))return file;
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }catch(IOException){}catch(UnauthorizedAccessException){}
        return null;
    }
    public Detection(){
        Index();
        KimiDesktop=App("Kimi Code","Kimi Code.exe");
        ZCodeDesktop=App("ZCode","ZCode.exe");
        MiniDesktop=App("MiniMax Code","MiniMax Code.exe");
        string package=Package("OpenAI.Codex_2p2nqsd0c76g0");
        Codex=Pick(package==null?null:Path.Combine(package,@"app\resources\codex.exe"),App("Codex",@"resources\codex.exe"),NpmCodex(),Path.Combine(Home,@".local\bin\codex.exe"),Search("codex.exe"));
        var bundled=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"providers","agy.exe");
        Agy=Pick(Path.Combine(Local,@"agy\bin\agy.exe"),Path.Combine(Home,@".local\bin\agy.exe"),App("Antigravity CLI","agy.exe"),Search("agy.exe"),bundled);
        Bundled=Agy==bundled;
        FallbackAgy=Bundled?null:Pick(bundled);
        Gh=Pick(Path.Combine(ProgramFiles,@"GitHub CLI\gh.exe"),App("GitHub CLI","gh.exe"),Search("gh.exe"));
        Grok=Pick(Path.Combine(Home,@".grok\bin\grok.exe"),Search("grok.exe"));
        Mmx=Pick(Path.Combine(Home,@".local\bin\mmx.exe"),Search("mmx.exe"));
        MmxArgs="quota show --output json";
        var js=Pick(Path.Combine(Roaming,@"npm\node_modules\mmx-cli\dist\mmx.mjs"),
            Path.Combine(ProgramFiles,@"nodejs\node_modules\mmx-cli\dist\mmx.mjs"));
        if(Mmx==null&&js!=null){
            Mmx=Pick(Path.Combine(ProgramFiles,@"nodejs\node.exe"),Search("node.exe"));
            MmxArgs="\""+js+"\" "+MmxArgs;
        }
        Desktop=App("Antigravity","Antigravity.exe")!=null;
        Ide=App("Antigravity IDE","Antigravity IDE.exe")!=null;
        Cursor=App("Cursor","Cursor.exe")!=null||Search("cursor.cmd")!=null;
        ClaudeCli=Pick(Path.Combine(Home,@".local\bin\claude.exe"),
            Path.Combine(Roaming,@"npm\node_modules\@anthropic-ai\claude-code\bin\claude.exe"),
            Path.Combine(Roaming,@"npm\node_modules\@anthropic-ai\claude-code-win32-x64\claude.exe"),
            Path.Combine(Local,@"Microsoft\WinGet\Links\claude.exe"))
            ??ClaudePackage(Path.Combine(Local,@"Microsoft\WinGet\Packages"))
            ??ClaudePackage(Path.Combine(ProgramFiles,@"WinGet\Packages"))
            ??Search("claude.exe");
        Claude=Package("AnthropicPBC.Claude_fnn82j28hfe8t")!=null||App("Claude","Claude.exe")!=null||File.Exists(Path.Combine(Local,@"AnthropicClaude\claude.exe"))||Search("claude-desktop-msstore.exe")!=null;
        Copilot=Search("copilot.exe")!=null||App("GitHub Copilot","copilot.exe")!=null;
        Gemini=Search("gemini.cmd")!=null||Search("gemini.exe")!=null||File.Exists(Path.Combine(Roaming,@"npm\gemini.cmd"));
        GrokBot=App("Grok Bot","Grok Bot.exe")!=null;
    }
}
}
