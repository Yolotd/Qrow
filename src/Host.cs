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
static class Host {
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32")] internal static extern IntPtr FindWindow(string cls,string title);
    [DllImport("user32")] internal static extern bool GetWindowRect(IntPtr hwnd,out RECT r);
    [DllImport("user32")] internal static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] internal static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32")] internal static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32")] internal static extern bool DestroyIcon(IntPtr handle);
    [DllImport("gdi32")] internal static extern IntPtr CreateRoundRectRgn(int left,int top,int right,int bottom,int w,int h);
    [DllImport("user32")] internal static extern int SetWindowRgn(IntPtr handle,IntPtr region,bool draw);
    internal struct RECT{public int left,top,right,bottom;}
    internal static Stream Resource(string key)=>Assembly.GetExecutingAssembly().GetManifestResourceStream(key);
#if QUOTA_DIAGNOSTICS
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
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var gate=new Mutex(true,Check?@"Local\AIQuotaWin-Check":@"Local\AIQuotaWin",out var first)){
            if(!first){if(!Check)MessageBox.Show("AI 额度已在运行，可点击任务栏图标查看。");return 0;}
#if QUOTA_DIAGNOSTICS
            File.WriteAllText(Report,"");
#endif
            try{
                if(string.IsNullOrEmpty(CoreWebView2Environment.GetAvailableBrowserVersionString()))throw new Exception();
            }catch{
                if(!Check&&MessageBox.Show("需要 Microsoft Edge WebView2 运行时。打开微软安装页面？","AI 额度",MessageBoxButtons.YesNo)==DialogResult.Yes)
                    Process.Start("https://developer.microsoft.com/microsoft-edge/webview2/");
                Log("WebView2 missing");return 2;
            }
            try{
                using(var f=new Popup()){Application.Run(f);}
                return Environment.ExitCode;
            }catch(Exception e){Log(e.GetType().Name+" "+e.StackTrace);if(!Check)MessageBox.Show("启动失败，请确认已完整安装 AI 额度并安装 WebView2。");return 3;}
        }
    }
}
internal sealed class Strip:Form {
    static readonly string[] logos={"codex-color","antigravity-color","claude-color","githubcopilot","cursor","gemini-color","grok","deepseek-color","kimi-color","zhipu-color","minimax-color"};
    internal readonly List<Bitmap> pics=new List<Bitmap>();
    internal List<Tuple<int,string>> shown=new List<Tuple<int,string>>();
    internal float scale=1;
    internal int slot=74;
    internal bool night;
    protected override bool ShowWithoutActivation=>true;
    protected override CreateParams CreateParams {get{var c=base.CreateParams;c.ExStyle|=0x08000080;return c;}}
    public Strip(){
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
        DoubleBuffered=true;Cursor=Cursors.Hand;BackColor=Color.Magenta;TransparencyKey=BackColor;
        foreach(string name in logos)using(var source=Host.Resource(name+".png"))using(var bitmap=new Bitmap(source))pics.Add(new Bitmap(bitmap));
    }
    protected override void Dispose(bool d){if(d)foreach(var p in pics)p.Dispose();base.Dispose(d);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        using(var font=new Font("Segoe UI",14*scale,FontStyle.Bold,GraphicsUnit.Pixel)){
            int size=(int)(21*scale);
            for(int i=0;i<Math.Min(shown.Count,Width/slot);i++){
                int x=i*slot+3;
                var item=shown[i];
                g.DrawImage(pics[item.Item1],x,(Height-size)/2,size,size);
                TextRenderer.DrawText(g,item.Item2,font,new Rectangle(x+size+2,0,slot-size-3,Height),night?Color.White:Color.FromArgb(25,39,58),TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPadding);
            }
        }
    }
    // Observe only the shell's button bounds. Never inject into Explorer.
    public static Rectangle Gap(IntPtr bar,Host.RECT r,float scale) {
        try{
            var root=AutomationElement.FromHandle(bar);
            var cond=new OrCondition(new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.CheckBox),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.ListItem),
                new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Edit));
            int l=r.left+(int)(166*scale),end=r.left+(r.right-r.left)/2;
            bool seen=false;
            foreach(AutomationElement b in root.FindAll(TreeScope.Descendants,cond)){
                var box=b.Current.BoundingRectangle;
                if(box.IsEmpty||box.Width<8||box.Height<8||box.Bottom<=r.top||box.Top>=r.bottom||box.Width>(r.right-r.left)*.7)continue;
                if(box.Left<l&&box.Right>r.left){
                    if(box.Right>r.left+205*scale)return Rectangle.Empty;
                    l=Math.Max(l,(int)box.Right+8);
                }else if(box.Left>=l&&box.Left<end){
                    end=(int)box.Left-10;seen=true;
                }
            }
            if(!seen||end-l<74*scale)return Rectangle.Empty;
            return new Rectangle(l,r.top,end-l,r.bottom-r.top);
        }catch{return Rectangle.Empty;}
    }
}
internal sealed class Popup:Form {
    readonly WebView2 web=new WebView2();
    readonly Strip stripForm=new Strip();
    readonly Timer timer=new Timer{Interval=1500};
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Dictionary<string,string> chosen=new Dictionary<string,string>();
    readonly Stopwatch uptime=Stopwatch.StartNew();
    long at,next,geometry,refreshAfter;
    bool ready,busy,used,dark,visibleStrip=true,placing,closing,authorizing;
    int interval=5,desired=315;
    Rectangle gap;
    Provider[] items=new Provider[0];
    float ScaleFactor=>Math.Max(1,Host.GetDpiForWindow(Handle)/96f);
    internal Popup(){
        Text="AI 额度";ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
        AutoScaleMode=AutoScaleMode.None;TopMost=!Host.Check;BackColor=Color.FromArgb(240,246,253);
        Bounds=new Rectangle(-9000,-9000,410,315);Opacity=0;
        if(!Host.Check){
            LocalData.Prepare(LocalData.Folder);
            try{
                var lines=LocalData.Load(LocalData.Folder);
                var legacy=Path.Combine(LocalData.Root,"appearance.txt");
                if(lines.Length==0&&File.Exists(legacy)){
                    LocalData.Validate(legacy);
                    if(new FileInfo(legacy).Length<=4096)lines=File.ReadAllLines(legacy);
                }
                foreach(var line in lines)Option(line,false);
            }catch{tray.Text="AI 额度 · 未能读取本机偏好";}
        }
        web.Dock=DockStyle.Fill;web.DefaultBackgroundColor=BackColor;Controls.Add(web);
        Shown+=Start;
        Deactivate+=(s,e)=>{if(!Host.Check&&ready&&Visible&&!closing&&!authorizing)Collapse();};
        stripForm.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Left)Toggle();};
        tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)Toggle();};
        var menu=new ContextMenuStrip();
        menu.Items.Add("显示额度",null,(s,e)=>OpenPanel());
        menu.Items.Add("刷新额度",null,(s,e)=>RefreshData());
        menu.Items.Add("退出",null,(s,e)=>Close());
        tray.ContextMenuStrip=menu;stripForm.ContextMenuStrip=menu;
        using(var img=new Bitmap(32,32)){
            using(var g=Graphics.FromImage(img)){
                g.Clear(Color.Transparent);
                g.FillRectangle(Brushes.DeepSkyBlue,2,14,7,16);
                g.FillRectangle(Brushes.DodgerBlue,12,2,7,28);
                g.FillRectangle(Brushes.CornflowerBlue,22,8,7,22);
            }
            IntPtr h=img.GetHicon();using(var icon=Icon.FromHandle(h)){tray.Icon=(Icon)icon.Clone();}Host.DestroyIcon(h);
        }
        Icon=tray.Icon;tray.Text="AI 额度";tray.Visible=!Host.Check;
        timer.Tick+=(s,e)=>{
            if(Readers.Now>=next&&!busy)RefreshData();
            if(Host.Check&&uptime.Elapsed.TotalSeconds>135){Fail("timeout");return;}
            LayoutStrip();
        };
    }
    void Fail(string text){
        Host.Log(text);Environment.ExitCode=4;
        if(!Host.Check)MessageBox.Show("额度面板启动失败，请检查 WebView2 运行时。","AI 额度");
        Close();
    }
    async void Start(object sender,EventArgs args){
        try{
            var folder=Path.Combine(LocalData.Folder,Host.Check?"Checks":"WebView2");
            LocalData.Prepare(folder);
            var options=new CoreWebView2EnvironmentOptions{
                ExclusiveUserDataFolderAccess=true,IsCustomCrashReportingEnabled=true,AreBrowserExtensionsEnabled=false
            };
            var env=await CoreWebView2Environment.CreateAsync(null,folder,options);
            if(closing)return;
            if(!String.Equals(env.UserDataFolder.TrimEnd('\\'),folder,StringComparison.OrdinalIgnoreCase))throw new IOException();
            var controller=env.CreateCoreWebView2ControllerOptions();
            controller.IsInPrivateModeEnabled=true;
            await web.EnsureCoreWebView2Async(env,controller);
            if(closing)return;
            var core=web.CoreWebView2;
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
            core.NavigationCompleted+=(s,e)=>{Host.Log("navigation success="+e.IsSuccess);if(!ready&&!e.IsSuccess&&!closing)Fail("Local document failed");};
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
                try{MessageFromPage(e.TryGetWebMessageAsString());}catch(ArgumentException){}
            };
            RefreshData();timer.Start();
            using(var r=new StreamReader(Host.Resource("panel.html")))core.NavigateToString(r.ReadToEnd());
        }catch(Exception e){if(!closing)Fail("WebView "+e.GetType().Name);}
    }
    void Option(string msg,bool save){
        var a=msg.Split(':');
        if(a.Length<2||msg.Length>100||msg.Any(char.IsControl))return;
        switch(a[0]){
            case "used":used=a[1]=="1";break;
            case "dark":dark=a[1]=="1";break;
            case "strip":visibleStrip=a[1]=="1";break;
            case "interval":if(a[1]=="5"||a[1]=="10"||a[1]=="15"){interval=int.Parse(a[1]);next=Readers.Now+60*interval;}break;
            case "pin":if(a.Length==3&&int.TryParse(a[1],out int id)&&id>=0&&id<=10&&a[2].Length<70)chosen[a[1]]=a[2];break;
            default:return;
        }
        if(save&&!Host.Check)try{
            LocalData.Save(LocalData.Folder,String.Join("\n",new[]{"used:"+(used?1:0),"dark:"+(dark?1:0),"strip:"+(visibleStrip?1:0),"interval:"+interval}.Concat(chosen.Select(x=>"pin:"+x.Key+":"+x.Value))));
        }catch{tray.Text="AI 额度 · 本次偏好未保存";}
    }
    void MessageFromPage(string msg){
        if(closing||msg==null||msg.Length>160)return;
        switch(msg){
            case "ready":
                ready=true;Host.Log("readyMs="+uptime.ElapsedMilliseconds);Sync();
                if(!Host.Check){Place();Opacity=1;Activate();}else{ResizeCheck();TryTest();}
                break;
            case "hide":Collapse();break;
            case "refresh":RefreshData();break;
            case "quit":Close();break;
            default:
                if(msg.StartsWith("authorize:")&&int.TryParse(msg.Substring(10),out int provider)&&provider>=8&&provider<=10){
                    if(!Host.Check&&!authorizing)BeginInvoke(new Action(()=>Authorize(provider)));
                }else if(msg.StartsWith("region:")&&int.TryParse(msg.Substring(7),out int region)&&region>=0&&region<Readers.Routes.Length){
                    if(!Host.Check)try{Process.Start(Readers.Routes[region].Console);}catch{}
                }else if(msg.StartsWith("height:")&&int.TryParse(msg.Substring(7),out int h)){
                    desired=Math.Max(145,Math.Min(h,670));
                    if(ready){if(Host.Check)ResizeCheck();else Place();}
                }else if(msg.StartsWith("link:")&&int.TryParse(msg.Substring(5),out int i)&&i>=0&&i<items.Length){
                    if(!Host.Check&&items[i].action.StartsWith("https://"))try{Process.Start(items[i].action);}catch{}
                }else {Option(msg,true);LayoutStrip();}
                break;
        }
    }
    void Authorize(int id){
        if(authorizing||closing||!Visible||id>=items.Length)return;
        authorizing=true;
        try{
            using(var dialog=new PlanDialog(id)){
                if(dialog.ShowDialog(this)!=DialogResult.OK)return;
            }
            // Ignore any pending result from credentials that were just replaced.
            generation++;busy=false;refreshAfter=0;
            items[id].rows.Clear();items[id].regions.Clear();items[id].note="正在检查本机授权…";
            Sync();LayoutStrip();
        }finally{authorizing=false;}
        RefreshData();
    }
    int generation;
    void ResizeCheck(){ClientSize=new Size((int)Math.Ceiling(410*ScaleFactor),(int)Math.Ceiling(desired*ScaleFactor));}
    void Send(object data){if(ready&&!closing)web.CoreWebView2.PostWebMessageAsJson(Readers.Json(data));}
    void Sync(){Send(new{items,busy,time=at,used,dark,chosen,interval,strip=visibleStrip});}
    async void RefreshData(){
        if(busy||closing||authorizing)return;
        var round=generation;
        if(Readers.Now<refreshAfter){Send(new{kind="cooldown",seconds=refreshAfter-Readers.Now});return;}
        busy=true;refreshAfter=Readers.Now+12;
        Send(new{kind="busy"});
        try{
            var progress=at==0?new Progress<Provider[]>(partial=>{
                if(closing||round!=generation||!busy||at!=0)return;
                if(items.Length==0)Host.Log("firstProviderMs="+uptime.ElapsedMilliseconds);
                items=partial;Sync();LayoutStrip();
            }):null;
            var result=await Task.Run(()=>Readers.Collect(progress));
            if(closing||round!=generation)return;
            items=result;at=Readers.Now;
        }catch(Exception e){if(round!=generation)return;Host.Log("Collect "+e.GetType().Name);items=new Provider[0];}
        finally{if(round==generation){busy=false;next=Readers.Now+interval*60;}}
        if(!closing){Sync();LayoutStrip();TryTest();}
    }
    void Toggle(){if(Visible&&Opacity>0)Collapse();else OpenPanel();}
    void Collapse(){Hide();Send(new{kind="hide"});}
    void OpenPanel(){
        if(!ready)return;
        Place();Show();Opacity=1;Activate();Host.SetForegroundWindow(Handle);Send(new{kind="open"});
    }
    void Place(){
        var area=Screen.PrimaryScreen.WorkingArea;float s=ScaleFactor;
        var w=(int)Math.Ceiling(Math.Min(410*s,area.Width-12));
        var h=(int)Math.Min(Math.Ceiling(desired*s),area.Height-22);
        int left=gap.Width>0?gap.Left-(int)(70*s):area.Left+(int)(12*s);
        var rect=new Rectangle(Math.Max(area.Left+6,Math.Min(left,area.Right-w-6)),area.Bottom-h-(int)(10*s),w,h);
        if(Bounds!=rect){
            Bounds=rect;int radius=(int)(28*s);
            Host.SetWindowRgn(Handle,Host.CreateRoundRectRgn(0,0,w+1,h+1,radius,radius),true);
        }
    }
    async void LayoutStrip(){
        if(placing||closing)return;
        placing=true;
        try{
            var bar=Host.FindWindow("Shell_TrayWnd",null);
            var screen=Screen.PrimaryScreen.Bounds;
            if(bar==IntPtr.Zero||!Host.GetWindowRect(bar,out var r)||r.bottom!=screen.Bottom||r.top>=screen.Bottom-20||r.bottom-r.top>125||!visibleStrip){stripForm.Hide();gap=Rectangle.Empty;return;}
            var fg=Host.GetForegroundWindow();
            if(fg!=IntPtr.Zero&&fg!=bar&&Host.GetWindowRect(fg,out var full)&&full.top<=screen.Top&&full.left<=screen.Left&&full.right>=screen.Right&&full.bottom>=screen.Bottom){stripForm.Hide();return;}
            float scale=Host.GetDpiForWindow(bar)/96f;
            if(Readers.Now>=geometry||gap.Top!=r.top){
                var result=await Task.Run(()=>Strip.Gap(bar,r,scale));
                if(closing)return;
                gap=result;geometry=Readers.Now+5;
            }
            var list=new List<Tuple<int,string>>();
            foreach(var p in items){
                chosen.TryGetValue(p.id.ToString(),out var key);
                var b=p.Primary(key);
                if(b==null)continue;
                string value=b.reset<=Readers.Now?"—":Math.Round(used?100-b.left:b.left,MidpointRounding.AwayFromZero)+"%";
                list.Add(Tuple.Create(p.id,value));
            }
            stripForm.shown=list;stripForm.scale=scale;stripForm.slot=(int)Math.Ceiling(74*scale);
            int count=Math.Min(list.Count,Math.Min(5,gap.Width/stripForm.slot));
            if(count==0||Host.Check){stripForm.Hide();return;}
            stripForm.night=(int?)Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","SystemUsesLightTheme",1)==0;
            stripForm.Bounds=new Rectangle(gap.Left,gap.Top+(gap.Height-(int)(32*scale))/2,count*stripForm.slot,(int)(32*scale));
            stripForm.Invalidate();if(!stripForm.Visible)stripForm.Show();
        }catch{if(!closing)stripForm.Hide();}finally{placing=false;}
    }
