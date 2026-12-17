using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

sealed partial class Alpine : Form {
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,int modifiers,int key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    const string Origin="https://alpine.example/";
    readonly Reservation reservation=new Reservation();
    readonly WebView2 view=new WebView2();
    readonly Timer pulse=new Timer{Interval=400};
    readonly NotifyIcon tray=new NotifyIcon();
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    readonly Devices devices=new Devices();
    readonly bool smoke;
    readonly bool testReservation;
    Rectangle originalWorkArea;
    bool ready,opened,refreshing,writing,hotkey;
    int counter,desired=-1,brightnessRevision;
    string lastStatus="",lastApp="";
    float scale;
    int Px(int n){return (int)Math.Ceiling(n*scale);}
    public Alpine(bool testing, bool checkReservation){
        smoke=testing;
        testReservation=checkReservation;
        FormBorderStyle=FormBorderStyle.None;
        StartPosition=FormStartPosition.Manual;
        ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None;
        BackColor=Color.FromArgb(225,233,246);
        // Keep a stable layout viewport for WebView2 to measure menus before showing
        // them. Only the child uses this size. Windows clips it to the small host.
        view.Dock=DockStyle.None;
        Controls.Add(view);
        TopMost=!testing;
        if(testing)Opacity=0;
        Desktop.Track();
        reservation.Placed=b=>{
            screenTop=b.Top;
            slideOffset=0;
            Bounds=new Rectangle(b.Left,b.Top,b.Width,Px(barHeight));
            view.Size=new Size(b.Width,Screen.PrimaryScreen.Bounds.Bottom-b.Top);
            Clip(flyout);
        };
        reservation.Fullscreen=full=>{
            if(mode!="docked")return;
            fullscreen=full;
            UpdateVisibility();
        };
        pulse.Tick+=(sender,e)=>{
            Desktop.Track();
            PollDiscovery();
            if(mode=="desktop" || mode=="maximized")UpdateVisibility();
            if(lastApp!=Desktop.App){ lastApp=Desktop.App;Post(new{kind="status",app=lastApp}); }
            if(++counter%5==0)RefreshStatus();
        };
        edgeTimer.Tick+=PollEdge;
        Deactivate+=(sender,e)=>{if(opened && !smoke){Clip(null);Post(new{kind="close"});}};
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {
        get{var cp=base.CreateParams;cp.ExStyle|=0x80;return cp;}
    }

    Region BarRegion(int height){
        int left=Px(inset),right=barWidth>0?Math.Min(Width,Px(inset+barWidth)):Width;
        int radius=Math.Min(Px(Math.Min(inset,14)),height/2);
        var bounds=Rectangle.FromLTRB(left,slideOffset,right,height);
        if(radius==0)return new Region(bounds);
        // Match the two rounded bottom corners, including the hit-test area.
        using(var path=new GraphicsPath()){
            int diameter=2*radius;
            path.AddLine(left,0,right,0);
            path.AddArc(right-diameter,height-diameter,diameter,diameter,0,90);
            path.AddArc(left,height-diameter,diameter,diameter,90,90);
            path.CloseFigure();
            var shape=new Region(path);
            shape.Intersect(bounds);
            return shape;
        }
    }
    void Clip(int[] rect){
        flyout=rect;
        int hostHeight=Px(barHeight);
        var region=BarRegion(hostHeight);
        opened=rect!=null && rect[2]>0 && rect[3]>0;
        if(opened){
            int x=Px(rect[0]),y=Px(rect[1]),w=Px(rect[2]),h=Px(rect[3]);
            hostHeight=Math.Max(hostHeight,Math.Min(view.Height,y+h));
            int d=Math.Min(Math.Min(w,h),Px(rect.Length==5?2*rect[4]:36));
            using(var path=new GraphicsPath()){
                path.AddArc(x,y,d,d,180,90);path.AddArc(x+w-d,y,d,d,270,90);
                path.AddArc(x+w-d,y+h-d,d,d,0,90);path.AddArc(x,y+h-d,d,d,90,90);
                path.CloseFigure();
                region.Union(path);
            }
        }
        // Install the cutout before expanding so no rectangular background flashes.
        var old=Region;Region=region;if(old!=null)old.Dispose();
        if(Height!=hostHeight)Height=hostHeight;
    }
    void LayoutBar(){
        scale=GetDpiForWindow(Handle)/96f;
        reservation.BarHeight=Px(barHeight);
        if(mode!="docked" || (smoke && !testReservation)){
            reservation.Release();
            var screen=Screen.PrimaryScreen.Bounds;
            reservation.Placed(new Rectangle(screen.Left,screen.Top,screen.Width,Px(barHeight)));
        }else{
            if(!reservation.Visible)reservation.Show();
            reservation.Place();
        }
    }
    protected override void OnLoad(EventArgs e){
        base.OnLoad(e);
        originalWorkArea=WorkArea();
        // Let the saved mode decide whether to reserve space, even on the first frame.
        var screen=Screen.PrimaryScreen.Bounds;
        scale=GetDpiForWindow(Handle)/96f;
        Region=new Region(Rectangle.Empty);
        Bounds=new Rectangle(screen.Left,screen.Top,screen.Width,Px(barHeight));
        view.Size=screen.Size;
    }
    protected override async void OnShown(EventArgs e){
        base.OnShown(e);
        try {
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AlpineMenu","WebView2");
            if(smoke)dir=Path.Combine(dir+"Tests","v11");
            var env=await CoreWebView2Environment.CreateAsync(null,dir);
            await view.EnsureCoreWebView2Async(env);
            var core=view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled=false;
            core.Settings.AreDevToolsEnabled=false;
            core.Settings.AreBrowserAcceleratorKeysEnabled=false;
            core.Settings.IsZoomControlEnabled=false;
            core.Settings.IsPinchZoomEnabled=false;
            core.Settings.IsStatusBarEnabled=false;
            core.Settings.IsPasswordAutosaveEnabled=false;
            core.Settings.IsGeneralAutofillEnabled=false;
            core.NewWindowRequested+=(sender,args)=>args.Handled=true;
            core.NavigationStarting+=(sender,args)=>args.Cancel=args.Uri!=Origin+"index.html";
            core.SetVirtualHostNameToFolderMapping("alpine.example",Path.Combine(Application.StartupPath,"ui"),CoreWebView2HostResourceAccessKind.Deny);
            core.WebMessageReceived+=MessageFromUI;
            core.Navigate(Origin+"index.html");
            if(smoke)return;
            tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray.Text="Alpine menu bar";
            var menu=new ContextMenuStrip();
            menu.Items.Add("Search",null,(s,a)=>ShowPanel("search"));
            menu.Items.Add("Menu Bar Settings",null,(s,a)=>ShowPanel("preferences"));
            menu.Items.Add("Quit Alpine",null,(s,a)=>Close());
            tray.ContextMenuStrip=menu;
            tray.DoubleClick+=(s,a)=>ShowPanel("preferences");
            tray.Visible=true;
            hotkey=RegisterHotKey(Handle,1,0x4003,32);
        } catch(Exception ex){Fail(ex.Message);}
    }
    void ShowPanel(string kind){
        if(edgeActive)HoldBar();
        else if(!Visible){Show();TopMost=true;}
        Activate();SetForegroundWindow(Handle);view.Focus();Post(new{kind});
    }
    void Post(object data){
        if(ready && !IsDisposed)view.CoreWebView2.PostWebMessageAsJson(json.Serialize(data));
    }
    void Fail(string message){
        if(smoke){Console.Error.WriteLine(message);Environment.ExitCode=1;}
        else MessageBox.Show(message,"Alpine",MessageBoxButtons.OK,MessageBoxIcon.Error);
        Close();
    }
    async void RefreshStatus(){
        if(refreshing || !ready)return;
        refreshing=true;
        try {
            Audio.Update();
            if(counter%25==0 && !writing){
                int revision=brightnessRevision;
                int current=await Task.Run(()=>Devices.GetBrightness());
                if(revision==brightnessRevision)devices.Brightness=current;
            }
            await devices.Refresh();
            if(!ready)return;
            var battery=SystemInformation.PowerStatus;
            float pct=battery.BatteryLifePercent;
            string data=json.Serialize(new{
                kind="status",volume=Audio.Level,mute=Audio.Muted,output=Audio.Name,headphones=Audio.Headphones,
                brightness=devices.Brightness,
                battery=battery.BatteryChargeStatus.HasFlag(BatteryChargeStatus.NoSystemBattery)||pct>1?-1:(int)Math.Round(pct*100),
                charging=battery.PowerLineStatus==PowerLineStatus.Online, wifi=Devices.IsOn(devices.Wifi),
                network=devices.Network,bluetooth=Devices.IsOn(devices.Bluetooth),
                title=devices.Title,artist=devices.Artist,playing=devices.Playing,art=devices.Art,startup=Desktop.Startup
            });
            if(data!=lastStatus){view.CoreWebView2.PostWebMessageAsJson(data);lastStatus=data;}
        } catch(Exception ex){if(smoke)Fail(ex.Message);}
        finally{refreshing=false;}
    }
    // Start immediately. Keep only the most recent drag position while WMI is busy.
    async void WriteBrightness(int level){
        brightnessRevision++;
        desired=devices.Brightness=level;
        if(writing)return;
        writing=true;
        try {
            while(desired>=0){
                int value=desired;
                desired=-1;
                if(!await Task.Run(()=>devices.SetBrightness(value)))throw new InvalidOperationException();
            }
        } catch {
            desired=devices.Brightness=-1;
            Post(new{kind="status",brightness=-1});
            Post(new{kind="error",message="This display does not support direct brightness changes. Use the display settings instead."});
        } finally{writing=false;}
    }
    async void MessageFromUI(object sender,CoreWebView2WebMessageReceivedEventArgs e){
        if(e.Source!=Origin+"index.html")return;
        try {
            var msg=json.Deserialize<Dictionary<string,string>>(e.WebMessageAsJson);
            string cmd=msg["action"],value=msg["value"];
            switch(cmd) {
                case "ready":
                    ready=true;
                    if(connectedDevices==null)connectedDevices=new Nearby(true);
                    UpdateVisibility();
                    Post(new{kind="status",app=Desktop.App,windows=Desktop.Windows()});
                    RefreshStatus();
                    if(!smoke)pulse.Start();
                    var tint=await Task.Run(()=>WallpaperTint());
                    if(tint!=null)Post(new{kind="tint",message=tint});
                    var apps=await Task.Run(()=>Desktop.ScanPrograms());
                    Post(new{kind="status",apps});
                    if(smoke)await SmokeTest();
                    return;
                case "appearance":ApplyAppearance(value);return;
                case "discover":SetDiscovery(value);return;
                case "join":await Join(value);return;
                case "hotspot":await ChangeHotspot(value=="on");return;
                case "bounds":
                    var rect=value.Split(',').Select(int.Parse).ToArray();
                    if((rect.Length!=4 && rect.Length!=5)||rect.Any(v=>v<0||v>32768))return;
                    if(!opened && rect[2]>0)Post(new{kind="status",windows=Desktop.Windows()});
                    Clip(rect);
                    if(opened && edgeActive)HoldBar();
                    return;
                case "volume": Audio.Update(Math.Max(0,Math.Min(100,int.Parse(value))));return;
                case "mute": Audio.Update(-1,true);break;
                case "brightness":
                    WriteBrightness(Math.Max(0,Math.Min(100,int.Parse(value))));return;
                case "bluetooth":case "wifi":
                    if(!await devices.ToggleRadio(cmd))Desktop.Run(cmd+"Settings","");
                    break;
                case "startup":Desktop.Startup=!Desktop.Startup;break;
                case "quit":Close();return;
                case "complete":tray.ShowBalloonTip(5000,"Alpine","Focus session complete. Time for a break.",ToolTipIcon.Info);return;
                default: Desktop.Run(cmd,value);return;
            }
            lastStatus="";RefreshStatus();
        } catch(Exception ex){
            lastStatus="";
            Post(new{kind="error",message=ex.Message});
        }
    }
    // Use only a small grid of wallpaper colors locally to tint the frosted surfaces.
    static string WallpaperTint(){
        try{
            string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Microsoft","Windows","Themes","TranscodedWallpaper");
            if(!File.Exists(path))return null;
            using(var wallpaper=Image.FromFile(path))
            using(var grid=new Bitmap(24,14))
            using(var output=new MemoryStream()){
                using(var g=Graphics.FromImage(grid)){
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.DrawImage(wallpaper,0,0,24,14);
                }
                grid.Save(output,System.Drawing.Imaging.ImageFormat.Png);
                return Convert.ToBase64String(output.ToArray());
            }
        }catch{return null;}
    }
    [StructLayout(LayoutKind.Sequential)] struct Area {public int left,top,right,bottom;}
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action,uint param,out Area area,uint flags);
    static Rectangle WorkArea(){
        Area r;
        if(!SystemParametersInfo(48,0,out r,0))throw new InvalidOperationException("Unable to read work area");
        return Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom);
    }
    async Task SmokeTest(){
        try {
            for(int i=0;i<80 && refreshing;i++)await Task.Delay(125);
            if(!ready)return;
            if(lastStatus=="")throw new Exception("Missing native status");
            await view.CoreWebView2.ExecuteScriptAsync("document.querySelector('[data-id=controls]').click()");
            await Task.Delay(550);
            if(!opened || Height<=Px(barHeight) || Region.IsVisible(10,Height-10))throw new Exception("Invalid flyout region");
            var rendered=await view.CoreWebView2.ExecuteScriptAsync("document.querySelectorAll('.controls .tile').length");
            if(rendered!="7")throw new Exception("Control Center tiles: "+rendered);
            Post(new{kind="close"});
            await Task.Delay(300);
            if(opened || Height!=Px(barHeight))throw new Exception("Dismiss did not restore the bar height");
            if(Environment.GetCommandLineArgs().Contains("--radio-test"))await TestConnectivity();
            if(testReservation){
                if(WorkArea().Top!=originalWorkArea.Top+Px(34))throw new Exception("Incorrect work area while docked");
                await TestAppearance();
                reservation.Close();
                await Task.Delay(500);
                if(WorkArea()!=originalWorkArea)throw new Exception("Work area was not restored");
                Console.WriteLine("AppBar reservation and work area restoration passed.");
            }
            Console.WriteLine("WebView2 ready. Native status, Control Center, clipping and dismissal passed.");
            Close();
        } catch(Exception ex){Fail(ex.Message);}
    }
    protected override void WndProc(ref Message m){
        // WM_MOUSEACTIVATE arrives before the menu takes focus.
        if(m.Msg==0x0021 && ready && !opened)Desktop.Track();
        base.WndProc(ref m);
        if(m.Msg==0x0312 && ready)ShowPanel("search");
        if((m.Msg==0x02E0 || m.Msg==0x007E) && ready)BeginInvoke((Action)LayoutBar);
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        ready=false;pulse.Stop();edgeTimer.Dispose();
        if(connectedDevices!=null)connectedDevices.Dispose();
        SetDiscovery("");
        if(hotkey)UnregisterHotKey(Handle,1);
        tray.Visible=false;tray.Dispose();
        if(!reservation.IsDisposed)reservation.Close();
        base.OnFormClosing(e);
    }
    [STAThread] static void Main(string[] args){
        bool smoke=args.Contains("--smoke-test") || args.Contains("--appbar-test") || args.Contains("--radio-test");
        using(var single=new System.Threading.Mutex(true,@"Local\Alpine.MenuBar"+(smoke?".test":""),out created)){
            if(!created)return;
            SetProcessDpiAwarenessContext(new IntPtr(-4));
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Alpine(smoke,args.Contains("--appbar-test")));
        }
    }
    static bool created;
}
