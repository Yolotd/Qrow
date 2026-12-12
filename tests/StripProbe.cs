using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace Quota {
// Read-only inspection of Qrow's taskbar placement. Do not print account data or other window titles.
internal static class StripProbe {
    delegate bool Visit(IntPtr h,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visit callback,IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    static int Exercise(IntPtr bar,Rectangle gap,float scale){
        if(gap.Width<74*scale)return 3;
        using(var strip=new Strip()){
            strip.scale=scale;
            int width=strip.Fit(new System.Collections.Generic.List<Tuple<int,string>>{Tuple.Create(0,"—")},gap.Width);
            strip.Bounds=new Rectangle(gap.X,gap.Y+(gap.Height-(int)(32*scale))/2,width,(int)(32*scale));
            var foreground=Host.GetForegroundWindow();
            strip.Present();strip.Show();
            using(var frame=strip.Frame()){
                if(frame.GetPixel(0,0).A!=0)return 8;
                int partial=0;
                for(int x=0;x<frame.Width;x++)for(int y=0;y<frame.Height;y++){
                    var c=frame.GetPixel(x,y);
                    if(c.A>0&&c.A<255)partial++;
                    if(c.R>220&&c.G<40&&c.B>220)return 9;
                }
                if(partial<10)return 10;
                Console.WriteLine("Alpha edges PASS");
            }
            for(int i=0;i<3;i++){
                if(!SetWindowPos(strip.Handle,bar,0,0,0,0,0x213)||!strip.BehindTaskbar(bar))return 4;
                strip.KeepAboveTaskbar(bar);
                strip.Refresh();Application.DoEvents();System.Threading.Thread.Sleep(90);
                if(strip.BehindTaskbar(bar))return 5;
                bool hit=false;
                for(int x=strip.Left;x<strip.Right;x++)
                    if(WindowFromPoint(new Point(x,strip.Top+strip.Height/2))==strip.Handle){hit=true;break;}
                if(!hit)return 6;
                if(Host.GetForegroundWindow()!=foreground)return 7;
            }
            Console.WriteLine("PASS: recovered from behind taskbar 3 times with clickable pixels and no activation");
        }
        return 0;
    }
    [STAThread] static int Main(string[] args){
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        var ids=Process.GetProcessesByName("Qrow").Select(p=>p.Id).ToArray();
        var prefs=LocalData.Load(LocalData.Folder);
        Console.WriteLine("instances="+ids.Length+" stripOff="+prefs.Contains("strip:0")+" codexHidden="+prefs.Contains("visible:0:0"));
        var bar=Host.FindWindow("Shell_TrayWnd",null);
        if(bar==IntPtr.Zero||!Host.GetWindowRect(bar,out var r))return 2;
        var fg=Host.GetForegroundWindow();
        var screen=Screen.PrimaryScreen.Bounds;
        var scale=Host.GetDpiForWindow(bar)/96f;
        var gap=Strip.Gap(bar,r,scale);
        Console.WriteLine("screen="+screen+" taskbar="+Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom)+" scale="+scale+" gap="+gap);
        Console.WriteLine("fullscreen="+(fg!=bar&&Host.GetWindowRect(fg,out var full)&&full.top<=screen.Top&&full.left<=screen.Left&&full.right>=screen.Right&&full.bottom>=screen.Bottom));
        bool barSeen=false;
        EnumWindows((h,unused)=>{
            if(h==bar)barSeen=true;
            GetWindowThreadProcessId(h,out int pid);
            if(!ids.Contains(pid)||!Host.GetWindowRect(h,out var w)||w.right<=w.left||w.bottom<=w.top)return true;
            var box=Rectangle.FromLTRB(w.left,w.top,w.right,w.bottom);
            if(box.Height<10||box.Width<10)return true;
            int hits=0;
            if(box.IntersectsWith(gap))for(int x=box.Left;x<box.Right;x+=3)
                if(GetAncestor(WindowFromPoint(new Point(x,box.Top+box.Height/2)),2)==h)hits++;
            Console.WriteLine("Qrow bounds="+box+" visible="+IsWindowVisible(h)+" behindBar="+barSeen+" hits="+hits);
            return true;
        },IntPtr.Zero);
        return args.Contains("--exercise")?Exercise(bar,gap,scale):0;
    }
}
}
