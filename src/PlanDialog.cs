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
    readonly OptionButton forget=new OptionButton(Locale.T("断开授权")),save=new OptionButton(Locale.T("保存授权"));
    readonly OptionButton cancel=new OptionButton(Locale.T("取消")){DialogResult=DialogResult.Cancel};
    readonly OptionButton[] regions;
    readonly OptionButton[] accounts=new OptionButton[LocalData.PlanSlots];
    readonly bool[] linked=new bool[LocalData.PlanSlots];
    readonly bool night;
    readonly string platform;
    readonly Bitmap logo;
    const int logicalHeight=350;
    readonly int logicalWidth,accountPitch;
    int RightEdge=>logicalWidth-22;
    int ContentWidth=>logicalWidth-44;
    static string SlotName(int index)=>index==0?Locale.T("主账号"):string.Format(Locale.T("账号 {0}"),index+1);
    static string ProblemName(LocalData.PlanKeyProblem problem)=>Locale.T(problem.Route.Label)+" · "+SlotName(problem.Slot);
    int selected,slot;
    LocalData.PlanKeyProblem repair;
    internal readonly System.Collections.Generic.HashSet<int> ChangedPlatforms=new System.Collections.Generic.HashSet<int>();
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
    static void PaintText(Graphics g,string text,Color color,int size,float x,float y,float width,float height,bool bold=false,bool center=false,bool right=false){
        using(var brush=new SolidBrush(color))
        using(var font=new Font("Microsoft YaHei UI",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel))
        using(var format=new StringFormat{Alignment=right?StringAlignment.Far:center?StringAlignment.Center:StringAlignment.Near,LineAlignment=StringAlignment.Center,Trimming=StringTrimming.EllipsisCharacter})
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
    readonly bool allowAdd;
    internal PlanDialog(int provider,bool dark=false,bool canAdd=true){
        allowAdd=canAdd;
        night=dark;
        routes=Readers.Routes.Where(r=>r.Id==provider).ToArray();
        if(routes.Length!=(provider==7?1:2))throw new ArgumentException();
        platform=Locale.T(new[]{"DeepSeek","Kimi Code","智谱 ZCode","MiniMax"}[provider-7]);
        var asset=new[]{"deepseek-color","kimi-color","zhipu-color","minimax-color"}[provider-7];
        using(var stream=Host.Resource(asset+".png"))using(var bitmap=new Bitmap(stream))logo=new Bitmap(bitmap);
        SuspendLayout();
        Font=new Font("Microsoft YaHei UI",10);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Text="Qrow · "+Locale.T("本机授权");StartPosition=FormStartPosition.CenterParent;
        // Reserve space for all five accounts, even when only one is connected.
        using(var font=new Font("Microsoft YaHei UI",13,FontStyle.Bold,GraphicsUnit.Pixel)){
            var labels=Enumerable.Range(0,accounts.Length).Select(SlotName).Concat(new[]{Locale.T("当前账号"),Locale.T("新账号"),Locale.T("＋ 添加")});
            accountPitch=Math.Max(74,labels.Max(label=>TextRenderer.MeasureText(label,font).Width)+12);
        }
        logicalWidth=40+accounts.Length*accountPitch;
        ClientSize=new Size(logicalWidth,logicalHeight);BackColor=Field;
        FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;MaximizeBox=false;MinimizeBox=false;
        regions=routes.Select(r=>new OptionButton(Locale.T(r.Label))).ToArray();
        if(regions.Length>1)for(int i=0;i<regions.Length;i++){
            int index=i,pitch=(ContentWidth+6)/2;Add(regions[i],22+i*pitch,65,pitch-6,34);
            regions[i].Click+=(s,e)=>{if(selected!=index)SelectRegion(index);};
        }
        for(int i=0;i<accounts.Length;i++){
            int index=i;
            accounts[i]=new OptionButton(SlotName(i));
            Add(accounts[i],22+i*accountPitch,131,accountPitch-5,34);
            accounts[i].Click+=(s,e)=>{if(slot!=index)SelectAccount(index);};
        }
        secret.AccessibleName=provider==7?Locale.T("DeepSeek API 密钥"):Locale.T("套餐查询密钥");
        secret.BackColor=Field;secret.ForeColor=Ink;
        Add(secret,35,213,ContentWidth-26,25);
        secret.GotFocus+=(s,e)=>Invalidate();secret.LostFocus+=(s,e)=>Invalidate();
        secret.TextChanged+=(s,e)=>{save.Enabled=!linked[slot]&&secret.TextLength>0;if(error!=""){error="";Invalidate();}};
        Add(forget,22,logicalHeight-57,106,36);
        Add(cancel,RightEdge-201,logicalHeight-57,92,36);Add(save,RightEdge-101,logicalHeight-57,101,36);
        CancelButton=cancel;AcceptButton=save;
        save.Click+=(s,e)=>Change(false);forget.Click+=(s,e)=>Change(true);
        SelectRegion(0);
        FormClosing+=(s,e)=>{secret.Clear();if(ChangedPlatforms.Count>0)DialogResult=DialogResult.OK;};
        Shown+=(s,e)=>{
            Backdrop.Apply(this,night);
            if(linked[slot])accounts[slot].Focus();else secret.Focus();
        };
        ResumeLayout(true);
    }
    void SelectRegion(int index){
        selected=index;secret.Clear();save.Enabled=false;error="";
        for(int i=0;i<regions.Length;i++){regions[i].selected=i==selected;regions[i].Invalidate();}
        for(int i=0;i<linked.Length;i++){
#if QUOTA_DIAGNOSTICS
            linked[i]=i==0;
#else
            try{linked[i]=LocalData.HasPlanKey(LocalData.Folder,Selected.Variable,i);}
            catch{Error(Locale.T("无法读取本机授权目录。"));Array.Clear(linked,0,linked.Length);break;}
#endif
        }
        int free=Array.IndexOf(linked,false),first=Array.IndexOf(linked,true);
        int next=22,count=linked.Count(b=>b);
        for(int pass=0;pass<2;pass++)for(int i=0;i<accounts.Length;i++){
            var button=accounts[i];
            if(pass==0)button.Visible=false;
            if(pass==0?!linked[i]:!allowAdd||i!=free)continue;
            button.Text=linked[i]?(count==1&&i==0?Locale.T("当前账号"):SlotName(i)):first<0?Locale.T("新账号"):Locale.T("＋ 添加");
            var region=Locale.T(Selected.Label);
            button.AccessibleName=linked[i]?region+" "+button.Text:string.Format(Locale.T("添加 {0} {1}"),region,SlotName(i));
            button.Left=(int)Math.Round(next*ClientSize.Width/(double)logicalWidth);next+=accountPitch;
            button.Visible=true;
        }
        SelectAccount(first<0?0:first);
    }
    void SelectAccount(int index){
        slot=index;secret.Clear();secret.ClearUndo();save.Enabled=false;
        for(int i=0;i<accounts.Length;i++){accounts[i].selected=i==slot;accounts[i].Invalidate();}
        forget.Visible=forget.Enabled=linked[slot];
        secret.Visible=secret.Enabled=allowAdd&&!linked[slot];
        save.Visible=allowAdd&&!linked[slot];
        cancel.Left=(int)Math.Round((RightEdge-(linked[slot]?92:201))*ClientSize.Width/(double)logicalWidth);
        cancel.Text=cancel.AccessibleName=linked[slot]?Locale.T("完成"):Locale.T("取消");
        if(Visible&&!linked[slot])secret.Focus();
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.ScaleTransform(ClientSize.Width/(float)logicalWidth,ClientSize.Height/(float)logicalHeight);
        g.DrawImage(logo,22,17,23,23);
        PaintText(g,platform,Ink,16,54,12,222,33,true);
        PaintText(g,Locale.T("本机授权"),Sub,13,RightEdge-140,12,140,33,right:true);
        using(var pen=new Pen(night?Color.FromArgb(75,93,114):Color.FromArgb(203,216,232)))g.DrawLine(pen,22,54,RightEdge,54);
        if(routes.Length==1)PaintText(g,Locale.T("API 余额"),Ink,14,22,65,ContentWidth,34,true);
        PaintText(g,Locale.T("查询地址")+"   "+Address,Sub,12,22,102,ContentWidth,25);
        PaintText(g,secret.AccessibleName,Ink,13,22,174,ContentWidth-124,26,true);
        PaintText(g,repair!=null?Locale.T("需检查"):forget.Enabled?Locale.T("已授权"):Locale.T("未授权"),Sub,12,RightEdge-124,174,124,26,right:true);
        using(var path=Round(22,203,ContentWidth,40,10))
        using(var brush=new SolidBrush(Field))
        using(var pen=new Pen(secret.Focused?Color.DodgerBlue:Color.FromArgb(175,190,209),secret.Focused?1.6f:1)){
            g.FillPath(brush,path);g.DrawPath(pen,path);
        }
        if(linked[slot])PaintText(g,repair==null?Locale.T("密钥已保存在本机"):ProblemName(repair)+" · "+Locale.T("无法解密"),Sub,13,35,203,ContentWidth-26,40);
        if(error!="")PaintText(g,error,night?Color.LightSalmon:Color.Firebrick,12,22,245,ContentWidth,44);
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);
        if(e.Button!=MouseButtons.Left)return;
        float y=e.Y*logicalHeight/(float)ClientSize.Height;
        if(y>=203&&y<=243&&secret.Enabled)secret.Focus();
        if(y<54){Capture=false;var msg=Message.Create(Handle,0xa1,new IntPtr(2),IntPtr.Zero);DefWndProc(ref msg);}
    }
    protected override void Dispose(bool disposing){if(disposing){logo?.Dispose();if(regions?.Length==1)regions[0].Dispose();}base.Dispose(disposing);}
    void Error(string text){error=text;Invalidate();}
    bool Locate(LocalData.PlanKeyProblem problem){
        int index=Array.IndexOf(routes,problem.Route);
        if(index<0||!problem.Damaged)return false;
        SelectRegion(index);
        if(!linked[problem.Slot])return false;
        SelectAccount(problem.Slot);
        repair=problem;
        // Restrict this confirmation to the exact credential that failed.
        foreach(var button in regions)button.Enabled=button==regions[index];
        foreach(var button in accounts)button.Enabled=button==accounts[slot];
        cancel.Text=cancel.AccessibleName=Locale.T("取消");
        Error(Locale.T("断开后，可在本机重新授权。"));
        return true;
    }
    void OfferRepair(LocalData.PlanKeyProblem problem){
        var label=ProblemName(problem);
        Error(string.Format(Locale.T("{0} 无法验证，未保存。"),label));
        if(!problem.Damaged){
            MessageBox.Show(this,string.Format(Locale.T("{0} 暂时无法读取，请检查文件权限或稍后重试。"),label),Locale.T("授权未保存"));
            return;
        }
        string text=string.Format(Locale.T("{0} 无法解密，暂时不能检查密钥是否重复。\n\n前往查看这项授权？"),label);
        if(MessageBox.Show(this,text,Locale.T("授权未保存"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        using(var dialog=new PlanDialog(problem.Route.Id,night)){
            if(!dialog.Locate(problem)){Error(Locale.T("授权状态已变化，请重试。"));return;}
            if(dialog.ShowDialog(this)!=DialogResult.OK)return;
        }
        ChangedPlatforms.Add(problem.Route.Id);
        if(Selected==problem.Route)SelectRegion(selected);
        Error(string.Format(Locale.T("{0} 已断开，请重新保存授权。"),label));
    }
#if QUOTA_DIAGNOSTICS
    internal void CheckControls(){
        if(!secret.UseSystemPasswordChar||secret.Text.Length!=0||save.Enabled)throw new Exception("Initial credential controls");
        if(!linked[slot]||secret.Enabled||!forget.Enabled)throw new Exception("Existing account");
        SelectAccount(1);
        var first=Address;
        secret.Text="synthetic-test-value";
        if(!save.Enabled)throw new Exception("Save state");
        SelectAccount(0);
        if(secret.Enabled||secret.TextLength!=0||save.Enabled)throw new Exception("Account selection");
        if(routes.Length==1)return;
        SelectAccount(1);secret.Text="second-synthetic-value";
        SelectRegion(1);
        if(first==Address||secret.TextLength!=0||save.Enabled)throw new Exception("Region selection");
        if(!Locate(new LocalData.PlanKeyProblem(routes[0],0,true))||slot!=0||selected!=0||
            secret.Enabled||!forget.Enabled||accounts[1].Enabled||regions[1].Enabled)throw new Exception("Repair targeting");
    }
#endif
    void Change(bool remove){
        if(Host.Check)return;
        if(remove!=linked[slot]||!remove&&!allowAdd)return;
        string label=repair!=null?ProblemName(repair):Locale.T(Selected.Label)+" · "+accounts[slot].Text;
        if(remove&&MessageBox.Show(this,string.Format(Locale.T("断开 {0} 的本机授权？"),label),Locale.T("断开授权"),MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        try{
            if(repair!=null){
                if(!remove||!LocalData.DisconnectDamaged(LocalData.Folder,repair)){Error(Locale.T("此授权已变化，未断开。"));return;}
            }else LocalData.SetPlanKey(LocalData.Folder,LocalData.PlanVariable(Selected.Variable,slot),remove?null:secret.Text.Trim(),adding:!remove);
            ChangedPlatforms.Add(Selected.Id);
            DialogResult=DialogResult.OK;
        }catch(LocalData.PlanKeyProblem problem){
            OfferRepair(problem);
        }catch(ArgumentException){Error(Locale.T("请检查密钥长度和格式。"));}
        catch(InvalidOperationException){Error(Locale.T("此账号或密钥已存在，未覆盖原授权。"));}
        catch{Error(Locale.T("无法更新授权，请检查本机用户目录及加密权限。"));}
    }
}
}
