using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
namespace Quota {
internal sealed partial class Popup {
    internal Point anchor;
    internal void TwoPlatforms(){
        var ag=new Provider(1,"Antigravity","",true);
        foreach(var group in new[]{"Gemini","Claude 与 GPT"})foreach(var period in new[]{"5 小时","每周"})
            ag.rows.Add(new Bucket{key=group+period,group=group,period=period,left=period=="每周"?79:100,reset=Readers.Now+86400});
        items=new[]{items[0],ag};Sync();
    }
    internal void Navigate(int id){Send(new{kind="open",id});}
    internal void Reopen(int id){
        SetPanelBounds(new Rectangle(anchor.X,anchor.Y-desired,410,desired));
        Show();Activate();Navigate(id);
    }
    internal void StartShort(){
        ResizeCheck();
        Collapse();TwoPlatforms();
    }
    internal bool Loaded=>ready;
    internal async Task CheckMotion(){
        anchor=new Point(Left,Top+620);
        TwoPlatforms();
        Navigate(0);
        for(int i=0;i<60&&(!dockReady||!docked);i++)await Task.Delay(100);
        if(!dockReady||!docked)throw new Exception("Bottom view ready="+dockReady+" active="+docked);
        await Task.Delay(600);
        foreach(bool night in new[]{false,true}){
            Theme(night);
            await Task.Delay(250);
            var sizes=new System.Collections.Generic.HashSet<int>();
            int bottom=Bottom;
            int round=0;
            foreach(int target in new[]{1,0,1,0}){
                var clicked=await dock.CoreWebView2.ExecuteScriptAsync("(()=>{const b=document.querySelectorAll('.platformTabs button')["+target+"];if(!b)return false;b.click();return true})()");
                if(clicked!="true")throw new Exception("No platform button");
                var clock=System.Diagnostics.Stopwatch.StartNew();
                int wait=round++==0?130:600;
                while(clock.ElapsedMilliseconds<wait){
                    if(Bottom!=bottom||web.Top!=0||viewport.Top!=0||viewport.Bottom!=dock.Top||
                        !dock.Visible||dock.Bottom!=ClientSize.Height)
                        throw new Exception("Unstable document or bottom controls");
                    sizes.Add(Height);
                    await Task.Delay(12);
                }
            }
            var state=await dock.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('.platformTabs [data-glass-highlight]').length===1&&!document.querySelector('.platformTabs canvas')&&document.querySelector('.platformTabs button').getAttribute('aria-checked')==='true'");
            if(state!="true"||await JsTitle()!="\"Codex\"")throw new Exception("Tab selection or progress layer out of sync");
            if(sizes.Count<4&&await web.CoreWebView2.ExecuteScriptAsync("matchMedia('(prefers-reduced-motion: reduce)').matches")!="true")
                throw new Exception("Missing intermediate heights");
            Console.WriteLine("Top and bottom anchors PASS, dark="+night+", distinct heights="+sizes.Count);
        }
        await CheckAccountLayout();
        await CheckDockFocus();
    }
    async Task CheckAccountLayout(){
        var first=items[0];
        first.account="A";first.plan="Pro";
        first.extraAccounts.Add(new Provider(0,"Codex","",true){
            account="B",plan="Free",rows={new Bucket{period="30 天",left=100,reset=Readers.Now+86400}}
        });
        Sync();
        foreach(int id in new[]{1,0}){
            Navigate(id);
            await Task.Delay(700);
        }
        var aligned=await web.CoreWebView2.ExecuteScriptAsync(@"(()=>{
            const top=document.querySelector('.quota-shell > header')?.getBoundingClientRect();
            const row=document.querySelector('.alternate .rail')?.getBoundingClientRect();
            const nav=document.querySelector('.quota-shell > nav')?.getBoundingClientRect();
            return !!top && top.top>=0 && top.top<=2 && !!row && !!nav &&
                row.top>top.bottom && row.bottom<=nav.top &&
                Math.abs(nav.top-"+dock.Top+@"/devicePixelRatio)<=2;
        })()");
        if(aligned!="true"||!dock.Visible||dock.Bottom!=ClientSize.Height)
            throw new Exception("Multi-account content or dock clipped");
        Console.WriteLine("Multi-account detail top, secondary quota and native dock PASS");
        first.account=first.plan="";first.extraAccounts.Clear();Sync();
    }
    async Task CheckDockFocus(){
        // Send keys only to the test WebViews, never to the active desktop.
        async Task Press(Microsoft.Web.WebView2.Core.CoreWebView2 view,string key,int code){
            foreach(var kind in new[]{"keyDown","keyUp"}){
                var text=key=="Enter"&&kind=="keyDown"?"\r":"";
                await view.CallDevToolsProtocolMethodAsync("Input.dispatchKeyEvent",Readers.Json(new{type=kind,key,code=key,text,windowsVirtualKeyCode=code}));
            }
            await Task.Delay(100);
        }
        var providers=new System.Collections.Generic.List<Provider>(items);
        foreach(int id in new[]{2,3,6,10})
            providers.Add(new Provider(id,"Test"+id,"",true){rows={new Bucket{group="Test",period="每周",left=35}}});
        items=providers.ToArray();Sync();
        var main=web.CoreWebView2;
        var bar=dock.CoreWebView2;
        await Task.Delay(450);
        if(await main.ExecuteScriptAsync("document.querySelector('nav').inert")!="true")
            throw new Exception("Duplicate navigation still active");
        web.Focus();
        await main.ExecuteScriptAsync("document.querySelector('[data-act=refresh]').focus()");
        await Press(main,"Tab",9);
        if(!dock.ContainsFocus||await bar.ExecuteScriptAsync("document.activeElement.dataset.act")!="\"home\"")
            throw new Exception("Tab missed the visible navigation");
        await Press(bar,"Tab",9);
        await Press(bar,"ArrowRight",39);
        if(!dock.ContainsFocus||await JsTitle()!="\"Antigravity\"")throw new Exception("Arrow navigation lost focus");
        await Press(bar,"Tab",9);
        foreach(bool select in new[]{false,true}){
            if(await bar.ExecuteScriptAsync("document.activeElement.matches('.moreBtn')")!="true")
                throw new Exception("Tab did not reach the overflow button");
            await Press(bar,"Enter",13);
            await Task.Delay(450);
            if(await main.ExecuteScriptAsync("document.activeElement.matches('.pop button')")!="true"||
               await bar.ExecuteScriptAsync("document.querySelector('.moreBtn').ariaExpanded")!="\"true\"")
                throw new Exception("Menu not focused or expanded");
            if(select)await main.ExecuteScriptAsync("document.querySelector('.pop button:last-child').click()");
            else await Press(main,"Escape",27);
            await Task.Delay(450);
            if(await main.ExecuteScriptAsync("!document.querySelector('.platformPopup')")!="true"||
               await bar.ExecuteScriptAsync("document.activeElement.matches('.moreBtn[aria-expanded=false]')")!="true"||
               !dock.ContainsFocus)
                throw new Exception("Visible dock focus not restored, selection="+select);
        }
        if(await JsTitle()!="\"Test10\"")throw new Exception("Menu selection lost");
        FallbackDock();
        await Task.Delay(350);
        if(dock.Visible||await main.ExecuteScriptAsync("!document.querySelector('nav').inert")!="true")
            throw new Exception("Single-view fallback inactive");
        Console.WriteLine("Native dock focus, Escape, selection and fallback PASS");
    }
    Task<string> JsTitle()=>web.CoreWebView2.ExecuteScriptAsync("document.querySelector('.intro h2')?.innerText");
    internal async Task Preview(int level){
        if(!glassEnabled)throw new Exception("Desktop transparency is disabled");
        var core=web.CoreWebView2;
        await core.ExecuteScriptAsync("document.querySelector('[data-act=settings]')?.click()");
        await Task.Delay(200);
        var result=await core.ExecuteScriptAsync("(()=>{const el=document.querySelector('input[type=range]');if(!el)return false;el.value='"+level+"';el.dispatchEvent(new Event('input',{bubbles:true}));return true})()");
        if(result!="true")throw new Exception("Slider unavailable");
        await Task.Delay(250);
    }
    internal void Theme(bool value){Option("dark:"+(value?1:0),false);Sync();}
    internal TrayMenu Tray=>menu;
}
internal static class GlassProbe {
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    static Color Sample(Control f,string variant){
        var area=f.RectangleToScreen(f.ClientRectangle);
        for(int x=18;x<area.Width-16;x+=18)for(int y=18;y<area.Height-16;y+=18)
            if(GetAncestor(WindowFromPoint(new Point(area.X+x,area.Y+y)),2)!=f.Handle)throw new Exception(variant+" test surface obstructed at "+x+","+y+" "+area+" visible="+f.Visible+" center="+(GetAncestor(WindowFromPoint(new Point(area.X+200,area.Y+100)),2)==f.Handle));
        using(var bitmap=new Bitmap(area.Width,area.Height)){
            using(var g=Graphics.FromImage(bitmap))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            bitmap.Save("build/checks/glass/"+variant+".png",System.Drawing.Imaging.ImageFormat.Png);
            if(variant=="panel-cool"||variant.StartsWith("resize-blue")){
                // Sample just inside the system corner. A second, larger web
                // radius exposes a dark wedge here even on a flat backdrop.
                int d=(int)Math.Round(5*Host.GetDpiForWindow(f.Handle)/96f);
                foreach(int x in new[]{d,area.Width-1-d})foreach(int y in new[]{d,area.Height-1-d}){
                    int delta=Math.Abs(bitmap.GetPixel(x,y).R-bitmap.GetPixel(6*d,y).R);
                    if(delta>9)throw new Exception(variant+" corner mismatch "+x+","+y+" delta="+delta);
                }
            }
            if(variant.StartsWith("resize")){
                var colors=new int[4];int n=0;
                foreach(var y in new[]{86,248,364,464}){
                    int sum=0;
                    for(int i=9;i<17;i++)for(int j=y;j<y+8;j++)sum+=bitmap.GetPixel(i,j).R;
                    colors[n++]=sum/64;
                }
                Console.WriteLine(variant+" red="+String.Join(",",colors));
                Array.Sort(colors);
                if(colors[3]-colors[0]>6||(variant.Contains("blue")?colors[3]>210:colors[0]<225))Environment.ExitCode=6;
            }
            return bitmap.GetPixel(area.Width/2,area.Height/2);
        }
    }
    static async Task Verify(Form f,Form backing,string name){
        f.Bounds=new Rectangle(backing.Left+40,backing.Top+40,f.Width,f.Height);
        f.BringToFront();f.Activate();
        backing.BackColor=Color.FromArgb(230,53,37);
        backing.Refresh();
        await Task.Delay(2300);
        var warm=Sample(f,name+"-warm");
        backing.BackColor=Color.FromArgb(30,123,248);
        backing.Refresh();
        await Task.Delay(1550);
        var cool=Sample(f,name+"-cool");
        Console.WriteLine(name+" active="+(Host.GetForegroundWindow()==f.Handle)+" "+warm+" vs "+cool);
        if(warm.R-cool.R+cool.B-warm.B<10)Environment.ExitCode=5;
    }
    [STAThread] static int Main(string[] args){
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var backing=new Form{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.CenterScreen,Size=new Size(560,490),BackColor=Color.SteelBlue,ShowInTaskbar=false,TopMost=true})
        using(var panel=new Popup()){
            if(Array.IndexOf(args,"--resize")>=0||Array.IndexOf(args,"--slider")>=0||Array.IndexOf(args,"--motion")>=0)backing.Size=new Size(520,744);
            backing.Shown+=async(s,e)=>{
                try{
                    panel.Show(backing);
                    for(int i=0;i<80&&!panel.Loaded;i++)await Task.Delay(100);
                    if(!panel.Loaded)throw new Exception("panel not ready");
                    panel.Location=new Point(backing.Left+40,backing.Top+40);
                    panel.Theme(false);
                    await Task.Delay(1700);
                    if(Array.IndexOf(args,"--motion")>=0){await panel.CheckMotion();return;}
                    if(Array.IndexOf(args,"--slider")>=0){
                        backing.BackColor=Color.FromArgb(30,123,248);backing.Refresh();
                        foreach(bool night in new[]{false,true}){
                            panel.Theme(night);
                            int? previous=null;
                            foreach(int level in new[]{0,35,65,100}){
                                await panel.Preview(level);
                                var color=Sample(panel,(night?"dark":"light")+"-slider-"+level);
                                Console.WriteLine("dark="+night+" transparency="+level+" sample="+color);
                                if(previous.HasValue&&(night?color.B<=previous.Value:color.R>=previous.Value))throw new Exception("Tint did not follow drag");
                                previous=night?color.B:color.R;
                            }
                        }
                        return;
                    }
                    if(Array.IndexOf(args,"--menu")>=0){
                        panel.Hide();
                        var menu=panel.Tray;
                        foreach(bool dark in new[]{false,true}){
                            panel.Theme(dark);
                            backing.BackColor=Color.FromArgb(30,123,248);backing.Refresh();
                            menu.Show(new Point(backing.Left+70,backing.Top+70));
                            menu.Items[1].Select();await Task.Delay(680);
                            Sample(menu,dark?"menu-dark":"menu-light");
                            Console.WriteLine(menu.Size+" "+menu.Items[0].Bounds+" "+menu.Items[3].Bounds);
                            foreach(ToolStripItem item in menu.Items)
                                if(!menu.ClientRectangle.Contains(item.Bounds))throw new Exception("Clipped menu item");
                            if(menu.Items.Count!=9||((ToolStripMenuItem)menu.Items[5]).Checked!=dark)
                                throw new Exception("Tray settings state");
                            menu.Items[menu.Items.Count-1].Select();await Task.Delay(250);
                            Sample(menu,dark?"quit-dark":"quit-light");
                            menu.Close();
                            if(menu.Visible)throw new Exception("Menu did not close");
                        }
                        return;
                    }
                    if(Array.IndexOf(args,"--resize")>=0){
                        backing.BackColor=Color.White;
                        panel.anchor=new Point(backing.Left+40,backing.Bottom-32);
                        panel.StartShort();
                        await Task.Delay(780);
                        for(int i=0;i<3;i++){
                            if(i>0)panel.Hide();
                            panel.Reopen(0);await Task.Delay(630);
                            Console.WriteLine("short="+panel.Height);
                            if(i==1){panel.Hide();await Task.Delay(330);panel.Reopen(1);}
                            panel.Navigate(1);await Task.Delay(850);
                            Console.WriteLine("tall="+panel.Height);
                            Sample(panel,"resize"+i);
                            backing.BackColor=Color.FromArgb(30,123,248);backing.Refresh();
                            await Task.Delay(480);
                            Sample(panel,"resize-blue"+i);
                            backing.BackColor=Color.White;backing.Refresh();
                        }
                        backing.Paint+=(sender,paint)=>{
                            var g=paint.Graphics;
                            using(var wash=new System.Drawing.Drawing2D.LinearGradientBrush(backing.ClientRectangle,
                                Color.FromArgb(74,165,246),Color.FromArgb(155,135,235),35f))g.FillRectangle(wash,backing.ClientRectangle);
                            g.FillEllipse(Brushes.LightCyan,-100,200,380,400);
                            g.FillEllipse(Brushes.SkyBlue,180,470,430,280);
                            for(int y=100;y<640;y+=40)g.DrawString("Qrow   0123456789    •    ABCD",SystemFonts.CaptionFont,Brushes.Black,120,y);
                        };
                        backing.Refresh();await Task.Delay(650);
                        Sample(panel,"frost");
                        return;
                    }
                    await Verify(panel,backing,"panel");
                    panel.Theme(true);
                    await Verify(panel,backing,"night");
                    panel.Hide();
                    using(var dialog=new PlanDialog(8)){
                        dialog.Show(backing);
                        await Verify(dialog,backing,"auth");
                    }
                    using(var dialog=new PlanDialog(9,true)){
                        dialog.Show(backing);
                        await Verify(dialog,backing,"auth-night");
                    }
                }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=4;}
                finally{backing.Close();}
            };
            Application.Run(backing);
        }
        return Environment.ExitCode;
    }
}
}
