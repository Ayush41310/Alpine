using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

static class Desktop {
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr handle);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr handle,int command);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr handle);
    [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr handle);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr handle,int flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle,out Rect rect);
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int left,top,right,bottom; }
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr handle);
    [DllImport("user32.dll")] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int process);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder title,int size);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder name,int size);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h,int command);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h,int attr,out int value,int size);
    [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,int flags,UIntPtr info);
    delegate bool Visitor(IntPtr handle,IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Visitor visit,IntPtr data);

    static readonly int pid=Process.GetCurrentProcess().Id;
    public static bool MaximizedOnPrimary(IntPtr bar, IntPtr testWindow){
        var monitor=MonitorFromWindow(bar,1);
        var bounds=Screen.PrimaryScreen.Bounds;
        bool found=false;
        EnumWindows((h,d)=>{
            if(testWindow!=IntPtr.Zero && h!=testWindow)return true;
            if(!IsWindowVisible(h)||IsIconic(h)||GetWindow(h,4)!=IntPtr.Zero||(GetWindowLong(h,-20)&128)!=0)return true;
            int owner,cloaked;
            GetWindowThreadProcessId(h,out owner);
            if((owner==pid && h!=testWindow)||MonitorFromWindow(h,0)!=monitor)return true;
            Rect r;
            if(!GetWindowRect(h,out r))return true;
            bool covering=r.left<=bounds.Left && r.right>=bounds.Right && r.top<=bounds.Top && r.bottom>=bounds.Bottom;
            if(!IsZoomed(h)&&!covering)return true;
            if(DwmGetWindowAttribute(h,14,out cloaked,4)==0 && cloaked!=0)return true;
            var name=new StringBuilder(256);
            GetClassName(h,name,name.Capacity);
            if(new[]{"Progman","WorkerW","Shell_TrayWnd","Shell_SecondaryTrayWnd","Windows.UI.Core.CoreWindow"}.Contains(name.ToString()))return true;
            found=true;
            return false;
        },IntPtr.Zero);
        return found;
    }
    const string startupKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public static bool Startup {
        get { return Registry.GetValue(@"HKEY_CURRENT_USER\"+startupKey,"Alpine",null) != null; }
        set {
            using(var key=Registry.CurrentUser.CreateSubKey(startupKey)){
                if(value) key.SetValue("Alpine","\""+Application.ExecutablePath+"\"");
                else key.DeleteValue("Alpine",false);
            }
        }
    }

    static IntPtr target;
    public static string App="Explorer";
    static readonly Dictionary<string,string> names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"explorer","Explorer"},{"chrome","Chrome"},{"msedge","Edge"},{"Code","Visual Studio Code"},
        {"WINWORD","Word"},{"EXCEL","Excel"},{"POWERPNT","PowerPoint"},{"ApplicationFrameHost","Windows"},
        {"firefox","Firefox"},{"notepad","Notepad"},{"WindowsTerminal","Terminal"}
    };
    public static void Track() {
        var h=GetForegroundWindow();
        if(h==IntPtr.Zero || h==target) return;
        int owner; GetWindowThreadProcessId(h,out owner);
        if(owner==pid) return;
        var name=new StringBuilder(256);
        GetClassName(h,name,name.Capacity);
        if(name.ToString()=="Shell_TrayWnd")return;
        try {
            using(var p=Process.GetProcessById(owner)){
                var key=p.ProcessName;
                string label;
                App=names.TryGetValue(key,out label)?label:char.ToUpper(key[0])+key.Substring(1);
                target=h;
            }
        } catch(ArgumentException) {}
        catch(InvalidOperationException) {}
    }
    static readonly Dictionary<long,IntPtr> windows=new Dictionary<long,IntPtr>();
    public static object[] Windows(){
        windows.Clear();
        var result=new List<object>();
        EnumWindows((h,d)=>{
            if(!IsWindowVisible(h) || GetWindow(h,4)!=IntPtr.Zero || (GetWindowLong(h,-20)&128)!=0) return true;
            int owner,hidden;
            GetWindowThreadProcessId(h,out owner);
            if(owner==pid || (DwmGetWindowAttribute(h,14,out hidden,4)==0 && hidden!=0)) return true;
            var text=new StringBuilder(256);
            if(GetWindowText(h,text,text.Capacity)==0 || text.ToString()=="Program Manager")return true;
            windows[h.ToInt64()]=h;
            result.Add(new {id=h.ToInt64(),name=text.ToString()});
            return true;
        },IntPtr.Zero);
        return result.ToArray();
    }
    static string[] programs = new string[0];
    public static object[] ScanPrograms() {
        var shortcuts=new List<string>();
        foreach(var folder in new[]{Environment.SpecialFolder.Programs,Environment.SpecialFolder.CommonPrograms}) {
            try { shortcuts.AddRange(Directory.GetFiles(Environment.GetFolderPath(folder),"*.lnk", SearchOption.AllDirectories)); }
            catch(UnauthorizedAccessException) {} catch(IOException) {}
        }
        programs=shortcuts.Where(p=>!Path.GetFileName(p).ToLowerInvariant().StartsWith("uninstall"))
            .OrderBy(p=>Path.GetFileName(p)).GroupBy(p=>Path.GetFileNameWithoutExtension(p)).Select(g=>g.First()).ToArray();
        return programs.Select((path,index)=>(object)new{id=index,name=Path.GetFileNameWithoutExtension(path)}).ToArray();
    }

    static readonly Dictionary<string,string> settings=new Dictionary<string,string>{
        {"settings",""},{"network","network"},{"bluetoothSettings","bluetooth"},{"wifiSettings","network-wifi"},
        {"hotspotSettings","network-mobilehotspot"},{"locationSettings","privacy-location"},
        {"displaySettings","display"},{"power","powersleep"},{"shareSettings","crossdevice"},
        {"soundSettings","sound"},{"mixer","apps-volume"},{"dateSettings","dateandtime"}
    };
    static readonly Dictionary<string,string> paths=new Dictionary<string,string>{
        {"explorer","shell:MyComputerFolder"},{"home","shell:Profile"},{"downloads","shell:Downloads"},
        {"desktopFolder","shell:Desktop"},{"documents","shell:Personal"},{"pictures","shell:My Pictures"},
        {"music","shell:My Music"},{"videos","shell:My Video"},{"recycle","shell:RecycleBinFolder"}
    };
    static readonly Dictionary<string,Keys[]> shortcuts=new Dictionary<string,Keys[]> {
        {"new",new[]{Keys.ControlKey,Keys.N}},{"folder",new[]{Keys.ControlKey,Keys.ShiftKey,Keys.N}},
        {"save",new[]{Keys.ControlKey,Keys.S}},{"open",new[]{Keys.ControlKey,Keys.O}},
        {"print",new[]{Keys.ControlKey,Keys.P}},{"close",new[]{Keys.Menu,Keys.F4}},
        {"undo",new[]{Keys.ControlKey,Keys.Z}},{"redo",new[]{Keys.ControlKey,Keys.Y}},
        {"cut",new[]{Keys.ControlKey,Keys.X}},{"copy",new[]{Keys.ControlKey,Keys.C}},
        {"paste",new[]{Keys.ControlKey,Keys.V}},{"all",new[]{Keys.ControlKey,Keys.A}},
        {"find",new[]{Keys.ControlKey,Keys.F}},{"refresh",new[]{Keys.F5}},{"fullscreen",new[]{Keys.F11}},
        {"zoomIn",new[]{Keys.ControlKey,Keys.Oemplus}},{"zoomOut",new[]{Keys.ControlKey,Keys.OemMinus}},
        {"zoomReset",new[]{Keys.ControlKey,Keys.D0}},{"back",new[]{Keys.Menu,Keys.Left}},
        {"forward",new[]{Keys.Menu,Keys.Right}},{"up",new[]{Keys.Menu,Keys.Up}},
        {"tasks",new[]{Keys.LWin,Keys.Tab}},{"desktop",new[]{Keys.LWin,Keys.D}},
        {"left",new[]{Keys.LWin,Keys.Left}},{"right",new[]{Keys.LWin,Keys.Right}},
        {"connect",new[]{Keys.LWin,Keys.K}},{"project",new[]{Keys.LWin,Keys.P}},
        {"run",new[]{Keys.LWin,Keys.R}},{"clipboard",new[]{Keys.LWin,Keys.V}},
        {"play",new[]{Keys.MediaPlayPause}},{"next",new[]{Keys.MediaNextTrack}},{"previous",new[]{Keys.MediaPreviousTrack}}
    };
    static void Key(Keys key,bool released){
        bool extended=key>=Keys.MediaNextTrack && key<=Keys.MediaPlayPause || key==Keys.LWin || (key>=Keys.Left && key<=Keys.Down);
        keybd_event((byte)key,0,(released?2:0)|(extended?1:0),UIntPtr.Zero);
    }
    static void Start(string path,string args="") {
        Process.Start(new ProcessStartInfo(path,args){UseShellExecute=true});
    }
    public static void Run(string command, string value) {
        if(command=="networkPicker"){Start("ms-availablenetworks:");return;}
        if(settings.ContainsKey(command)){Start("ms-settings:"+settings[command]);return;}
        if(paths.ContainsKey(command)){Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),paths[command]);return;}
        if(command=="taskManager"){Start(Path.Combine(Environment.SystemDirectory,"Taskmgr.exe"));return;}
        if(command=="lock"){LockWorkStation();return;}
        if(command=="launch"){
            int id;
            if(int.TryParse(value,out id) && id>=0 && id<programs.Length)Start(programs[id]);
            return;
        }
        if(command=="window"){
            long id; IntPtr selected;
            if(long.TryParse(value,out id) && windows.TryGetValue(id,out selected)){
                if(IsIconic(selected)) ShowWindowAsync(selected,9);
                SetForegroundWindow(selected);
            }
            return;
        }
        bool media=command=="play"||command=="previous"||command=="next";
        bool global=media||new[]{"connect","project","desktop","tasks","run"}.Contains(command);
        if(!global) {
            if(target==IntPtr.Zero || !IsWindowVisible(target)) throw new InvalidOperationException("Select a window first.");
            var name=new StringBuilder(256);
            GetClassName(target,name,name.Capacity);
            if(name.ToString()=="Progman" || name.ToString()=="WorkerW") {
                if(command=="new"){Run("explorer","");return;}
                if(new[]{"close","minimize","maximize","restore","left","right"}.Contains(command))
                    throw new InvalidOperationException("Select an application window first.");
            }
            if(command=="minimize"){ShowWindowAsync(target,6);return;}
            if(command=="maximize"){ShowWindowAsync(target,3);return;}
            if(command=="restore"){ShowWindowAsync(target,9);return;}
            if(!SetForegroundWindow(target) && GetForegroundWindow()!=target)
                throw new InvalidOperationException("Windows could not activate this window.");
        }
        Keys[] keys;
        if(!shortcuts.TryGetValue(command,out keys))return;
        foreach(var key in keys) Key(key,false);
        foreach(var key in keys.Reverse()) Key(key,true);
    }
}
