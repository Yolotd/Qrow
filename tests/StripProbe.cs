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
    [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread,Visit callback,IntPtr data);
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")] static extern IntPtr WindowStyle(IntPtr window,int index);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window,int attribute,out int value,int size);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int length);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    static void Press(byte key){
        keybd_event(key,0,1,UIntPtr.Zero);keybd_event(key,0,3,UIntPtr.Zero);
    }
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
    static void Pump(int ms){
        var t=Stopwatch.StartNew();
        do{Application.DoEvents();System.Threading.Thread.Sleep(4);}while(t.ElapsedMilliseconds<ms);
    }
    static bool ShownAbove(IntPtr bar,IntPtr target,bool enumOnly=false){
        if(!IsWindowVisible(target)||IsIconic(target)||!Host.GetWindowRect(target,out var t)||
            !Host.GetWindowRect(bar,out var b)||t.bottom<=b.top||t.top>=b.bottom||t.left>=b.right||t.right<=b.left)return false;
        if(!enumOnly)return GetAncestor(WindowFromPoint(new Point((t.left+t.right)/2,(t.top+t.bottom)/2)),2)==target;
        bool above=false;
        EnumWindows((h,data)=>{
            if(h==target)above=true;
            return h!=bar&&!above;
        },IntPtr.Zero);
        return above;
    }
    static string ShellKind(IntPtr h){
        if(h==IntPtr.Zero)return "none";
        GetWindowThreadProcessId(h,out int id);
        try{using(var p=Process.GetProcessById(id)){
            switch(p.ProcessName){
                case "StartMenuExperienceHost":return "start";
                case "SearchHost":case "SearchApp":return "search";
                case "ShellExperienceHost":return "shell";
                case "explorer":return "explorer";
            }
        }}catch{}
        return "other";
    }
    static bool Snapshot(string phase,IntPtr bar,IntPtr target,Rectangle gap){
        var fg=Host.GetForegroundWindow();
        var kind=ShellKind(fg);
        var screen=Screen.PrimaryScreen.Bounds;
        var cls=new System.Text.StringBuilder(90);
        if(kind=="start"||kind=="search"||kind=="shell")GetClassName(fg,cls,cls.Capacity);
        bool barOk=Host.GetWindowRect(bar,out var rect)&&Strip.TaskbarVisible(bar,screen,rect);
        bool covered=Strip.Covered(bar,screen,fg);
        var point=new Point(gap.X+12,gap.Y+gap.Height/2);
        IntPtr top=GetAncestor(WindowFromPoint(point),2);
        bool hit=target!=IntPtr.Zero&&top==target;
        bool shown=target!=IntPtr.Zero&&IsWindowVisible(target)&&!IsIconic(target);
        bool above=shown&&ShownAbove(bar,target,true);
        Console.WriteLine(phase+" fg="+(fg==bar?"taskbar":kind)+" "+cls+" covered="+covered+" barOk="+barOk+" shown="+shown+" above="+above+" owned="+(GetWindow(target,4)==bar)+" hit="+(hit?"strip":top==bar?"bar":ShellKind(top)));
        return barOk&&shown&&hit;
    }
    static bool InMenu(){
        var kind=ShellKind(Host.GetForegroundWindow());
        return kind=="start"||kind=="search";
    }
    [DllImport("user32.dll")] static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
    static bool TestClick(Point point,IntPtr root){
        if(GetAncestor(WindowFromPoint(point),2)!=root)return false;
        var old=Cursor.Position;
        try{
            Cursor.Position=point;
            if(Cursor.Position!=point||GetAncestor(WindowFromPoint(point),2)!=root)return false;
            mouse_event(6,0,0,0,UIntPtr.Zero);
            return true;
        }finally{if(Cursor.Position==point)Cursor.Position=old;}
    }
    static bool ClickStart(IntPtr bar){
        var root=System.Windows.Automation.AutomationElement.FromHandle(bar);
        var condition=new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.AutomationIdProperty,"StartButton");
        var button=root.FindFirst(System.Windows.Automation.TreeScope.Descendants,condition);
        if(button==null)return false;
        var rect=button.Current.BoundingRectangle;
        return !rect.IsEmpty&&TestClick(new Point((int)(rect.Left+rect.Width/2),(int)(rect.Top+rect.Height/2)),bar);
    }
    static int StartTest(IntPtr bar,IntPtr target,Rectangle gap,string[] args){
        if(InMenu()||new[]{16,17,18,91,92}.Any(k=>GetAsyncKeyState(k)<0))return 24;
        bool taskbar=args.Contains("--taskbar");
        bool good=Snapshot("before",bar,target,gap);
        if(taskbar){
            var blank=new Point(gap.Right-18,gap.Y+gap.Height/2);
            if(!TestClick(blank,bar))return 28;
        }else if(args.Contains("--start-button")){
            if(!ClickStart(bar))return 28;
        }else Press(91);
        try{
            var wait=Stopwatch.StartNew();
            while(!(taskbar?Host.GetForegroundWindow()==bar:InMenu())&&wait.ElapsedMilliseconds<1100)Pump(10);
            if(!taskbar&&!InMenu()){Snapshot("unconfirmed",bar,target,gap);return 25;}
            if(taskbar&&Host.GetForegroundWindow()!=bar)return 25;
            foreach(int ms in new[]{0,60,200,700,1400}){
                Pump(ms);
                if(!taskbar&&!InMenu())return 26;
                bool current=Snapshot("open-"+wait.ElapsedMilliseconds,bar,target,gap);
                if(ms>=200)good&=current;
            }
        }finally{
            if(!taskbar&&InMenu())Press(27);
        }
        Pump(500);
        good&=Snapshot("after",bar,target,gap);
        return good?0:27;
    }
    static int LocalTest(IntPtr bar,IntPtr installed,Rectangle gap,float scale,string[] args){
        if(installed!=IntPtr.Zero&&Host.GetWindowRect(installed,out var actual))
            gap=Rectangle.FromLTRB(actual.right+8,gap.Top,gap.Right,gap.Bottom);
        if(gap.Width<120*scale)return 29;
        using(var strip=new Strip()){
            strip.scale=scale;
            int w=strip.Fit(new[]{Tuple.Create(0,"—")}.ToList(),gap.Width,gap.Height);
            strip.Bounds=new Rectangle(gap.X,gap.Y,w,gap.Height);
            strip.Present();strip.Reveal(bar);
            Action sync=()=>{
                if(Host.GetWindowRect(bar,out var b)&&Strip.TaskbarVisible(bar,Screen.PrimaryScreen.Bounds,b))strip.Reveal(bar);
                else strip.Hide();
            };
            using(var watch=new TaskbarWatch(strip,sync)){
                if(args.Contains("--fullscreen"))return FullscreenTest(bar,strip.Handle);
                if(args.Contains("--switch"))return SwitchTest(bar,strip.Handle);
                return StartTest(bar,strip.Handle,gap,args);
            }
        }
    }
    static int FullscreenTest(IntPtr bar,IntPtr target){
        if(target==IntPtr.Zero)return 11;
        using(var test=new Form{Text="Qrow · 全屏切换测试",StartPosition=FormStartPosition.Manual,FormBorderStyle=FormBorderStyle.None,BackColor=Color.FromArgb(32,43,60)}){
            test.Controls.Add(new Label{Text="Qrow   /   全屏切换测试",ForeColor=Color.White,TextAlign=ContentAlignment.MiddleCenter,Dock=DockStyle.Fill});
            var small=new Rectangle(Screen.PrimaryScreen.WorkingArea.Width/2-130,120,260,88);
            test.Bounds=small;test.Show();test.Activate();Host.SetForegroundWindow(test.Handle);Pump(350);
            int worst=0;bool allYielded=true;
            for(int round=0;round<3;round++){
                if(Host.GetForegroundWindow()!=test.Handle){
                    test.TopMost=true;test.Activate();Pump(120);
                    if(Host.GetForegroundWindow()!=test.Handle&&TestClick(new Point(test.Left+24,test.Top+24),test.Handle))Pump(180);
                    if(Host.GetForegroundWindow()!=test.Handle){
                        Console.WriteLine("No fullscreen test focus, current shell surface="+ShellKind(Host.GetForegroundWindow()));return 12;
                    }
                }
                test.Bounds=Screen.PrimaryScreen.Bounds;test.TopMost=true;
                Pump(round==0?1700:650);
                bool yielded=Host.GetForegroundWindow()==test.Handle&&!ShownAbove(bar,target);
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
                    bool visible=IsWindowVisible(target)&&!IsIconic(target);
                    bool behind=visible&&!ShownAbove(bar,target);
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
        if(args.Contains("--geometry")){
            var test=new Host.RECT{left=0,right=1920,top=1032,bottom=1080};
            var buttons=new System.Collections.Generic.List<Rectangle>{new Rectangle(716,1032,48,48)};
            var initial=Strip.MeasureGap(test,1,buttons,Rectangle.Empty,out bool observed);
            if(!observed||initial.Width!=540)return 31;
            buttons.Clear();
            if(Strip.MeasureGap(test,1,buttons,initial,out observed)!=initial||observed)return 32;
            buttons.Add(new Rectangle(180,1032,48,48));
            if(!Strip.MeasureGap(test,1,buttons,initial,out observed).IsEmpty||!observed)return 33;
            buttons[0]=new Rectangle(130,1032,100,48);
            if(!Strip.MeasureGap(test,1,buttons,initial,out observed).IsEmpty||!observed)return 34;
            buttons[0]=new Rectangle(336,1032,48,48);
            if(Strip.MeasureGap(test,1,buttons,initial,out observed).Right!=326||!observed)return 35;
            Console.WriteLine("Taskbar geometry PASS: lost UIA tree, occupied, left aligned and reduced space");
            return 0;
        }
        var ids=Process.GetProcessesByName("Qrow").Select(p=>p.Id).ToArray();
        Console.WriteLine("instances="+ids.Length);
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
        // EnumWindows and EnumThreadWindows can both omit the visible strip in
        // shell mode. Confirm the direct hit, process and taskbar bounds first.
        var liveGap=gap.IsEmpty?Rectangle.FromLTRB(r.left+(int)(166*scale),r.top,(r.left+r.right)/2,r.bottom):gap;
        if(target==IntPtr.Zero)for(int x=liveGap.Left+8;x<liveGap.Right;x+=24){
            var hit=GetAncestor(WindowFromPoint(new Point(x,(r.top+r.bottom)/2)),2);
            if(hit==IntPtr.Zero||hit==bar)continue;
            GetWindowThreadProcessId(hit,out int pid);
            if(!ids.Contains(pid)||!Host.GetWindowRect(hit,out var slot)||slot.top!=r.top||slot.bottom!=r.bottom)continue;
            target=hit;
            Console.WriteLine("Direct strip hit: visible="+IsWindowVisible(hit)+" width="+(slot.right-slot.left));
            break;
        }
        if(args.Contains("--inspect")){
            foreach(int id in ids){
                using(var app=Process.GetProcessById(id)){
                    foreach(ProcessThread thread in app.Threads)EnumThreadWindows((uint)thread.Id,(h,unused)=>{
                        if(!Host.GetWindowRect(h,out var box)||box.right-box.left<12)return true;
                        DwmGetWindowAttribute(h,14,out int cloaked,4);
                        Console.WriteLine("thread window size="+(box.right-box.left)+"x"+(box.bottom-box.top)+" visible="+IsWindowVisible(h)+" ownerIsBar="+(GetWindow(h,4)==bar)+" style="+WindowStyle(h,-20).ToInt64().ToString("X")+" cloaked="+cloaked);
                        return true;
                    },IntPtr.Zero);
                }
            }
            for(int x=12;x<Math.Min(liveGap.Width,230);x+=74){
                var top=GetAncestor(WindowFromPoint(new Point(liveGap.Left+x,liveGap.Top+liveGap.Height/2)),2);
                GetWindowThreadProcessId(top,out int hit);
                Console.WriteLine("offset="+x+" hit="+(top==bar?"bar":ids.Contains(hit)?"Qrow":ShellKind(top)));
                if(ids.Contains(hit)){
                    bool ok=Host.GetWindowRect(top,out var rect);
                    int hr=DwmGetWindowAttribute(top,14,out int cloaked,4);
                    Console.WriteLine("direct size="+(ok?(rect.right-rect.left)+"x"+(rect.bottom-rect.top):"unknown")+" visible="+IsWindowVisible(top)+" ownerIsBar="+(GetWindow(top,4)==bar)+" style="+WindowStyle(top,-20).ToInt64().ToString("X")+" cloaked="+(hr==0?cloaked.ToString():"unknown"));
                }
            }
            return 0;
        }
        if(args.Contains("--local"))return LocalTest(bar,target,gap,scale,args);
        if(gap.IsEmpty&&target!=IntPtr.Zero&&Host.GetWindowRect(target,out var bounds)){
            if(args.Contains("--taskbar"))return 28;
            gap=Rectangle.FromLTRB(bounds.left,bounds.top,bounds.right,bounds.bottom);
        }
        if(args.Contains("--start")||args.Contains("--start-button")||args.Contains("--taskbar"))return StartTest(bar,target,gap,args);
        if(args.Contains("--switch"))return SwitchTest(bar,target);
        if(args.Contains("--fullscreen"))return FullscreenTest(bar,target);
        return args.Contains("--exercise")?Exercise(bar,gap,scale):0;
    }
}
}
