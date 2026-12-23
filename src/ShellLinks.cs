using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Quota {
internal static class ShellLinks {
    // Use the Unicode shell interface even on Windows installations with a non-Chinese code page.
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder path,int length,IntPtr data,uint flags);
        void GetIDList();void SetIDList();void GetDescription();
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
        void GetWorkingDirectory();
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
        void GetArguments([Out,MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder args,int length);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);void GetHotkey();void SetHotkey();
        void GetShowCmd();void SetShowCmd();void GetIconLocation();void SetIconLocation();
        void SetRelativePath();void Resolve();
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
    internal static string UserLink(Environment.SpecialFolder folder){
        try{
            var dir=Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify);
            return String.IsNullOrEmpty(dir)?null:Path.Combine(dir,"Qrow.lnk");
        }catch{return null;}
    }
    // null is a read-only check. Only manage an exact target and argument pair.
    internal static bool Shortcut(string target,string shortcut,bool? wanted,string args=""){
        if(String.IsNullOrEmpty(shortcut))return wanted==false;
        IShellLinkW item=null;
        try{
            LocalData.Validate(shortcut);
            bool exists=File.Exists(shortcut);
            if(!exists&&wanted!=true)return wanted==false;
            item=(IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
            var file=(System.Runtime.InteropServices.ComTypes.IPersistFile)item;
            string path=Path.Combine(target,"Qrow.exe");
            if(exists){
                file.Load(shortcut,0);
                var actual=new StringBuilder(32768);
                item.GetPath(actual,actual.Capacity,IntPtr.Zero,4);
                var arguments=new StringBuilder(32768);
                item.GetArguments(arguments,arguments.Capacity);
                if(!String.Equals(actual.ToString(),path,StringComparison.OrdinalIgnoreCase)||arguments.ToString()!=args)
                    return wanted==false;
                if(wanted==false)File.Delete(shortcut);
            }else{
                item.SetPath(path);item.SetWorkingDirectory(target);item.SetDescription("Qrow · "+Locale.T("AI 额度"));
                if(args!="")item.SetArguments(args);
                var temp=Path.Combine(Path.GetDirectoryName(shortcut),"Qrow-"+Guid.NewGuid().ToString("N")+".lnk");
                file.Save(temp,true);
                try{File.Move(temp,shortcut);}
                catch{File.Delete(temp);throw;}
            }
            return true;
        }catch{return false;}
        finally{if(item!=null)Marshal.FinalReleaseComObject(item);}
    }
}

// Installed copies opt in once. Do not recreate a link the user removed in Windows.
internal sealed class LoginStart {
    internal const string Argument="--startup";
    readonly string target,store,link;
    internal LoginStart(string target,string store,string link){
        this.target=target;this.store=store;this.link=link;
    }
    internal static LoginStart Current(string target)=>new LoginStart(target,LocalData.Folder,
        ShellLinks.UserLink(Environment.SpecialFolder.Startup));
    internal bool Enabled=>ShellLinks.Shortcut(target,link,null,Argument);
    internal bool Initialize(){
        try{
            if(!String.Equals(LocalData.LoadInstallDir(store),target,StringComparison.OrdinalIgnoreCase))return true;
            var state=LocalData.ReadRecord(store,"startup");
            if(state=="off")return !Enabled||ShellLinks.Shortcut(target,link,false,Argument);
            if(state=="on")return true;
            return state==""&&Set(true);
        }catch{return false;}
    }
    internal bool Set(bool enabled){
        bool old=Enabled;
        if(!ShellLinks.Shortcut(target,link,enabled,Argument)||Enabled!=enabled)return false;
        try{
            LocalData.Write(store,"startup",enabled?"on":"off");
            return true;
        }catch{
            if(old!=enabled)ShellLinks.Shortcut(target,link,old,Argument);
            return false;
        }
    }
    internal bool Uninstall(){
        if(!Enabled)return true;
        if(!ShellLinks.Shortcut(target,link,false,Argument))return false;
        try{
            var path=Path.Combine(store,"startup.dat");
            LocalData.Validate(path);
            File.Delete(path);
            return true;
        }catch{return false;}
    }
}
}
