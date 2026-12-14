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
using System.Collections.Generic;
using System.Globalization;
using System.Security.Principal;
using System.Security.Cryptography;
using System.Threading;

namespace Quota {
internal sealed class Setup:Form {
    string folder=Path.Combine(Detection.Local,"Programs","Qrow");
    bool installed;
    readonly Label pathLabel=new Label{Text=Locale.T("安装位置"),Bounds=new Rectangle(26,105,200,26),ForeColor=Ink};
    readonly TextBox location=new TextBox{ReadOnly=true,Multiline=true,BorderStyle=BorderStyle.None,BackColor=Color.White,ForeColor=Color.FromArgb(74,78,89),Font=new Font("Segoe UI",10),Bounds=new Rectangle(28,138,352,42),AccessibleName=Locale.T("安装位置"),TabStop=true};
    readonly Command change=new Command(Locale.T("更改"),298,86){Bounds=new Rectangle(298,99,86,31)};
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
    static string UiFont {
        get{
            switch(Locale.Code){
                case "ja":return "Yu Gothic UI";
                case "ko":return "Malgun Gothic";
                case "zh-Hant":return "Microsoft JhengHei UI";
                case "zh-Hans":return "Microsoft YaHei UI";
                default:return "Segoe UI";
            }
        }
    }
    static void Caption(Graphics g,string text,Color color,float x,float y,float size,bool bold=false,string family=null){
        using(var font=new Font(family??UiFont,size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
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
            BackColor=Color.White;Bounds=new Rectangle(left,304,width,44);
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
            using(var font=new Font(UiFont,(primary?14:13)*DeviceDpi/96f,primary?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
            using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap})
                g.DrawString(Text,font,primary?Brushes.White:Brushes.Black,new RectangleF(0,0,Width,Height),fmt);
            if(primary)using(var pen=new Pen(Color.White,1.5f*s)){
                var x=Width-23*s;var y=Height*.5f;
                g.DrawLine(pen,x-13*s,y,x,y);g.DrawLines(pen,new[]{new PointF(x-5*s,y-5*s),new PointF(x,y),new PointF(x-5*s,y+5*s)});
            }
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-6,-6),primary?Color.White:Ink,primary?Ink:Color.White);
        }
    }
    readonly Choice desktop=new Choice(Locale.T("创建桌面快捷方式"),186){Checked=true};
    readonly Choice launch=new Choice(Locale.T("安装后启动 Qrow"),232){Checked=true};
    readonly Label status=new Label{Left=26,Top=278,Width=356,Height=23,AutoEllipsis=true,ForeColor=Color.DimGray,BackColor=Color.Transparent};
    readonly Command start=new Command(Locale.T("安装 Qrow"),24,360,true);
    readonly Command remove=new Command(Locale.T("卸载"),24,128);
    readonly Command cancel=new Command(Locale.T("关闭"),362,32){DialogResult=DialogResult.Cancel,Bounds=new Rectangle(362,12,32,32),AccessibleName=Locale.T("关闭")};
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
        if(e.Button==MouseButtons.Left&&e.Y<ClientSize.Height*0.25){
            ReleaseCapture();SendMessage(Handle,0x00A1,new IntPtr(2),IntPtr.Zero);
        }
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        var g=e.Graphics;var state=g.Save();
        g.ScaleTransform(ClientSize.Width/408f,ClientSize.Height/372f);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.FillRectangle(Brushes.White,0,0,408,372);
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
        Caption(g,Locale.T("AI 额度"),Color.FromArgb(92,96,105),102,62,13);
        using(var rule=new Pen(Color.FromArgb(234,235,238)))g.DrawLine(rule,28,183,380,183);
        g.Restore(state);
    }
    protected override void Dispose(bool disposing){if(disposing)logo?.Dispose();base.Dispose(disposing);}
    internal Setup(){
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);Text=Locale.T("Qrow 安装");
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("app.png"))
        using(var image=Image.FromStream(stream))logo=new Bitmap(image);
        SuspendLayout();DoubleBuffered=true;Font=new Font(UiFont,10);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(408,372);BackColor=Color.White;
        MaximizeBox=false;FormBorderStyle=FormBorderStyle.None;
        Controls.AddRange(new Control[]{pathLabel,change,location,desktop,launch,status,remove,cancel,start});
        AcceptButton=start;CancelButton=cancel;cancel.Click+=(s,e)=>Close();
#if SETUP_PREVIEW
        installed=false;folder=@"D:\Apps\Qrow";
#else
        string recorded=null;
        try{recorded=LocalData.LoadInstallDir(LocalData.Folder);}catch{status.Text=Locale.T("无法读取上次安装位置");}
        var legacy=Path.Combine(Detection.Local,"Programs","AIQuotaWin");
        if(recorded!=null)folder=recorded;
        else if(File.Exists(Path.Combine(legacy,"Qrow.exe")))folder=legacy;
        installed=File.Exists(Path.Combine(folder,"Qrow.exe"));
