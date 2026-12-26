using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Forms;
using System.Windows.Automation;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Timer=System.Windows.Forms.Timer;

namespace Quota {
internal static class Backdrop {
    [StructLayout(LayoutKind.Sequential)] struct Accent { public int state,flags;public uint tint;public int animation; }
    [StructLayout(LayoutKind.Sequential)] struct Composition { public int attribute;public IntPtr data;public IntPtr length; }
    [DllImport("user32.dll")] static extern bool SetWindowCompositionAttribute(IntPtr handle,ref Composition data);
    static bool Tint(IntPtr handle,bool dark,bool adjustable){
        // Keep the blurred base stable. The panel changes only its foreground tint.
        var accent=new Accent{state=4,tint=adjustable?(dark?0x90382515u:0x5FFFF9F5u):(dark?0x94382515u:0x85FFF9F5u)};
        var size=Marshal.SizeOf(typeof(Accent));
        var data=new Composition{attribute=19,data=Marshal.AllocHGlobal(size),length=new IntPtr(size)};
        try{
            Marshal.StructureToPtr(accent,data.data,false);
            return SetWindowCompositionAttribute(handle,ref data);
        }catch(EntryPointNotFoundException){return false;}
        finally{Marshal.FreeHGlobal(data.data);}
    }
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr handle,int attribute,ref int value,int length);
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr handle,ref Padding margins);
    internal static bool Apply(Control form,bool dark,bool adjustable=false){
        int theme=dark?1:0,corners=2,material=3;
        var handle=form.Handle;
        DwmSetWindowAttribute(handle,20,ref theme,4);
        DwmSetWindowAttribute(handle,33,ref corners,4);
        var margins=new Padding(-1);
        bool enabled=!SystemInformation.HighContrast&&
            (int?)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1)!=0;
        bool glass=enabled&&DwmExtendFrameIntoClientArea(handle,ref margins)==0&&
            (Tint(handle,dark,adjustable)||DwmSetWindowAttribute(handle,38,ref material,4)==0);
        form.BackColor=glass?Color.Black:(dark?Color.FromArgb(29,35,46):Color.FromArgb(240,243,247));
        form.Invalidate(true);
        return glass;
    }
}
static class Host {
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32")] internal static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32")] internal static extern bool GetWindowRect(IntPtr hwnd,out RECT r);
    [DllImport("user32")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32")] internal static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32")] internal static extern bool DestroyIcon(IntPtr handle);
    internal struct RECT{public int left,top,right,bottom;}
    internal static Stream Resource(string key)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(key);
#if QUOTA_DIAGNOSTICS || GLASS_PROBE
    internal static readonly bool Check=true;
    internal static string Report=>Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"check.txt");
    internal static void Log(string s){if(Check)File.AppendAllText(Report,s+Environment.NewLine);}
#else
    internal static readonly bool Check=false;
    internal static void Log(string s){}
