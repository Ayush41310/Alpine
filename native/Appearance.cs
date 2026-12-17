using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed partial class Alpine {
    int barHeight=34, inset, barWidth;
    int[] flyout;
    string mode="docked";
    bool fullscreen,transparent;
    IntPtr probe;

    [StructLayout(LayoutKind.Sequential)]
    struct Margins { public int left,right,top,bottom; }
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref Margins m);

    void ApplyAppearance(string value){
        var fields=value.Split(',');
        if(fields.Length!=5 || !new[]{"docked","autohide","desktop"}.Contains(fields[3]))return;
        int height=int.Parse(fields[0]),offset=int.Parse(fields[1]),length=int.Parse(fields[2]);
        if(height<22 || height>120 || offset<0 || length<=0 || length>32768 || offset>32768)return;
        bool reposition=barWidth==0 || barHeight!=height || mode!=fields[3];
        barHeight=height;inset=offset;barWidth=length;
        if(mode!=fields[3])fullscreen=false;
        mode=fields[3];
        bool clear=fields[4]=="1";
        if(clear!=transparent){
            transparent=clear;
            BackColor=clear?Color.Black:Color.FromArgb(225,233,246);
            view.DefaultBackgroundColor=clear?Color.Transparent:Color.White;
        }
        var frame=new Margins{top=clear?Px(barHeight):0};
        DwmExtendFrameIntoClientArea(Handle,ref frame);
        if(reposition)LayoutBar();else Clip(flyout);
        UpdateVisibility();
    }

    void UpdateVisibility(){
        if(!ready || (smoke && probe==IntPtr.Zero))return;
        ConfigureEdge();
        if(mode=="autohide")return;
        // Tray settings and search remain available while the desktop bar is hidden.
        bool hide=mode=="desktop"?!opened && Desktop.MaximizedOnPrimary(Handle,probe):mode=="docked" && fullscreen;
        if(hide && Visible){TopMost=false;Hide();}
        if(!hide && !Visible){Show();TopMost=true;}
    }

    async Task TestAppearance(){
        var screen=Screen.PrimaryScreen.Bounds;
        int span=(int)(screen.Width/scale);
        ApplyAppearance("52,0,"+span+",docked,0");
        await Task.Delay(300);
        if(WorkArea().Top!=originalWorkArea.Top+Px(52))throw new Exception("Work area did not resize");
        ApplyAppearance("42,50,"+(span-100)+",desktop,0");
        await Task.Delay(300);
        if(WorkArea()!=originalWorkArea || Region.IsVisible(1,2) || !Region.IsVisible(Px(55),Px(40)))throw new Exception("Undocked geometry failed");
        using(var under=new Form()){
            under.FormBorderStyle=FormBorderStyle.None;
            under.StartPosition=FormStartPosition.Manual;
            under.Bounds=new Rectangle(screen.Left+screen.Width/2-Px(30),screen.Top,Px(60),Px(50));
            under.BackColor=Color.FromArgb(38,139,104);
            under.Show();
            probe=under.Handle;
            TopMost=true;
            Opacity=1;
            BringToFront();
            await Task.Delay(400);
            using(var baseline=new Bitmap(1,1)){
                using(var g=Graphics.FromImage(baseline))
                    g.CopyFromScreen(screen.Width/2,Px(15),0,0,new Size(1,1));
                var color=baseline.GetPixel(0,0);
                Console.WriteLine("Opaque sample "+color);
                if(Math.Abs(color.G-under.BackColor.G)<6)throw new Exception("Bar not covering test window");
            }
            await view.CoreWebView2.ExecuteScriptAsync("document.querySelector('main').classList.add('clear-bar')");
            ApplyAppearance("42,50,"+(span-100)+",desktop,1");
            await Task.Delay(700);
            using(var sample=new Bitmap(1,1)){
                using(var paint=Graphics.FromImage(sample))
                    paint.CopyFromScreen(screen.Width/2,Px(15),0,0,new Size(1,1));
                var result=sample.GetPixel(0,0);
                Console.WriteLine("Transparency sample "+result);
                if(Math.Abs(result.G-under.BackColor.G)>5)throw new Exception("Transparency failed");
            }
            Opacity=0;under.Opacity=0;
            under.WindowState=FormWindowState.Maximized;
            await Task.Delay(300);
            ApplyAppearance("34,0,"+span+",desktop,0");
            if(Visible)throw new Exception("Maximized window did not hide bar");
            under.WindowState=FormWindowState.Normal;
            await Task.Delay(300);UpdateVisibility();
            if(!Visible)throw new Exception("Restoring did not show bar");
            under.WindowState=FormWindowState.Maximized;
            await Task.Delay(300);
            ApplyAppearance("34,0,"+span+",autohide,0");
            if(Visible || WorkArea()!=originalWorkArea)throw new Exception("Auto-hide must leave the work area clear");
            var edge=new Point(screen.Left+screen.Width/2,screen.Top);
            var inside=new Point(edge.X,screen.Top+Px(22));
            var away=new Point(edge.X,screen.Top+Px(120));
            CheckPointer(inside,false,0);
            CheckPointer(inside,false,500);
            CheckPointer(edge,true,600);
            CheckPointer(edge,true,800);
            CheckPointer(edge,false,1000);
            CheckPointer(edge,false,1040);
            if(Visible)throw new Exception("Auto-hide activated too early");
            CheckPointer(edge,false,1100);
            CheckPointer(inside,false,1300);
            if(!Visible || !TopMost || Top!=screen.Top || !Desktop.MaximizedOnPrimary(Handle,probe))
                throw new Exception("Top edge failed to reveal over a maximized window");
            Post(new{kind="preferences"});
            await Task.Delay(350);
            CheckPointer(away,false,1400);
            CheckPointer(away,false,1900);
            CheckPointer(away,false,2200);
            if(!opened || !Visible)throw new Exception("Auto-hide interrupted an open panel");
            Post(new{kind="close"});
            await Task.Delay(300);
            CheckPointer(away,false,2300);
            CheckPointer(away,false,2700);
            CheckPointer(away,false,2900);
            if(Visible || opened)throw new Exception("Bar did not hide after leaving");
            under.WindowState=FormWindowState.Normal;
            await Task.Delay(300);
            CheckPointer(edge,false,3000);
            CheckPointer(edge,false,3100);
            CheckPointer(inside,false,3300);
            if(!Visible || Top!=screen.Top)throw new Exception("Top edge failed after restoring window");
            probe=IntPtr.Zero;
        }
        ApplyAppearance("34,0,"+span+",docked,0");
        Console.WriteLine("Resizing, transparency, desktop visibility and auto-hide with restored and maximized windows passed.");
    }
}
