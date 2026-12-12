using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
namespace Quota {
internal sealed partial class Popup {
    internal bool Loaded=>ready;
    internal void Theme(bool value){Option("dark:"+(value?1:0),false);Sync();}
}
internal static class GlassProbe {
    [DllImport("user32")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h,uint flags);
    static Color Sample(Form f,string variant){
        var area=f.RectangleToScreen(f.ClientRectangle);
        for(int x=18;x<area.Width-16;x+=18)for(int y=18;y<area.Height-16;y+=18)
            if(GetAncestor(WindowFromPoint(new Point(area.X+x,area.Y+y)),2)!=f.Handle)throw new Exception(variant+" test surface obstructed at "+x+","+y+" "+area+" visible="+f.Visible+" center="+(GetAncestor(WindowFromPoint(new Point(area.X+200,area.Y+100)),2)==f.Handle));
        using(var bitmap=new Bitmap(area.Width,area.Height)){
            using(var g=Graphics.FromImage(bitmap))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
            bitmap.Save("build/checks/glass/"+variant+".png",System.Drawing.Imaging.ImageFormat.Png);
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
    [STAThread] static int Main(){
        SetProcessDpiAwarenessContext(new IntPtr(-4));
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        using(var backing=new Form{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.CenterScreen,Size=new Size(560,490),BackColor=Color.SteelBlue,ShowInTaskbar=false,TopMost=true})
        using(var panel=new Popup()){
            backing.Shown+=async(s,e)=>{
                try{
                    panel.Show(backing);
                    for(int i=0;i<80&&!panel.Loaded;i++)await Task.Delay(100);
                    if(!panel.Loaded)throw new Exception("panel not ready");
                    panel.Location=new Point(backing.Left+40,backing.Top+40);
                    panel.Theme(false);
                    await Task.Delay(1700);
                    Host.SetWindowRgn(panel.Handle,Host.CreateRoundRectRgn(0,0,panel.Width+1,panel.Height+1,42,42),true);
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