#endif
    [STAThread] static int Main(string[] args){
        LocalData.Sanitize();
        if(Check!=args.Contains("--self-test"))return 2;
        bool atLogin=!Check&&args.Length==1&&args[0]==LoginStart.Argument;
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var gate=new Mutex(true,Check?@"Local\AIQuotaWin-Check":@"Local\AIQuotaWin",out var first)){
            if(!first){if(!Check&&!atLogin)MessageBox.Show(Locale.T("Qrow 已在运行，可点击任务栏图标查看。"));return 0;}
#if QUOTA_DIAGNOSTICS
            File.WriteAllText(Report,"");
#endif
            try{
                if(string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString()))throw new Exception();
            }catch{
                if(!Check&&!atLogin&&MessageBox.Show(Locale.T("需要 Microsoft Edge WebView2 运行时。打开微软安装页面？"),"Qrow",MessageBoxButtons.YesNo)==DialogResult.Yes)
                    Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/");
                Log("WebView2 missing");return 2;
            }
            try{
                using(var f=new Popup(atLogin)){Application.Run(f);}
                return Environment.ExitCode;
            }catch(Exception e){Log(e.GetType().Name+" "+e.StackTrace);if(!Check&&!atLogin)MessageBox.Show(Locale.T("启动失败，请确认已完整安装 Qrow并安装 WebView2。"));return 3;}
        }
    }
}
// Observe only window transitions, never input or window contents. Out-of-context
// callbacks run on the registering message loop and are coalesced before layout.
internal sealed class TaskbarWatch:IDisposable {
    delegate void Notice(IntPtr hook,uint code,IntPtr window,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,Notice callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    readonly List<IntPtr> hooks=new List<IntPtr>();
    readonly Control owner;
    readonly Action update;
    readonly Notice callback;
    readonly Timer settle=new Timer();
    bool pending,disposed;
    IntPtr bar;
    internal TaskbarWatch(Control owner,Action update){
        this.owner=owner;this.update=update;callback=Changed;
        bar=Host.FindWindow("Shell_TrayWnd",null);
        // Foreground, switch end, minimize end and window bounds (including F11 in-place).
        foreach(uint code in new uint[]{3,0x15,0x17,0x800B}){
            var hook=SetWinEventHook(code,code,IntPtr.Zero,callback,0,0,0);
            if(hook!=IntPtr.Zero)hooks.Add(hook);
        }
        settle.Tick+=(s,e)=>{
            settle.Stop();
            if(disposed)return;
            update();
            if(settle.Interval==16){settle.Interval=140;settle.Start();}
        };
    }
    void Changed(IntPtr hook,uint code,IntPtr window,int obj,int child,uint thread,uint time){
        if(disposed||pending||!owner.IsHandleCreated)return;
        if(code==0x800B&&(obj!=0||child!=0||window==IntPtr.Zero||(window!=bar&&window!=Host.GetForegroundWindow())))return;
        pending=true;
        try{owner.BeginInvoke(new Action(()=>{
            pending=false;
            if(disposed)return;
            bar=Host.FindWindow("Shell_TrayWnd",null);
            update();
            // Explorer can finish reordering the taskbar after the foreground event.
            settle.Stop();settle.Interval=16;settle.Start();
        }));}catch(InvalidOperationException){pending=false;}
    }
    public void Dispose(){
        if(disposed)return;
        disposed=true;settle.Dispose();
        foreach(var hook in hooks)UnhookWinEvent(hook);
        hooks.Clear();
    }
}
internal sealed class Strip:Form {
    static readonly string[] logos={"codex-color","antigravity-color","claude-color","githubcopilot","cursor","gemini-color","grok","deepseek-color","kimi-color","zhipu-color","minimax-color"};
    internal readonly List<Bitmap> pics=new List<Bitmap>();
    internal List<Tuple<int,string>> shown=new List<Tuple<int,string>>();
    internal float scale=1;
    internal readonly List<Rectangle> slots=new List<Rectangle>();
    internal int Hit(Point point){
        int index=slots.FindIndex(box=>box.Contains(point));
        return index<0?-1:shown[index].Item1;
    }
    // Keep the strip from stealing focus before MouseUp can switch providers.
    protected override void WndProc(ref Message m){
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    internal int Fit(List<Tuple<int,string>> items,int available,int height){
        slots.Clear();shown.Clear();
        int x=0,extra=(int)Math.Ceiling(40*scale);
        using(var font=new Font("Segoe UI",14*scale,FontStyle.Bold,GraphicsUnit.Pixel)){
            for(int i=0;i<items.Count;i++){
                int size=Math.Max((int)Math.Ceiling(74*scale),TextRenderer.MeasureText(items[i].Item2,font,Size.Empty,TextFormatFlags.NoPadding).Width+(int)(34*scale));
                if(i>=5||x+size+(i<items.Count-1?extra:0)>available){
                    if(x+extra<=available){
                        slots.Add(new Rectangle(x,0,extra,height));
                        shown.Add(Tuple.Create(-1,"+"+(items.Count-i)));x+=extra;
                    }
                    break;
                }
                slots.Add(new Rectangle(x,0,size,height));shown.Add(items[i]);x+=size;
            }
        }
        return x;
    }
    internal bool night;
    delegate bool WindowVisitor(IntPtr window,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(WindowVisitor visitor,IntPtr data);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    // Explorer can move its own topmost taskbar in front of a topmost form.
    // Only repair an observed occlusion. Never activate or reposition Explorer.
    [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,System.Text.StringBuilder name,int length);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr window,int command);
    static bool Above(IntPtr first,IntPtr second){
        bool above=false;
        EnumWindows((window,data)=>{
            if(window==first)above=true;
            return window!=second&&!above;
        },IntPtr.Zero);
        return above;
    }
    internal bool BehindTaskbar(IntPtr bar)=>Above(bar,Handle);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,uint command);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h,int index,IntPtr value);
    internal static bool Covered(IntPtr bar,Rectangle screen,IntPtr fg){
        if(fg==IntPtr.Zero||fg==bar||fg==GetShellWindow()||IsIconic(fg)||!IsWindowVisible(fg))return false;
        if(!Host.GetWindowRect(fg,out var full)||full.top>screen.Top||full.left>screen.Left||full.right<screen.Right||full.bottom<screen.Bottom)return false;
        var cls=new System.Text.StringBuilder(64);
        GetClassName(fg,cls,cls.Capacity);
        if(cls.ToString()=="Progman"||cls.ToString()=="WorkerW")return false;
        return Above(fg,bar);
    }
    internal static bool TaskbarVisible(IntPtr bar,Rectangle screen,Host.RECT r){
        return IsWindowVisible(bar)&&r.bottom==screen.Bottom&&r.top<screen.Bottom-20&&r.bottom-r.top<=125&&
            !Covered(bar,screen,Host.GetForegroundWindow());
    }
    internal void Reveal(IntPtr bar){
        // Start/Search can elevate the shell above ordinary topmost windows.
        // Keep this top-level, non-activating strip owned by the current taskbar.
        // GWLP_HWNDPARENT changes our owner only; no reparenting or Explorer writes.
        const int ownerIndex=-8;
        const uint getOwner=4;
        if(bar!=IntPtr.Zero&&GetWindow(Handle,getOwner)!=bar)SetWindowLongPtr(Handle,ownerIndex,bar);
        if(!Visible)Show();
        if(IsIconic(Handle)||!IsWindowVisible(Handle))ShowWindow(Handle,4); // SW_SHOWNOACTIVATE
        KeepAboveTaskbar(bar);
    }
    internal void KeepAboveTaskbar(IntPtr bar){
        if(!Visible)return;
        // EnumWindows can report the opposite order while a shell surface is
        // open. If our slot is already directly clickable, leave it alone.
        var hit=GetAncestor(WindowFromPoint(new Point(Left+Width/2,Top+Height/2)),2);
        if(hit==Handle||(hit!=bar&&!BehindTaskbar(bar)))return;
        const uint preserve=0x0001|0x0002|0x0010|0x0200; // no size, move, activation or owner change
        SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,preserve);
    }
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams {get{var c=base.CreateParams;c.ExStyle|=0x08080080;return c;}}
    public Strip(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
        Cursor=Cursors.Hand;
        foreach(string name in logos)using(var source=Host.Resource(name+".png"))using(var bitmap=new Bitmap(source))pics.Add(new Bitmap(bitmap));
    }
    protected override void Dispose(bool d){if(d)foreach(var p in pics)p.Dispose();base.Dispose(d);}
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr window,IntPtr dest,ref Point position,ref Size size,IntPtr src,ref Point origin,uint key,ref uint blend,uint flags);
    internal Bitmap Frame(){
        var bitmap=new Bitmap(Width,Height,System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(bitmap))
        using(var font=new Font("Segoe UI",14*scale,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var format=new StringFormat(StringFormat.GenericTypographic){LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
        using(var text=new SolidBrush(night?Color.White:Color.FromArgb(25,39,58)))
        using(var link=new SolidBrush(night?Color.LightSkyBlue:Color.FromArgb(0,86,183))){
            // Alpha zero passes the click to Explorer. One alpha step keeps
            // every pixel in each slot interactive without a visible button.
            g.Clear(Color.FromArgb(1,0,0,0));
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.HighQuality;
            int size=(int)(21*scale);
            for(int i=0;i<shown.Count;i++){
                int x=slots[i].X+(int)(6*scale),slot=slots[i].Width;
                var item=shown[i];
                if(item.Item1<0){
                    format.Alignment=StringAlignment.Center;
                    g.DrawString(item.Item2,font,link,slots[i],format);
                    continue;
                }
                g.DrawImage(pics[item.Item1],x,(Height-size)/2,size,size);
                format.Alignment=StringAlignment.Near;
                g.DrawString(item.Item2,font,text,new RectangleF(x+size+3,0,slot-size-3-(int)(6*scale),Height),format);
            }
        }
        return bitmap;
    }
    string lastFrame;
    internal void Present(){
        string key=Bounds.ToString()+scale+night+String.Join(",",shown.Select(i=>i.Item1+":"+i.Item2));
        if(Visible&&key==lastFrame)return;
        using(var frame=Frame()){
            var target=Location;var size=Size;var origin=Point.Empty;
            uint blend=0x01ff0000; // AC_SRC_OVER, full opacity, per-pixel source alpha
            var dc=CreateCompatibleDC(IntPtr.Zero);
            var dib=IntPtr.Zero;var previous=IntPtr.Zero;
            try{
                dib=frame.GetHbitmap(Color.FromArgb(0));previous=SelectObject(dc,dib);
                if(!UpdateLayeredWindow(Handle,IntPtr.Zero,ref target,ref size,dc,ref origin,0,ref blend,2))
                    throw new System.ComponentModel.Win32Exception();
                lastFrame=key;
            }finally{
                if(previous!=IntPtr.Zero)SelectObject(dc,previous);
                if(dib!=IntPtr.Zero)DeleteObject(dib);
                DeleteDC(dc);
            }
        }
    }
    // Observe only the shell's button bounds. Never inject into Explorer.
    public static Rectangle Gap(IntPtr bar,Host.RECT r,float scale) => Gap(bar,r,scale,Rectangle.Empty,out _);
    internal static Rectangle Gap(IntPtr bar,Host.RECT r,float scale,Rectangle previous,out bool measured){
        var buttons=new List<Rectangle>();
        try{
            var root=AutomationElement.FromHandle(bar);
            var cond=new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.CheckBox),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
            foreach(AutomationElement b in root.FindAll(TreeScope.Descendants,cond)){
                var box=b.Current.BoundingRectangle;
                if(box.IsEmpty||box.Width<8||box.Height<8||box.Bottom<=r.top||box.Top>=r.bottom||box.Width>(r.right-r.left)*.7)continue;
                buttons.Add(Rectangle.FromLTRB((int)box.Left,(int)box.Top,(int)Math.Ceiling(box.Right),(int)Math.Ceiling(box.Bottom)));
            }
        }catch{
            measured=false;
            return buttons.Any(b=>b.IntersectsWith(previous))?Rectangle.Empty:previous;
        }
        return MeasureGap(r,scale,buttons,previous,out measured);
    }
    internal static Rectangle MeasureGap(Host.RECT r,float scale,List<Rectangle> buttons,Rectangle previous,out bool measured){
        int l=r.left+(int)(166*scale),end=r.left+(r.right-r.left)/2;
        measured=false;
        foreach(var box in buttons.OrderBy(b=>b.Left)){
            if(box.Left<l&&box.Right>r.left){
                if(box.Right>r.left+205*scale){measured=true;return Rectangle.Empty;}
                l=Math.Max(l,box.Right+8);
            }else if(box.Left>=l&&box.Left<end){
                end=box.Left-10;measured=true;
            }
        }
        // During a shell flyout UIA can return no center buttons at all.
        // Never reuse a prior slot if there is evidence it is now occupied.
        if(!measured)return previous.Left>=l&&!buttons.Any(b=>b.IntersectsWith(previous))?previous:Rectangle.Empty;
        return end-l<74*scale?Rectangle.Empty:new Rectangle(l,r.top,end-l,r.bottom-r.top);
    }
}
internal sealed partial class Popup:Form {
    readonly WebView2 web=new WebView2();
    readonly Panel viewport=new Panel();
    readonly WebView2 dock=new WebView2();
    bool dockReady,docked;
    readonly Strip stripForm=new Strip();
    readonly Timer timer=new Timer{Interval=1500};
    TaskbarWatch watch;
    bool stripReady;
    readonly NotifyIcon tray=new NotifyIcon();
    readonly TrayMenu menu;
    readonly HashSet<int> hidden=new HashSet<int>();
    int width;
    bool motion=true,glassEnabled;
    int transparency=65;
    readonly Stopwatch uptime=Stopwatch.StartNew();
    long at,next,geometry,refreshAfter,started;
    readonly HashSet<int> missing=new HashSet<int>();
    bool ready,busy,used,dark,visibleStrip=true,placing,closing,authorizing;
    int interval=5,desired=315;
    Rectangle gap;
    Rectangle measuredBar;
    IntPtr measuredHandle;
    float measuredScale;
    Provider[] items=new Provider[0];
    Membership membership=new Membership(false,null,"");
    bool Multi=>Host.Check||membership.Full;
    int Single=>Multi?-1:membership.Single(items,hidden);
    AccountChoices choices=new AccountChoices();
    float ScaleFactor=>Math.Max(1,Host.GetDpiForWindow(Handle)/96f);
    string language="auto",trayLabel="AI 额度";
    void TrayLabel(string label){
        trayLabel=label;tray.Text="Qrow · "+Locale.T(label);
    }
    readonly LoginStart startup=LoginStart.Current(Path.GetDirectoryName(Application.ExecutablePath));
    bool startQuietly,autoStart=true;
    protected override bool ShowWithoutActivation=>startQuietly;
    internal Popup(bool atLogin=false){
        startQuietly=atLogin;
        Text="Qrow · "+Locale.T("AI 额度");ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;TopMost=!Host.Check;BackColor=Color.FromArgb(240,246,253);
        Bounds=new Rectangle(-9000,-9000,410,315);
        if(!Host.Check){
            LocalData.Prepare(LocalData.Folder);
            startup.Initialize();
            autoStart=startup.Enabled;
            try{
                choices=new AccountChoices(LocalData.Folder);
                if(choices.LoadFailed)TrayLabel("部分账号偏好不可用");
                Readers.accountSalt=LocalData.IdentitySalt(LocalData.Folder);
            }catch{TrayLabel("账号偏好不可用");}
            try{
                var lines=LocalData.Load(LocalData.Folder);
                var legacy=Path.Combine(LocalData.Root,"appearance.txt");
                if(lines.Length==0&&File.Exists(legacy)){
                    LocalData.Validate(legacy);
                    if(new FileInfo(legacy).Length<=4096)lines=File.ReadAllLines(legacy);
                }
                foreach(var line in lines)Option(line,false);
            }catch{TrayLabel("未能读取本机偏好");}
        }
        // The native child repaints before Chromium resumes after Show(). Match
        // DWM's black glass surface (or the solid fallback) during that frame.
        // Clip the document from below; Chromium can present a frame later
        // than DWM. A separate, constant-size child owns the bottom controls.
        viewport.BackColor=web.BackColor=dock.BackColor=BackColor;
        web.DefaultBackgroundColor=dock.DefaultBackgroundColor=Color.Transparent;
        viewport.TabIndex=web.TabIndex=0;dock.TabIndex=1;
        web.TabStop=dock.TabStop=true;
        viewport.Controls.Add(web);Controls.Add(viewport);
        dock.Visible=false;Controls.Add(dock);
        ClientSizeChanged+=(s,e)=>AlignSurface();
        HandleCreated+=(s,e)=>AlignSurface();
        DpiChanged+=(s,e)=>BeginInvoke((Action)(()=>{if(!closing){AlignSurface();Sync();}}));
        BackColorChanged+=(s,e)=>viewport.BackColor=web.BackColor=dock.BackColor=BackColor;
        Shown+=Start;
        Deactivate+=(s,e)=>{if(!Host.Check&&ready&&Visible&&!closing&&!authorizing)Collapse();};
        stripForm.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left&&stripForm.ClientRectangle.Contains(e.Location))OpenPanel(stripForm.Hit(e.Location));};
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Toggle();};
        menu=new TrayMenu(()=>dark,()=>OpenPanel(),RefreshData,Close,
            ()=>OpenPanel(settings:true),()=>visibleStrip,()=>Host.Check?autoStart:startup.Enabled,ToggleQuick);
        tray.BalloonTipClicked+=(s,e)=>ViewUpdate();
        tray.ContextMenuStrip=menu;stripForm.ContextMenuStrip=menu;
        tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Icon=tray.Icon;TrayLabel(trayLabel);tray.Visible=!Host.Check;
        timer.Tick+=(s,e)=>{
            CheckRefresh();
            CheckAutomaticUpdate();
            if(Host.Check&&uptime.Elapsed.TotalSeconds>135){Fail("timeout");return;}
            LayoutStrip();
        };
    }
    void ToggleQuick(string key,bool enabled){
        if(closing||!ready)return;
        if(key=="autoStart"){
            if(Host.Check)autoStart=enabled;
            else{
                bool saved=startup.Set(enabled);
                autoStart=startup.Enabled;
                if(!saved)tray.ShowBalloonTip(4000,"Qrow",Locale.T("未能更改开机自启"),ToolTipIcon.Warning);
            }
        }else if(key=="strip"||key=="dark"){
            Option(key+":"+(enabled?"1":"0"),true);
            LayoutStrip();
        }else return;
        Sync();
    }
    void Fail(string text){
        Host.Log(text);Environment.ExitCode=4;
        if(!Host.Check&&!startQuietly)MessageBox.Show(Locale.T("额度面板启动失败，请检查 WebView2 运行时。"),"Qrow");
        Close();
    }
    async void Start(object sender,EventArgs args){
        try{
            var folder=Path.Combine(LocalData.Folder,Host.Check?"Checks":"WebView2");
            LocalData.Prepare(folder);
#if QROW_OFFICIAL
            if(!Host.Check&&Authority.Official(Application.ExecutablePath)){
                membership=await Task.Run(()=>new Membership(true,LocalData.Folder,Membership.ReadMachine()));
                if(closing)return;
                try{available=Updates.Restore(LocalData.ReadRecord(LocalData.Folder,"required-update"));}catch{}
            }
#endif
            if(!Host.Check&&!membership.Official)membership=new Membership(false,LocalData.Folder,"");
#if !GLASS_PROBE
            // Start local detection and the initial read alongside WebView2.
            RefreshData();
#endif
            var options=new CoreWebView2EnvironmentOptions{
                ExclusiveUserDataFolderAccess=true,IsCustomCrashReportingEnabled=true,AreBrowserExtensionsEnabled=false
            };
            var env=await CoreWebView2Environment.CreateAsync(null,folder,options);
            if(closing)return;
            if(!String.Equals(env.UserDataFolder.TrimEnd('\\'),folder,StringComparison.OrdinalIgnoreCase))throw new IOException();
            string html;
            using(var r=new StreamReader(Host.Resource("panel.html")))html=r.ReadToEnd();
            await PrepareView(web,env,false);
            if(closing)return;
            var core=web.CoreWebView2;
#if GLASS_PROBE
            items=new[]{new Provider(0,"Codex","",true){plan="Pro 100",rows={new Bucket{group="Codex",period="每周",left=38,reset=Readers.Now+86400}}}};
            at=Readers.Now;
#else
            if(!Host.Check)watch=new TaskbarWatch(this,SyncTaskbar);
            timer.Start();
#endif
            core.NavigateToString(html);
            try{
                await PrepareView(dock,env,true);
                if(!closing)dock.CoreWebView2.NavigateToString(html.Replace("<html lang=","<html data-dock lang="));
            }catch{if(!closing)FallbackDock();}
        }catch(Exception e){if(!closing)Fail("WebView "+e.GetType().Name);}
    }
    async Task PrepareView(WebView2 view,CoreWebView2Environment env,bool controls){
            var controller=env.CreateCoreWebView2ControllerOptions();
            controller.IsInPrivateModeEnabled=true;
            await view.EnsureCoreWebView2Async(env,controller);
            if(closing)return;
            var core=view.CoreWebView2;
            if(!core.Profile.IsInPrivateModeEnabled)throw new InvalidOperationException();
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.IsZoomControlEnabled=false;
            core.Settings.AreHostObjectsAllowed=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            core.NewWindowRequested+=(s,e)=>e.Handled=true;
            bool loading=true;
            core.NavigationStarting+=(s,e)=>{
                if(!loading||!(e.Uri=="about:blank"||e.Uri.StartsWith("data:text/html",StringComparison.Ordinal)))e.Cancel=true;
                loading=false;
                Host.Log("local navigation allowed="+!e.Cancel);
            };
            core.NavigationCompleted+=(s,e)=>{
                Host.Log("navigation success="+e.IsSuccess);
                if(e.IsSuccess||closing)return;
                if(controls)FallbackDock();else if(!ready)Fail("Local document failed");
            };
            if(controls)core.ProcessFailed+=(s,e)=>{if(!closing)FallbackDock();};
            core.FrameNavigationStarting+=(s,e)=>e.Cancel=true;
            core.DownloadStarting+=(s,e)=>e.Cancel=true;
            core.AddWebResourceRequestedFilter("*",CoreWebView2WebResourceContext.All);
            core.WebResourceRequested+=(s,e)=>{
                var uri=e.Request.Uri;
                if(uri!="about:blank"&&!uri.StartsWith("data:")&&!uri.StartsWith("blob:"))
                    e.Response=env.CreateWebResourceResponse(null,403,"Blocked","Cache-Control: no-store");
            };
            core.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
            core.WebMessageReceived+=(s,e)=>{
                if(e.Source!="about:blank"){Host.Log("Unexpected message origin");return;}
                try{
                    var message=e.TryGetWebMessageAsString();
                    if(controls)DockMessage(message);else MessageFromPage(message);
                }catch(ArgumentException){}
            };
    }
    void FallbackDock(){
        dockReady=docked=false;AlignSurface();Sync();
    }
    void DockMessage(string action){
        if(closing)return;
        if(action=="ready"){dockReady=true;AlignSurface();if(ready)Sync();return;}
        if(!dockReady||!docked||!Visible||action==null||action.Length>20)return;
        if(action=="home"||action=="more"||action=="closeMore"||action=="escape"||action=="all"||action=="refresh"||
            int.TryParse(action,out var id)&&items.Any(p=>p.id==id)){
            // Arrow navigation stays in the visible tab group.
            if(action=="home"||action=="more"||action=="escape"||action=="all")web.Focus();
            Send(new{kind="dockAction",action});
        }
    }
    void Option(string msg,bool save){
        var a=msg.Split(':');
        if(a.Length<2||msg.Length>100||msg.Any(char.IsControl))return;
        switch(a[0]){
            case "language":
                if(a.Length!=2||!Locale.Use(a[1]))return;
                language=a[1];Text="Qrow · "+Locale.T("AI 额度");TrayLabel(trayLabel);
                break;
            case "updates":return; // Ignore the optional-update preference from 1.0.
            case "used":used=a[1]=="1";break;
            case "dark":dark=a[1]=="1";if(ready)glassEnabled=Backdrop.Apply(this,dark,true);break;
            case "transparency":
                if(a.Length!=2||!int.TryParse(a[1],out int t)||t<0||t>100)return;
                transparency=t;break;
            case "strip":visibleStrip=a[1]=="1";break;
            case "interval":if(a[1]=="1"||a[1]=="5"||a[1]=="10"||a[1]=="15"){interval=int.Parse(a[1]);next=RefreshPolicy.Next(started,interval,items);}break;
            case "width":
                if(int.TryParse(a[1],out int w)&&(w==0||w==260||w==336||w==410)){width=w;if(ready&&!Host.Check)Place();}
                break;
            case "motion":motion=a[1]=="1";break;
            case "visible":
                if(a.Length==3&&int.TryParse(a[1],out int id)&&id>=0&&id<=10){
                    if(save&&!Multi){
                        if(a[2]=="1")membership.Select(items,id);
                        Sync();return;
                    }
                    if(a[2]=="1")hidden.Remove(id);else if(a[2]=="0")hidden.Add(id);
                }
                break;
            default:return;
        }
        if(save&&!Host.Check)try{
            LocalData.Save(LocalData.Folder,String.Join("\n",new[]{"language:"+language,"transparency:"+transparency,"updates:"+(automaticUpdates?1:0),"used:"+(used?1:0),"dark:"+(dark?1:0),"strip:"+(visibleStrip?1:0),"interval:"+interval,"width:"+width,"motion:"+(motion?1:0)}.Concat(hidden.Select(id=>"visible:"+id+":0"))));
        }catch{TrayLabel("本次偏好未保存");}
    }
    SignIn.Attempt activeLogin;
    int activeLoginId=-1;
    async void StartLogin(int id){
        if(Host.Check||!Visible||closing||!Multi||RequiredUpdate)return;
        if(activeLogin!=null){Send(new{kind="login",id=activeLoginId,message="登录进行中",waiting=true});return;}
        if(id==6){
            if(!items.Any(p=>p.id==6&&!p.pending&&p.note=="需登录 Grok CLI")){
                Send(new{kind="login",id,message="登录状态已变化，请重新检测",waiting=false});return;
            }
        }else if(!SignIn.Independent(id))return;
        var attempt=SignIn.Begin();
        if(attempt==null){Send(new{kind="login",id,message="登录进行中",waiting=false});return;}
        activeLogin=attempt;activeLoginId=id;
        Send(new{kind="login",id,message="等待登录…",waiting=true});
        _=Task.Run(()=>attempt.Run(id));
        var message=await attempt.Result;
        if(closing||activeLogin!=attempt)return;
        activeLogin=null;activeLoginId=-1;
        Send(new{kind="login",id,message,waiting=false});
        if(message=="已登录")await RefreshAccount(id,id==6);
    }
    readonly HashSet<int> accountReads=new HashSet<int>();
    readonly HashSet<int> replaced=new HashSet<int>();
    void PreserveReplacements(Provider[] result){
        for(int i=0;i<result.Length;i++){
            if(replaced.Contains(result[i].id))result[i]=items.First(q=>q.id==result[i].id);
        }
    }
    async Task RefreshAccount(int id,bool reset=false){
        if(RequiredUpdate)return;
        while(!closing&&accountReads.Contains(id))await Task.Delay(200);
        if(closing||!accountReads.Add(id))return;
        int index=Array.FindIndex(items,p=>p.id==id);
        if(index<0){accountReads.Remove(id);return;}
        replaced.Add(id);
        var old=items[index];
        items[index]=reset?new Provider(id,old.name,old.via,true,"正在读取…",old.action){pending=true}:old.PendingCopy();
        Sync();LayoutStrip();
        try{
            bool multi=Multi;
            var updated=await Task.Run(()=>Readers.SingleAccountSource(id,multi));
            if(closing)return;
            items[index]=reset?updated:RefreshPolicy.Merge(old,updated);
            missing.Remove(id);
            at=Readers.Now;
            next=Math.Min(next,RefreshPolicy.Next(at,interval,items));
        }catch{
            items[index]=reset?new Provider(id,old.name,old.via,true,"查询失败",old.action):old.LastSuccessful("查询失败");
        }finally{
            accountReads.Remove(id);
            if(!closing){Sync();LayoutStrip();}
        }
    }
    async void AccountAction(string message){
        if(Host.Check||!Visible||authorizing||RequiredUpdate)return;
        var parts=message.Split(':');
        if(parts.Length!=3||!int.TryParse(parts[1],out var id))return;
        var root=items.FirstOrDefault(p=>p.id==id);
        if(root==null||!root.independent&&id<7)return;
        try{
            if(parts[0]=="display"){
                if(!choices.Select(root,parts[2],Multi))throw new InvalidOperationException();
                Sync();LayoutStrip();
            }else{
                var target=root.Accounts().FirstOrDefault(p=>p.entry==parts[2]);
                if(busy||items.Any(p=>p.pending)||target==null||!SignIn.Detach(target))throw new InvalidOperationException();
                if(root.pinned&&target==root.Display()&&!root.unavailable)choices.Select(root,"auto");
                await RefreshAccount(id,true);
            }
        }catch{Send(new{kind="accountError",message="账号状态已变化，请重试"});}
    }
    void MessageFromPage(string msg){
        if(!closing&&dockReady&&msg!=null&&msg.Length<4096&&msg.StartsWith("dock:",StringComparison.Ordinal)){
            bool show=msg.Length>5;
            if(show)dock.CoreWebView2.PostWebMessageAsString(msg.Substring(5));
            if(docked!=show){docked=show;AlignSurface();}
            return;
        }
        if(closing||msg==null||msg.Length>160)return;
        if(RequiredUpdate&&msg!="ready"&&msg!="hide"&&msg!="quit"&&msg!="checkUpdate"&&msg!="cancelUpdate"&&
            !msg.StartsWith("installUpdate:",StringComparison.Ordinal)&&!msg.StartsWith("height:",StringComparison.Ordinal))return;
        switch(msg){
            case "focusMore":
                if(dockReady&&docked&&Visible){
                    dock.Focus();
                    dock.CoreWebView2.PostWebMessageAsString("focusMore");
                }
                break;
            case "ready":
                ready=true;Host.Log("readyMs="+uptime.ElapsedMilliseconds);
                glassEnabled=Backdrop.Apply(this,dark,true);Sync();
                if(!Host.Check){
                    if(startQuietly){Collapse();startQuietly=false;}
                    else{Place();Activate();}
                    LayoutStrip();
                }else{ResizeCheck();TryTest();}
                break;
            case "autoStart:1":case "autoStart:0":
                if(Visible&&!Host.Check)ToggleQuick("autoStart",msg=="autoStart:1");
                break;
            case "hide":Collapse();break;
            case "refresh":RefreshData();break;
            case "copyMachine":
                if(Visible&&membership.Official&&membership.Machine!=""){
                    try{Clipboard.SetText(membership.Machine);membership.Message="机器码已复制";}
                    catch{membership.Message="复制失败";}
                    Sync();
                }
                break;
            case "checkUpdate":CheckUpdate(true);break;
            case "cancelUpdate":download?.Cancel();break;
            case "quit":Close();break;
            default:
                if(msg.StartsWith("activate:",StringComparison.Ordinal)&&Visible&&!Host.Check&&membership.Official){
                    membership.Activate(msg.Substring(9).Trim());Sync();LayoutStrip();
                }
                else if(msg=="cancelLogin:"+activeLoginId){if(Visible)activeLogin?.Cancel();}
                else if(msg.StartsWith("display:",StringComparison.Ordinal)||msg.StartsWith("detach:",StringComparison.Ordinal))AccountAction(msg);
                else if(msg.StartsWith("addAccount:",StringComparison.Ordinal)&&int.TryParse(msg.Substring(11),out int loginId))StartLogin(loginId);
                else if(msg.StartsWith("installUpdate:",StringComparison.Ordinal))InstallUpdate(msg.Substring(14));
                else if(msg.StartsWith("usagePage:",StringComparison.Ordinal)&&int.TryParse(msg.Substring(10),out int page)){
                    var url=SignIn.UsagePage(page);
                    if(!Host.Check&&Visible&&url!="")try{Process.Start(url);}catch{}
                }
                else if(msg.StartsWith("guide:")&&int.TryParse(msg.Substring(6),out int service)&&service>=0&&service<=6){
                    var url=SignIn.Guide(service);
                    if(!Host.Check&&url?.StartsWith("https://",StringComparison.Ordinal)==true)try{Process.Start(url);}catch{}
                }else if(msg.StartsWith("authorize:")&&int.TryParse(msg.Substring(10),out int provider)&&provider>=7&&provider<=10){
                    if(!Host.Check&&!authorizing)BeginInvoke(new Action(()=>Authorize(provider)));
                }else if(msg.StartsWith("region:")&&int.TryParse(msg.Substring(7),out int region)&&region>=0&&region<Readers.Routes.Length){
                    if(!Host.Check)try{Process.Start(Readers.Routes[region].Console);}catch{}
                }else if(msg.StartsWith("height:",StringComparison.Ordinal)){
                    var parts=msg.Split(':');
                    if(!int.TryParse(parts[1],out int h))return;
                    desired=Math.Max(145,Math.Min(h,670));
                    if(ready){if(Host.Check)ResizeCheck();else Place();}
                    if(parts.Length==3&&int.TryParse(parts[2],out var seq))Send(new{kind="heightAck",id=seq});
                }else if(msg.StartsWith("link:")&&int.TryParse(msg.Substring(5),out int i)&&i>=0){
                    var link=items.FirstOrDefault(q=>q.id==i)?.action;
                    if(!Host.Check&&link?.StartsWith("https://")==true)try{Process.Start(link);}catch{}
                }else if(msg.StartsWith("transparency:",StringComparison.Ordinal))Option(msg,true);
                else {Option(msg,true);LayoutStrip();}
                break;
        }
    }
    async void Authorize(int id){
        if(authorizing||closing||!Visible||RequiredUpdate||accountReads.Count!=0||!items.Any(q=>q.id==id))return;
        int[] changed;
        authorizing=true;
        try{
            using(var dialog=new PlanDialog(id,dark,Multi)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
                changed=dialog.ChangedPlatforms.ToArray();
            }
        }finally{authorizing=false;}
        await Task.WhenAll(changed.Select(platform=>RefreshAccount(platform,true)));
    }
    int generation;
    readonly GoogleFlight googleFlight=new GoogleFlight();
    void ResizeCheck(){
#if GLASS_PROBE
        if(anchor!=Point.Empty){SetPanelBounds(new Rectangle(anchor.X,anchor.Y-desired,410,desired));return;}
#endif
        ClientSize=new Size((int)Math.Ceiling(410*ScaleFactor),(int)Math.Ceiling(desired*ScaleFactor));
    }
    void Send(object data){if(ready&&!closing)web.CoreWebView2.PostWebMessageAsJson(Readers.Json(data));}
    int SurfaceLimit=>Math.Max(145,Math.Min(670,(int)Math.Floor((Screen.PrimaryScreen.WorkingArea.Height-22)/ScaleFactor)));
    void AlignSurface(){
        if(!IsHandleCreated||closing)return;
        int surface=(int)Math.Ceiling(SurfaceLimit*ScaleFactor);
        int bar=(int)Math.Ceiling(82*ScaleFactor);
        int offset=docked?bar:0;
        viewport.SetBounds(0,0,ClientSize.Width,Math.Max(1,ClientSize.Height-offset));
        web.SetBounds(0,dockReady?0:ClientSize.Height-surface,ClientSize.Width,surface);
        dock.SetBounds(0,ClientSize.Height-bar,ClientSize.Width,bar);
        dock.Visible=docked;
    }
    void Sync(){
        foreach(var root in items)choices.Apply(root);
        var single=Single;
        var shown=RequiredUpdate?new Provider[0]:Multi?items:membership.ForPanel(items,single);
        var excluded=Multi?hidden.ToArray():items.Where(p=>p.id!=single).Select(p=>p.id).ToArray();
        var failed=shown.Any(p=>!excluded.Contains(p.id)&&(p.unavailable||p.Display().stale||
            (missing.Contains(p.id)&&!p.Display().HasValue())));
        Send(new{items=shown,member=Host.Check?null:membership.View(Readers.Now),dockReady,busy=busy||accountReads.Count!=0,surfaceLimit=SurfaceLimit,language,systemLanguage=Locale.SystemCode,updates=automaticUpdates,update=UpdateState(),time=at,used,dark,width,motion,transparency,glassEnabled,hidden=excluded,interval,strip=visibleStrip,autoStart,failed});
    }
    void CheckRefresh(){
        if(RequiredUpdate||busy||closing||authorizing||accountReads.Count!=0)return;
        var now=Readers.Now;
        if(now<started)refreshAfter=0;
        if(now>=refreshAfter&&RefreshPolicy.Due(now,started,next))RefreshData();
        else if(items.Length>1&&GoogleFlight.CanPrepare(now,started,next,interval,items[1])){
            var task=googleFlight.Prepare(now,()=>Readers.GoogleQuota(new Detection()));
            if(task!=null)PublishPrepared(task,generation);
        }
    }
    async void PublishPrepared(Task<Provider> task,int round){
        Provider ag;
        try{ag=await task;}catch{return;}
        if(closing||round!=generation||items.Length<2||!ag.HasValue()||ag.rows.Any(r=>r.reset<=Readers.Now))return;
        items[1]=ag;missing.Remove(1);
        next=RefreshPolicy.Next(started,interval,items);
        Sync();LayoutStrip();
    }
    async void RefreshData(){
        if(RequiredUpdate||busy||closing||authorizing||accountReads.Count!=0)return;
        if(Readers.Now<refreshAfter){Send(new{kind="cooldown",seconds=refreshAfter-Readers.Now});return;}
        var round=++generation;
        replaced.Clear();
        busy=true;started=Readers.Now;refreshAfter=started+12;
        var previous=items=items.Select(p=>p.PendingCopy()).ToArray();
        Sync();LayoutStrip();
        try{
            var progress=new Progress<Provider[]>(partial=>{
                if(closing||round!=generation||!busy)return;
                if(items.Length==0)Host.Log("firstDetectionMs="+uptime.ElapsedMilliseconds);
                if(!items.Any(p=>p.HasValue())&&partial.Any(p=>p.HasValue()))Host.Log("firstProviderMs="+uptime.ElapsedMilliseconds);
                bool googleOnly=partial[1].pending&&partial.All(p=>p.id==1||!p.pending);
                RefreshPolicy.MergeAll(previous,partial);
                PreserveReplacements(partial);
                items=partial;
                if(googleOnly){
                    // Release refresh for all other services. A later round joins
                    // the same CLI request and supersedes this round's callback.
                    busy=false;
                    next=RefreshPolicy.Next(started,interval,items);
                    Host.Log("otherProvidersMs="+uptime.ElapsedMilliseconds);
                }
                Sync();LayoutStrip();
            });
            bool multi=Multi;
            var result=await Task.Run(()=>Readers.Collect(progress,googleFlight,multi));
            if(closing||round!=generation)return;
            foreach(var p in previous){
                if(p.HasValue())missing.Add(p.id);
            }
            RefreshPolicy.MergeAll(previous,result);
            PreserveReplacements(result);
            foreach(var p in result)if(p.HasValue()&&!p.stale)missing.Remove(p.id);
            items=result;at=Readers.Now;
        }catch(Exception e){
            if(round!=generation)return;
            Host.Log("Collect "+e.GetType().Name);
            foreach(var p in items)if(p.pending&&!replaced.Contains(p.id)){
                p.pending=false;
                if(p.HasValue()){p.stale=true;missing.Add(p.id);}
            }
        }
        finally{if(round==generation){busy=false;next=RefreshPolicy.Next(started,interval,items);}}
        if(!closing){Sync();LayoutStrip();TryTest();}
    }
    void Toggle(){if(Visible&&Opacity>0)Collapse();else OpenPanel();}
    void Collapse(){Hide();Send(new{kind="hide"});}
    void OpenPanel(int id=-1,bool settings=false){
        if(!ready)return;
        if(!Host.Check){
            bool current=startup.Enabled;
            if(current!=autoStart){autoStart=current;Sync();}
        }
        if(RequiredUpdate)settings=false;
        if(RequiredUpdate||!Multi&&id!=Single)id=-1;
        Place();Show();Activate();Host.SetForegroundWindow(Handle);Send(new{kind="open",id,settings});
    }
    void Place(){
        var area=Screen.PrimaryScreen.WorkingArea;float s=ScaleFactor;
        var w=(int)Math.Ceiling(Math.Min((width==0?410:width)*s,area.Width-12));
        var h=(int)Math.Min(Math.Ceiling(desired*s),area.Height-22);
        int left=gap.Width>0?gap.Left-(int)(70*s):area.Left+(int)(12*s);
        var rect=new Rectangle(Math.Max(area.Left+6,Math.Min(left,area.Right-w-6)),area.Bottom-h-(int)(10*s),w,h);
        SetPanelBounds(rect);
    }
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
    void SetPanelBounds(Rectangle rect){
        if(Bounds!=rect){
            // A bottom-anchored resize must not copy the old rounded surface.
            const uint noCopyBits=0x100,noZOrder=4,noActivate=16;
            if(!SetWindowPos(Handle,IntPtr.Zero,rect.X,rect.Y,rect.Width,rect.Height,noCopyBits|noZOrder|noActivate))Bounds=rect;
        }
    }
    // Reuse the last rendered frame on a switch. Do not wait for UI Automation
    // geometry or a network refresh and do not invalidate the quota display.
    void SyncTaskbar(){
        if(closing||!visibleStrip)return;
        var bar=Host.FindWindow("Shell_TrayWnd",null);
        if(bar==IntPtr.Zero||!Host.GetWindowRect(bar,out var r)||!Strip.TaskbarVisible(bar,Screen.PrimaryScreen.Bounds,r)){
            if(stripForm.Visible)stripForm.Hide();
            return;
        }
        if(!stripReady||gap.Top!=r.top||gap.Height!=r.bottom-r.top){
            if(items.Any(p=>p.HasValue()&&!hidden.Contains(p.id)))LayoutStrip();
            return;
        }
        stripForm.Reveal(bar);
    }
    async void LayoutStrip(){
        if(placing||closing||!ready)return;
        placing=true;
        try{
            var bar=Host.FindWindow("Shell_TrayWnd",null);
            var screen=Screen.PrimaryScreen.Bounds;
            if(bar==IntPtr.Zero||!Host.GetWindowRect(bar,out var r)||!visibleStrip){stripReady=false;stripForm.Hide();gap=Rectangle.Empty;return;}
            if(r.bottom!=screen.Bottom||r.top>=screen.Bottom-20||r.bottom-r.top>125||!Strip.TaskbarVisible(bar,screen,r)){
                stripForm.Hide();stripReady=false;return;
            }
            float scale=Host.GetDpiForWindow(bar)/96f;
            var currentBar=Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);
            bool sameBar=measuredHandle==bar&&measuredBar==currentBar&&measuredScale==scale;
            if(Readers.Now>=geometry||!sameBar){
                bool measured=false;
                var previous=sameBar?gap:Rectangle.Empty;
                var result=await Task.Run(()=>Strip.Gap(bar,r,scale,previous,out measured));
                if(closing)return;
                measuredHandle=bar;measuredBar=currentBar;measuredScale=scale;
                gap=result;geometry=Readers.Now+(!measured||gap.IsEmpty?1:5);
            }
            var list=new List<Tuple<int,string>>();
            var single=Single;
            if(RequiredUpdate){stripForm.Hide();stripReady=false;return;}
            foreach(var source in items){
                var p=source.Display();
                if(Multi?hidden.Contains(p.id):source.id!=single)continue;
                if(source.unavailable){list.Add(Tuple.Create(p.id,"—"));continue;}
                if(p.starting&&p.pending&&!p.HasValue()){list.Add(Tuple.Create(p.id,"…"));continue;}
                string prior=p.stale?"≈":"";
                if(p.credits!=""&&p.rows.Count==0){
                    list.Add(Tuple.Create(p.id,prior+p.credits+" "+Locale.T("积分")));continue;
                }
                if(p.balances.Count>0){
                    var amount=String.Join(" / ",p.balances.Select(bal=>(bal.currency=="CNY"?"¥":"$")+bal.amount));
                    list.Add(Tuple.Create(p.id,prior+amount));continue;
                }
                var b=p.Primary();
                if(b==null)continue;
                string value=b.reset<=Readers.Now?"—":prior+b.Percent(used);
                list.Add(Tuple.Create(p.id,value));
            }
            stripForm.scale=scale;
            int stripWidth=stripForm.Fit(list,gap.Width,gap.Height);
            if(stripWidth==0||Host.Check||!visibleStrip){stripReady=false;stripForm.Hide();return;}
            stripForm.night=(int?)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",1)==0;
            stripForm.Bounds=new Rectangle(gap.Left,gap.Top,stripWidth,gap.Height);
            stripForm.Present();stripReady=true;
            SyncTaskbar();
        }catch{if(!closing){stripReady=false;stripForm.Hide();}}finally{placing=false;}
    }
