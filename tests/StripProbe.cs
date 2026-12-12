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
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    static void Pump(int ms){
        var t=Stopwatch.StartNew();
        do{Application.DoEvents();System.Threading.Thread.Sleep(4);}while(t.ElapsedMilliseconds<ms);
    }
    static bool ShownAbove(IntPtr bar,IntPtr target){
        if(!IsWindowVisible(target)||IsIconic(target)||!Host.GetWindowRect(target,out var t)||
            !Host.GetWindowRect(bar,out var b)||t.bottom<=b.top||t.top>=b.bottom||t.left>=b.right||t.right<=b.left)return false;
        bool above=false;
        EnumWindows((h,data)=>{
            if(h==target)above=true;
            return h!=bar&&!above;
        },IntPtr.Zero);
        return above;
    }
    static int FullscreenTest(IntPtr bar,IntPtr target){
        if(target==IntPtr.Zero)return 11;
        using(var test=new Form{Text="Qrow · 全屏切换测试",StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,BackColor=Color.FromArgb(32,43,60)}){
            test.Controls.Add(new Label{Text="Qrow   /   全屏切换测试",ForeColor=Color.White,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill});
            var small=new Rectangle(Screen.PrimaryScreen.WorkingArea.Width/2-130,120,260,88);
            test.Bounds=small;test.Show();test.Activate();Host.SetForegroundWindow(test.Handle);Pump(350);
            for(int i=0;i<100&&Host.GetForegroundWindow()!=test.Handle;i++)Pump(100);
            int worst=0;bool allYielded=true;
            for(int round=0;round<3;round++){
                if(Host.GetForegroundWindow()!=test.Handle)return 12;
                test.Bounds=Screen.PrimaryScreen.Bounds;test.TopMost=true;
                Pump(round==0?1700:650);
                bool yielded=!ShownAbove(bar,target);
                allYielded&=yielded;
                test.TopMost=false;test.Bounds=small;
                var t=Stopwatch.StartNew();
                while(t.ElapsedMilliseconds<2400&&!ShownAbove(bar,target))Pump(4);
                int delay=(int)t.ElapsedMilliseconds;
                Console.WriteLine("fullscreen yielded="+yielded+" returnMs="+delay);
                worst=Math.Max(worst,delay);
                Pump(160);
            }
            return !allYielded?14:worst>100?13:0;
        }
    }
    static int SwitchTest(IntPtr bar,IntPtr target){
        if(target==IntPtr.Zero)return 11;
        using(var a=new Form{Text="Qrow · A",StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(230,90)})
        using(var b=new Form{Text="Qrow · B",StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(220,80)}){
            a.Show();b.Show();Host.SetForegroundWindow(b.Handle);Pump(180);
            for(int i=0;i<100&&Host.GetForegroundWindow()!=a.Handle&&Host.GetForegroundWindow()!=b.Handle;i++)Pump(100);
            var sw=Stopwatch.StartNew();
            int count=0,hidden=0,overlaps=0,missed=0,visits=0;
            long longest=0,since=-1;
            for(int i=0;i<14;){
                var fg=Host.GetForegroundWindow();
                if(fg!=a.Handle&&fg!=b.Handle){
                    if(sw.ElapsedMilliseconds>12000)break;
                    Pump(50);continue;
                }
                var form=(i%2==0)?a:b;
                if(i<12)form.Activate();
                long end=sw.ElapsedMilliseconds+(i<12?245:810);
                if(i<12){
                    if(Host.GetForegroundWindow()!=form.Handle)return 12;
                    visits++;
                }
                i++;
                while(sw.ElapsedMilliseconds<end){
                    Application.DoEvents();count++;
                    bool behind=false,found=false;
                    EnumWindows((h,data)=>{
                        if(h==bar)behind=true;
                        if(h==target)found=true;
                        return !behind&&!found;
                    },IntPtr.Zero);
                    bool visible=found&&IsWindowVisible(target)&&!IsIconic(target);
                    if(!visible)hidden++;
                    if(behind)overlaps++;
                    if(!visible||behind){
                        if(since<0){since=sw.ElapsedMilliseconds;missed++;}
                        longest=Math.Max(longest,sw.ElapsedMilliseconds-since);
                    }else since=-1;
                    System.Threading.Thread.Sleep(5);
                }
            }
            Console.WriteLine("switches="+visits+" samples="+count+" hidden="+hidden+" behind="+overlaps+" dropouts="+missed+" maxMs="+longest);
            return visits<12?12:longest>=32?13:0;
        }
    }
    static int Exercise(IntPtr bar,Rectangle gap,float scale){
        if(gap.Width<74*scale)return 3;
        var shell=GetShellWindow();
        if(shell==IntPtr.Zero)return 14;
        foreach(var h in new[]{shell,Host.FindWindow("Progman",null),Host.FindWindow("WorkerW",null)})
            if(h!=IntPtr.Zero&&Strip.Covered(bar,Screen.PrimaryScreen.Bounds,h))return 15;
        Console.WriteLine("Desktop window classification PASS");
        using(var strip=new Strip()){
            strip.scale=scale;
            var entries=Enumerable.Range(0,8).Select(i=>Tuple.Create(i,"—")).ToList();
            int width=strip.Fit(entries,gap.Width,gap.Height);
            strip.Bounds=new Rectangle(gap.X,gap.Y,width,gap.Height);
            var foreground=Host.GetForegroundWindow();
            strip.Present();strip.Show();
            using(var frame=strip.Frame()){
                if(frame.GetPixel(0,0).A!=1)return 8;
                int partial=0;
                for(int x=0;x<frame.Width;x++)for(int y=0;y<frame.Height;y++){
                    var c=frame.GetPixel(x,y);
                    if(c.A>1&&c.A<255)partial++;
                    if(c.A==0)return 16;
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
                if(i==0){
                    int count=0;
                    for(int slot=0;slot<strip.slots.Count;slot++){
                        var box=strip.slots[slot];
                        for(int x=box.Left;x<box.Right;x++)for(int y=0;y<strip.Height;y++){
                            if(strip.Hit(new Point(x,y))!=strip.shown[slot].Item1)return 17;
                            if(WindowFromPoint(new Point(strip.Left+x,strip.Top+y))!=strip.Handle)return 6;
                            count++;
                        }
                    }
                    Console.WriteLine("Full slot hit test PASS slots="+strip.slots.Count+" pixels="+count+" height="+strip.Height);
                }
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
        Console.WriteLine("desktopForeground="+(fg!=IntPtr.Zero&&(fg==GetShellWindow()||fg==Host.FindWindow("WorkerW",null)||fg==Host.FindWindow("Progman",null))));
        var screen=Screen.PrimaryScreen.Bounds;
        var scale=Host.GetDpiForWindow(bar)/96f;
        var gap=Strip.Gap(bar,r,scale);
        Console.WriteLine("screen="+screen+" taskbar="+Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom)+" scale="+scale+" gap="+gap);
        Console.WriteLine("fullscreen="+(fg!=bar&&Host.GetWindowRect(fg,out var full)&&full.top<=screen.Top&&full.left<=screen.Left&&full.right>=screen.Right&&full.bottom>=screen.Bottom));
        bool barSeen=false;
        var target=IntPtr.Zero;
        EnumWindows((h,unused)=>{
            if(h==bar)barSeen=true;
            GetWindowThreadProcessId(h,out int pid);
            if(!ids.Contains(pid)||!Host.GetWindowRect(h,out var w)||w.right<=w.left||w.bottom<=w.top)return true;
            var box=Rectangle.FromLTRB(w.left,w.top,w.right,w.bottom);
            if(box.Height<10||box.Width<10)return true;
            if(box.IntersectsWith(gap)&&box.Height<=gap.Height)target=h;
            int hits=0;
            if(box.IntersectsWith(gap))for(int x=box.Left;x<box.Right;x+=3)
                if(GetAncestor(WindowFromPoint(new Point(x,box.Top+box.Height/2)),2)==h)hits++;
            Console.WriteLine("Qrow bounds="+box+" visible="+IsWindowVisible(h)+" behindBar="+barSeen+" hits="+hits);
            return true;
        },IntPtr.Zero);
        if(args.Contains("--switch"))return SwitchTest(bar,target);
        if(args.Contains("--fullscreen"))return FullscreenTest(bar,target);
        return args.Contains("--exercise")?Exercise(bar,gap,scale):0;
    }
}
}