#endif
        location.Text=folder;
        location.TextChanged+=(s,e)=>location.ScrollBars=location.GetLineFromCharIndex(Math.Max(0,location.TextLength-1))>1?ScrollBars.Vertical:ScrollBars.None;
        Shown+=(s,e)=>{location.ScrollBars=location.GetLineFromCharIndex(Math.Max(0,location.TextLength-1))>1?ScrollBars.Vertical:ScrollBars.None;start.Focus();};
        change.Visible=!installed;change.Click+=(s,e)=>SelectFolder();
        remove.Visible=installed;
        if(installed){Text=Locale.T("Qrow 更新");start.Text=Locale.T("更新 Qrow");start.Bounds=new Rectangle(162,304,222,44);launch.Text=Locale.T("更新后启动 Qrow");}
        start.Click+=(s,e)=>Run(false);
        remove.Click+=(s,e)=>{if(MessageBox.Show(Locale.T("卸载 Qrow？保留本机授权和偏好。"),"Qrow",MessageBoxButtons.YesNo)==DialogResult.Yes)Run(true);};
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
            dialog.SetTitle(Locale.T("选择安装位置"));dialog.SetOkButtonLabel(Locale.T("选择文件夹"));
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
        }catch(InvalidOperationException){status.Text=Locale.T("Qrow 文件夹非空，请更换位置");}
        catch{status.Text=Locale.T("请选择可写的本地文件夹");}
    }
    static void ValidateFolder(string path){
        LocalData.Validate(path);
        string full=Path.GetFullPath(path);
        for(DirectoryInfo d=new DirectoryInfo(full);d!=null;d=d.Parent)
            if(d.Exists&&(d.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException(Locale.T("不支持重定向安装目录"));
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
    static string UserLink(Environment.SpecialFolder folder){
        try{
            var dir=Environment.GetFolderPath(folder,Environment.SpecialFolderOption.DoNotVerify);
            return String.IsNullOrEmpty(dir)?null:Path.Combine(dir,"Qrow.lnk");
        }catch{return null;}
    }
    // Keep unknown links and user-customized icons/arguments intact. Never use
    // Resolve: the raw target is sufficient and resolution could raise shell UI.
    static bool Shortcut(string target,string shortcut,bool wanted){
        if(String.IsNullOrEmpty(shortcut))return !wanted;
        IShellLinkW item=null;
        try{
            LocalData.Validate(shortcut);
            bool exists=File.Exists(shortcut);
            if(!exists&&!wanted)return true;
            item=(IShellLinkW)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046")));
            var file=(System.Runtime.InteropServices.ComTypes.IPersistFile)item;
            string path=Path.Combine(target,"Qrow.exe");
            if(exists){
                file.Load(shortcut,0);
                var actual=new System.Text.StringBuilder(32768);
                item.GetPath(actual,actual.Capacity,IntPtr.Zero,4);
                if(!String.Equals(actual.ToString(),path,StringComparison.OrdinalIgnoreCase))return !wanted;
                if(!wanted)File.Delete(shortcut);
            }else{
                item.SetPath(path);item.SetWorkingDirectory(target);item.SetDescription("Qrow · "+Locale.T("AI 额度"));
                // Atomic, non-replacing publish if a same-name link appears during installation.
                string temp=Path.Combine(Path.GetDirectoryName(shortcut),"Qrow-"+Guid.NewGuid().ToString("N")+".lnk");
                file.Save(temp,true);
                try{File.Move(temp,shortcut);}
                catch{File.Delete(temp);throw;}
            }
            return true;
        }catch{return false;}
        finally{if(item!=null)Marshal.FinalReleaseComObject(item);}
    }
    static string Shortcuts(string target,string menu,string desk,bool installed,bool createDesktop){
        bool menuOk=Shortcut(target,menu,installed);
        bool deskOk=Shortcut(target,desk,installed&&createDesktop);
        if(menuOk&&deskOk)return "";
        string warning=menuOk?Locale.T("桌面快捷方式未更改。"):deskOk?Locale.T("开始菜单快捷方式未更改。"):Locale.T("桌面和开始菜单快捷方式未更改。");
        return Environment.NewLine+warning+Environment.NewLine+Locale.T("请检查写入权限或同名文件。");
    }
    sealed class RestoreFailure:IOException {
        internal RestoreFailure(string stage,Exception reason):base(Locale.T("请重新运行安装程序修复。备份位置")+Environment.NewLine+stage,reason){}
    }
    static byte[] Digest(Stream stream){
        using(stream)using(var hash=SHA256.Create())return hash.ComputeHash(stream);
    }
    static string PayloadName(ZipArchiveEntry entry){
        string name=entry.Name;
        if(name==""||name!=entry.FullName||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0||
           name.TrimEnd(' ','.')!=name)throw new InvalidDataException();
        return name;
    }
    // Stage on the same volume. The old host may still be running until
    // beforePublish has acknowledged the handoff. Publish Qrow.exe last.
    static bool InstallPayload(string target,Func<bool> beforePublish,Action finish){
        ValidateFolder(target);
        bool created=!Directory.Exists(target),committed=false,restored=true;
        string stage=Path.Combine(target,".qr-"+Path.GetRandomFileName());
        var files=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);
        var changes=new Stack<Tuple<string,string>>();
        var cleanup=new List<string>();
        if(Directory.Exists(stage))throw new IOException();
        try{
            Directory.CreateDirectory(stage);
            ValidateFolder(stage);
            using(var zip=new ZipArchive(UpdatePayload(),ZipArchiveMode.Read)){
                foreach(var e in zip.Entries){
                    string name=PayloadName(e);
                    if(files.ContainsKey(name))throw new InvalidDataException();
                    LocalData.Validate(Path.Combine(target,name));
                    string file=Path.Combine(stage,name);
                    cleanup.Add(file);
                    e.ExtractToFile(file,false);
                    var expected=Digest(e.Open());
                    if(!expected.SequenceEqual(Digest(File.OpenRead(file))))throw new InvalidDataException();
                    files.Add(name,expected);
                }
            }
            if(!files.ContainsKey("Qrow.exe"))throw new InvalidDataException();
            if(beforePublish!=null&&!beforePublish())return false;
            foreach(string name in files.Keys.OrderBy(n=>String.Equals(n,"Qrow.exe",StringComparison.OrdinalIgnoreCase))){
                string dest=Path.Combine(target,name),source=Path.Combine(stage,name);
                LocalData.Validate(source);LocalData.Validate(dest);
                if(File.Exists(dest)){
                    string backup=Path.Combine(stage,Path.GetRandomFileName());
                    // A failed ReplaceFile can already have moved the original.
                    try{ReplaceFile(source,dest,backup);}
                    catch{
                        if(File.Exists(backup))changes.Push(Tuple.Create(dest,backup));
                        throw;
                    }
                    changes.Push(Tuple.Create(dest,backup));cleanup.Add(backup);
                }else{
                    File.Move(source,dest);
                    changes.Push(Tuple.Create(dest,(string)null));
                }
#if SETUP_UPDATE_TEST
                if(name==interruptAfter)throw new IOException("Simulated interruption");
#endif
            }
#if SETUP_UPDATE_TEST
            if(corruptWrite)File.AppendAllText(Path.Combine(target,MockDll),"unexpected bytes");
#endif
            foreach(var file in files){
                string dest=Path.Combine(target,file.Key);
                LocalData.Validate(dest);
                if(!file.Value.SequenceEqual(Digest(File.OpenRead(dest))))throw new InvalidDataException();
            }
            // The manual installer commits the atomic per-user record here.
            // In-app updates keep the existing record and relaunch instead.
            finish();
            committed=true;
            return true;
        }catch(Exception error){
            foreach(var change in changes){
                try{
                    LocalData.Validate(change.Item1);
                    if(change.Item2==null)File.Delete(change.Item1);
                    else if(File.Exists(change.Item1))ReplaceFile(change.Item2,change.Item1,null);
                    else File.Move(change.Item2,change.Item1);
                }catch{restored=false;}
            }
            if(!restored)throw new RestoreFailure(stage,error);
            throw;
        }finally{
            if(restored){
                foreach(string file in cleanup)try{File.Delete(file);}catch{}
                try{Directory.Delete(stage);}catch{}
                if(created&&!committed)try{Directory.Delete(target);}catch{}
            }
        }
    }
    static string Install(string target,string menu,string desk,bool createDesktop,string store){
        var record=PrepareMembership(target,store);
        InstallPayload(target,null,()=>{record();LocalData.SaveInstallDir(store,target);});
        // Optional shell integrations are best-effort, only after commit.
        return Shortcuts(target,menu,desk,true,createDesktop);
    }
    static Action PrepareMembership(string target,string store){
#if QROW_OFFICIAL && !SETUP_UPDATE_TEST
        if(store==LocalData.Folder&&LocalData.ReadRecord(store,"first-install")==""){
            bool legacy=Membership.Legacy(store,target);
            var machine=legacy?Membership.ReadMachine():"";
            return ()=>Membership.RecordInstall(store,legacy,machine,Readers.Now);
        }
#endif
        return ()=>{};
    }
    static string Uninstall(string target,string menu,string desk){
        return UninstallPayload(target,menu,desk,null);
    }
    // Move only files named in the embedded payload. Keep both the shell
    // links and the installation record until every move has succeeded.
    static string UninstallPayload(string target,string menu,string desk,string store){
        ValidateFolder(target);
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using(var zip=new ZipArchive(UpdatePayload(),ZipArchiveMode.Read))
            foreach(var entry in zip.Entries)if(!names.Add(PayloadName(entry)))throw new InvalidDataException();
        string executable=Path.Combine(target,"Qrow.exe");
        LocalData.Validate(executable);
        if(!names.Contains("Qrow.exe")||!File.Exists(executable))throw new InvalidDataException();
        bool registered=false;
        if(store!=null){
            string record=Path.Combine(store,"install-dir.dat");
            LocalData.Validate(record);
            registered=File.Exists(record);
            if(registered&&!String.Equals(LocalData.LoadInstallDir(store),target,StringComparison.OrdinalIgnoreCase))
                throw new IOException();
        }
        string stage=Path.Combine(target,".qr-"+Path.GetRandomFileName());
        if(Directory.Exists(stage))throw new IOException();
        var moved=new Stack<string>();
        Directory.CreateDirectory(stage);
        try{
            ValidateFolder(stage);
            foreach(string name in names.OrderBy(n=>String.Equals(n,"Qrow.exe",StringComparison.OrdinalIgnoreCase))){
                string source=Path.Combine(target,name);
                LocalData.Validate(source);
                FileAttributes attributes;
                try{attributes=File.GetAttributes(source);}catch(FileNotFoundException){continue;}
                if((attributes&(FileAttributes.Directory|FileAttributes.ReadOnly))!=0)throw new UnauthorizedAccessException();
                // A shared-delete handle can allow rename while preventing
                // subsequent cleanup. Refuse a busy file before moving it.
                using(File.Open(source,FileMode.Open,FileAccess.Read,FileShare.None)){}
                File.Move(source,Path.Combine(stage,name));
                moved.Push(name);
#if SETUP_UPDATE_TEST
                if(name==interruptAfter)throw new IOException("Simulated interruption");
#endif
            }
            if(registered)LocalData.SaveInstallDir(store,null);
        }catch(Exception error){
            bool restored=true;
            foreach(string name in moved){
                try{
                    string backup=Path.Combine(stage,name);
                    LocalData.Validate(backup);
                    File.Move(backup,Path.Combine(target,name));
                }catch{restored=false;}
            }
            if(!restored)throw new RestoreFailure(stage,error);
            try{Directory.Delete(stage);}catch{}
            throw;
        }
        string warning=Shortcuts(target,menu,desk,false,false);
        // After commit, a new external lock must not turn an otherwise
        // complete uninstall into a retry against an absent executable.
        foreach(string name in moved){
            try{
                string file=Path.Combine(stage,name);
                LocalData.Validate(file);
                File.Delete(file);
            }catch{}
        }
        try{Directory.Delete(stage);}
        catch{return warning+Environment.NewLine+Locale.T("部分临时文件未清理。")+Environment.NewLine+stage;}
        try{if(!Directory.EnumerateFileSystemEntries(target).Any())Directory.Delete(target);}catch{}
        return warning;
    }
    void Run(bool deleting){
        if(active)return;
        if(System.Threading.Mutex.TryOpenExisting(@"Local\AIQuotaWin",out var gate)){
            gate.Dispose();status.Text=Locale.T("请从托盘退出 Qrow，再重试。");return;
        }
        active=true;change.Enabled=start.Enabled=remove.Enabled=desktop.Enabled=launch.Enabled=cancel.Enabled=false;
        try{
            string menu=UserLink(Environment.SpecialFolder.Programs),desk=UserLink(Environment.SpecialFolder.DesktopDirectory);
            if(deleting){
                status.Text=Locale.T("正在卸载…");
                string warning=UninstallPayload(folder,menu,desk,LocalData.Folder);
                MessageBox.Show(this,Locale.T("卸载完成。")+warning,"Qrow");
            }
            else{
                status.Text=installed?Locale.T("正在更新…"):Locale.T("正在安装…");
                if(!installed)Destination(folder);
                string warning=Install(folder,menu,desk,desktop.Checked,LocalData.Folder);
                string done=installed?Locale.T("更新完成。"):Locale.T("安装完成。");
                if(!launch.Checked||warning!="")MessageBox.Show(this,done+warning,"Qrow");
                if(launch.Checked)try{Process.Start(Path.Combine(folder,"Qrow.exe"));}
                    catch{MessageBox.Show(this,done+Environment.NewLine+Locale.T("请手动启动 Qrow。"),"Qrow");}
            }
            active=false;Close();
        }catch(Exception e){
            if(e is RestoreFailure)MessageBox.Show(this,e.Message,"Qrow",MessageBoxButtons.OK,MessageBoxIcon.Warning);
            status.Text=e is InvalidOperationException?Locale.T("Qrow 文件夹非空，请更换位置"):e is UnauthorizedAccessException?Locale.T("该目录不可写，请更换位置"):String.Format(Locale.T("操作失败（{0}）"),e.GetType().Name);
            active=false;change.Enabled=start.Enabled=remove.Enabled=desktop.Enabled=launch.Enabled=cancel.Enabled=true;
        }
    }
    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool OpenProcessToken(IntPtr process,uint access,out IntPtr token);
    [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
    static bool SameUser(Process old){
        if(!OpenProcessToken(old.Handle,8,out var token))return false; // TOKEN_QUERY
        try{
            using(var identity=new WindowsIdentity(token))
            using(var current=WindowsIdentity.GetCurrent())return current.User.Equals(identity.User);
        }finally{CloseHandle(token);}
    }
    static string ReadyEvent(int pid,long time)=>@"Local\Qrow_UpdateReady_"+pid.ToString(CultureInfo.InvariantCulture)+"_"+time.ToString(CultureInfo.InvariantCulture);
    static void StartInstalled(string target){
        using(var process=Process.Start(new ProcessStartInfo(Path.Combine(target,"Qrow.exe")){
            WorkingDirectory=target,UseShellExecute=false,CreateNoWindow=true
        })){
            if(process==null)throw new IOException();
#if SETUP_UPDATE_TEST
            if(!process.WaitForExit(5000)||process.ExitCode!=0)throw new IOException();
#endif
        }
    }
    static void ReplaceFile(string source,string destination,string backup){
        // WebView child processes can briefly retain a DLL after the host exits.
        for(int retry=0;;retry++){
            try{File.Replace(source,destination,backup);return;}
            catch(IOException e)when(retry<15&&((e.HResult&65535)==32||(e.HResult&65535)==33)){Thread.Sleep(150);}
        }
    }
    // No directory is accepted from the command line. The running process,
    // protected per-user record and existing executable must all agree.
    static int UpdateFrom(string[] args){
        if(args.Length!=3||!int.TryParse(args[1],NumberStyles.None,CultureInfo.InvariantCulture,out int pid)||pid<=0||
           !long.TryParse(args[2],NumberStyles.None,CultureInfo.InvariantCulture,out long time)||time<=0)return 31;
        string target=null;
        bool stopped=false;
        try{
#if SETUP_UPDATE_TEST
            string testRoot=AppDomain.CurrentDomain.BaseDirectory;
            target=LocalData.LoadInstallDir(Path.Combine(testRoot,"Private"));
            if(target!=Path.Combine(testRoot,"模拟安装","Qrow"))return 32;
#else
            target=LocalData.LoadInstallDir(LocalData.Folder)??Path.Combine(Detection.Local,"Programs","Qrow");
#endif
            ValidateFolder(target);
            string exe=Path.Combine(target,"Qrow.exe");
            LocalData.Validate(exe);
            if(!File.Exists(exe))return 32;
            using(var old=Process.GetProcessById(pid)){
                if(old.StartTime.ToUniversalTime().ToFileTimeUtc()!=time||!SameUser(old)||
                   !String.Equals(old.MainModule.FileName,exe,StringComparison.OrdinalIgnoreCase))return 33;
                using(var ready=EventWaitHandle.OpenExisting(ReadyEvent(pid,time))){
                    var record=PrepareMembership(target,LocalData.Folder);
                    bool done=InstallPayload(target,()=>{
                        if(old.HasExited||!ready.Set()||!old.WaitForExit(30000))return false;
                        stopped=true;
                        return true;
                    },()=>{
#if SETUP_UPDATE_TEST
                        if(File.Exists(Path.Combine(testRoot,"fail")))throw new IOException();
#endif
                        record();StartInstalled(target);
                    });
                    return done?0:35;
                }
            }
        }catch(Exception error){
            if(!stopped)return 36;
            bool resumed=false;
            if(!(error is RestoreFailure))try{StartInstalled(target);resumed=true;}catch{}
#if !SETUP_UPDATE_TEST
            string hint=resumed?Locale.T("已重新启动原版本。"):error is RestoreFailure?error.Message:Locale.T("已恢复原版本，请手动启动 Qrow。");
            MessageBox.Show(Locale.T("Qrow 更新失败。")+Environment.NewLine+hint,"Qrow",MessageBoxButtons.OK,MessageBoxIcon.Warning);
#endif
            return resumed?37:38;
        }
    }
    static Stream UpdatePayload(){
#if SETUP_UPDATE_TEST
        return TestPayload();
#else
        return Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip");
#endif
    }
#if SETUP_UPDATE_TEST
    // Standalone build under build/checks. The same test binary plays the
    // installer, mock old and restarted app. No real profile paths or UI.
    const string MockDll="Microsoft.Web.WebView2.Core.dll";
    static string interruptAfter;
    static bool corruptWrite;
    static Stream TestPayload(){
        var data=new MemoryStream();
        using(var zip=new ZipArchive(data,ZipArchiveMode.Create,true)){
            zip.CreateEntryFromFile(Application.ExecutablePath,"Qrow.exe");
            using(var w=new StreamWriter(zip.CreateEntry("version.txt").Open()))w.Write("new");
            using(var w=new StreamWriter(zip.CreateEntry("added.txt").Open()))w.Write("new file");
            using(var w=new StreamWriter(zip.CreateEntry(MockDll).Open()))w.Write("new dll");
        }
        data.Position=0;return data;
    }
    static Process TestProcess(string file,string args){
        return Process.Start(new ProcessStartInfo(file,args){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
    }
    static string[] Snapshot(string root){
        return Directory.GetFiles(root,"*",SearchOption.AllDirectories).OrderBy(f=>f,StringComparer.Ordinal)
            .Select(f=>f+" "+BitConverter.ToString(Digest(File.OpenRead(f)))).ToArray();
    }
    static void TestManualInstall(string root){
        string store=Path.Combine(root,"Private"),target=Path.Combine(root,"Qrow");
        string desk=Path.Combine(root,"桌面.lnk"),menu=Path.Combine(root,"菜单.lnk");
        string exe=Path.Combine(target,"Qrow.exe"),dll=Path.Combine(target,MockDll);
        string record=Path.Combine(store,"install-dir.dat");
        Directory.CreateDirectory(target);
        File.WriteAllText(exe,"old exe");
        File.WriteAllText(dll,"old dll");
        File.WriteAllText(Path.Combine(target,"version.txt"),"old");
        File.WriteAllText(Path.Combine(target,"keep.txt"),"keep");
        LocalData.SaveInstallDir(store,target);
        if(!Shortcut(target,menu,true)||!Shortcut(target,desk,true))throw new Exception("Shortcut fixture failed");
        var expected=Snapshot(root);
        foreach(string test in new[]{"locked DLL","interrupted write","corrupt write","locked record","new installation"}){
            bool fresh=test=="new installation",failed=false;
            var destination=fresh?Path.Combine(root,"fresh"):target;
            string locked=test=="locked DLL"?dll:(fresh||test=="locked record")?record:null;
            try{
                interruptAfter=test=="interrupted write"?"added.txt":null;
                corruptWrite=test=="corrupt write";
                using(var hold=locked==null?null:File.Open(locked,FileMode.Open,FileAccess.Read,FileShare.None))
                    Install(destination,menu,desk,false,store);
            }catch(RestoreFailure){throw;}
            catch(InvalidDataException)when(corruptWrite){failed=true;}
            catch(IOException ex)when(!corruptWrite){failed=interruptAfter==null||ex.Message=="Simulated interruption";}
            catch(UnauthorizedAccessException)when(locked!=null){failed=true;}
            finally{interruptAfter=null;corruptWrite=false;}
            if(!failed||!expected.SequenceEqual(Snapshot(root))||LocalData.LoadInstallDir(store)!=target||
               Directory.GetDirectories(target).Length!=0||(fresh&&Directory.Exists(destination)))
                throw new Exception("Manual rollback failed: "+test);
        }
        if(Install(target,menu,desk,false,store)!=""||File.Exists(desk)||!File.Exists(menu)||
           !Digest(File.OpenRead(exe)).SequenceEqual(Digest(File.OpenRead(Application.ExecutablePath)))||
           File.ReadAllText(dll)!="new dll"||File.ReadAllText(Path.Combine(target,"keep.txt"))!="keep"||
           LocalData.LoadInstallDir(store)!=target||Directory.GetDirectories(target).Length!=0)
            throw new Exception("Manual retry failed");
        Console.WriteLine("Manual install PASS: locked DLL, interrupted write, corrupt write, locked record, new install, hashes, shortcuts, retry");
        if(!Shortcut(target,desk,true))throw new Exception("Uninstall shortcut fixture failed");
        var privateFile=Path.Combine(store,"keep.dat");
        File.WriteAllText(privateFile,"private fixture");
        expected=Snapshot(root);
        foreach(string test in new[]{"locked DLL","locked exe","locked record","interrupted uninstall"}){
            bool failed=false;
            string locked=test=="locked DLL"?dll:test=="locked exe"?exe:test=="locked record"?record:null;
            try{
                interruptAfter=locked==null?"Qrow.exe":null;
                // Allow reading the record so the failure occurs when committing
                // its deletion, after all application files have been moved.
                using(var hold=locked==null?null:File.Open(locked,FileMode.Open,FileAccess.Read,locked==record?FileShare.Read:FileShare.None))
                    UninstallPayload(target,menu,desk,store);
            }catch(RestoreFailure){throw;}
            catch(IOException ex){failed=locked!=null||ex.Message=="Simulated interruption";}
            catch(UnauthorizedAccessException)when(locked!=null){failed=true;}
            finally{interruptAfter=null;}
            if(!failed||!expected.SequenceEqual(Snapshot(root))||LocalData.LoadInstallDir(store)!=target||
               Directory.GetDirectories(target).Length!=0)throw new Exception("Uninstall rollback failed: "+test);
        }
        if(UninstallPayload(target,menu,desk,store)!=""||File.Exists(menu)||File.Exists(desk)||File.Exists(record)||
           File.ReadAllText(privateFile)!="private fixture"||File.ReadAllText(Path.Combine(target,"keep.txt"))!="keep"||
           Directory.GetFileSystemEntries(target).Length!=1)throw new Exception("Uninstall retry failed");
        File.Delete(privateFile);File.Delete(Path.Combine(target,"keep.txt"));
        Directory.Delete(store);Directory.Delete(target);Directory.Delete(root);
        Console.WriteLine("Uninstall PASS: locked DLL, EXE and record, interrupted uninstall, hashes, links, private data, retry");
    }
    static int TestUpdate(string[] args){
        string root=AppDomain.CurrentDomain.BaseDirectory;
        if(root.IndexOf(@"\build\checks\",StringComparison.OrdinalIgnoreCase)<0)return 50;
        if(Path.GetFileName(Application.ExecutablePath)=="Qrow.exe"){
            if(args.Contains("--mock-old")){Console.ReadLine();return 0;}
            File.WriteAllText(Path.Combine(root,"restarted.txt"),File.ReadAllText(Path.Combine(root,"version.txt")));
            return 0;
        }
        if(args.Length>0&&args[0]=="--update-from")return UpdateFrom(args);
        if(args.Length!=1||args[0]!="--test-update")return 51;
        root=Path.Combine(root,"模拟更新-"+Guid.NewGuid().ToString("N"));
        TestManualInstall(Path.Combine(root,"手动安装"));
        string store=Path.Combine(root,"Private"),target=Path.Combine(root,"模拟安装","Qrow");
        string setup=Path.Combine(root,"Setup.exe"),exe=Path.Combine(target,"Qrow.exe");
        string version=Path.Combine(target,"version.txt"),added=Path.Combine(target,"added.txt");
        string started=Path.Combine(target,"restarted.txt"),failure=Path.Combine(root,"fail");
        string desk=Path.Combine(root,"桌面.lnk");
        Directory.CreateDirectory(target);
        File.Copy(Application.ExecutablePath,setup);
        File.Copy(Application.ExecutablePath,exe);
        File.WriteAllText(version,"old");
        LocalData.SaveInstallDir(store,target);
        if(!Shortcut(target,desk,true))return 52;
        var link=File.ReadAllBytes(desk);
        foreach(bool fail in new[]{true,false}){
            if(fail)File.WriteAllText(failure,"rollback");
            else{File.Delete(failure);File.Delete(desk);}
            using(var old=TestProcess(exe,"--mock-old")){
                long time=old.StartTime.ToUniversalTime().ToFileTimeUtc();
                string command="--update-from "+old.Id+" ";
                try{
                    using(var bad=TestProcess(setup,command+(time+1)))
                        if(!bad.WaitForExit(5000)||bad.ExitCode!=33||old.HasExited)return 53;
                    using(var me=Process.GetCurrentProcess())
                    using(var wrong=TestProcess(setup,"--update-from "+me.Id+" "+me.StartTime.ToUniversalTime().ToFileTimeUtc()))
                        if(!wrong.WaitForExit(5000)||wrong.ExitCode!=33)return 54;
                    using(var ready=new EventWaitHandle(false,EventResetMode.AutoReset,ReadyEvent(old.Id,time)))
                    using(var child=TestProcess(setup,command+time)){
                        if(!ready.WaitOne(10000)||old.HasExited||child.HasExited||File.ReadAllText(version)!="old")return 55;
                        old.StandardInput.Close();
                        if(!old.WaitForExit(5000)||!child.WaitForExit(15000)||child.ExitCode!=(fail?37:0))return 56;
                    }
                }finally{if(!old.HasExited)old.StandardInput.Close();}
            }
            if(!SpinWait.SpinUntil(()=>File.Exists(started),5000))return 57;
            string expected=fail?"old":"new";
            if(File.ReadAllText(started)!=expected||File.ReadAllText(version)!=expected||File.Exists(added)==fail)return 58;
            if(fail?!link.SequenceEqual(File.ReadAllBytes(desk)):File.Exists(desk))return 59;
            if(LocalData.LoadInstallDir(store)!=target||Directory.GetDirectories(target).Length!=0)return 60;
            File.Delete(started);
        }
        LocalData.SaveInstallDir(store,null);
        File.Delete(added);File.Delete(version);File.Delete(setup);File.Delete(Path.Combine(target,MockDll));
        for(int i=0;;i++)try{File.Delete(exe);break;}catch(IOException)when(i<20){Thread.Sleep(100);}
        Directory.Delete(store);Directory.Delete(target);Directory.Delete(Path.GetDirectoryName(target));Directory.Delete(root);
        Console.WriteLine("Update PASS: identity, PID time, path, ready handshake, normal exit, rollback, relaunch, desktop preference");
        return 0;
    }
#endif
    [DllImport("user32.dll",EntryPoint="SetProcessDpiAwarenessContext")] static extern bool HostDpi(IntPtr context);
    [STAThread] static int Main(string[] args){
        HostDpi(new IntPtr(-4));LocalData.Sanitize();
#if SETUP_UPDATE_TEST
        try{return TestUpdate(args);}
        catch(Exception e){Console.Error.WriteLine(e.GetType().Name+" 0x"+e.HResult.ToString("X8")+" "+e.Message);return 61;}
#else
        if(args.Length>0&&args[0]=="--update-from")return UpdateFrom(args);
        if(args.Contains("--self-test")){
            string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"install-check-"+Guid.NewGuid().ToString("N"));
            string parent=Path.Combine(root,"应用 目录"),temp=Destination(parent),store=Path.Combine(root,"Private");
            string menu=Path.Combine(root,"开始 菜单","Qrow.lnk"),desk=Path.Combine(root,"桌面","Qrow.lnk");
            try{
                PickParent(IntPtr.Zero,true);
                if(temp!=Path.Combine(parent,"Qrow")||Destination(temp)!=temp)return 9;
                Directory.CreateDirectory(Path.GetDirectoryName(menu));
                Directory.CreateDirectory(Path.GetDirectoryName(desk));
                if(Install(temp,menu,desk,true,store)!="")return 13;
                if(LocalData.LoadInstallDir(store)!=temp)return 10;
                try{Destination(temp);return 11;}catch(InvalidOperationException){}
                if(!File.Exists(menu)||!File.Exists(desk)||!File.Exists(Path.Combine(temp,"Qrow.exe")))return 2;
                if(Install(temp,menu,desk,false,store)!=""||File.Exists(desk)||!File.Exists(menu))return 14;
                if(Install(temp,menu,desk,true,store)!=""||!File.Exists(desk))return 15;
                if(Uninstall(temp,menu,desk)!=""||File.Exists(menu)||File.Exists(desk)||Directory.Exists(temp))return 16;
                if(Install(temp,menu,desk,false,store)!=""||File.Exists(desk)||!File.Exists(menu))return 17;
                string missing=Path.Combine(root,"不可写","Qrow.lnk");
                if(Install(temp,menu,missing,true,store)==""||!File.Exists(Path.Combine(temp,"Qrow.exe")))return 18;
                if(!Shortcut(temp,menu,false))return 19;
                string other=Path.Combine(root,"其他应用");
                Directory.CreateDirectory(other);
                File.WriteAllText(Path.Combine(other,"Qrow.exe"),"fixture");
                if(!Shortcut(other,menu,true)||!Shortcut(other,desk,true))return 20;
                var savedMenu=File.ReadAllBytes(menu);var savedDesk=File.ReadAllBytes(desk);
                if(Install(temp,menu,desk,true,store)==""||Install(temp,menu,desk,false,store)=="")return 21;
                File.WriteAllText(Path.Combine(temp,"keep.txt"),"fixture");
                if(Uninstall(temp,menu,desk)!=""||!savedMenu.SequenceEqual(File.ReadAllBytes(menu))||!savedDesk.SequenceEqual(File.ReadAllBytes(desk)))return 22;
                if(!File.Exists(Path.Combine(temp,"keep.txt"))||Directory.GetFiles(temp,"*",SearchOption.AllDirectories).Length!=1)return 3;
                File.Delete(menu);File.Delete(desk);
                Directory.Delete(Path.GetDirectoryName(menu));Directory.Delete(Path.GetDirectoryName(desk));
                File.Delete(Path.Combine(other,"Qrow.exe"));Directory.Delete(other);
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
            if(form.FormBorderStyle!=FormBorderStyle.None||form.Controls.OfType<Choice>().Count()!=2||!form.desktop.Checked)return 7;
            // Exercise real child-window repaint order and reused back buffers.
            for(int i=0;i<24;i++){
                form.launch.Checked=!form.launch.Checked;form.desktop.Checked=!form.desktop.Checked;
                form.start.Refresh();form.change.Refresh();form.launch.Refresh();form.desktop.Refresh();form.cancel.Refresh();
                form.Invalidate(true);form.Update();Application.DoEvents();
            }
            if(!form.launch.Checked||!form.desktop.Checked||form.start.Bounds.IntersectsWith(form.launch.Bounds)
               ||form.desktop.Bounds.IntersectsWith(form.launch.Bounds)||form.desktop.Bounds.IntersectsWith(form.location.Bounds)
               ||form.start.Bottom>form.ClientSize.Height)return 8;
            Console.WriteLine("Setup repaint PASS: 24 toggle cycles, desktop and launch");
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
#endif
    }
}
}
