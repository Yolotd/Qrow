using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Quota {
// This window never passes secrets to WebView2, command lines or environment variables.
internal sealed class PlanDialog:Form {
    readonly Readers.PlanRoute[] routes;
    readonly ComboBox region=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
    readonly TextBox secret=new TextBox{UseSystemPasswordChar=true,MaxLength=4096,AutoCompleteMode=AutoCompleteMode.None};
    readonly Label address=new Label{ForeColor=Color.FromArgb(21,94,162)};
    readonly Label note=new Label{ForeColor=Color.FromArgb(68,87,112)};
    readonly Button forget=new Button{Text="断开授权",FlatStyle=FlatStyle.Flat};
    readonly Button save=new Button{Text="保存授权",FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(15,101,190),ForeColor=Color.White};
    Readers.PlanRoute Selected=>routes[region.SelectedIndex];
    void Add(Control c,int x,int y,int width,int height){c.SetBounds(x,y,width,height);Controls.Add(c);}
    internal PlanDialog(int provider){
        routes=Readers.Routes.Where(r=>r.Id==provider).ToArray();
        region.Enabled=routes.Length>1;
        if(routes.Length!=(provider==7?1:2))throw new ArgumentException();
        Font=new Font("Microsoft YaHei UI",9.5f);
        AutoScaleDimensions=new SizeF(96,96);AutoScaleMode=AutoScaleMode.Dpi;
        Text="Qrow · 本机授权";StartPosition=FormStartPosition.CenterParent;
        BackColor=Color.FromArgb(245,249,254);ClientSize=new Size(410,298);
        FormBorderStyle=FormBorderStyle.FixedDialog;ShowInTaskbar=false;MaximizeBox=false;MinimizeBox=false;
        Add(new Label{Text=provider==7?"查询 API 余额":"选择订阅地区",Font=new Font(Font,FontStyle.Bold)},22,17,350,24);
        region.AccessibleName="订阅地区";
        Add(region,22,45,366,29);
        Add(address,22,80,366,23);
        Add(new Label{Text=provider==7?"DeepSeek API 密钥":"套餐查询密钥",Font=new Font(Font,FontStyle.Bold)},22,112,366,24);
        secret.AccessibleName=provider==7?"DeepSeek API 密钥":"套餐查询密钥";
        Add(secret,22,140,366,30);
        Add(note,22,176,366,44);
        Add(forget,22,242,101,34);
        var cancel=new Button{Text="取消",DialogResult=DialogResult.Cancel,FlatStyle=FlatStyle.Flat};
        Add(cancel,196,242,82,34);Add(save,287,242,101,34);
        CancelButton=cancel;
        region.Items.AddRange(routes.Select(r=>(object)r.Label).ToArray());
        region.SelectedIndexChanged+=(s,e)=>UpdateRegion();
        secret.TextChanged+=(s,e)=>save.Enabled=secret.TextLength>0;
        save.Click+=(s,e)=>Change(false);forget.Click+=(s,e)=>Change(true);
        region.SelectedIndex=0;
        FormClosing+=(s,e)=>secret.Clear();
    }
    void UpdateRegion(){
        secret.Clear();save.Enabled=false;
        address.Text="查询地址   "+new Uri(Selected.Url).Host;
        forget.Enabled=File.Exists(Path.Combine(LocalData.Folder,Selected.Variable+".dat"));
        note.Text=(forget.Enabled?"已授权":"未授权")+"  ·  本机加密保存";
    }
#if QUOTA_DIAGNOSTICS
    internal void CheckControls(){
        if(!secret.UseSystemPasswordChar||secret.Text.Length!=0||save.Enabled)throw new Exception("Initial credential controls");
        var first=address.Text;
        secret.Text="synthetic-test-value";
        if(!save.Enabled)throw new Exception("Save state");
        if(routes.Length==1){secret.Clear();return;}
        region.SelectedIndex=1;
        if(first==address.Text||secret.TextLength!=0||save.Enabled)throw new Exception("Region selection");
    }
#endif
    void Change(bool remove){
        if(remove&&MessageBox.Show(this,"移除 "+Selected.Label+" 的本机授权？","断开授权",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
        try{
            LocalData.SetPlanKey(LocalData.Folder,Selected.Variable,remove?null:secret.Text.Trim());
            DialogResult=DialogResult.OK;
        }catch(ArgumentException){note.Text="请检查密钥长度和格式。";}
        catch(InvalidOperationException){note.Text="此密钥已用于其他平台或地区，未保存。";}
        catch{note.Text="无法更新授权，请检查本机用户目录及加密权限。";}
    }
}
}
