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
    bool fullscreen,transparent,acrylic,dark,glassReady;
    IntPtr probe;

    [StructLayout(LayoutKind.Sequential)]
    struct Margins { public int left,right,top,bottom; }
    [DllImport("dwmapi.dll")] static extern int DwmExtendFrameIntoClientArea(IntPtr h,ref Margins m);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h,int attribute,ref int value,int size);

    // The desktop compositor blurs real windows. On unsupported systems the UI uses a local wallpaper tint.
    void Glass(bool clear,bool night){
        if(!glassReady || clear!=transparent || night!=dark){
            glassReady=true;transparent=clear;dark=night;
            const int immersiveDarkMode=20,systemBackdropType=38;
            int theme=night?1:0,backdrop=clear?1:3; // none or transient window (Acrylic)
            DwmSetWindowAttribute(Handle,immersiveDarkMode,ref theme,4);
            acrylic=DwmSetWindowAttribute(Handle,systemBackdropType,ref backdrop,4)==0 && !clear;
            BackColor=acrylic||clear?Color.Black:Color.FromArgb(225,233,246);
            view.DefaultBackgroundColor=acrylic||clear?Color.Transparent:Color.White;
            Post(new{kind="material",message=acrylic?"acrylic":"tint"});
        }
        var frame=new Margins{left=acrylic?-1:0,top=clear?Px(barHeight):0};
        DwmExtendFrameIntoClientArea(Handle,ref frame);
    }

    void ApplyAppearance(string value){
        var fields=value.Split(',');
        if((fields.Length!=5 && fields.Length!=7 && fields.Length!=8) || !new[]{"docked","autohide","maximized","desktop"}.Contains(fields[3]))return;
        int height=int.Parse(fields[0]),offset=int.Parse(fields[1]),length=int.Parse(fields[2]);
        if(height<22 || height>120 || offset<0 || length<=0 || length>32768 || offset>32768)return;
        if(fields.Length>=7){
            revealDelay=Math.Max(0,Math.Min(5000,int.Parse(fields[5])));
            hideDelay=Math.Max(0,Math.Min(5000,int.Parse(fields[6])));
        }
        bool reposition=barWidth==0 || barHeight!=height || mode!=fields[3];
        barHeight=height;inset=offset;barWidth=length;
        if(mode!=fields[3])fullscreen=false;
        mode=fields[3];
        Glass(fields[4]=="1",fields.Length==8 && fields[7]=="1");
        if(reposition)LayoutBar();else Clip(flyout);
        UpdateVisibility();
    }

    void UpdateVisibility(){
        if(!ready || (smoke && probe==IntPtr.Zero))return;
        bool maximized=(mode=="desktop" || mode=="maximized") && Desktop.MaximizedOnPrimary(Handle,probe);
        ConfigureEdge(mode=="autohide" || (mode=="maximized" && maximized));
        if(edgeActive)return;
        // Tray settings and search remain available while the desktop bar is hidden.
        bool hide=mode=="desktop"?!opened && maximized:mode=="docked" && fullscreen;
        if(hide && Visible){TopMost=false;Hide();}
        if(!hide && !Visible){Show();TopMost=true;}
    }

    async Task TestAppearance(){
        Console.WriteLine("Desktop material: "+(acrylic?"Acrylic":"wallpaper tint"));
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
            ApplyAppearance("34,0,"+span+",maximized,0,350,700");
            if(edgeActive || !Visible)throw new Exception("Desktop must stay visible in conditional mode");
            under.WindowState=FormWindowState.Maximized;
            await Task.Delay(300);
            UpdateVisibility();
            if(!edgeActive || Visible)throw new Exception("Conditional mode did not hide on maximize");
            CheckPointer(edge,false,4000);
            UpdateVisibility();
            CheckPointer(edge,false,4349);
            if(Visible)throw new Exception("Custom reveal delay was ignored");
            CheckPointer(edge,false,4350);
            CheckPointer(inside,false,4550);
            UpdateVisibility();
            if(!Visible || !showing)throw new Exception("Conditional reveal failed");
            CheckPointer(away,false,4600);
            CheckPointer(away,false,5299);
            if(!showing)throw new Exception("Custom hide delay was ignored");
            CheckPointer(away,false,5300);
            CheckPointer(away,false,5500);
            if(Visible)throw new Exception("Conditional hide failed");
            ApplyAppearance("34,0,"+span+",maximized,0,0,0");
            CheckPointer(edge,false,5600);
            if(!showing)throw new Exception("Zero reveal delay failed");
            CheckPointer(inside,false,5800);
            CheckPointer(away,false,5900);
            if(showing)throw new Exception("Zero hide delay failed");
            CheckPointer(away,false,6100);
            under.WindowState=FormWindowState.Minimized;
            await Task.Delay(300);
            UpdateVisibility();
            if(!Visible || edgeActive || Top!=screen.Top)throw new Exception("Minimizing should restore the bar");
            Console.WriteLine("Conditional visibility, custom delays and zero delays passed.");
            probe=IntPtr.Zero;
        }
        ApplyAppearance("34,0,"+span+",docked,0");
        Console.WriteLine("Resizing, transparency, desktop visibility and auto-hide with restored and maximized windows passed.");
    }
}
