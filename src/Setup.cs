using System;
using System.IO;
using System.IO.Compression;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Linq;

namespace Quota {
internal sealed class Setup:Form {
    string folder=Path.Combine(Detection.Local,"Programs","Qrow");
    bool installed;
    readonly Label pathLabel=new Label{Text="安装位置",Bounds=new Rectangle(26,105,200,26),ForeColor=Ink};
    readonly TextBox location=new TextBox{ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Color.FromArgb(74,78,89),Font=new Font("Segoe UI",10),Bounds=new Rectangle(28,138,352,42),AccessibleName="安装位置",TabStop=true};
    readonly Command change=new Command("更改",313,71){Bounds=new Rectangle(313,99,71,31)};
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
            var g=e.Graphics;g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;g.ScaleTransform(Width/360f,Height/46f);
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
            BackColor=Color.White;Bounds=new Rectangle(left,258,width,44);
            FlatAppearance.MouseOverBackColor=FlatAppearance.MouseDownBackColor=Color.Transparent;
        }
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.Clear(Color.White);g.SmoothingMode=SmoothingMode.AntiAlias;float s=Height/44f;
            bool hover=Enabled&&ClientRectangle.Contains(PointToClient(MousePosition));
            if(this.DialogResult==DialogResult.Cancel){
                g.ScaleTransform(Width/32f,Height/32f);
                if(hover||Focused)Tile(g,Color.FromArgb(240,241,244),1,1,30,30,15);
                using(var pen=new Pen(Ink,1.5f)){g.DrawLine(pen,11,11,21,21);g.DrawLine(pen,11,21,21,11);}
                return;
            }
            Tile(g,primary?(Enabled?(hover?Color.FromArgb(49,49,52):Ink):Color.Gray):Color.FromArgb(241,242,244),0,0,Width-1,Height-1,11*s);
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using(var font=new Font("Microsoft YaHei UI",(primary?14:13)*DeviceDpi/96f,primary?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center})
                g.DrawString(Text,font,primary?Brushes.White:Brushes.Black,new RectangleF(0,0,Width,Height),fmt);
            if(primary)using(var pen=new Pen(Color.White,1.5f*s)){
                var x=Width-23*s;var y=Height*.5f;
                g.DrawLine(pen,x-13*s,y,x,y);g.DrawLines(pen,new[]{new PointF(x-5*s,y-5*s),new PointF(x,y),new PointF(x-5*s,y+5*s)});
            }
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-6,-6),primary?Color.White:Ink,primary?Ink:Color.White);
        }
    }
    readonly Choice launch=new Choice("安装后启动 Qrow",186){Checked=true};
    readonly Label status=new Label{Left=26,Top=232,Width=356,Height=23,ForeColor=Color.DimGray,BackColor=Color.Transparent};
    readonly Command start=new Command("安装 Qrow",24,360,true);
    readonly Command remove=new Command("卸载",24,94);
    readonly Command cancel=new Command("关闭",362,32){DialogResult=DialogResult.Cancel,Bounds=new Rectangle(362,12,32,32),AccessibleName="关闭"};
    readonly Bitmap logo;
    bool active;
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
        if(e.Button==MouseButtons.Left&&e.Y<ClientSize.Height*0.29){
            ReleaseCapture();SendMessage(Handle,0x00A1,new IntPtr(2),IntPtr.Zero);
        }
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        var g=e.Graphics;var state=g.Save();
        g.ScaleTransform(ClientSize.Width/408f,ClientSize.Height/326f);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.FillRectangle(Brushes.White,0,0,408,326);
        using(var haze=new LinearGradientBrush(new Rectangle(0,0,408,108),Color.FromArgb(243,244,247),Color.White,90f))
            g.FillRectangle(haze,0,0,408,108);
        // Fine contour lines fade into the white body of the window.
        for(int i=0;i<58;i++){
            float t=i/57f;
            using(var pen=new Pen(Color.FromArgb((int)(12+42*Math.Sin(t*Math.PI)),64,69,82),.8f))
                g.DrawBezier(pen,164+115*t,-6,255+8*t,119-35*t,315+50*t,-24+164*t,420,43+43*t);
        }
        using(var right=new LinearGradientBrush(new Rectangle(290,0,72,108),Color.FromArgb(0,255,255,255),Color.White,0f))
            g.FillRectangle(right,290,0,72,108);
        g.FillRectangle(Brushes.White,362,0,46,108);
        using(var fade=new LinearGradientBrush(new Rectangle(0,0,408,108),Color.FromArgb(0,255,255,255),Color.White,90f))
            g.FillRectangle(fade,0,0,408,108);
        if(logo!=null){
            for(int i=1;i<=7;i++)Tile(g,Color.FromArgb(4,45,50,63),28-i,32-i,56+2*i,56+2*i,15+i);
            g.DrawImage(logo,new Rectangle(26,26,60,60));
        }
        Caption(g,"Qrow",Ink,100,22,29,true,"Segoe UI");
        Caption(g,"AI 额度",Color.FromArgb(92,96,105),102,62,13);
        using(var rule=new Pen(Color.FromArgb(234,235,238)))g.DrawLine(rule,28,183,380,183);
        g.Restore(state);
    }
    protected override void Dispose(bool disposing){if(disposing)logo?.Dispose();base.Dispose(disposing);}
    internal Setup(){
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text="Qrow 安装";
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("app.png"))
        using(var image=Image.FromStream(stream))logo=new Bitmap(image);
        SuspendLayout();DoubleBuffered=true;Font=new Font("Microsoft YaHei UI",10);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(408,326);BackColor=Color.White;
        MaximizeBox=false;FormBorderStyle=FormBorderStyle.None;
        Controls.AddRange(new Control[]{pathLabel,change,location,launch,status,remove,cancel,start});
        AcceptButton=start;CancelButton=cancel;cancel.Click+=(s,e)=>Close();
        string recorded=null;
        try{recorded=LocalData.LoadInstallDir(LocalData.Folder);}catch{status.Text="无法读取上次安装位置";}
        var legacy=Path.Combine(Detection.Local,"Programs","AIQuotaWin");
        if(recorded!=null)folder=recorded;
        else if(File.Exists(Path.Combine(legacy,"Qrow.exe")))folder=legacy;
        installed=File.Exists(Path.Combine(folder,"Qrow.exe"));