#if QUOTA_DIAGNOSTICS
    bool testing;
    async void TryTest(){
        if(!Host.Check||testing||!ready||busy||at==0)return;testing=true;
        try{
            Host.Log("dataMs="+uptime.ElapsedMilliseconds);
            Host.Log("connected ids="+String.Join(",",items.Where(p=>p.rows.Count>0).Select(p=>p.id)));
            if(!items[1].rows.Any())Host.Log("Antigravity "+items[1].note);
            foreach(var id in new[]{8,9,10})using(var dialog=new PlanDialog(id))dialog.CheckControls();
            Host.Log("Native authorization controls PASS");
            await Task.Delay(1300);
            var core=web.CoreWebView2;
            string stats=await core.ExecuteScriptAsync("JSON.stringify([document.querySelectorAll('.rail').length,document.querySelector('.quota-shell').hasAttribute('data-glass-ready'),document.body.scrollWidth<=innerWidth])");
            int expected=items.Count(p=>p.rows.Any(r=>r.reset==null||r.reset>Readers.Now));
            Host.Log("render="+stats+" expected="+expected+" gap="+gap.Width);
            if(stats!="\"["+expected+",true,true]\"")throw new Exception("Render failed");
            using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"live.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
            if(items[1].rows.Count>0){
                if(items[1].rows.Any(r=>r.period=="5 小时")&&await core.ExecuteScriptAsync("document.querySelector('[data-act=\"windows:1\"] .tail').textContent.includes('5 小时')")!="true")throw new Exception("Default period mismatch");
                await core.ExecuteScriptAsync("document.querySelector('[data-act=\"windows:1\"]').click()");
                await Task.Delay(600);
                if(await core.ExecuteScriptAsync("document.querySelectorAll('.subrow').length")!=items[1].rows.Count.ToString())throw new Exception("Window count failed");
                using(var f=File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"detail.png")))await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png,f);
                await core.ExecuteScriptAsync("document.querySelector('.subrow:last-child').click()");
                await Task.Delay(250);
                if(!chosen.ContainsKey("1"))throw new Exception("Pin failed");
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
            next=Readers.Now;
            for(int wait=0;wait<295&&at==last;wait++)await Task.Delay(200);
            if(at<=last||busy)throw new Exception("Scheduled refresh failed");
            Host.Log("timer refresh PASS; native PASS; connected ids="+String.Join(",",items.Where(p=>p.rows.Count>0).Select(p=>p.id)));
        }catch(Exception e){Host.Log("FAIL "+e.Message);Environment.ExitCode=5;}
        Close();
    }
#else
    void TryTest(){}
#endif
    protected override void OnFormClosing(FormClosingEventArgs e){
        closing=true;timer.Stop();tray.Visible=false;stripForm.Close();
        base.OnFormClosing(e);
    }
    protected override void Dispose(bool disposing){
        if(disposing){timer.Dispose();tray.Dispose();stripForm.Dispose();}
        base.Dispose(disposing);
    }
}
}
