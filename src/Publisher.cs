using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography.X509Certificates;

namespace Quota {
// Check the embedded Windows signature, independently of the CLI version.
// A downloaded payload must additionally match the vendor's current manifest.
internal static class Publisher {
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct FileInfo {
        internal uint Size;
        [MarshalAs(UnmanagedType.LPWStr)] internal string Path;
        internal IntPtr Handle,Subject;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct TrustData {
        internal uint Size;
        internal IntPtr Policy,Client;
        internal uint Ui,Revocation,Choice;
        internal IntPtr Subject;
        internal uint Action;
        internal IntPtr State,Url;
        internal uint Flags,Context;
        internal IntPtr SignatureSettings;
    }
    [DllImport("wintrust.dll",ExactSpelling=true)]
    static extern int WinVerifyTrust(IntPtr owner,ref Guid action,ref TrustData data);
    internal static bool Google(string path) {
        if(!File.Exists(path))return false;
        try{
            using(var locked=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                var file=new FileInfo{Size=(uint)Marshal.SizeOf(typeof(FileInfo)),Path=System.IO.Path.GetFullPath(path)};
                var ptr=Marshal.AllocHGlobal((int)file.Size);
                try{
                    Marshal.StructureToPtr(file,ptr,false);
                    var policy=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
                    var data=new TrustData{Size=(uint)Marshal.SizeOf(typeof(TrustData)),Ui=2,Choice=1,Subject=ptr,Action=1,Flags=0x1000};
                    try{
                        if(WinVerifyTrust(new IntPtr(-1),ref policy,ref data)!=0)return false;
                        using(var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(path))){
                            return cert.GetNameInfo(X509NameType.SimpleName,false)=="Google LLC";
                        }
                    }finally{
                        data.Action=2;
                        if(data.State!=IntPtr.Zero)WinVerifyTrust(new IntPtr(-1),ref policy,ref data);
                    }
                }finally{
                    Marshal.DestroyStructure(ptr,typeof(FileInfo));
                    Marshal.FreeHGlobal(ptr);
                }
            }
        }catch{return false;}
    }
}
}