#if SETUP_PREVIEW
        installed=false;folder=@"D:\Apps\Qrow";
#endif
        location.Text=folder;
        location.TextChanged+=(s,e)=>location.ScrollBars=location.GetLineFromCharIndex(Math.Max(0,location.TextLength-1))>1?ScrollBars.Vertical:ScrollBars.None;
        Shown+=(s,e)=>{location.ScrollBars=location.GetLineFromCharIndex(Math.Max(0,location.TextLength-1))>1?ScrollBars.Vertical:ScrollBars.None;start.Focus();};
        change.Visible=!installed;change.Click+=(s,e)=>SelectFolder();
        remove.Visible=installed;
        if(installed){Text="Qrow 更新";start.Text="更新 Qrow";start.Bounds=new Rectangle(128,258,256,44);launch.Text="更新后启动 Qrow";}
        start.Click+=(s,e)=>Run(false);
        remove.Click+=(s,e)=>{if(MessageBox.Show("卸载 Qrow？保留本机授权和偏好。","Qrow",MessageBoxButtons.YesNo)==DialogResult.Yes)Run(true);};
        FormClosing+=(s,e)=>e.Cancel=active;
        ResumeLayout(true);
    }
    // Use the Windows shell folder picker (FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM).
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
        void BindToHandler(); void GetParent();
        void GetDisplayName(uint kind,[MarshalAs(UnmanagedType.LPWStr)] out string name);
    }
    [ComImport,Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileDialog {
        [PreserveSig]int Show(IntPtr owner);
        void SetFileTypes();void SetFileTypeIndex();void GetFileTypeIndex();void Advise();void Unadvise();
        void SetOptions(uint value);void GetOptions(out uint value);
        void SetDefaultFolder();void SetFolder();void GetFolder();void GetCurrentSelection();
        void SetFileName();void GetFileName();void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);void SetFileNameLabel();
        void GetResult(out IShellItem result);
    }
    static string PickParent(IntPtr owner,bool verifyOnly=false){
        var dialog=(IFileDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")));
        try{
            dialog.GetOptions(out uint flags);dialog.SetOptions(flags|0x60u|0x800u|0x02000000u);
            dialog.SetTitle("选择安装位置");dialog.SetOkButtonLabel("选择文件夹");
            if(verifyOnly){dialog.GetOptions(out uint options);if((options&0x60)!=0x60)throw new IOException();return null;}
            int hr=dialog.Show(owner);
            if(hr==unchecked((int)0x800704C7))return null;
            Marshal.ThrowExceptionForHR(hr);
            dialog.GetResult(out var item);
            try{item.GetDisplayName(0x80058000u,out string name);return name;}
            finally{Marshal.FinalReleaseComObject(item);}
        }finally{Marshal.FinalReleaseComObject(dialog);}
    }
    static string Destination(string parent){
        ValidateFolder(parent);
        var root=new DirectoryInfo(parent);
        var target=String.Equals(root.Name,"Qrow",StringComparison.OrdinalIgnoreCase)?root.FullName:Path.Combine(root.FullName,"Qrow");
        ValidateFolder(target);
        if(target.Length>200||File.Exists(target))throw new IOException();
        if(Directory.Exists(target)&&Directory.EnumerateFileSystemEntries(target).Any())throw new InvalidOperationException();
        return target;
    }
    void SelectFolder(){
        if(active||installed)return;
        try{
            var parent=PickParent(Handle);
            if(parent==null)return;
            folder=Destination(parent);location.Text=folder;status.Text="";
        }catch(InvalidOperationException){status.Text="Qrow 文件夹非空，请更换位置";}
        catch{status.Text="请选择可写的本地文件夹";}
    }
    static void ValidateFolder(string path){
        LocalData.Validate(path);
        string full=Path.GetFullPath(path);
        for(DirectoryInfo d=new DirectoryInfo(full);d!=null;d=d.Parent)
            if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("不支持重定向安装目录");
    }
    // Use the Unicode shell interface even on Windows installations with a non-Chinese code page.
    [ComImport,Guid("000214F9-0000-0000-C000-000000000046"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellLinkW {
        void GetPath([Out,MarshalAs(UnmanagedType.LPWStr)] System.Text.StringBuilder path,int length,IntPtr data,uint flags);
        void GetIDList();void SetIDList();void GetDescription();
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
        void GetWorkingDirectory();
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);
        void GetArguments();void SetArguments();void GetHotkey();void SetHotkey();
        void GetShowCmd();void SetShowCmd();void GetIconLocation();void SetIconLocation();
        void SetRelativePath();void Resolve();
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
    }
    static void Shortcut(string target,string shortcut,bool remove){
        var item=(IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
        try{
            var file=(System.Runtime.InteropServices.ComTypes.IPersistFile)item;
            string path=Path.Combine(target,"Qrow.exe");
            if(remove){
                file.Load(shortcut,0);
                var actual=new System.Text.StringBuilder(32768);
                item.GetPath(actual,actual.Capacity,IntPtr.Zero,4);
                if(String.Equals(actual.ToString(),path,StringComparison.OrdinalIgnoreCase))File.Delete(shortcut);
            }else{
                item.SetPath(path);item.SetWorkingDirectory(target);item.SetDescription("Qrow · AI 额度");
                file.Save(shortcut,true);
            }
        }finally{Marshal.FinalReleaseComObject(item);}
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
        Shortcut(target,shortcut,false);
    }
    static void Uninstall(string target,string shortcut){
        ValidateFolder(target);
        if(File.Exists(shortcut))Shortcut(target,shortcut,true);
        using(var zip=new ZipArchive(Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip"),ZipArchiveMode.Read))
            foreach(var entry in zip.Entries)if(entry.FullName==entry.Name)File.Delete(Path.Combine(target,entry.Name));
        if(Directory.Exists(target)&&!Directory.EnumerateFileSystemEntries(target).Any())Directory.Delete(target);
    }
    void Run(bool deleting){
        if(active)return;
        if(System.Threading.Mutex.TryOpenExisting(@"Local\AIQuotaWin",out var gate)){
            gate.Dispose();status.Text="请从托盘退出 Qrow，再重试。";return;
        }
        active=true;change.Enabled=start.Enabled=remove.Enabled=launch.Enabled=cancel.Enabled=false;
        try{
            if(deleting){status.Text="正在卸载…";Uninstall(folder,link);LocalData.SaveInstallDir(LocalData.Folder,null);MessageBox.Show("卸载完成。");}
            else{
                status.Text="正在安装…";
                if(!installed)Destination(folder);
                Install(folder,link);
                LocalData.SaveInstallDir(LocalData.Folder,folder);
                if(launch.Checked)Process.Start(Path.Combine(folder,"Qrow.exe"));else MessageBox.Show("安装完成。");
            }
            active=false;Close();
        }catch(Exception e){
            status.Text=e is InvalidOperationException?"Qrow 文件夹非空，请更换位置":e is UnauthorizedAccessException?"该目录不可写，请更换位置":"操作失败（"+e.GetType().Name+"）";
            active=false;change.Enabled=start.Enabled=remove.Enabled=launch.Enabled=cancel.Enabled=true;
        }
    }
    [DllImport("user32.dll",EntryPoint="SetProcessDpiAwarenessContext")] static extern bool HostDpi(IntPtr context);
    [STAThread] static int Main(string[] args){
        HostDpi(new IntPtr(-4));LocalData.Sanitize();
        if(args.Contains("--self-test")){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"install-check-"+Guid.NewGuid().ToString("N"));
            string parent=Path.Combine(root,"应用 目录"),temp=Destination(parent),lnk=Path.Combine(root,"Qrow.lnk"),store=Path.Combine(root,"Private");
            try{
                PickParent(IntPtr.Zero,true);
                if(temp!=Path.Combine(parent,"Qrow")||Destination(temp)!=temp)return 9;
                Install(temp,lnk);
                LocalData.SaveInstallDir(store,temp);
                if(LocalData.LoadInstallDir(store)!=temp)return 10;
                try{Destination(temp);return 11;}catch(InvalidOperationException){}
                if(!File.Exists(lnk)||!File.Exists(Path.Combine(temp,"Qrow.exe")))return 2;
                Install(temp,lnk);
                File.WriteAllText(Path.Combine(temp,"keep.txt"),"fixture");
                Uninstall(temp,lnk);
                if(File.Exists(lnk)||!File.Exists(Path.Combine(temp,"keep.txt"))||Directory.GetFiles(temp,"*",SearchOption.AllDirectories).Length!=1)return 3;
                File.Delete(Path.Combine(temp,"keep.txt"));Directory.Delete(temp);Directory.Delete(parent);
                if(LocalData.LoadInstallDir(store)!=null)return 12;
                LocalData.SaveInstallDir(store,null);Directory.Delete(store);Directory.Delete(root);
                return 0;
            }catch(Exception e){File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"install-error.txt"),"0x"+e.HResult.ToString("X8")+" "+e.ToString());return 1;}
        }
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
#if SETUP_PREVIEW
        using(var form=new Setup()){
            form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;
            form.Location=new Point(-10000,-10000);form.Show();form.Update();
            if(form.FormBorderStyle!=FormBorderStyle.None||form.Controls.OfType<Choice>().Count()!=1)return 7;
            // Exercise real child-window repaint order and reused back buffers.
            for(int i=0;i<24;i++){
                form.launch.Checked=!form.launch.Checked;
                form.start.Refresh();form.change.Refresh();form.launch.Refresh();form.cancel.Refresh();
                form.Invalidate(true);form.Update();Application.DoEvents();
            }
            if(!form.launch.Checked||form.start.Bounds.IntersectsWith(form.launch.Bounds))return 8;
            Console.WriteLine("Setup repaint PASS: 24 toggle cycles");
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
