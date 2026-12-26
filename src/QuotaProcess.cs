using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Quota {
// Read-only agy, Codex and Grok calls may bootstrap MCP tools, Git or cmd.
// Never apply this to interactive CLI sessions, sign-in or other providers.
internal sealed class QuotaProcess : IDisposable {
    internal static bool Isolated(int id)=>id==0||id==1||id==6;
    [StructLayout(LayoutKind.Sequential)]
    struct BasicLimits {
        public long processTime,jobTime;
        public uint flags;
        public UIntPtr minWorkingSet,maxWorkingSet;
        public uint activeProcesses;
        public UIntPtr affinity;
        public uint priority,scheduling;
    }
    [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
    static extern SafeFileHandle CreateJobObject(IntPtr attributes,string name);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool SetInformationJobObject(SafeFileHandle job,int kind,ref BasicLimits limits,int size);

    [StructLayout(LayoutKind.Sequential)]
    struct StartupInfoEx {
        public int size;
        public IntPtr reserved,desktop,title;
        public int x,y,width,height,columns,rows,fill,flags;
        public short showWindow,reservedSize;
        public IntPtr reservedBytes,input,output,error,attributes;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct ProcessInfo {
        public IntPtr process,thread;
        public int pid,tid;
    }
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref IntPtr size);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool UpdateProcThreadAttribute(IntPtr list,int flags,IntPtr attribute,IntPtr value,IntPtr size,IntPtr previous,IntPtr returned);
    [DllImport("kernel32.dll")]
    static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32.dll",SetLastError=true,CharSet=CharSet.Unicode)]
    static extern bool CreateProcessW(string exe,StringBuilder command,IntPtr processSecurity,IntPtr threadSecurity,
        bool inherit,uint flags,IntPtr environment,string directory,ref StartupInfoEx startup,out ProcessInfo info);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern uint WaitForSingleObject(SafeProcessHandle handle,int timeout);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool GetExitCodeProcess(SafeProcessHandle handle,out int code);
    [DllImport("kernel32.dll",SetLastError=true)]
    static extern bool TerminateProcess(SafeProcessHandle handle,int code);

    Process ordinary;
    SafeProcessHandle process;
    StreamWriter input;
    StreamReader output,error;
    internal StreamWriter StandardInput=>input??ordinary.StandardInput;
    internal StreamReader StandardOutput=>output??ordinary.StandardOutput;
    internal StreamReader StandardError=>error??ordinary.StandardError;
    internal bool HasExited=>WaitForExit(0);
    internal int ExitCode {
        get{
            if(ordinary!=null)return ordinary.ExitCode;
            if(!GetExitCodeProcess(process,out int code))throw new Win32Exception();
            return code;
        }
    }
    internal bool WaitForExit(int timeout=-1){
        if(ordinary!=null)return ordinary.WaitForExit(timeout);
        uint result=WaitForSingleObject(process,timeout);
        if(result==0x102)return false;
        if(result!=0)throw new Win32Exception();
        return true;
    }
    internal void Kill(){
        if(ordinary!=null)ordinary.Kill();
        else if(!TerminateProcess(process,-1)&&!HasExited)throw new Win32Exception();
    }
    public void Dispose(){
        if(ordinary!=null){ordinary.Dispose();return;}
        if(process!=null&&!process.IsClosed){
            try{if(!HasExited)Kill();}catch(Win32Exception){}
            process.Dispose();
        }
        try{input?.Dispose();}catch(IOException){}catch(InvalidOperationException){input.BaseStream?.Dispose();}
        output?.Dispose();error?.Dispose();
    }

    internal static QuotaProcess Start(ProcessStartInfo command,int id){
        if(!Isolated(id))return new QuotaProcess{ordinary=Process.Start(command)};
        var reader=new QuotaProcess();
        try{reader.Launch(command);return reader;}
        catch{reader.Dispose();throw;}
    }

    // JOB_LIST applies the limit as part of process creation. There is no runnable
    // interval before assignment and no unrestricted retry on failure.
    void Launch(ProcessStartInfo command){
        const int jobList=0x2000D,handleList=0x20002;
        const uint noWindow=0x08000000,unicodeEnvironment=0x400,extendedStartup=0x80000;
        var exe=command.FileName;
        if(!Path.IsPathRooted(exe)||exe.Contains("\""))throw new ArgumentException("Reader path");
        var line=new StringBuilder("\""+exe+"\" "+command.Arguments);
        var vars=command.EnvironmentVariables;
        var env=String.Join("\0",vars.Keys.Cast<string>().OrderBy(k=>k,StringComparer.OrdinalIgnoreCase)
            .Select(k=>k+"="+vars[k]))+"\0";
        var stdin=new AnonymousPipeServerStream(PipeDirection.Out,HandleInheritability.Inheritable);
        input=new StreamWriter(stdin,new UTF8Encoding(false)){AutoFlush=true};
        var stdout=new AnonymousPipeServerStream(PipeDirection.In,HandleInheritability.Inheritable);
        output=new StreamReader(stdout,command.StandardOutputEncoding??Encoding.UTF8);
        var stderr=new AnonymousPipeServerStream(PipeDirection.In,HandleInheritability.Inheritable);
        error=new StreamReader(stderr,command.StandardErrorEncoding??Encoding.UTF8);
        using(var job=CreateJobObject(IntPtr.Zero,null)){
            var limits=new BasicLimits{flags=8,activeProcesses=1};
            if(job.IsInvalid||!SetInformationJobObject(job,2,ref limits,Marshal.SizeOf(limits)))throw new Win32Exception();
            var si=new StartupInfoEx{size=Marshal.SizeOf(typeof(StartupInfoEx)),flags=0x101,
                input=stdin.ClientSafePipeHandle.DangerousGetHandle(),
                output=stdout.ClientSafePipeHandle.DangerousGetHandle(),
                error=stderr.ClientSafePipeHandle.DangerousGetHandle()};
            IntPtr size=IntPtr.Zero,values=IntPtr.Zero,block=IntPtr.Zero;
            bool initialized=false;
            try{
                InitializeProcThreadAttributeList(IntPtr.Zero,2,0,ref size);
                if(size==IntPtr.Zero)throw new Win32Exception();
                si.attributes=Marshal.AllocHGlobal(size);
                initialized=InitializeProcThreadAttributeList(si.attributes,2,0,ref size);
                if(!initialized)throw new Win32Exception();
                values=Marshal.AllocHGlobal(4*IntPtr.Size);
                Marshal.Copy(new[]{job.DangerousGetHandle(),si.input,si.output,si.error},0,values,4);
                void Add(int key,int index,int count){
                    if(!UpdateProcThreadAttribute(si.attributes,0,(IntPtr)key,values+index*IntPtr.Size,
                        (IntPtr)(count*IntPtr.Size),IntPtr.Zero,IntPtr.Zero))throw new Win32Exception();
                }
                Add(jobList,0,1);Add(handleList,1,3);
                block=Marshal.StringToHGlobalUni(env);
                if(!CreateProcessW(exe,line,IntPtr.Zero,IntPtr.Zero,true,noWindow|unicodeEnvironment|extendedStartup,
                    block,String.IsNullOrEmpty(command.WorkingDirectory)?null:command.WorkingDirectory,ref si,out var pi))
                    throw new Win32Exception();
                process=new SafeProcessHandle(pi.process,true);
                new SafeFileHandle(pi.thread,true).Dispose();
            }finally{
                if(initialized)DeleteProcThreadAttributeList(si.attributes);
                Marshal.FreeHGlobal(si.attributes);Marshal.FreeHGlobal(values);Marshal.FreeHGlobal(block);
            }
            stdin.DisposeLocalCopyOfClientHandle();stdout.DisposeLocalCopyOfClientHandle();stderr.DisposeLocalCopyOfClientHandle();
        }
    }
}
}
