using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Quota {
// Keep the standard tray menu's keyboard navigation, dismissal and work-area placement.
internal sealed class TrayMenu:ContextMenuStrip {
    readonly Func<bool> theme;
    bool dark,glass;
    float scale=1;
    int Px(int n)=>(int)Math.Round(n*scale);
    internal TrayMenu(Func<bool> theme,Action open,Action refresh,Action quit,
        Action settings,Func<bool> strip,Func<bool> startup,Action<string,bool> toggle){
        this.theme=theme;
        ShowImageMargin=false;ShowCheckMargin=false;ShowItemToolTips=false;AutoSize=false;
        Items.Add(new Entry("显示额度",0,open));
        Items.Add(new Entry("刷新额度",1,refresh));
        Items.Add(new ToolStripSeparator());
        Items.Add(new Entry("开机自启",3,startup,toggle,"autoStart"));
        Items.Add(new Entry("任务栏显示",4,strip,toggle,"strip"));
        Items.Add(new Entry("深色模式",5,theme,toggle,"dark"));
        Items.Add(new ToolStripSeparator());
        Items.Add(new Entry("设置",6,settings));
        Items.Add(new Entry("退出",2,quit));
    }
    protected override void OnOpening(System.ComponentModel.CancelEventArgs e){
        dark=theme();
        scale=Math.Max(1,Host.GetDpiForWindow(Handle)/96f);
        int width=Px(180),height=Padding.Vertical;
        using(var font=new Font("Microsoft YaHei UI",13*scale,FontStyle.Regular,GraphicsUnit.Pixel)){
            foreach(ToolStripItem item in Items){
                height+=Px(item is ToolStripSeparator?9:35);
                if(!(item is Entry command))continue;
                command.Translate();
                width=Math.Max(width,Px(91)+TextRenderer.MeasureText(command.Text,font).Width);
            }
        }
        Size=new Size(width,height);
        foreach(ToolStripItem item in Items){
            item.AutoSize=false;item.Margin=Padding.Empty;
            item.Size=new Size(width,Px(item is ToolStripSeparator?9:35));
        }
        glass=Backdrop.Apply(this,dark);
        base.OnOpening(e);
    }
    protected override void OnPaintBackground(PaintEventArgs e){
        e.Graphics.Clear(glass?Color.FromArgb(0,0,0,0):BackColor);
    }
    protected override void OnPaint(PaintEventArgs e){
        foreach(ToolStripItem item in Items){
            var state=e.Graphics.Save();
            e.Graphics.TranslateTransform(item.Bounds.X,item.Bounds.Y);
            if(item is Entry command)command.Draw(e.Graphics,this);
            else using(var p=new Pen(dark?Color.FromArgb(75,91,113):Color.FromArgb(196,209,224)))
                e.Graphics.DrawLine(p,Px(14),item.Height/2,Width-Px(14),item.Height/2);
            e.Graphics.Restore(state);
        }
    }
    sealed class Entry:ToolStripMenuItem {
        readonly int id;
        readonly string key;
        internal Entry(string label,int id,Action action){
            this.id=id;key=label;Translate();Click+=(s,e)=>action();
        }
        readonly Func<bool> state;
        internal Entry(string label,int id,Func<bool> state,Action<string,bool> toggle,string option)
            :this(label,id,()=>toggle(option,!state())){
            this.state=state;
        }
        internal void Translate(){
            Text=AccessibleName=Locale.T(key);
            if(state!=null)Checked=state();
        }
        internal void Draw(Graphics g,TrayMenu m){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.ScaleTransform(m.scale,m.scale);
            float w=Width/m.scale,h=Height/m.scale;
            var ink=m.dark?Color.FromArgb(236,243,255):Color.FromArgb(24,43,68);
            var accent=m.dark?Color.FromArgb(151,208,255):Color.FromArgb(8,100,202);
            if(Selected||Pressed){
                if(id==2)accent=m.dark?Color.FromArgb(255,179,177):Color.FromArgb(178,42,42);
                ink=accent;
                using(var shape=new GraphicsPath())
                using(var b=new SolidBrush(m.dark?Color.FromArgb(53,74,99):Color.FromArgb(247,251,255))){
                    shape.AddArc(5,1,16,16,180,90);shape.AddArc(w-21,1,16,16,270,90);
                    shape.AddArc(w-21,h-17,16,16,0,90);shape.AddArc(5,h-17,16,16,90,90);
                    shape.CloseFigure();g.FillPath(b,shape);
                }
            }
            using(var font=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel))
            using(var brush=new SolidBrush(ink))
            using(var format=new StringFormat{LineAlignment=StringAlignment.Center})
                g.DrawString(Text,font,brush,new RectangleF(43,0,w-51,h),format);
            if(state!=null){
                using(var track=new Pen(Checked?accent:m.dark?Color.FromArgb(96,110,129):Color.FromArgb(173,184,199),16){
                    StartCap=LineCap.Round,EndCap=LineCap.Round})
                    g.DrawLine(track,w-37,h/2,w-23,h/2);
                g.FillEllipse(Brushes.White,Checked?w-29:w-43,h/2-6,12,12);
            }
            g.TranslateTransform(24,h/2);
            using(var p=new Pen(id==0?accent:ink,1.45f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
                if(id==0){
                    p.Width=2.7f;
                    g.DrawLine(p,-5,0,-5,5);g.DrawLine(p,0,-6,0,5);g.DrawLine(p,5,-3,5,5);
                }else if(id==1){
                    g.DrawArc(p,-6,-6,12,12,15,312);
                    g.DrawLines(p,new[]{new PointF(5.5f,-6.5f),new PointF(5.5f,-2),new PointF(1,-2)});
                }else if(id==3){
                    g.DrawArc(p,-6,-6,12,12,-130,297);
                    g.DrawLines(p,new[]{new PointF(-5,-7),new PointF(-5,-3.5f),new PointF(-1.5f,-3.5f)});
                    g.DrawLines(p,new[]{new PointF(0,-3),new PointF(0,0),new PointF(3,1.5f)});
                }else if(id==4){
                    g.DrawRectangle(p,-7,-5,14,10);g.DrawLine(p,-7,2,7,2);
                }else if(id==5){
                    g.DrawArc(p,-6,-6,12,12,0,270);
                    g.DrawBezier(p,0,-6,-2,-1,1,2,6,0);
                }else if(id==6){
                    g.DrawEllipse(p,-5,-5,10,10);g.DrawEllipse(p,-2,-2,4,4);
                    for(int i=0;i<8;i++){g.DrawLine(p,0,-5,0,-7);g.RotateTransform(45);}
                }else{
                    g.DrawArc(p,-6,-6,12,12,-54,288);g.DrawLine(p,0,-7,0,-1);
                }
            }
        }
    }
}
}