#if QUOTA_DIAGNOSTICS
    bool testing;
    async void TryTest(){
        if(!Host.Check||testing||!ready||busy||at==0||items.Any(p=>p.pending))return;testing=true;
        try{
            Host.Log("dataMs="+uptime.ElapsedMilliseconds);
            if(!items.Select(x=>x.id).SequenceEqual(new[]{0,1,2,3,6,7,8,9,10}))throw new Exception("Provider inventory");
            foreach(var root in items){
                var secondary=root.Accounts().Skip(1).FirstOrDefault(q=>q.selectable);
                if(secondary==null)continue;
                var probe=new AccountChoices();
                var copy=root.Snapshot();
                if(!probe.Select(copy,secondary.entry)||copy.Display()!=secondary||
                    !probe.Select(copy,"auto")||copy.Display()!=copy)throw new Exception("Account display");
                Host.Log("In-memory secondary display PASS source="+root.id);
            }
            Host.Log("connected ids="+String.Join(",",items.Where(p=>p.HasValue()).Select(p=>p.id)));
            foreach(var q in items){
                Host.Log("source="+q.id+" detected="+q.detected+" masked="+(q.account!="")+
                    " tier="+(q.id==1||q.id==3?q.plan:(q.plan!="").ToString())+" extra="+q.extraAccounts.Count+
                    " signed="+q.authenticated+" resets="+q.rows.Count(r=>r.reset.HasValue)+" inactive="+q.otherAccounts.Count+" windows="+q.rows.Count+" balances="+q.balances.Count+
                    " state="+(q.HasValue()?"ok":q.note));
            }
            if(!items[1].rows.Any())Host.Log("Antigravity "+items[1].note);
            foreach(var id in new[]{7,8,9,10})using(var dialog=new PlanDialog(id))dialog.CheckControls();
            Host.Log("Native authorization controls PASS");
            await Task.Delay(1300);
            var core=web.CoreWebView2;
            string stats=await core.ExecuteScriptAsync("JSON.stringify([document.querySelectorAll('.rail').length,document.querySelector('.quota-shell').hasAttribute('data-glass-ready'),document.body.scrollWidth<=innerWidth])");
            int expected=items.Count(p=>p.Primary()!=null&&(p.Primary().reset==null||p.Primary().reset>Readers.Now));
            Host.Log("render="+stats+" expected="+expected+" gap="+gap.Width);
            if(stats!="\"["+expected+",true,true]\"")throw new Exception("Render failed");
            using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"live.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
            if(items[1].rows.Count>0){
                if(items[1].rows.Any(r=>r.period=="5 小时")&&await core.ExecuteScriptAsync("document.querySelector('[data-act=\"windows:1\"] .period').dataset.period==='5 小时'")!="true")throw new Exception("Default period mismatch");
                await core.ExecuteScriptAsync("document.querySelector('[data-act=\"windows:1\"]').click()");
                await Task.Delay(600);
                if(await core.ExecuteScriptAsync("document.querySelectorAll('.periodrow').length")!=items[1].rows.Count.ToString())throw new Exception("Window count failed");
                using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"detail.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
                await core.ExecuteScriptAsync("document.querySelector('.periodrow:last-child').click()");
                await Task.Delay(250);
                if(await core.ExecuteScriptAsync("document.querySelectorAll('button.periodrow').length")!="0")throw new Exception("Editable period");
                await core.ExecuteScriptAsync("document.querySelector('[data-act=home]').click()");
                await Task.Delay(250);
            }
            await core.ExecuteScriptAsync("document.querySelector('[data-act=all]').click()");
            await Task.Delay(350);
            if(await core.ExecuteScriptAsync("document.querySelectorAll('.device').length")!=items.Length.ToString())throw new Exception("List mismatch");
            await core.ExecuteScriptAsync("document.querySelector('[data-act=home]').click()");
            await Task.Delay(250);
            await core.ExecuteScriptAsync("document.querySelectorAll('[role=radio]')[1].click()");
            await Task.Delay(900);
            if(!used)throw new Exception("Mode switch failed");
            await core.ExecuteScriptAsync("window.deltas=[];let prev=performance.now();function step(t){if(t>prev)deltas.push(t-prev);prev=t;if(deltas.length<125)requestAnimationFrame(step)};requestAnimationFrame(step);window.receive({kind:'hide'});requestAnimationFrame(()=>window.receive({kind:'open'}))");
            await Task.Delay(2900);
            Host.Log("warm frames + median/p95/max ms="+await core.ExecuteScriptAsync("(()=>{const a=deltas.slice().sort((x,y)=>x-y);return [a.length,a[Math.floor(a.length*.5)],a[Math.floor(a.length*.95)],a.at(-1)]})()"));
            var last=at;
            Collapse();
            next=Readers.Now;
            for(int wait=0;wait<295&&at==last;wait++)await Task.Delay(200);
            if(at<=last||busy||Visible||items.Any(p=>p.pending))throw new Exception("Scheduled refresh failed");
            Host.Log("timer refresh PASS; native PASS; connected ids="+String.Join(",",items.Where(p=>p.HasValue()).Select(p=>p.id)));
        }catch(Exception e){Host.Log("FAIL "+e.Message);Environment.ExitCode=5;}
        Close();
    }
#else
    void TryTest(){}
#endif
    protected override void OnFormClosing(FormClosingEventArgs e){
        closing=true;activeLogin?.Cancel();download?.Cancel();watch?.Dispose();timer.Stop();tray.Visible=false;stripForm.Close();
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing){
        if(disposing){watch?.Dispose();timer.Dispose();tray.Dispose();stripForm.Dispose();menu?.Dispose();}
        base.Dispose(disposing);
    }
}
}
