using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace Quota {
// This window never passes secrets to WebView2, command lines or environment variables.
internal sealed class PlanDialog:Form {
    readonly Readers.PlanRoute[] routes;
    // Keep the native edit surface opaque inside the acrylic host.
    sealed class PasswordBox:TextBox {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h,uint key,byte opacity,uint flags);
        protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x80000;return p;}}
        protected override void OnHandleCreated(EventArgs e){
            base.OnHandleCreated(e);
            SetLayeredWindowAttributes(Handle,0,255,2);
        }
    }
    readonly PasswordBox secret=new PasswordBox{UseSystemPasswordChar=true,MaxLength=4096,BorderStyle=BorderStyle.None,AutoCompleteMode=AutoCompleteMode.None};
    readonly OptionButton forget=new OptionButton("断开授权"),save=new OptionButton("保存授权");
    readonly OptionButton[] regions;
    readonly bool night;
    readonly string platform;
    readonly Bitmap logo;
    int selected;
    string error="";
    Color Ink=>night?Color.FromArgb(240,245,255):Color.FromArgb(23,41,67);
    Color Sub=>night?Color.FromArgb(197,214,235):Color.FromArgb(66,87,112);
    Color Field=>night?Color.FromArgb(39,51,68):Color.FromArgb(252,253,255);
    Readers.PlanRoute Selected=>routes[selected];
    string Address=>new Uri(Selected.Url).Host;
    static GraphicsPath Round(float x,float y,float w,float h,float r){
        var path=new GraphicsPath();float d=2*r;
        path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
        path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
        path.CloseFigure();return path;
    }
    static void PaintText(Graphics g,string text,Color color,int size,float x,float y,float width,float height,bool bold=false,bool center=false){
        using(var brush=new SolidBrush(color))
        using(var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var format=new StringFormat{Alignment=center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter})
            g.DrawString(text,font,brush,new RectangleF(x,y,width,height),format);
    }
    sealed class OptionButton:Button {
        public bool selected;
        public OptionButton(string label){
            Text=label;AccessibleName=label;FlatStyle=FlatStyle.Flat;Cursor=Cursors.Hand;
            SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        }
        protected override void OnPaint(PaintEventArgs e){
            var form=(PlanDialog)Parent;var g=e.Graphics;
            float s=Width/(float)(int)Tag;
            g.ScaleTransform(s,s);
            g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            bool hover=Enabled&&ClientRectangle.Contains(PointToClient(MousePosition));
            bool primary=this==form.save;
            Color fill=primary&&Enabled?(hover?Color.FromArgb(3,89,191):Color.FromArgb(12,109,220)):form.Field;
            if(!primary&&!selected&&!hover)fill=form.night?Color.FromArgb(48,63,83):Color.FromArgb(232,239,249);
            Color ink=!Enabled?(form.night?Color.FromArgb(154,173,197):Color.FromArgb(121,139,161)):primary?Color.White:selected?(form.night?Color.LightSkyBlue:Color.FromArgb(0,96,202)):this==form.forget?Color.IndianRed:form.Ink;
            float w=Width/s,h=Height/s;
            g.Clear(form.BackColor==Color.Black?Color.Transparent:form.BackColor);
            using(var path=Round(1,1,w-2,h-2,Math.Min(11,h/2-1)))
            using(var brush=new SolidBrush(fill)){
                g.FillPath(brush,path);
                if(Focused&&ShowFocusCues)using(var pen=new Pen(Color.DodgerBlue,1.6f))g.DrawPath(pen,path);
            }
            PaintText(g,Text,ink,13,0,0,w,h,selected||primary,true);
        }
    }
    void Add(Control c,int x,int y,int width,int height){
        c.Tag=width;c.SetBounds(x,y,width,height);Controls.Add(c);
    }
    internal PlanDialog(int provider,bool dark=false){
        night=dark;
        routes=Readers.Routes.Where(r=>r.Id==provider).ToArray();
        if(routes.Length!=(provider==7?1:2))throw new ArgumentException();
        platform=new[]{"DeepSeek","Kimi Code","智谱 ZCode","MiniMax"}[provider-7];
        var asset=new[]{"deepseek-color","kimi-color","zhipu-color","minimax-color"}[provider-7];
        using(var stream=Host.Resource(asset+".png"))using(var bitmap=new Bitmap(stream))logo=new Bitmap(bitmap);
        SuspendLayout();
        Font=new Font("Microsoft YaHei UI",10);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Text="Qrow · 本机授权";StartPosition=FormStartPosition.CenterParent;
        ClientSize=new Size(410,290);BackColor=Field;
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;MaximizeBox=false;MinimizeBox=false;
        regions=routes.Select(r=>new OptionButton(r.Label)).ToArray();
        if(regions.Length>1)for(int i=0;i<regions.Length;i++){
            int index=i;Add(regions[i],22+i*186,65,180,34);
            regions[i].Click+=(s,e)=>{if(selected!=index)SelectRegion(index);};
        }
        secret.AccessibleName=provider==7?"DeepSeek API 密钥":"套餐查询密钥";
        secret.BackColor=Field;secret.ForeColor=Ink;
        Add(secret,35,169,340,25);
        secret.GotFocus+=(s,e)=>Invalidate();secret.LostFocus+=(s,e)=>Invalidate();
        secret.TextChanged+=(s,e)=>{save.Enabled=secret.TextLength>0;if(error!=""){error="";Invalidate();}};
        Add(forget,22,233,95,36);
        var cancel=new OptionButton("取消"){DialogResult=DialogResult.Cancel};
        Add(cancel,203,233,76,36);Add(save,287,233,101,36);
        CancelButton=cancel;AcceptButton=save;
        save.Click+=(s,e)=>Change(false);forget.Click+=(s,e)=>Change(true);
        SelectRegion(0);
        FormClosing+=(s,e)=>secret.Clear();
        Shown+=(s,e)=>{
            Backdrop.Apply(this,night);
            int radius=(int)(38*DeviceDpi/96f);
            Host.SetWindowRgn(Handle,Host.CreateRoundRectRgn(0,0,Width+1,Height+1,radius,radius),true);
            secret.Focus();
        };
        ResumeLayout(true);
    }
    void SelectRegion(int index){
        selected=index;secret.Clear();save.Enabled=false;error="";
        for(int i=0;i<regions.Length;i++){regions[i].selected=i==selected;regions[i].Invalidate();}
        forget.Visible=forget.Enabled=File.Exists(Path.Combine(LocalData.Folder,Selected.Variable+".dat"));
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(ClientSize.Width/410f,ClientSize.Height/290f);
        g.DrawImage(logo,22,17,23,23);
        PaintText(g,platform,Ink,16,54,12,222,33,true);
        PaintText(g,"本机授权",Sub,13,330,12,66,33);
        using(var pen=new Pen(night?Color.FromArgb(75,93,114):Color.FromArgb(203,216,232)))g.DrawLine(pen,22,54,388,54);
        if(routes.Length==1)PaintText(g,"API 余额",Ink,14,22,65,360,34,true);
        PaintText(g,"查询地址   "+Address,Sub,12,22,102,366,25);
        PaintText(g,secret.AccessibleName,Ink,13,22,130,255,26,true);
        PaintText(g,forget.Enabled?"已授权":"未授权",Sub,12,349,130,58,26);
        using(var path=Round(22,159,366,40,10))
        using(var brush=new SolidBrush(Field))
        using(var pen=new Pen(secret.Focused?Color.DodgerBlue:Color.FromArgb(175,190,209),secret.Focused?1.6f:1)){
            g.FillPath(brush,path);g.DrawPath(pen,path);
        }
        if(error!="")PaintText(g,error,night?Color.LightSalmon:Color.Firebrick,12,22,201,366,28);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        float y=e.Y*290f/ClientSize.Height;
        if(y>=159&&y<=199)secret.Focus();
        if(y<54){Capture=false;var msg=Message.Create(Handle,0xa1,new IntPtr(2),IntPtr.Zero);DefWndProc(ref msg);}
    }
    protected override void Dispose(bool disposing){if(disposing){logo?.Dispose();if(regions?.Length==1)regions[0].Dispose();}base.Dispose(disposing);}
    void Error(string text){error=text;Invalidate();}
#if QUOTA_DIAGNOSTICS
    internal void CheckControls(){
        if(!secret.UseSystemPasswordChar||secret.Text.Length!=0||save.Enabled)throw new Exception("Initial credential controls");
        var first=Address;
        secret.Text="synthetic-test-value";
        if(!save.Enabled)throw new Exception("Save state");
        if(routes.Length==1){secret.Clear();return;}
        SelectRegion(1);
        if(first==Address||secret.TextLength!=0||save.Enabled)throw new Exception("Region selection");
    }
#endif
    void Change(bool remove){
        if(remove&&MessageBox.Show(this,"移除 "+Selected.Label+" 的本机授权？","断开授权",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        try{
            LocalData.SetPlanKey(LocalData.Folder,Selected.Variable,remove?null:secret.Text.Trim());
            DialogResult=DialogResult.OK;
        }catch(ArgumentException){Error("请检查密钥长度和格式。");}
        catch(InvalidOperationException){Error("此密钥已用于其他平台或地区，未保存。");}
        catch{Error("无法更新授权，请检查本机用户目录及加密权限。");}
    }
}
}
