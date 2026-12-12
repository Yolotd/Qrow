using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Net;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Linq;

namespace Quota {
internal sealed class Setup:Form {
    const string ManifestUrl="https://antigravity-cli-auto-updater-974169037036.us-central1.run.app/manifests/windows_amd64.json";
    readonly string folder=Path.Combine(Detection.Local,"Programs","AIQuotaWin");
    readonly string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Qrow.lnk");
    static readonly Color Ink=Color.FromArgb(20,20,22);
    static readonly Color Blue=Color.FromArgb(47,104,190);
    static GraphicsPath Shape(float x,float y,float w,float h,float radius){
        var path=new GraphicsPath();float d=radius*2;
        path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
        path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    static void Tile(Graphics g,Color color,float x,float y,float w,float h,float r){
        using(var path=Shape(x,y,w,h,r))using(var brush=new SolidBrush(color))g.FillPath(brush,path);
    }
    static void Caption(Graphics g,string text,Color color,float x,float y,float size,bool bold=false,string family="Microsoft YaHei UI"){
        using(var font=new Font(family,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))g.DrawString(text,font,brush,x,y,StringFormat.GenericTypographic);
    }
    sealed class Choice:CheckBox {
        public Choice(string label,int top){
            Text=label;Bounds=new Rectangle(24,top,360,46);Cursor=Cursors.Hand;AutoSize=false;
            FlatStyle=FlatStyle.Flat;DoubleBuffered=true;BackColor=Color.White;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(Width/360f,Height/46f);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            bool hover=Enabled&&ClientRectangle.Contains(PointToClient(MousePosition));
            if(hover)Tile(g,Color.FromArgb(247,248,250),0,0,359,45,9);
            Caption(g,Text,Enabled?Ink:Color.DimGray,4,13,14);
            var fill=Enabled?(Checked?Ink:Color.FromArgb(207,209,214)):Color.FromArgb(203,206,211);
            Tile(g,fill,321,13,35,20,10);g.FillEllipse(Brushes.White,Checked?339:324,16,14,14);
            if(Focused&&ShowFocusCues)using(var path=Shape(1,1,357,43,9))using(var pen=new Pen(Blue,1.5f))g.DrawPath(pen,path);
        }
    }
    sealed class Command:Button {
        readonly bool primary;
        public Command(string label,int left,int width,bool accent=false){
            primary=accent;Text=label;Cursor=Cursors.Hand;FlatStyle=FlatStyle.Flat;DoubleBuffered=true;
            BackColor=Color.Transparent;Bounds=new Rectangle(left,232,width,44);
            FlatAppearance.MouseOverBackColor=FlatAppearance.MouseDownBackColor=Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float s=Height/44f;
            bool hover=Enabled&&ClientRectangle.Contains(PointToClient(MousePosition));
            if(this.DialogResult==DialogResult.Cancel){
                g.ScaleTransform(Width/32f,Height/32f);
                if(hover||Focused)Tile(g,Color.FromArgb(207,255,255,255),1,1,30,30,15);
                using(var pen=new Pen(Ink,1.5f)){g.DrawLine(pen,11,11,21,21);g.DrawLine(pen,11,21,21,11);}
                return;
            }
            Tile(g,primary?(Enabled?(hover?Color.FromArgb(49,49,52):Ink):Color.Gray):Color.FromArgb(241,242,244),0,0,Width-1,Height-1,11*s);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using(var font=new Font("Microsoft YaHei UI",14*s,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString(Text,font,primary?Brushes.White:Brushes.Black,new RectangleF(0,0,Width,Height),fmt);
            if(primary)using(var pen=new Pen(Color.White,1.5f*s)){
                var x=Width-23*s;var y=Height*.5f;
                g.DrawLine(pen,x-13*s,y,x,y);g.DrawLines(pen,new[]{new PointF(x-5*s,y-5*s),new PointF(x,y),new PointF(x-5*s,y+5*s)});
            }
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-6,-6),primary?Color.White:Ink,primary?Ink:Color.White);
        }
    }
    readonly Choice google=new Choice("下载 Antigravity CLI   ·   约 284 MB",111);
    readonly Choice launch=new Choice("安装后启动 Qrow",158){Checked=true};
    readonly Label status=new Label{Left=26,Top=206,Width=356,Height=23,ForeColor=Color.DimGray,BackColor=Color.Transparent};
    readonly Command start=new Command("安装 Qrow",24,360,true);
    readonly Command remove=new Command("卸载",24,94);
    readonly Command cancel=new Command("关闭",362,32){DialogResult=DialogResult.Cancel,Bounds=new Rectangle(362,12,32,32),AccessibleName="关闭"};
    readonly Bitmap logo;
    bool active,componentAvailable;
    [DllImport("user32.dll")]static extern bool ReleaseCapture();
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr wp,IntPtr lp);
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int size);
    [DllImport("dwmapi.dll")]static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref Padding margins);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        int round=2;var edge=new Padding(1);
        DwmSetWindowAttribute(Handle,33,ref round,4);
        DwmExtendFrameIntoClientArea(Handle,ref edge);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button==MouseButtons.Left&&e.Y<ClientSize.Height*0.35){
            ReleaseCapture();SendMessage(Handle,0x00A1,new IntPtr(2),IntPtr.Zero);
        }
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        var g=e.Graphics;var state=g.Save();
        g.ScaleTransform(ClientSize.Width/408f,ClientSize.Height/300f);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.FillRectangle(Brushes.White,0,0,408,300);
        using(var haze=new LinearGradientBrush(new Rectangle(0,0,408,108),Color.FromArgb(243,244,247),Color.White,90f))
            g.FillRectangle(haze,0,0,408,108);
        // Fine contour lines fade into the white body of the window.
        for(int i=0;i<58;i++){
            float t=i/57f;
            using(var pen=new Pen(Color.FromArgb((int)(12+42*Math.Sin(t*Math.PI)),64,69,82),.8f))
                g.DrawBezier(pen,164+115*t,-6,255+8*t,119-35*t,315+50*t,-24+164*t,420,43+43*t);
        }
        using(var fade=new LinearGradientBrush(new Rectangle(0,0,408,108),Color.FromArgb(0,255,255,255),Color.White,90f))
            g.FillRectangle(fade,0,0,408,108);
        if(logo!=null){
            for(int i=1;i<=7;i++)Tile(g,Color.FromArgb(4,45,50,63),28-i,32-i,56+2*i,56+2*i,15+i);
            g.DrawImage(logo,new Rectangle(26,26,60,60));
        }
        Caption(g,"Qrow",Ink,100,22,29,true,"Segoe UI");
        Caption(g,"AI 额度",Color.FromArgb(92,96,105),102,62,13);
        using(var line=new Pen(Color.FromArgb(235,236,239)))g.DrawLine(line,28,157,380,157);
        g.Restore(state);
    }
    protected override void Dispose(bool disposing){if(disposing)logo?.Dispose();base.Dispose(disposing);}
    internal Setup(){
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="Qrow 安装";
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("app.png"))
        using(var image=Image.FromStream(stream))logo=new Bitmap(image);
        SuspendLayout();DoubleBuffered=true;Font=new Font("Microsoft YaHei UI",10);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(408,300);BackColor=Color.White;
        MaximizeBox=false;FormBorderStyle=FormBorderStyle.None;
        Controls.AddRange(new Control[]{google,launch,status,remove,cancel,start});
        AcceptButton=start;CancelButton=cancel;cancel.Click+=(s,e)=>Close();
        bool installed=File.Exists(Path.Combine(folder,"Qrow.exe"));
        remove.Visible=installed;
        if(installed){Text="Qrow 更新";start.Text="更新 Qrow";start.Bounds=new Rectangle(128,232,256,44);launch.Text="更新后启动 Qrow";}
        var detection=new Detection();
        componentAvailable=(detection.Agy!=null&&!detection.Bundled)||File.Exists(Path.Combine(folder,"providers","agy.exe"));
        if(componentAvailable){google.Text="Antigravity CLI  ·  已安装";google.Checked=true;google.Enabled=false;}
        start.Click+=async(s,e)=>await Run(false);
        remove.Click+=async(s,e)=>{if(MessageBox.Show("卸载 Qrow 和随附组件？保留本机授权和偏好。","Qrow",MessageBoxButtons.YesNo)==DialogResult.Yes)await Run(true);};
        FormClosing+=(s,e)=>e.Cancel=active;
        ResumeLayout(true);
    }
    static void ValidateFolder(string path){
        LocalData.Validate(path);
        string full=Path.GetFullPath(path);
        for(DirectoryInfo d=new DirectoryInfo(full);d!=null;d=d.Parent)
            if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("不支持重定向安装目录");
    }
    static void Install(string target,string shortcut){
        ValidateFolder(target);Directory.CreateDirectory(target);
        using(var zip=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"),ZipArchiveMode.Read)){
            foreach(var e in zip.Entries){
                if(e.Name!=e.FullName||e.Name.Contains(":"))throw new InvalidDataException();
                var dest=Path.Combine(target,e.Name);
                if(File.Exists(dest)&&(File.GetAttributes(dest)&FileAttributes.ReparsePoint)!=0)throw new IOException();
                e.ExtractToFile(dest,true);
            }
        }
        var path=Path.Combine(target,"Qrow.exe");
        dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic item=shell.CreateShortcut(shortcut);
        item.TargetPath=path;item.WorkingDirectory=target;item.Description="Qrow · AI 额度";item.Save();
        Marshal.FinalReleaseComObject(item);Marshal.FinalReleaseComObject(shell);
    }
    sealed class DownloadClient:WebClient {
        protected override WebRequest GetWebRequest(Uri address){
            var request=(HttpWebRequest)base.GetWebRequest(address);
            request.AllowAutoRedirect=false;request.UseDefaultCredentials=false;
            request.Timeout=30000;request.ReadWriteTimeout=60000;
            return request;
        }
    }
    static void DownloadComponent(string part,string cached){
        using(var client=new DownloadClient()){
            var manifest=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object>>(client.DownloadString(ManifestUrl));
            string url=manifest["url"] as string,hash=manifest["sha512"] as string;
            if(!System.Text.RegularExpressions.Regex.IsMatch(url??"", @"\Ahttps://storage\.googleapis\.com/antigravity-public/antigravity-cli/[0-9.-]+/windows-x64/cli_windows_x64\.exe\z")||
                !System.Text.RegularExpressions.Regex.IsMatch(hash??"", @"\A[a-fA-F0-9]{128}\z"))throw new InvalidDataException();
            if(cached!=null&&Matches(cached,hash))File.Copy(cached,part);
            else client.DownloadFile(url,part);
            if(!Matches(part,hash))throw new InvalidDataException();
        }
    }
    static bool Matches(string file,string hash){
        using(var f=File.OpenRead(file))using(var sha=SHA512.Create())return string.Equals(BitConverter.ToString(sha.ComputeHash(f)).Replace("-",""),hash,StringComparison.OrdinalIgnoreCase);
    }
    static void Component(string target,string offline,bool isolatedTest=false){
        var dir=Path.Combine(target,"providers");ValidateFolder(dir);Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,"agy.exe"),part=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");
        if(File.Exists(path))throw new IOException();
        try{
            if(isolatedTest)File.Copy(offline,part);
            else DownloadComponent(part,offline);
            if(!Publisher.Google(part))throw new InvalidDataException();
            File.Move(part,path);
        }finally{if(File.Exists(part))File.Delete(part);}
    }
    static void Uninstall(string target,string shortcut){
        ValidateFolder(target);
        if(File.Exists(shortcut)){
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic item=shell.CreateShortcut(shortcut);
            if(String.Equals(item.TargetPath,Path.Combine(target,"Qrow.exe"),StringComparison.OrdinalIgnoreCase))File.Delete(shortcut);
            Marshal.FinalReleaseComObject(item);Marshal.FinalReleaseComObject(shell);
        }
        using(var zip=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"),ZipArchiveMode.Read))
            foreach(var entry in zip.Entries)if(entry.FullName==entry.Name)File.Delete(Path.Combine(target,entry.Name));
        var extra=Path.Combine(target,"providers");ValidateFolder(extra);
        var path=Path.Combine(extra,"agy.exe");
        if(File.Exists(path)&&Publisher.Google(path))File.Delete(path);
        foreach(var d in new[]{extra,target})if(Directory.Exists(d)&&!Directory.EnumerateFileSystemEntries(d).Any())Directory.Delete(d);
    }
    async Task Run(bool deleting){
        if(active)return;
        if(System.Threading.Mutex.TryOpenExisting(@"Local\AIQuotaWin",out var gate)){
            gate.Dispose();status.Text="请从托盘退出 Qrow，再重试。";return;
        }
        active=true;start.Enabled=remove.Enabled=google.Enabled=launch.Enabled=cancel.Enabled=false;
        try{
            if(deleting){status.Text="正在卸载…";Uninstall(folder,link);MessageBox.Show("卸载完成。");}
            else{
                if(google.Checked&&!componentAvailable){
                    status.Text="正在下载并校验 Antigravity CLI…";
                    var cached=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"providers","agy.exe");
                    if(!File.Exists(cached))cached=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Qrow","providers","agy.exe");
                    await Task.Run(()=>Component(folder,File.Exists(cached)?cached:null));
                }
                status.Text="正在安装…";
                Install(folder,link);
                if(launch.Checked)Process.Start(Path.Combine(folder,"Qrow.exe"));else MessageBox.Show("安装完成。");
            }
            active=false;Close();
        }catch(Exception e){
            status.Text="操作失败（"+e.GetType().Name+"）";
            active=false;start.Enabled=remove.Enabled=launch.Enabled=cancel.Enabled=true;google.Checked=componentAvailable;google.Enabled=!componentAvailable;
        }
    }
    [DllImport("user32.dll",EntryPoint="SetProcessDpiAwarenessContext")] static extern bool HostDpi(IntPtr context);
    [STAThread] static int Main(string[] args){
        HostDpi(new IntPtr(-4));LocalData.Sanitize();
        if(args.Contains("--self-test")){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"install-check-"+Guid.NewGuid().ToString("N"));
            string temp=Path.Combine(root,"应用 目录"),lnk=Path.Combine(root,"Qrow.lnk");
            try{
                Install(temp,lnk);
                if(!File.Exists(lnk)||!File.Exists(Path.Combine(temp,"Qrow.exe")))return 2;
                Install(temp,lnk);
                string cmp=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"providers","agy.exe");
                if(File.Exists(cmp))Component(temp,cmp,true);
                File.WriteAllText(Path.Combine(temp,"keep.txt"),"fixture");
                Uninstall(temp,lnk);
                if(File.Exists(lnk)||!File.Exists(Path.Combine(temp,"keep.txt"))||Directory.GetFiles(temp,"*",SearchOption.AllDirectories).Length!=1)return 3;
                File.Delete(Path.Combine(temp,"keep.txt"));Directory.Delete(temp);Directory.Delete(root);
                return 0;
            }catch(Exception e){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"install-error.txt"),e.ToString());return 1;}
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
#if SETUP_PREVIEW
        using(var form=new Setup()){
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;
            form.Location=new Point(-10000,-10000);form.Show();form.Update();
            using(var image=new Bitmap(form.Width,form.Height)){
                form.DrawToBitmap(image,new Rectangle(Point.Empty,form.Size));
                using(var content=image.Clone(new Rectangle(form.PointToScreen(Point.Empty)-new Size(form.Location),form.ClientSize),image.PixelFormat))
                    content.Save("build/setup-preview.png",System.Drawing.Imaging.ImageFormat.Png);
            }
        }
#else
        Application.Run(new Setup());
#endif
        return 0;
    }
}
}
